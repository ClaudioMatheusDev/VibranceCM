using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using static VibranceCM.Core.Monitoring.NativeMethods;

namespace VibranceCM.Core.Monitoring;

/// <summary>
/// Avisa quando a janela em primeiro plano muda. Usa SetWinEventHook fora de contexto,
/// então precisa ser criado numa thread com loop de mensagens (a thread da UI no WinForms).
/// </summary>
public sealed class ForegroundWatcher : IDisposable
{
    private readonly WinEventProc _callback; // mantém o delegate vivo enquanto o hook existir
    private readonly IntPtr[] _hooks;

    public event EventHandler<ForegroundInfo?>? ForegroundChanged;

    public ForegroundWatcher()
    {
        _callback = OnWinEvent;
        const uint flags = WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS;
        _hooks = new[]
        {
            SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _callback, 0, 0, flags),
            SetWinEventHook(EVENT_SYSTEM_MINIMIZEEND, EVENT_SYSTEM_MINIMIZEEND, IntPtr.Zero, _callback, 0, 0, flags),
        };
        if (_hooks.All(h => h == IntPtr.Zero))
            throw new InvalidOperationException("Não foi possível registrar o hook de janela em primeiro plano.");
    }

    private void OnWinEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time) =>
        ForegroundChanged?.Invoke(this, Describe(GetForegroundWindow()));

    /// <summary>Lê a janela em primeiro plano agora (usado também pelo timer de segurança).</summary>
    public static ForegroundInfo? Current() => Describe(GetForegroundWindow());

    private static ForegroundInfo? Describe(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return null;
        GetWindowThreadProcessId(hwnd, out int pid);
        if (pid == 0) return null;

        string? path = GetProcessPath(pid);
        if (string.IsNullOrEmpty(path)) return null;

        return new ForegroundInfo(pid, path, GetMonitorDeviceName(hwnd));
    }

    private static string? GetProcessPath(int pid)
    {
        IntPtr process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process != IntPtr.Zero)
        {
            try
            {
                var buffer = new StringBuilder(1024);
                int size = buffer.Capacity;
                if (QueryFullProcessImageName(process, 0, buffer, ref size))
                    return buffer.ToString();
            }
            finally
            {
                CloseHandle(process);
            }
        }

        // Processos protegidos (alguns anti-cheats) negam o caminho; o nome ainda permite casar a regra.
        try
        {
            using var p = Process.GetProcessById(pid);
            return p.ProcessName + ".exe";
        }
        catch (ArgumentException)
        {
            return null; // processo já terminou
        }
    }

    private static string? GetMonitorDeviceName(IntPtr hwnd)
    {
        IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
        return monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info) ? info.szDevice : null;
    }

    public void Dispose()
    {
        foreach (var hook in _hooks)
            if (hook != IntPtr.Zero) UnhookWinEvent(hook);
    }
}
