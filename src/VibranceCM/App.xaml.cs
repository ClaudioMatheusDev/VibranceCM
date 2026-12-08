using System.Windows;
using VibranceCM.Core;
using VibranceCM.Core.Display;
using VibranceCM.Core.Gpu;
using VibranceCM.Core.Monitoring;
using VibranceCM.Core.Settings;
using Wpf.Ui.Appearance;

namespace VibranceCM;

/// <summary>
/// Dono do estado do app: configurações, GPU, controller, monitor de janela e bandeja.
/// A janela principal só mostra e edita esse estado, e pode ser fechada sem parar nada.
/// </summary>
public partial class App : Application
{
    private readonly bool _forceMinimized;
    private readonly System.Windows.Threading.DispatcherTimer _pollTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly System.Windows.Threading.DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private ForegroundWatcher? _watcher;
    private TrayIcon? _tray;
    private MainWindow? _window;

    public App(bool forceMinimized) => _forceMinimized = forceMinimized;

    public SettingsStore Store { get; } = new();
    public AppSettings Settings { get; private set; } = new();
    public IVibranceProvider? Provider { get; private set; }
    public IReadOnlyList<string> GpuDiagnostics { get; private set; } = Array.Empty<string>();
    public DisplayModeService DisplayModes { get; } = new();
    public VibranceController Controller { get; private set; } = null!;

    /// <summary>Estado mudou (regra ativa, pausa, erro): a janela e a bandeja se atualizam.</summary>
    public event EventHandler? StateChanged;

    public string? LastError { get; private set; }

    public static new App Current => (App)Application.Current;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ApplicationThemeManager.ApplySystemTheme();

        Settings = Store.Load();
        Provider = VibranceProviderFactory.TryCreate(out var diagnostics);
        GpuDiagnostics = diagnostics;

        // Sem NVIDIA/AMD o controller ainda cuida da resolução por jogo.
        Controller = new VibranceController(Provider, Settings, DisplayModes);
        Controller.ActiveRuleChanged += (_, _) => { LastError = null; RaiseStateChanged(); };
        Controller.Error += (_, message) => { LastError = message; RaiseStateChanged(); };

        _watcher = new ForegroundWatcher();
        _watcher.ForegroundChanged += (_, info) => Controller.OnForegroundChanged(info);

        // Rede de segurança: o driver pode resetar a vibrância (troca de resolução, outro app etc.).
        _pollTimer.Tick += (_, _) => Controller.OnForegroundChanged(ForegroundWatcher.Current());
        _pollTimer.Start();
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); Store.Save(Settings); };

        _tray = new TrayIcon(this);
        Controller.OnForegroundChanged(ForegroundWatcher.Current());

        if (!(_forceMinimized || Settings.StartMinimized))
            ShowMainWindow();
    }

    public void ShowMainWindow()
    {
        if (_window is null)
        {
            _window = new MainWindow(this);
            _window.Closed += (_, _) => _window = null; // fechar só esconde na bandeja; a janela é recriada depois
        }
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    /// <summary>Aplica e agenda a gravação das configurações (espera 500 ms para juntar várias mudanças).</summary>
    public void SettingsChanged()
    {
        Controller.UpdateSettings(Settings);
        _saveTimer.Stop();
        _saveTimer.Start();
        RaiseStateChanged();
    }

    public void SetPaused(bool paused)
    {
        Controller.SetPaused(paused);
        RaiseStateChanged();
    }

    /// <summary>Resumo curto do estado para a janela e a dica da bandeja.</summary>
    public string StatusText => Controller switch
    {
        { Paused: true } => "Pausado — vibrância e resolução do Windows",
        { ActiveRule: { } rule } => $"Jogo ativo: {rule.Name} ({rule.Level}%" +
                                    (rule.Resolution is null ? ")" : $", {rule.Resolution})"),
        _ when Provider is null => "Sem GPU compatível para vibrância",
        _ => $"Windows ({Settings.WindowsLevel}%)",
    };

    /// <summary>Verdadeiro durante "Sair": aí o X da janela fecha de verdade em vez de esconder.</summary>
    public bool IsExiting { get; private set; }

    public void Quit()
    {
        IsExiting = true;
        _window?.Close();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _pollTimer.Stop();
        if (_saveTimer.IsEnabled) { _saveTimer.Stop(); Store.Save(Settings); }
        _watcher?.Dispose();
        Controller?.RestoreAll();
        Provider?.Dispose();
        _tray?.Dispose();
        base.OnExit(e);
    }

    private void RaiseStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);
}
