namespace VibranceCM.Core.Gpu.Nvidia;

/// <summary>Vibrância digital (DVC) via NVAPI. Faixa típica 0–63, onde 0 = 50% no painel da NVIDIA.</summary>
public sealed class NvidiaVibranceProvider : IVibranceProvider
{
    private readonly NvApi _api;
    private readonly Dictionary<string, IntPtr> _handles = new(StringComparer.OrdinalIgnoreCase);

    public NvidiaVibranceProvider()
    {
        _api = new NvApi();
        var displays = new List<GpuDisplay>();
        try
        {
            foreach (var handle in _api.EnumerateDisplayHandles())
            {
                string name = _api.GetDisplayName(handle);
                if (string.IsNullOrEmpty(name) || _handles.ContainsKey(name)) continue;

                var info = _api.GetDvcInfo(handle);
                _handles[name] = handle;
                // A API legada não informa o padrão: o mínimo (0) é o padrão do Windows.
                var range = new VibranceRange(info.minLevel, info.minLevel, info.maxLevel);
                displays.Add(new GpuDisplay(name, $"NVIDIA {name}", range));
            }
        }
        catch
        {
            _api.Dispose();
            throw;
        }
        Displays = displays;
    }

    public string VendorName => "NVIDIA";

    public IReadOnlyList<GpuDisplay> Displays { get; }

    public int GetRawLevel(GpuDisplay display) => _api.GetDvcInfo(Handle(display)).currentLevel;

    public void SetRawLevel(GpuDisplay display, int rawLevel) => _api.SetDvcLevel(Handle(display), rawLevel);

    private IntPtr Handle(GpuDisplay display) =>
        _handles.TryGetValue(display.DeviceName, out var h)
            ? h
            : throw new GpuException($"Monitor desconhecido: {display.DeviceName}");

    public void Dispose() => _api.Dispose();
}
