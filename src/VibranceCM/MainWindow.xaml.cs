using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using VibranceCM.Core.Display;
using VibranceCM.Core.Gpu;
using VibranceCM.Core.Settings;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace VibranceCM;

public partial class MainWindow : FluentWindow
{
    private readonly App _app;
    private bool _loading;

    public MainWindow(App app)
    {
        _app = app;
        InitializeComponent();

        // Claro/escuro e cor de destaque acompanham o Windows, inclusive se mudarem com o app aberto.
        SystemThemeWatcher.Watch(this);

        LoadValues();
        _app.StateChanged += OnAppStateChanged;
        _app.GpuChanged += OnGpuChanged;
        Closed += (_, _) =>
        {
            _app.StateChanged -= OnAppStateChanged;
            _app.GpuChanged -= OnGpuChanged;
        };
        UpdateStatus();
    }

    private AppSettings Settings => _app.Settings;

    private void LoadValues()
    {
        _loading = true;

        LoadGpu();

        WindowsLevelSlider.Value = Math.Clamp(Settings.WindowsLevel, 0, 100);
        WindowsLevelText.Text = $"{Settings.WindowsLevel}%";
        OnlyGameMonitorSwitch.IsChecked = Settings.OnlyGameMonitor;
        StartMinimizedSwitch.IsChecked = Settings.StartMinimized;
        StartWithWindowsSwitch.IsChecked = StartupManager.IsEnabled;
        FooterText.Text = $"VibranceCM {typeof(App).Assembly.GetName().Version?.ToString(3)} · Fechar a janela mantém o app rodando na bandeja.";
        RefreshRules();

        _loading = false;
    }

    /// <summary>Seção "Placa de vídeo" e avisos de driver; refeita quando os monitores são relidos.</summary>
    private void LoadGpu()
    {
        GpuInfo.IsOpen = false;

        var provider = _app.Provider;
        if (provider is null)
        {
            GpuTitle.Text = "Nenhuma GPU NVIDIA ou AMD compatível";
            GpuDetails.Text = "A vibrância não será alterada; a resolução por jogo continua funcionando.";
            MonitorChips.ItemsSource = null;
            ShowGpuInfo("Vibrância indisponível",
                string.Join(Environment.NewLine, _app.GpuDiagnostics.DefaultIfEmpty("Driver NVIDIA ou AMD não encontrado.")),
                InfoBarSeverity.Warning);
        }
        else
        {
            GpuTitle.Text = provider.VendorName;
            GpuDetails.Text = $"{provider.Displays.Count} monitor(es) com controle de vibrância";
            MonitorChips.ItemsSource = provider.Displays.Select(d => d.DeviceName.Replace(@"\\.\", string.Empty)).ToList();
        }

        var (nvidia, amd) = VibranceProviderFactory.DetectInstalledDrivers();
        string? conflict = VibranceProviderFactory.BuildDriverConflictWarning(nvidia, amd, provider?.VendorName);
        if (conflict is not null) ShowGpuInfo("Dois drivers de vídeo instalados", conflict, InfoBarSeverity.Warning);
    }

    private void OnGpuChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(LoadGpu);

    private void ShowGpuInfo(string title, string message, InfoBarSeverity severity)
    {
        GpuInfo.Title = title;
        GpuInfo.Message = message;
        GpuInfo.Severity = severity;
        GpuInfo.IsOpen = true;
    }

    private void RefreshRules()
    {
        var items = Settings.Rules
            .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(r => new RuleItem(r, _app.SettingsChanged))
            .ToList();
        RulesList.ItemsSource = items;
        EmptyState.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnAppStateChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(UpdateStatus);

    private void UpdateStatus()
    {
        var controller = _app.Controller;
        StatusText.Text = _app.StatusText;
        StatusDot.Fill = controller switch
        {
            { Paused: true } => Brushes.Gray,
            { ActiveRule: not null } => new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E)), // verde: jogo ativo
            _ => (Brush)FindResource("AccentFillColorDefaultBrush"),
        };
        PauseButton.Content = controller.Paused ? "Retomar" : "Pausar";
        PauseButton.Icon = new SymbolIcon(controller.Paused ? SymbolRegular.Play24 : SymbolRegular.Pause24);

        ErrorInfo.Message = _app.LastError ?? string.Empty;
        ErrorInfo.IsOpen = _app.LastError is not null;
    }

    private int MinPercent => _app.Provider?.Displays.Select(d => d.Range.MinPercent).DefaultIfEmpty(0).Max() ?? 0;

    /// <summary>Resoluções suportadas por qualquer monitor conectado.</summary>
    private IReadOnlyList<DisplayMode> SupportedModes() =>
        System.Windows.Forms.Screen.AllScreens
            .SelectMany(s => _app.DisplayModes.GetSupportedModes(s.DeviceName))
            .Distinct()
            .OrderByDescending(m => m.Width).ThenByDescending(m => m.Height).ThenByDescending(m => m.Frequency)
            .ToList();

    // ----- Eventos -----

    private void OnPauseClick(object sender, RoutedEventArgs e) => _app.SetPaused(!_app.Controller.Paused);

    private void OnWindowsLevelChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (WindowsLevelText is null) return; // ainda montando a janela
        int value = (int)Math.Round(e.NewValue);
        WindowsLevelText.Text = $"{value}%";
        if (_loading) return;
        Settings.WindowsLevel = value;
        _app.SettingsChanged();
    }

