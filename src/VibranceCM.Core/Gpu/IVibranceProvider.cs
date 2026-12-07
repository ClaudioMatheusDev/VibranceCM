namespace VibranceCM.Core.Gpu;

/// <summary>Acesso à vibrância digital/saturação de um fabricante de GPU.</summary>
public interface IVibranceProvider : IDisposable
{
    string VendorName { get; }

    IReadOnlyList<GpuDisplay> Displays { get; }

    int GetRawLevel(GpuDisplay display);

    void SetRawLevel(GpuDisplay display, int rawLevel);
}

public sealed class GpuException(string message) : Exception(message);
