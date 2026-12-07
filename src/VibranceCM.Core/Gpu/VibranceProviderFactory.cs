using VibranceCM.Core.Gpu.Amd;
using VibranceCM.Core.Gpu.Nvidia;

namespace VibranceCM.Core.Gpu;

public static class VibranceProviderFactory
{
    /// <summary>
    /// Tenta NVIDIA e depois AMD. Devolve null se nenhum driver suportado
    /// estiver instalado; o motivo de cada falha vai em <paramref name="diagnostics"/>.
    /// </summary>
    public static IVibranceProvider? TryCreate(out IReadOnlyList<string> diagnostics)
    {
        var notes = new List<string>();
        diagnostics = notes;

        var factories = new Func<IVibranceProvider>[]
        {
            () => new NvidiaVibranceProvider(),
            () => new AmdVibranceProvider(),
        };

        foreach (var factory in factories)
        {
            try
            {
                var provider = factory();
                if (provider.Displays.Count > 0) return provider;
                notes.Add($"{provider.VendorName}: nenhum monitor encontrado.");
                provider.Dispose();
            }
            catch (Exception ex) when (ex is GpuException or DllNotFoundException
                                           or EntryPointNotFoundException or BadImageFormatException)
            {
                notes.Add(ex.Message);
            }
        }
        return null;
    }
}
