using Microsoft.Win32;

namespace VibranceCM;

/// <summary>Liga/desliga a inicialização com o Windows pela chave Run do usuário atual.</summary>
internal static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "VibranceCM";

    private static string Command => $"\"{Environment.ProcessPath}\" --minimized";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string value &&
                   value.Equals(Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Se a inicialização está ligada mas aponta para outro .exe (app movido ou versão nova em outra pasta),
    /// passa a apontar para este. Devolve true se mudou algo.
    /// </summary>
    public static bool RepairPath()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (key?.GetValue(ValueName) is not string value || value.Equals(Command, StringComparison.OrdinalIgnoreCase))
            return false;
        key.SetValue(ValueName, Command);
        return true;
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(ValueName, Command);
        else key.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
