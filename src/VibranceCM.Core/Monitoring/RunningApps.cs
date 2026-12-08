using System.Text;
using static VibranceCM.Core.Monitoring.NativeMethods;

namespace VibranceCM.Core.Monitoring;

/// <summary>Programa aberto com janela visível.</summary>
/// <param name="ExecutableName">Nome do .exe.</param>
/// <param name="ExecutablePath">Caminho completo, ou null se o Windows negar (processos protegidos).</param>
/// <param name="WindowTitle">Título da janela principal.</param>
public sealed record RunningApp(int ProcessId, string ExecutableName, string? ExecutablePath, string WindowTitle);

public static class RunningApps
{
    /// <summary>
    /// Lista os programas com janela visível na barra de tarefas (um por processo).
    /// Só deve ser chamado quando o usuário pede: para mostrar o caminho e o ícone,
    /// abre cada processo com o acesso mínimo do Windows.
    /// </summary>
    public static IReadOnlyList<RunningApp> List()
    {
        int ownPid = Environment.ProcessId;
        var windows = new List<(int Pid, string Title)>();
        var seen = new HashSet<int>();

        EnumWindows((hwnd, _) =>
        {
            if (!IsAppWindow(hwnd)) return true;
            GetWindowThreadProcessId(hwnd, out int pid);
            if (pid == 0 || pid == ownPid || !seen.Add(pid)) return true;
            windows.Add((pid, GetTitle(hwnd)));
            return true;
        }, IntPtr.Zero);

        var apps = new List<RunningApp>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (pid, title) in windows)
        {
            string? path = ProcessNames.TryGetExecutablePath(pid);
            string? name = path is not null ? Path.GetFileName(path) : ProcessNames.TryGetExecutableName(pid);
            // Um item por programa (o Explorer, por exemplo, pode ter vários processos com janela).
            if (name is null || !names.Add(name)) continue;
            apps.Add(new RunningApp(pid, name, path, title));
        }
        return apps.OrderBy(a => a.ExecutableName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool IsAppWindow(IntPtr hwnd)
    {
        if (!IsWindowVisible(hwnd) || GetWindowTextLength(hwnd) == 0) return false;
        if (GetWindow(hwnd, GW_OWNER) != IntPtr.Zero) return false; // diálogos e janelas filhas
        if ((GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64() & WS_EX_TOOLWINDOW) != 0) return false;
        // Janelas "escondidas" de apps da Store continuam visíveis para o Win32.
        return DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) != 0 || cloaked == 0;
    }

    private static string GetTitle(IntPtr hwnd)
    {
        var buffer = new StringBuilder(GetWindowTextLength(hwnd) + 1);
        GetWindowText(hwnd, buffer, buffer.Capacity);
        return buffer.ToString();
    }
}
