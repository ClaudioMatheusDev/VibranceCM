using VibranceCM.Core.Gpu;

namespace VibranceCM.Tests;

/// <summary>GPU em memória para testar o controller sem driver.</summary>
internal sealed class FakeVibranceProvider : IVibranceProvider
{
    public FakeVibranceProvider(VibranceRange range, params string[] devices)
    {
        Displays = devices.Select(d => new GpuDisplay(d, d, range)).ToList();
        foreach (var d in Displays) Levels[d.DeviceName] = range.Default;
    }

    public Dictionary<string, int> Levels { get; } = new(StringComparer.OrdinalIgnoreCase);

    public int SetCalls { get; private set; }

    public string VendorName => "Fake";

    public IReadOnlyList<GpuDisplay> Displays { get; }

    public int GetRawLevel(GpuDisplay display) => Levels[display.DeviceName];

    public void SetRawLevel(GpuDisplay display, int rawLevel)
    {
        SetCalls++;
        Levels[display.DeviceName] = rawLevel;
    }

    public void Dispose() { }
}
