using VibranceCM.Core.Settings;

namespace VibranceCM;

/// <summary>Janela para criar ou editar a regra de um jogo.</summary>
internal sealed class RuleEditorForm : Form
{
    private readonly TextBox _name = new() { Dock = DockStyle.Fill };
    private readonly TextBox _path = new() { Dock = DockStyle.Fill };
    private readonly TrackBar _level = new() { Minimum = 0, Maximum = 100, TickFrequency = 10, Dock = DockStyle.Fill };
    private readonly Label _levelLabel = new() { AutoSize = true, Anchor = AnchorStyles.Left, MinimumSize = new Size(45, 0) };
    private readonly CheckBox _enabled = new() { Text = "Regra ativa", AutoSize = true };

    public RuleEditorForm(AppRule? rule, int minPercent)
    {
        Text = rule is null ? "Adicionar jogo" : "Editar jogo";
        Font = SystemFonts.MessageBoxFont;
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, 230);
        Padding = new Padding(12);

        var browse = new Button { Text = "...", Width = 36, Anchor = AnchorStyles.Left };
        browse.Click += (_, _) => Browse();

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 5 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        layout.Controls.Add(Caption("Executável:"), 0, 0);
        layout.Controls.Add(_path, 1, 0);
        layout.Controls.Add(browse, 2, 0);
        layout.Controls.Add(Caption("Nome:"), 0, 1);
        layout.Controls.Add(_name, 1, 1);
        layout.SetColumnSpan(_name, 2);
        layout.Controls.Add(Caption("Vibrância:"), 0, 2);
        layout.Controls.Add(_level, 1, 2);
        layout.Controls.Add(_levelLabel, 2, 2);

        var hint = new Label
        {
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Text = minPercent > 0
                ? $"50% = padrão do driver. Esta GPU não aceita valores abaixo de {minPercent}%."
                : "50% = padrão do driver; abaixo disso a imagem fica menos saturada.",
        };
        layout.Controls.Add(hint, 1, 3);
        layout.SetColumnSpan(hint, 2);
        layout.Controls.Add(_enabled, 1, 4);

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Width = 90 };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Width = 90 };
        ok.Click += OnOk;
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
        buttons.Controls.AddRange(new Control[] { cancel, ok });

        Controls.Add(layout);
        Controls.Add(buttons);
        AcceptButton = ok;
        CancelButton = cancel;

        _level.ValueChanged += (_, _) => _levelLabel.Text = $"{_level.Value}%";
        _path.TextChanged += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_name.Text) || _name.Tag is true)
            {
                _name.Text = Path.GetFileNameWithoutExtension(_path.Text);
                _name.Tag = true; // nome ainda automático
            }
        };
        _name.KeyPress += (_, _) => _name.Tag = false;

        Rule = rule is null ? new AppRule() : new AppRule
        {
            Name = rule.Name,
            ExecutablePath = rule.ExecutablePath,
            Level = rule.Level,
            Enabled = rule.Enabled,
        };
        _path.Text = Rule.ExecutablePath;
        _name.Text = Rule.Name;
        _name.Tag = rule is null;
        _level.Value = Math.Clamp(Rule.Level, 0, 100);
        _levelLabel.Text = $"{_level.Value}%";
        _enabled.Checked = Rule.Enabled;
    }

    public AppRule Rule { get; }

    private static Label Caption(string text) => new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left };

    private void Browse()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Escolha o executável do jogo",
            Filter = "Programas (*.exe)|*.exe",
            FileName = _path.Text,
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) _path.Text = dialog.FileName;
    }

    private void OnOk(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_path.Text))
        {
            MessageBox.Show(this, "Escolha o executável do jogo.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }
        Rule.ExecutablePath = _path.Text.Trim();
        Rule.Name = string.IsNullOrWhiteSpace(_name.Text) ? Path.GetFileNameWithoutExtension(Rule.ExecutablePath) : _name.Text.Trim();
        Rule.Level = _level.Value;
        Rule.Enabled = _enabled.Checked;
    }
}
