using VibranceCM.Core.Monitoring;

namespace VibranceCM;

/// <summary>Lista os programas abertos para adicionar um jogo com um clique.</summary>
internal sealed class RunningAppsForm : Form
{
    private readonly ListView _list = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        MultiSelect = false,
        HideSelection = false,
        SmallImageList = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(16, 16) },
    };
    private readonly Button _ok = new() { Text = "Adicionar", DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(90, 0), Enabled = false };

    public RunningAppsForm()
    {
        Text = "Adicionar de um programa aberto";
        Font = SystemFonts.MessageBoxFont;
        // Tamanhos fixos são escritos para 96 DPI (100%) e escalados para a escala da tela (125%, 150%...).
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(640, 420);
        Padding = new Padding(10);

        var hint = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(0, 0, 0, 6),
            Text = "Abra o jogo antes, selecione-o na lista e clique em Adicionar.",
        };

        _list.Columns.Add("Programa", 160);
        _list.Columns.Add("Janela", 220);
        _list.Columns.Add("Caminho", 400);
        _list.SelectedIndexChanged += (_, _) => _ok.Enabled = _list.SelectedItems.Count > 0;
        _list.DoubleClick += (_, _) => { if (_list.SelectedItems.Count > 0) { DialogResult = DialogResult.OK; } };

        var refresh = new Button { Text = "Atualizar", AutoSize = true, MinimumSize = new Size(90, 0) };
        refresh.Click += (_, _) => LoadApps();
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(90, 0) };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
        buttons.Controls.AddRange(new Control[] { cancel, _ok, refresh });

        Controls.Add(_list);
        Controls.Add(hint);
        Controls.Add(buttons);
        AcceptButton = _ok;
        CancelButton = cancel;

        Load += (_, _) => LoadApps();
        ResumeLayout(false);
        PerformLayout();
    }

    public RunningApp? SelectedApp => _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as RunningApp : null;

    private void LoadApps()
    {
        UseWaitCursor = true;
        _list.BeginUpdate();
        _list.Items.Clear();
        _list.SmallImageList!.Images.Clear();
        foreach (var app in RunningApps.List())
        {
            string key = app.ExecutableName.ToLowerInvariant();
            if (app.ExecutablePath is not null && !_list.SmallImageList.Images.ContainsKey(key))
            {
                try
                {
                    using var icon = Icon.ExtractAssociatedIcon(app.ExecutablePath);
                    if (icon is not null) _list.SmallImageList.Images.Add(key, icon.ToBitmap()); // cópia: o ícone é liberado logo abaixo
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    // sem ícone, segue só com o texto
                }
            }
            _list.Items.Add(new ListViewItem(
                new[] { app.ExecutableName, app.WindowTitle, app.ExecutablePath ?? "(protegido — só o nome)" }, key)
            {
                Tag = app,
            });
        }
        _list.EndUpdate();
        _ok.Enabled = false;
        UseWaitCursor = false;
    }
}