    private void OnOnlyGameMonitorClick(object sender, RoutedEventArgs e)
    {
        Settings.OnlyGameMonitor = OnlyGameMonitorSwitch.IsChecked == true;
        _app.SettingsChanged();
    }

    private void OnStartMinimizedClick(object sender, RoutedEventArgs e)
    {
        Settings.StartMinimized = StartMinimizedSwitch.IsChecked == true;
        _app.SettingsChanged();
    }

    private async void OnStartWithWindowsClick(object sender, RoutedEventArgs e)
    {
        try
        {
            StartupManager.SetEnabled(StartWithWindowsSwitch.IsChecked == true);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
        {
            StartWithWindowsSwitch.IsChecked = StartupManager.IsEnabled;
            await new Wpf.Ui.Controls.MessageBox { Title = "Iniciar com o Windows", Content = ex.Message, CloseButtonText = "OK" }
                .ShowDialogAsync();
        }
    }

    private void OnAddRunningClick(object sender, RoutedEventArgs e)
    {
        var picker = new RunningAppsWindow { Owner = this };
        if (picker.ShowDialog() != true || picker.SelectedApp is not { } app) return;

        _ = AddRuleAsync(new AppRule
        {
            Name = System.IO.Path.GetFileNameWithoutExtension(app.ExecutableName),
            ExecutablePath = app.ExecutablePath ?? app.ExecutableName,
        });
    }

    private void OnAddExeClick(object sender, RoutedEventArgs e) => _ = AddRuleAsync(null);

    private async Task AddRuleAsync(AppRule? prefill)
    {
        var editor = new RuleEditorWindow(prefill, isNew: true, MinPercent, SupportedModes()) { Owner = this };
        if (editor.ShowDialog() != true) return;

        // A regra casa pelo nome do .exe, então não faz sentido ter duas para o mesmo nome.
        var existing = Settings.Rules.FirstOrDefault(r =>
            string.Equals(r.FileName, editor.Rule.FileName, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            var answer = await new Wpf.Ui.Controls.MessageBox
            {
                Title = "Substituir regra?",
                Content = $"Já existe uma regra para {editor.Rule.FileName} (\"{existing.Name}\"). Deseja substituí-la?",
                PrimaryButtonText = "Substituir",
                CloseButtonText = "Cancelar",
            }.ShowDialogAsync();
            if (answer != Wpf.Ui.Controls.MessageBoxResult.Primary) return;
            Settings.Rules.Remove(existing);
        }

        Settings.Rules.Add(editor.Rule);
        RefreshRules();
        _app.SettingsChanged();
    }

    private void OnEditClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not RuleItem item) return;
        var editor = new RuleEditorWindow(item.Rule, isNew: false, MinPercent, SupportedModes()) { Owner = this };
        if (editor.ShowDialog() != true) return;

        int index = Settings.Rules.IndexOf(item.Rule);
        if (index >= 0) Settings.Rules[index] = editor.Rule;
        RefreshRules();
        _app.SettingsChanged();
    }

    private async void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not RuleItem item) return;
        var answer = await new Wpf.Ui.Controls.MessageBox
        {
            Title = "Remover jogo",
            Content = $"Remover a regra de \"{item.Name}\"?",
            PrimaryButtonText = "Remover",
            CloseButtonText = "Cancelar",
        }.ShowDialogAsync();
        if (answer != Wpf.Ui.Controls.MessageBoxResult.Primary) return;

        Settings.Rules.Remove(item.Rule);
        RefreshRules();
        _app.SettingsChanged();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // O X só esconde a janela; para sair de verdade use "Sair" na bandeja.
        if (!_app.IsExiting)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState == WindowState.Minimized) Hide();
    }
}
