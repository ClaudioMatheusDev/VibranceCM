using VibranceCM.Core;
using VibranceCM.Core.Display;
using VibranceCM.Core.Gpu;
using VibranceCM.Core.Monitoring;
using VibranceCM.Core.Settings;

namespace VibranceCM;

/// <summary>Janela principal + ícone na bandeja do sistema.</summary>
internal sealed class MainForm : Form
{
    private readonly SettingsStore _store = new();
    private readonly AppSettings _settings;
    private readonly IVibranceProvider? _provider;
    private readonly VibranceController _controller;
    private readonly DisplayModeService _displayModes = new();
    private readonly ForegroundWatcher _watcher;
    private readonly bool _startHidden;
    private bool _exiting;

    private readonly NotifyIcon _tray = new();
    private readonly ToolStripMenuItem _pauseItem = new("Pausar");
    private readonly Label _gpuLabel = new() { AutoSize = true, Dock = DockStyle.Fill };
    private readonly TrackBar _windowsLevel = new() { Minimum = 0, Maximum = 100, TickFrequency = 10, Dock = DockStyle.Fill };
    private readonly Label _windowsLevelLabel = new() { AutoSize = true, Anchor = AnchorStyles.Left, MinimumSize = new Size(45, 0) };
    private readonly ListView _rules = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        MultiSelect = false,
        HideSelection = false,
        SmallImageList = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(16, 16) },
    };
    private readonly CheckBox _onlyGameMonitor = new() { Text = "Aplicar a vibrância do jogo só no monitor onde ele está", AutoSize = true };
    private readonly CheckBox _startWithWindows = new() { Text = "Iniciar com o Windows", AutoSize = true };
    private readonly CheckBox _startMinimized = new() { Text = "Iniciar minimizado na bandeja", AutoSize = true };
    private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly System.Windows.Forms.Timer _pollTimer = new() { Interval = 2000 };
    private readonly System.Windows.Forms.Timer _saveTimer = new() { Interval = 500 };

    public MainForm(bool forceMinimized)
    {
        _settings = _store.Load();
        _startHidden = forceMinimized || _settings.StartMinimized;

        _provider = VibranceProviderFactory.TryCreate(out var diagnostics);
        // Sem NVIDIA/AMD o controller ainda cuida da resolução por jogo.
        _controller = new VibranceController(_provider, _settings, _displayModes);
        _controller.ActiveRuleChanged += (_, _) => UpdateStatus();
        _controller.Error += (_, message) => _status.Text = message;

        BuildLayout();
        BuildTray();
        LoadValues(diagnostics);

        _watcher = new ForegroundWatcher();
        _watcher.ForegroundChanged += (_, info) => _controller.OnForegroundChanged(info);

        // Rede de segurança: o driver pode resetar a vibrância (troca de resolução, outro app etc.).
        _pollTimer.Tick += (_, _) => _controller.OnForegroundChanged(ForegroundWatcher.Current());
        _pollTimer.Start();
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); _store.Save(_settings); };

        _controller.OnForegroundChanged(ForegroundWatcher.Current());
        UpdateStatus();
    }

    private void BuildLayout()
    {
        Text = "VibranceCM";
        Icon = AppIcon.Create();
        Font = SystemFonts.MessageBoxFont;
        // Tamanhos fixos são escritos para 96 DPI (100%) e escalados para a escala da tela (125%, 150%...).
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(720, 560);
        MinimumSize = new Size(520, 420);
        StartPosition = FormStartPosition.CenterScreen;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Placa de vídeo
        var gpuGroup = new GroupBox { Text = "Placa de vídeo", Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8) };
        gpuGroup.Controls.Add(_gpuLabel);
        // Quebra o texto na largura do grupo em vez de passar da borda.
        gpuGroup.Resize += (_, _) => _gpuLabel.MaximumSize = new Size(Math.Max(100, gpuGroup.ClientSize.Width - 20), 0);
        root.Controls.Add(gpuGroup);

        // Vibrância do Windows
        var windowsGroup = new GroupBox { Text = "Vibrância no Windows (sem jogo aberto)", Dock = DockStyle.Fill, Height = 80 };
        var windowsLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        windowsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        windowsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        windowsLayout.Controls.Add(_windowsLevel, 0, 0);
        windowsLayout.Controls.Add(_windowsLevelLabel, 1, 0);
        windowsGroup.Controls.Add(windowsLayout);
        root.Controls.Add(windowsGroup);

        // Jogos
        var rulesGroup = new GroupBox { Text = "Jogos e programas", Dock = DockStyle.Fill, Padding = new Padding(8) };
        _rules.Columns.Add("Programa", 170);
        _rules.Columns.Add("Vibrância", 75);
        _rules.Columns.Add("Resolução", 140);
        _rules.Columns.Add("Executável", 300);
        _rules.DoubleClick += (_, _) => EditSelected();
        _rules.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSelected(); };

        var addRunning = new Button { Text = "Adicionar de um programa aberto...", AutoSize = true };
        var add = new Button { Text = "Adicionar .exe...", AutoSize = true };
        var edit = new Button { Text = "Editar...", AutoSize = true };
        var remove = new Button { Text = "Remover", AutoSize = true };
        addRunning.Click += (_, _) => AddFromRunningApp();
        add.Click += (_, _) => AddRule(null);
        edit.Click += (_, _) => EditSelected();
        remove.Click += (_, _) => RemoveSelected();
        var ruleButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true };
        ruleButtons.Controls.AddRange(new Control[] { addRunning, add, edit, remove });

        rulesGroup.Controls.Add(_rules);
        rulesGroup.Controls.Add(ruleButtons);
        root.Controls.Add(rulesGroup);

        // Opções
        var options = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        options.Controls.AddRange(new Control[] { _onlyGameMonitor, _startWithWindows, _startMinimized });
        root.Controls.Add(options);

        var statusStrip = new StatusStrip();
        statusStrip.Items.Add(_status);

        Controls.Add(root);
        Controls.Add(statusStrip);
        ResumeLayout(false);
        PerformLayout();
    }

    private void BuildTray()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir", null, (_, _) => ShowWindow());
        _pauseItem.CheckOnClick = true;
        _pauseItem.CheckedChanged += (_, _) => SetPaused(_pauseItem.Checked);
        menu.Items.Add(_pauseItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => ExitApp());

        _tray.Icon = AppIcon.Create();
        _tray.Text = "VibranceCM";
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => ShowWindow();
        _tray.Visible = true;
    }

    private void LoadValues(IReadOnlyList<string> diagnostics)
    {
        var lines = new List<string>();
        if (_provider is null)
        {
            _gpuLabel.ForeColor = Color.Firebrick;
            lines.Add("Nenhuma GPU NVIDIA ou AMD compatível encontrada: a vibrância não será alterada, mas a resolução por jogo funciona.");
            lines.AddRange(diagnostics);
        }
        else
        {
            string monitors = string.Join(", ", _provider.Displays.Select(d => d.DeviceName.Replace(@"\\.\", string.Empty)));
            lines.Add($"{_provider.VendorName} — {_provider.Displays.Count} monitor(es): {monitors}");
        }

        var (nvidiaInstalled, amdInstalled) = VibranceProviderFactory.DetectInstalledDrivers();
        string? conflict = VibranceProviderFactory.BuildDriverConflictWarning(nvidiaInstalled, amdInstalled, _provider?.VendorName);
        if (conflict is not null)
        {
            _gpuLabel.ForeColor = Color.DarkOrange;
            lines.Add("⚠ " + conflict);
        }
        _gpuLabel.Text = string.Join(Environment.NewLine, lines);

        _windowsLevel.Value = Math.Clamp(_settings.WindowsLevel, 0, 100);
        _windowsLevelLabel.Text = $"{_windowsLevel.Value}%";
        _onlyGameMonitor.Checked = _settings.OnlyGameMonitor;
        _startMinimized.Checked = _settings.StartMinimized;
        _startWithWindows.Checked = StartupManager.IsEnabled;
        RefreshRules();

        // Eventos ligados só depois de carregar os valores, para não gravar à toa.
        _windowsLevel.ValueChanged += (_, _) =>
        {
            _windowsLevelLabel.Text = $"{_windowsLevel.Value}%";
            _settings.WindowsLevel = _windowsLevel.Value;
            SettingsChanged();
        };
        _onlyGameMonitor.CheckedChanged += (_, _) => { _settings.OnlyGameMonitor = _onlyGameMonitor.Checked; SettingsChanged(); };
        _startMinimized.CheckedChanged += (_, _) => { _settings.StartMinimized = _startMinimized.Checked; SettingsChanged(); };
        _startWithWindows.CheckedChanged += (_, _) =>
        {
            try { StartupManager.SetEnabled(_startWithWindows.Checked); }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
            {
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };
    }

    private int MinPercent => _provider?.Displays.Select(d => d.Range.MinPercent).DefaultIfEmpty(0).Max() ?? 0;

    private void RefreshRules()
    {
        _rules.BeginUpdate();
        _rules.Items.Clear();
        _rules.SmallImageList!.Images.Clear();
        foreach (var rule in _settings.Rules.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            string key = rule.ExecutablePath.ToLowerInvariant();
            if (!_rules.SmallImageList.Images.ContainsKey(key) && File.Exists(rule.ExecutablePath))
            {
                try
                {
                    using var icon = Icon.ExtractAssociatedIcon(rule.ExecutablePath);
                    if (icon is not null) _rules.SmallImageList.Images.Add(key, icon.ToBitmap()); // cópia: o ícone é liberado logo abaixo
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    // sem ícone
                }
            }
            string resolution = rule.Resolution?.ToString() ?? "—";
            var item = new ListViewItem(new[] { rule.Name, $"{rule.Level}%", resolution, rule.ExecutablePath }, key)
            {
                Tag = rule,
                ForeColor = rule.Enabled ? SystemColors.WindowText : SystemColors.GrayText,
            };
            _rules.Items.Add(item);
        }
        _rules.EndUpdate();
    }

    /// <summary>Resoluções suportadas por qualquer monitor conectado.</summary>
    private IReadOnlyList<DisplayMode> SupportedModes() =>
        Screen.AllScreens
            .SelectMany(s => _displayModes.GetSupportedModes(s.DeviceName))
            .Distinct()
            .OrderByDescending(m => m.Width).ThenByDescending(m => m.Height).ThenByDescending(m => m.Frequency)
            .ToList();

    private void AddFromRunningApp()
    {
        using var picker = new RunningAppsForm();
        if (picker.ShowDialog(this) != DialogResult.OK || picker.SelectedApp is not { } app) return;

        AddRule(new AppRule
        {
            Name = Path.GetFileNameWithoutExtension(app.ExecutableName),
            ExecutablePath = app.ExecutablePath ?? app.ExecutableName,
        });
    }

    private void AddRule(AppRule? prefill)
    {
        using var editor = new RuleEditorForm(prefill, isNew: true, MinPercent, SupportedModes());
        if (editor.ShowDialog(this) != DialogResult.OK) return;

        // A regra casa pelo nome do .exe, então não faz sentido ter duas para o mesmo nome.
        var existing = _settings.Rules.FirstOrDefault(r =>
            string.Equals(r.FileName, editor.Rule.FileName, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            if (MessageBox.Show(this, $"Já existe uma regra para {editor.Rule.FileName} (\"{existing.Name}\"). Substituir?", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            _settings.Rules.Remove(existing);
        }
        _settings.Rules.Add(editor.Rule);
        RefreshRules();
        SettingsChanged();
    }

    private void EditSelected()
    {
        if (_rules.SelectedItems.Count == 0 || _rules.SelectedItems[0].Tag is not AppRule rule) return;
        using var editor = new RuleEditorForm(rule, isNew: false, MinPercent, SupportedModes());
        if (editor.ShowDialog(this) != DialogResult.OK) return;

        int index = _settings.Rules.IndexOf(rule);
        _settings.Rules[index] = editor.Rule;
        RefreshRules();
        SettingsChanged();
    }

    private void RemoveSelected()
    {
        if (_rules.SelectedItems.Count == 0 || _rules.SelectedItems[0].Tag is not AppRule rule) return;
        if (MessageBox.Show(this, $"Remover \"{rule.Name}\"?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        _settings.Rules.Remove(rule);
        RefreshRules();
        SettingsChanged();
    }

    private void SettingsChanged()
    {
        _controller.UpdateSettings(_settings);
        _saveTimer.Stop();
        _saveTimer.Start();
        UpdateStatus();
    }

    private void SetPaused(bool paused)
    {
        _controller.SetPaused(paused);
        _tray.Icon = AppIcon.Create(paused);
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        string text = _controller switch
        {
            { Paused: true } => "Pausado — vibrância e resolução do Windows",
            { ActiveRule: { } rule } => $"Jogo ativo: {rule.Name} ({rule.Level}%" +
                                        (rule.Resolution is null ? ")" : $", {rule.Resolution})"),
            _ when _provider is null => "Sem GPU compatível para vibrância",
            _ => $"Windows ({_settings.WindowsLevel}%)",
        };
        _status.Text = text;
        string tooltip = $"VibranceCM — {text}";
        _tray.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip; // limite do Windows para a dica da bandeja
    }

    public void ShowWindow()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    protected override void SetVisibleCore(bool value)
    {
        // Na primeira exibição, fica só na bandeja se estiver configurado para iniciar minimizado.
        if (_startHidden && !IsHandleCreated)
        {
            CreateHandle();
            value = false;
        }
        base.SetVisibleCore(value);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (WindowState == FormWindowState.Minimized) Hide();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // O X só esconde a janela; para sair de verdade use "Sair" na bandeja.
        if (!_exiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnFormClosing(e);
    }

    private void ExitApp()
    {
        _exiting = true;
        Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _pollTimer.Stop();
        if (_saveTimer.Enabled) { _saveTimer.Stop(); _store.Save(_settings); }
        _watcher.Dispose();
        _controller.RestoreAll();
        _provider?.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        base.OnFormClosed(e);
    }
}
