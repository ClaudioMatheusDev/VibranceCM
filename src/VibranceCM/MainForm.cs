using VibranceCM.Core;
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
    private readonly VibranceController? _controller;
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
        if (_provider is not null)
        {
            _controller = new VibranceController(_provider, _settings);
            _controller.ActiveRuleChanged += (_, _) => UpdateStatus();
            _controller.Error += (_, message) => _status.Text = message;
        }

        BuildLayout();
        BuildTray();
        LoadValues(diagnostics);

        _watcher = new ForegroundWatcher();
        _watcher.ForegroundChanged += (_, info) => _controller?.OnForegroundChanged(info);

        // Rede de segurança: o driver pode resetar a vibrância (troca de resolução, outro app etc.).
        _pollTimer.Tick += (_, _) => _controller?.OnForegroundChanged(ForegroundWatcher.Current());
        _pollTimer.Start();
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); _store.Save(_settings); };

        _controller?.OnForegroundChanged(ForegroundWatcher.Current());
        UpdateStatus();
    }

    private void BuildLayout()
    {
        Text = "VibranceCM";
        Icon = AppIcon.Create();
        Font = SystemFonts.MessageBoxFont;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(640, 520);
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
        _rules.Columns.Add("Programa", 200);
        _rules.Columns.Add("Vibrância", 80);
        _rules.Columns.Add("Executável", 300);
        _rules.DoubleClick += (_, _) => EditSelected();
        _rules.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSelected(); };

        var add = new Button { Text = "Adicionar...", AutoSize = true };
        var edit = new Button { Text = "Editar...", AutoSize = true };
        var remove = new Button { Text = "Remover", AutoSize = true };
        add.Click += (_, _) => AddRule();
        edit.Click += (_, _) => EditSelected();
        remove.Click += (_, _) => RemoveSelected();
        var ruleButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true };
        ruleButtons.Controls.AddRange(new Control[] { add, edit, remove });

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
        if (_provider is null)
        {
            _gpuLabel.ForeColor = Color.Firebrick;
            _gpuLabel.Text = "Nenhuma GPU NVIDIA ou AMD compatível encontrada. As regras podem ser editadas, mas nada será aplicado." +
                             (diagnostics.Count > 0 ? Environment.NewLine + string.Join(Environment.NewLine, diagnostics) : string.Empty);
        }
        else
        {
            string monitors = string.Join(", ", _provider.Displays.Select(d => d.DeviceName.Replace(@"\\.\", string.Empty)));
            _gpuLabel.Text = $"{_provider.VendorName} — {_provider.Displays.Count} monitor(es): {monitors}";
        }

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
                using var icon = Icon.ExtractAssociatedIcon(rule.ExecutablePath);
                if (icon is not null) _rules.SmallImageList.Images.Add(key, icon);
            }
            var item = new ListViewItem(new[] { rule.Name, $"{rule.Level}%", rule.ExecutablePath }, key)
            {
                Tag = rule,
                ForeColor = rule.Enabled ? SystemColors.WindowText : SystemColors.GrayText,
            };
            _rules.Items.Add(item);
        }
        _rules.EndUpdate();
    }

    private void AddRule()
    {
        using var editor = new RuleEditorForm(null, MinPercent);
        if (editor.ShowDialog(this) != DialogResult.OK) return;

        var existing = _settings.Rules.FirstOrDefault(r =>
            string.Equals(r.ExecutablePath, editor.Rule.ExecutablePath, StringComparison.OrdinalIgnoreCase));
        if (existing is not null) _settings.Rules.Remove(existing);
        _settings.Rules.Add(editor.Rule);
        RefreshRules();
        SettingsChanged();
    }

    private void EditSelected()
    {
        if (_rules.SelectedItems.Count == 0 || _rules.SelectedItems[0].Tag is not AppRule rule) return;
        using var editor = new RuleEditorForm(rule, MinPercent);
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
        _controller?.UpdateSettings(_settings);
        _saveTimer.Stop();
        _saveTimer.Start();
        UpdateStatus();
    }

    private void SetPaused(bool paused)
    {
        _controller?.SetPaused(paused);
        _tray.Icon = AppIcon.Create(paused);
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        string text = _controller switch
        {
            null => "Sem GPU compatível",
            { Paused: true } => "Pausado — vibrância do Windows aplicada",
            { ActiveRule: { } rule } => $"Jogo ativo: {rule.Name} ({rule.Level}%)",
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
        _controller?.RestoreWindowsLevel();
        _provider?.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        base.OnFormClosed(e);
    }
}
