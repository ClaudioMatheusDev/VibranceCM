namespace VibranceCM.Core.Gpu;

/// <summary>Um monitor controlável pela GPU.</summary>
/// <param name="DeviceName">Nome GDI do monitor, ex.: <c>\\.\DISPLAY1</c>.</param>
/// <param name="Description">Texto amigável para a interface.</param>
/// <param name="Range">Faixa de valores crus aceitos pelo driver.</param>
public sealed record GpuDisplay(string DeviceName, string Description, VibranceRange Range);
