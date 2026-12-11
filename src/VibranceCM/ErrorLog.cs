using System.IO;

namespace VibranceCM;

/// <summary>Grava erros inesperados em %APPDATA%\VibranceCM\erros.log para facilitar o diagnóstico.</summary>
internal static class ErrorLog
{
    private const long MaxSize = 512 * 1024; // passa disso: começa um arquivo novo

    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VibranceCM", "erros.log");

    public static void Write(string context, Exception exception)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            if (File.Exists(FilePath) && new FileInfo(FilePath).Length > MaxSize)
                File.Move(FilePath, FilePath + ".old", overwrite: true);

            string version = typeof(ErrorLog).Assembly.GetName().Version?.ToString(3) ?? "?";
            File.AppendAllText(FilePath,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] v{version} {context}{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // O log nunca pode derrubar o app.
        }
    }
}
