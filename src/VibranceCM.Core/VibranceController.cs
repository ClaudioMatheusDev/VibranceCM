using VibranceCM.Core.Display;
using VibranceCM.Core.Gpu;
using VibranceCM.Core.Monitoring;
using VibranceCM.Core.Settings;

namespace VibranceCM.Core;

/// <summary>
/// Decide a vibrância de cada monitor e a resolução do monitor do jogo a partir da janela
/// em primeiro plano e das regras. Só mexe no driver quando o valor atual é diferente.
/// </summary>
public sealed class VibranceController
{
    private IVibranceProvider? _provider;
    private readonly IDisplayModeService? _displayModes;
    private AppSettings _settings;
    private ForegroundInfo? _foreground;

    // Monitor cuja resolução foi trocada por nós e precisa ser restaurado.
    private string? _resolutionChangedOn;
    // Última troca recusada pelo monitor: não tenta de novo até o jogo sair da frente.
    private (string Device, DisplayMode Mode)? _failedResolution;
    // Monitores cujo último ajuste de vibrância falhou: o erro é avisado uma vez, não a cada checagem.
    private readonly HashSet<string> _failedVibrance = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="provider">GPU para a vibrância; null se não houver NVIDIA/AMD (a resolução continua funcionando).</param>
    /// <param name="displayModes">Serviço de resolução; null desativa a troca de resolução.</param>
    public VibranceController(IVibranceProvider? provider, AppSettings settings, IDisplayModeService? displayModes = null)
    {
        _provider = provider;
        _settings = settings;
        _displayModes = displayModes;
    }

    public IVibranceProvider? Provider => _provider;

    /// <summary>Regra em uso no momento (null = vibrância do Windows).</summary>
    public AppRule? ActiveRule { get; private set; }

    public bool Paused { get; private set; }

    /// <summary>Disparado quando a regra ativa muda.</summary>
    public event EventHandler? ActiveRuleChanged;

    /// <summary>Disparado quando o driver ou o monitor recusa um ajuste (uma vez por problema, não a cada checagem).</summary>
    public event EventHandler<string>? Error;

    /// <summary>Disparado quando um monitor que vinha falhando voltou a aceitar a vibrância.</summary>
    public event EventHandler? Recovered;

    /// <summary>Há monitores recusando a vibrância agora (sinal de que a lista de monitores pode estar velha).</summary>
    public bool HasVibranceErrors => _failedVibrance.Count > 0;

    /// <summary>
    /// Troca a GPU em uso (a lista de monitores foi relida) e reaplica o estado atual.
    /// Quem chama é dono do provider antigo e deve descartá-lo.
    /// </summary>
    public void ReplaceProvider(IVibranceProvider? provider)
    {
        _provider = provider;
        _failedVibrance.Clear();
        Reevaluate();
    }

    public void UpdateSettings(AppSettings settings)
    {
        _settings = settings;
        Reevaluate();
    }

    public void OnForegroundChanged(ForegroundInfo? foreground)
    {
        _foreground = foreground;
        Reevaluate();
    }

    public void SetPaused(bool paused)
    {
        Paused = paused;
        Reevaluate();
    }

    /// <summary>Volta vibrância e resolução ao normal do Windows (ao sair do app).</summary>
    public void RestoreAll()
    {
        foreach (var display in Displays)
            ApplyVibrance(display, _settings.WindowsLevel);
        RestoreResolution();
    }

    /// <summary>Reaplica o estado atual; chamar também periodicamente, porque o driver pode resetar o valor.</summary>
    public void Reevaluate()
    {
        var rule = Paused ? null : RuleMatcher.Find(_settings.Rules, _foreground);

        foreach (var display in Displays)
        {
            bool gameOnThisDisplay = rule is not null &&
                (!_settings.OnlyGameMonitor || SameDevice(display.DeviceName, _foreground?.MonitorDeviceName));
            ApplyVibrance(display, gameOnThisDisplay ? rule!.Level : _settings.WindowsLevel);
        }

        ApplyResolution(rule);

        if (!ReferenceEquals(rule, ActiveRule))
        {
            ActiveRule = rule;
            ActiveRuleChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private IReadOnlyList<GpuDisplay> Displays => _provider?.Displays ?? Array.Empty<GpuDisplay>();

    private void ApplyVibrance(GpuDisplay display, int percent)
    {
        try
        {
            int target = display.Range.ToRaw(percent);
            if (_provider!.GetRawLevel(display) != target)
                _provider.SetRawLevel(display, target);
            if (_failedVibrance.Remove(display.DeviceName) && _failedVibrance.Count == 0)
                Recovered?.Invoke(this, EventArgs.Empty);
        }
        catch (GpuException ex)
        {
            if (_failedVibrance.Add(display.DeviceName))
                Error?.Invoke(this, ex.Message);
        }
    }

    private void ApplyResolution(AppRule? rule)
    {
        if (_displayModes is null) return;

        DisplayMode? desired = rule?.Resolution;
        string? device = desired is null ? null : _foreground?.MonitorDeviceName;

        // Jogo saiu da frente, mudou de monitor ou não pede resolução: restaura o que trocamos.
        if (_resolutionChangedOn is not null && !SameDevice(_resolutionChangedOn, device))
            RestoreResolution();

        if (device is null || desired is null)
        {
            _failedResolution = null;
            return;
        }

        if (_failedResolution is { } failed && SameDevice(failed.Device, device) && failed.Mode == desired) return;

        var current = _displayModes.GetCurrent(device);
        if (current is not null && desired.IsSatisfiedBy(current)) return;

        if (_displayModes.TrySet(device, desired, out string? error))
        {
            _resolutionChangedOn = device;
        }
        else
        {
            _failedResolution = (device, desired);
            Error?.Invoke(this, error ?? $"Não foi possível usar {desired} em {device}.");
        }
    }

    private void RestoreResolution()
    {
        if (_displayModes is null || _resolutionChangedOn is null) return;
        _displayModes.Restore(_resolutionChangedOn);
        _resolutionChangedOn = null;
    }

    private static bool SameDevice(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
