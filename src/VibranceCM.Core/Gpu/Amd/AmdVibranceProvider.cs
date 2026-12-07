namespace VibranceCM.Core.Gpu.Amd;

/// <summary>Saturação via ADL. Faixa típica 0–200, padrão 100.</summary>
public sealed class AmdVibranceProvider : IVibranceProvider
{
    // A ADL informa o vendor ID em decimal (1002), mas aceitamos também 0x1002.
    private static readonly int[] AmdVendorIds = { 1002, 0x1002 };

    private readonly Adl _adl;
    private readonly Dictionary<string, (int Adapter, int Display)> _targets = new(StringComparer.OrdinalIgnoreCase);

    public AmdVibranceProvider()
    {
        _adl = new Adl();
        var displays = new List<GpuDisplay>();
        try
        {
            foreach (var adapter in _adl.GetAdapters())
            {
                if (adapter.iPresent == 0 || !AmdVendorIds.Contains(adapter.iVendorID)) continue;
                string deviceName = adapter.strDisplayName;
                if (string.IsNullOrEmpty(deviceName) || _targets.ContainsKey(deviceName)) continue;

                foreach (var display in _adl.GetDisplays(adapter.iAdapterIndex))
                {
                    const int required = Adl.ADL_DISPLAY_DISPLAYINFO_DISPLAYCONNECTED | Adl.ADL_DISPLAY_DISPLAYINFO_DISPLAYMAPPED;
                    if ((display.iDisplayInfoValue & required) != required) continue;
                    if (display.iDisplayLogicalAdapterIndex != adapter.iAdapterIndex) continue;

                    var color = _adl.GetSaturation(adapter.iAdapterIndex, display.iDisplayLogicalIndex);
                    _targets[deviceName] = (adapter.iAdapterIndex, display.iDisplayLogicalIndex);
                    string label = string.IsNullOrWhiteSpace(display.strDisplayName) ? deviceName : $"{display.strDisplayName} ({deviceName})";
                    displays.Add(new GpuDisplay(deviceName, $"AMD {label}", new VibranceRange(color.Min, color.Default, color.Max)));
                    break;
                }
            }
        }
        catch
        {
            _adl.Dispose();
            throw;
        }
        Displays = displays;
    }

    public string VendorName => "AMD";

    public IReadOnlyList<GpuDisplay> Displays { get; }

    public int GetRawLevel(GpuDisplay display)
    {
        var (adapter, index) = Target(display);
        return _adl.GetSaturation(adapter, index).Current;
    }

    public void SetRawLevel(GpuDisplay display, int rawLevel)
    {
        var (adapter, index) = Target(display);
        _adl.SetSaturation(adapter, index, rawLevel);
    }

    private (int, int) Target(GpuDisplay display) =>
        _targets.TryGetValue(display.DeviceName, out var t)
            ? t
            : throw new GpuException($"Monitor desconhecido: {display.DeviceName}");

    public void Dispose() => _adl.Dispose();
}
