using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VibranceCM;

internal static class IconHelper
{
    private static readonly Uri AppIconUri = new("pack://application:,,,/Assets/vibrancecm.ico");
    private static readonly Dictionary<string, ImageSource?> ExeIconCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Ícone do app (do .ico embutido) no tamanho pedido, para a bandeja.</summary>
    public static Icon LoadAppIcon(int size)
    {
        using var stream = Application.GetResourceStream(AppIconUri)!.Stream;
        return new Icon(stream, size, size);
    }

    /// <summary>Versão em tons de cinza do ícone, para indicar "pausado" na bandeja.</summary>
    public static Icon LoadPausedIcon(int size)
    {
        using var source = LoadAppIcon(size);
        using var color = source.ToBitmap();
        using var gray = new Bitmap(color.Width, color.Height);
        using (var g = Graphics.FromImage(gray))
        {
            var matrix = new ColorMatrix(new[]
            {
                new[] { 0.30f, 0.30f, 0.30f, 0, 0 },
                new[] { 0.59f, 0.59f, 0.59f, 0, 0 },
                new[] { 0.11f, 0.11f, 0.11f, 0, 0 },
                new[] { 0f, 0, 0, 0.8f, 0 },
                new[] { 0f, 0, 0, 0, 1 },
            });
            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(matrix);
            g.DrawImage(color, new Rectangle(0, 0, color.Width, color.Height), 0, 0, color.Width, color.Height,
                GraphicsUnit.Pixel, attributes);
        }
        IntPtr handle = gray.GetHicon();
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

    /// <summary>Ícone de um .exe para mostrar nas listas; null se o arquivo não existir ou não puder ser lido.</summary>
    public static ImageSource? GetExeIcon(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        if (ExeIconCache.TryGetValue(path, out var cached)) return cached;

        ImageSource? image = null;
        try
        {
            using var icon = Icon.ExtractAssociatedIcon(path);
            if (icon is not null)
            {
                var source = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                source.Freeze(); // cópia independente do ícone, que é liberado aqui
                image = source;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // sem ícone
        }
        ExeIconCache[path] = image;
        return image;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}
