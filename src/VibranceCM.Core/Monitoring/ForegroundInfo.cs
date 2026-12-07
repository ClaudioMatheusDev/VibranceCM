namespace VibranceCM.Core.Monitoring;

/// <summary>Janela em primeiro plano.</summary>
/// <param name="ProcessId">PID do processo dono da janela.</param>
/// <param name="ExecutablePath">Caminho do .exe, ou só o nome se o caminho não puder ser lido.</param>
/// <param name="MonitorDeviceName">Monitor onde a janela está, ex.: <c>\\.\DISPLAY1</c>.</param>
public sealed record ForegroundInfo(int ProcessId, string ExecutablePath, string? MonitorDeviceName)
{
    public string FileName => Path.GetFileName(ExecutablePath);
}
