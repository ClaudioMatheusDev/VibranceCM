namespace VibranceCM.Core.Monitoring;

/// <summary>Janela em primeiro plano.</summary>
/// <param name="ProcessId">PID do processo dono da janela.</param>
/// <param name="ExecutableName">Nome do .exe (ex.: <c>cs2.exe</c>), lido sem abrir o processo.</param>
/// <param name="MonitorDeviceName">Monitor onde a janela está, ex.: <c>\\.\DISPLAY1</c>.</param>
public sealed record ForegroundInfo(int ProcessId, string ExecutableName, string? MonitorDeviceName);
