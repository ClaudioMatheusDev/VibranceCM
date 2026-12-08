using VibranceCM.Core.Display;
using VibranceCM.Core.Settings;

namespace VibranceCM;

/// <summary>Janela para criar ou editar a regra de um jogo.</summary>
internal sealed class RuleEditorForm : Form
{
    private readonly TextBox _name = new() { Dock = DockStyle.Fill };
    private readonly TextBox _path = new() { Dock = DockStyle.Fill };
    private readonly TrackBar _level = new() { Minimum = 0, Maximum = 100, TickFrequency = 10, Dock = DockStyle.Fill };
    private readonly Label _levelLabel = new() { AutoSize = true, Anchor = AnchorStyles.Left, MinimumSize = new Size(45, 0) };
    private readonly CheckBox _changeResolution = new() { Text = "Trocar a resolução:", AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly ComboBox _resolution = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly CheckBox _enabled = new() { Text = "Regra ativa", AutoSize = true };

    /// <param name="rule">Regra existente ou pré-preenchida; null para começar vazia.</param>
    /// <param name="isNew">Define o título (Adicionar/Editar).</param>
    /// <param name="minPercent">Menor vibrância que a GPU aceita.</param>
    /// <param name="modes">Resoluções suportadas pelos monitores.</param>
    public RuleEditorForm(AppRule? rule, bool isNew, int minPercent, IReadOnlyList<DisplayMode> modes)
    {
        Text = isNew ? "Adicionar jogo" : "Editar jogo";
        Font = SystemFonts.MessageBoxFont;
        // Tamanhos fixos são escritos para 96 DPI (100%) e escalados para a escala da tela (125%, 150%...).
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        // A janela cresce até caber todo o conteúdo (evita cortar linhas com escala de DPI alta).
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        MinimumSize = new Size(560, 0);
        Padding = new Padding(12);

        var browse = new Button { Text = "Procurar...", AutoSize = true, Anchor = AnchorStyles.Left };
        browse.Click += (_, _) => Browse();

        var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, RowCount = 7 };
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
        layout.Controls.Add(Hint(minPercent > 0
            ? $"50% = padrão do driver. Esta GPU não aceita valores abaixo de {minPercent}%."
            : "50% = padrão do driver; abaixo disso a imagem fica menos saturada."), 1, 3);
        layout.SetColumnSpan(layout.GetControlFromPosition(1, 3)!, 2);

        layout.Controls.Add(_changeResolution, 0, 4);
        layout.Controls.Add(_resolution, 1, 4);
        layout.SetColumnSpan(_resolution, 2);
        var resolutionHint = Hint("Aplicada no monitor do jogo enquanto ele estiver na frente; a original volta ao sair.");
        layout.Controls.Add(resolutionHint, 1, 5);
        layout.SetColumnSpan(resolutionHint, 2);
        layout.Controls.Add(_enabled, 1, 6);

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(90, 0) };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(90, 0) };
        ok.Click += OnOk;
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
        buttons.Controls.AddRange(new Control[] { cancel, ok });

        Controls.Add(buttons); // Dock Top: o último adicionado fica em cima
        Controls.Add(layout);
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
        _changeResolution.CheckedChanged += (_, _) => _resolution.Enabled = _changeResolution.Checked;

        Rule = rule is null ? new AppRule() : new AppRule
        {
            Name = rule.Name,
            ExecutablePath = rule.ExecutablePath,
            Level = rule.Level,
            Enabled = rule.Enabled,
            Resolution = rule.Resolution,
        };

        var options = modes.ToList();
        if (Rule.Resolution is not null && !options.Contains(Rule.Resolution)) options.Insert(0, Rule.Resolution);
        _resolution.Items.AddRange(options.Cast<object>().ToArray());
        _resolution.SelectedItem = Rule.Resolution ?? options.FirstOrDefault();
        _changeResolution.Checked = Rule.Resolution is not null;
        _changeResolution.Enabled = options.Count > 0;
        _resolution.Enabled = _changeResolution.Checked;

        _path.Text = Rule.ExecutablePath;
        _name.Text = Rule.Name;
        _name.Tag = isNew && string.IsNullOrEmpty(rule?.Name);
        _level.Value = Math.Clamp(Rule.Level, 0, 100);
        _levelLabel.Text = $"{_level.Value}%";
        _enabled.Checked = Rule.Enabled;
        ResumeLayout(false);
        PerformLayout();
    }

    public AppRule Rule { get; }

    private static Label Caption(string text) => new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left };

    private static Label Hint(string text) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(420, 0), // quebra a linha em vez de alargar a janela
        ForeColor = SystemColors.GrayText,
        Margin = new Padding(3, 0, 3, 8),
    };

    private void Browse()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Escolha o executável do jogo",
            Filter = "Programas (*.exe)|*.exe",
            FileName = File.Exists(_path.Text) ? _path.Text : string.Empty,
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) _path.Text = dialog.FileName;
    }

    private void OnOk(object? sender, EventArgs e)
    {
        string path = _path.Text.Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            MessageBox.Show(this, "Escolha o executável do jogo ou digite o nome dele (ex.: cs2.exe).", Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }
        // A regra casa pelo nome do .exe; aceita "cs2" e completa a extensão.
        if (!Path.HasExtension(path)) path += ".exe";

        Rule.ExecutablePath = path;
        Rule.Name = string.IsNullOrWhiteSpace(_name.Text) ? Path.GetFileNameWithoutExtension(path) : _name.Text.Trim();
        Rule.Level = _level.Value;
        Rule.Enabled = _enabled.Checked;
        Rule.Resolution = _changeResolution.Checked ? _resolution.SelectedItem as DisplayMode : null;
    }
}
