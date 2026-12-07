using VibranceCM.Core.Gpu;
using VibranceCM.Core.Monitoring;
using VibranceCM.Core.Settings;

namespace VibranceCM.Core;

/// <summary>
/// Decide qual vibrância cada monitor deve ter a partir da janela em primeiro plano
/// e das regras, e aplica no driver só quando o valor atual for diferente.
/// </summary>
public sealed class VibranceController
{
    private readonly IVibranceProvider _provider;
    private AppSettings _settings;
    private ForegroundInfo? _foreground;

    public VibranceController(IVibranceProvider provider, AppSettings settings)
    {
        _provider = provider;
        _settings = settings;
    }

    public IVibranceProvider Provider => _provider;

    /// <summary>Regra em uso no momento (null = vibrância do Windows).</summary>
    public AppRule? ActiveRule { get; private set; }

    public bool Paused { get; private set; }

    /// <summary>Disparado quando a regra ativa muda.</summary>
    public event EventHandler? ActiveRuleChanged;

    /// <summary>Disparado quando o driver recusa um ajuste.</summary>
    public event EventHandler<string>? Error;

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

    /// <summary>Volta todos os monitores para a vibrância do Windows (ao sair do app).</summary>
    public void RestoreWindowsLevel()
    {
        foreach (var display in _provider.Displays)
            Apply(display, _settings.WindowsLevel);
    }

    /// <summary>Reaplica o estado atual; chamar também periodicamente, porque o driver pode resetar o valor.</summary>
    public void Reevaluate()
    {
        var rule = Paused ? null : RuleMatcher.Find(_settings.Rules, _foreground);

        foreach (var display in _provider.Displays)
        {
            bool gameOnThisDisplay = rule is not null &&
                (!_settings.OnlyGameMonitor ||
                 string.Equals(display.DeviceName, _foreground?.MonitorDeviceName, StringComparison.OrdinalIgnoreCase));
            Apply(display, gameOnThisDisplay ? rule!.Level : _settings.WindowsLevel);
        }

        if (!ReferenceEquals(rule, ActiveRule))
        {
            ActiveRule = rule;
            ActiveRuleChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Apply(GpuDisplay display, int percent)
    {
        try
        {
            int target = display.Range.ToRaw(percent);
            if (_provider.GetRawLevel(display) != target)
                _provider.SetRawLevel(display, target);
        }
        catch (GpuException ex)
        {
            Error?.Invoke(this, ex.Message);
        }
    }
}
