using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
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
    // Com o driver recusando a vibrância, relê os monitores no máximo a cada 15 s.
    private static readonly TimeSpan GpuRetryInterval = TimeSpan.FromSeconds(15);

    private readonly bool _forceMinimized;
    private readonly DispatcherTimer _pollTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    // O Windows avisa várias vezes seguidas numa troca de monitor: espera assentar antes de reler.
    private readonly DispatcherTimer _gpuReloadTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private DateTime _lastGpuReload = DateTime.MinValue;
    private ForegroundWatcher? _watcher;
    private TrayIcon? _tray;
    private MainWindow? _window;
    private bool _crashed;

    public App(bool forceMinimized) => _forceMinimized = forceMinimized;

    public SettingsStore Store { get; } = new();
    public AppSettings Settings { get; private set; } = new();
    public IVibranceProvider? Provider { get; private set; }
    public IReadOnlyList<string> GpuDiagnostics { get; private set; } = Array.Empty<string>();
    public DisplayModeService DisplayModes { get; } = new();
    public VibranceController Controller { get; private set; } = null!;

    /// <summary>Estado mudou (regra ativa, pausa, erro): a janela e a bandeja se atualizam.</summary>
    public event EventHandler? StateChanged;

    /// <summary>A lista de GPUs/monitores foi relida (monitor ligado/desligado, driver reiniciado).</summary>
    public event EventHandler? GpuChanged;

    public string? LastError { get; private set; }

    public static new App Current => (App)Application.Current;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledUiException;
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            ErrorLog.Write("Tarefa com erro não observado", args.Exception);
            args.SetObserved();
        };

        ApplicationThemeManager.ApplySystemTheme();
        RepairStartupEntry();

        Settings = Store.Load();
        Provider = VibranceProviderFactory.TryCreate(out var diagnostics);
        GpuDiagnostics = diagnostics;

        // Sem NVIDIA/AMD o controller ainda cuida da resolução por jogo.
        Controller = new VibranceController(Provider, Settings, DisplayModes);
        Controller.ActiveRuleChanged += (_, _) => { LastError = null; RaiseStateChanged(); };
        Controller.Error += (_, message) => { LastError = message; RaiseStateChanged(); };
        Controller.Recovered += (_, _) => { LastError = null; RaiseStateChanged(); };

        _watcher = new ForegroundWatcher();
        _watcher.ForegroundChanged += (_, info) => Controller.OnForegroundChanged(info);

        // Rede de segurança: o driver pode resetar a vibrância (troca de resolução, outro app etc.).
        _pollTimer.Tick += (_, _) => OnPoll();
        _pollTimer.Start();
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveSettings(); };
        _gpuReloadTimer.Tick += (_, _) => { _gpuReloadTimer.Stop(); ReloadGpu(); };

        // Monitor ligado/desligado ou resolução trocada: as referências da GPU podem ter mudado.
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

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
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _pollTimer.Stop();
        _gpuReloadTimer.Stop();
        if (_saveTimer.IsEnabled) { _saveTimer.Stop(); SaveSettings(); }
        _watcher?.Dispose();
        RestoreDisplays();
        Provider?.Dispose();
        _tray?.Dispose();
        base.OnExit(e);
    }

    // ----- Monitores / GPU -----

    private void OnPoll()
    {
        Controller.OnForegroundChanged(ForegroundWatcher.Current());

        // Driver recusando a vibrância sem o Windows ter avisado de troca de monitor
        // (driver atualizado ou reiniciado): tenta reler a lista de monitores.
        if (Controller.HasVibranceErrors && DateTime.UtcNow - _lastGpuReload > GpuRetryInterval)
            ReloadGpu();
    }

    // Vem de uma thread do SystemEvents: só agenda na thread da UI.
    private void OnDisplaySettingsChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() => { _gpuReloadTimer.Stop(); _gpuReloadTimer.Start(); });

    /// <summary>Relê GPU e monitores e reaplica o estado atual nos monitores novos.</summary>
    private void ReloadGpu()
    {
        _lastGpuReload = DateTime.UtcNow;

        // Primeiro solta o driver antigo: NVAPI/ADL não gostam de duas sessões abertas ao mesmo tempo.
        var old = Provider;
        Provider = null;
        Controller.ReplaceProvider(null);
        old?.Dispose();

        Provider = VibranceProviderFactory.TryCreate(out var diagnostics);
        GpuDiagnostics = diagnostics;
        Controller.ReplaceProvider(Provider);

        GpuChanged?.Invoke(this, EventArgs.Empty);
        RaiseStateChanged();
    }

    // ----- Erros inesperados -----

    private void OnUnhandledUiException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        if (_crashed) return; // um erro durante o próprio tratamento não abre outra caixa
        _crashed = true;

        ErrorLog.Write("Erro inesperado na interface", e.Exception);
        // Antes de qualquer coisa, devolve a tela ao normal: o app vai fechar.
        RestoreDisplays();

        MessageBox.Show(
            $"O VibranceCM encontrou um erro inesperado e vai fechar. A vibrância e a resolução do Windows foram restauradas.\n\n" +
            $"{e.Exception.Message}\n\nDetalhes em:\n{ErrorLog.FilePath}",
            "VibranceCM", MessageBoxButton.OK, MessageBoxImage.Error);
        Quit();
    }

    /// <summary>Último recurso (erro numa thread fora da UI): grava e devolve a tela ao normal.</summary>
    public static void OnFatalException(Exception exception)
    {
        ErrorLog.Write("Erro fatal", exception);
        if (Application.Current is App app)
        {
            try { app.Dispatcher.Invoke(app.RestoreDisplays, TimeSpan.FromSeconds(2)); }
            catch { /* a UI pode estar travada; não há mais o que fazer */ }
        }
    }

    /// <summary>Vibrância e resolução de volta ao Windows, sem deixar um erro aqui impedir a saída.</summary>
    private void RestoreDisplays()
    {
        try
        {
            Controller?.RestoreAll();
        }
        catch (Exception ex)
        {
            ErrorLog.Write("Falha ao restaurar a tela", ex);
        }
    }

    // ----- Configurações -----

    private void SaveSettings()
    {
        try
        {
            Store.Save(Settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Arquivo preso pelo antivírus, disco cheio...: avisa e tenta de novo na próxima mudança.
            ErrorLog.Write("Falha ao salvar as configurações", ex);
            LastError = $"Não foi possível salvar as configurações: {ex.Message}";
            RaiseStateChanged();
        }
    }

    /// <summary>
    /// "Iniciar com o Windows" guarda o caminho do .exe. Se o app foi movido ou atualizado para outra pasta,
    /// aponta a entrada para este .exe, senão o Windows continuaria abrindo a versão antiga.
    /// </summary>
    private static void RepairStartupEntry()
    {
        try
        {
            StartupManager.RepairPath();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            ErrorLog.Write("Falha ao atualizar a entrada de inicialização", ex);
        }
    }

    private void RaiseStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);
}
