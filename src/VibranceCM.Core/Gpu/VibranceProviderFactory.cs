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

    /// <summary>Verifica quais drivers têm a DLL instalada na pasta do sistema.</summary>
    public static (bool Nvidia, bool Amd) DetectInstalledDrivers()
    {
        string system = Environment.SystemDirectory;
        string nvidia = Environment.Is64BitProcess ? "nvapi64.dll" : "nvapi.dll";
        string amd = Environment.Is64BitProcess ? "atiadlxx.dll" : "atiadlxy.dll";
        return (File.Exists(Path.Combine(system, nvidia)), File.Exists(Path.Combine(system, amd)));
    }

    /// <summary>
    /// Aviso para quando os drivers da NVIDIA e da AMD estão instalados juntos.
    /// Diferente do vibranceGUI, o app não se recusa a abrir: notebooks com GPU integrada AMD
    /// e dedicada NVIDIA têm os dois drivers de propósito.
    /// </summary>
    public static string? BuildDriverConflictWarning(bool nvidiaInstalled, bool amdInstalled, string? vendorInUse)
    {
        if (!nvidiaInstalled || !amdInstalled) return null;
        string inUse = vendorInUse is null ? "Nenhum dos dois respondeu." : $"Usando: {vendorInUse}.";
        return "Drivers NVIDIA e AMD estão instalados ao mesmo tempo. " + inUse +
               " Se você trocou de placa de vídeo, desinstale o driver antigo (por exemplo, com o Display Driver Uninstaller).";
    }
}
