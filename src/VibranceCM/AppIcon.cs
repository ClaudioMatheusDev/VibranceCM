using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace VibranceCM;

/// <summary>Desenha o ícone do app em tempo de execução (um círculo com gradiente de cores).</summary>
internal static class AppIcon
{
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    public static Icon Create(bool paused = false)
    {
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(2, 2, 28, 28);
            using var brush = paused
                ? new LinearGradientBrush(rect, Color.Gray, Color.DarkGray, 45f)
                : new LinearGradientBrush(rect, Color.FromArgb(255, 0, 140), Color.FromArgb(0, 200, 255), 45f);
            g.FillEllipse(brush, rect);
            using var pen = new Pen(Color.White, 2f);
            g.DrawEllipse(pen, rect);
        }

        IntPtr handle = bitmap.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(handle);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }
}
