using System.Drawing;
using WinForms = System.Windows.Forms;

namespace VibranceCM;

/// <summary>Ícone na bandeja do sistema com Abrir / Pausar / Sair.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly App _app;
    private readonly WinForms.NotifyIcon _icon = new();
    private readonly WinForms.ToolStripMenuItem _pause = new("Pausar") { CheckOnClick = true };
    private readonly Icon _normal = IconHelper.LoadAppIcon(32);
    private readonly Icon _paused = IconHelper.LoadPausedIcon(32);

    public TrayIcon(App app)
    {
        _app = app;

        var menu = new WinForms.ContextMenuStrip { RenderMode = WinForms.ToolStripRenderMode.System };
        var open = new WinForms.ToolStripMenuItem("Abrir VibranceCM", null, (_, _) => _app.ShowMainWindow())
        {
            Font = new Font(WinForms.SystemInformation.MenuFont, System.Drawing.FontStyle.Bold),
        };
        menu.Items.Add(open);
        _pause.CheckedChanged += (_, _) => _app.SetPaused(_pause.Checked);
        menu.Items.Add(_pause);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => _app.Quit());

        _icon.ContextMenuStrip = menu;
        _icon.DoubleClick += (_, _) => _app.ShowMainWindow();
        _icon.Icon = _normal;
        _icon.Visible = true;

        _app.StateChanged += (_, _) => Refresh();
        Refresh();
    }

    private void Refresh()
    {
        bool paused = _app.Controller.Paused;
        if (_pause.Checked != paused) _pause.Checked = paused;
        _icon.Icon = paused ? _paused : _normal;
        string tooltip = $"VibranceCM — {_app.StatusText}";
        _icon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip; // limite do Windows para a dica da bandeja
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _normal.Dispose();
        _paused.Dispose();
    }
}
