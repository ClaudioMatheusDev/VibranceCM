using System.Runtime.InteropServices;

namespace VibranceCM.Core.Gpu.Nvidia;

/// <summary>
/// Acesso mínimo à NVAPI. A DLL só exporta <c>nvapi_QueryInterface</c>;
/// as demais funções são obtidas pelo ID de cada uma.
/// </summary>
internal sealed unsafe class NvApi : IDisposable
{
    public const int NVAPI_OK = 0;
    public const int NVAPI_END_ENUMERATION = -7;

    private const uint ID_Initialize = 0x0150E828;
    private const uint ID_Unload = 0xD22BDD7E;
    private const uint ID_EnumNvidiaDisplayHandle = 0x9ABDD40D;
    private const uint ID_GetAssociatedNvidiaDisplayName = 0x22A78B05;
    private const uint ID_GetDVCInfo = 0x4085DE45;
    private const uint ID_SetDVCLevel = 0x172409B4;

    [StructLayout(LayoutKind.Sequential)]
    public struct NV_DISPLAY_DVC_INFO
    {
        public uint version;
        public int currentLevel;
        public int minLevel;
        public int maxLevel;

        // MAKE_NVAPI_VERSION(NV_DISPLAY_DVC_INFO, 1)
        public static NV_DISPLAY_DVC_INFO Create() =>
            new() { version = (uint)sizeof(NV_DISPLAY_DVC_INFO) | (1u << 16) };
    }

    private readonly IntPtr _library;
    private readonly delegate* unmanaged[Cdecl]<int> _unload;
    private readonly delegate* unmanaged[Cdecl]<uint, IntPtr*, int> _enumDisplayHandle;
    private readonly delegate* unmanaged[Cdecl]<IntPtr, byte*, int> _getDisplayName;
    private readonly delegate* unmanaged[Cdecl]<IntPtr, uint, NV_DISPLAY_DVC_INFO*, int> _getDvcInfo;
    private readonly delegate* unmanaged[Cdecl]<IntPtr, uint, int, int> _setDvcLevel;

    public NvApi()
    {
        string dll = Environment.Is64BitProcess ? "nvapi64.dll" : "nvapi.dll";
        if (!NativeLibrary.TryLoad(dll, out _library))
            throw new GpuException($"NVIDIA: {dll} não encontrada (driver NVIDIA ausente).");

        try
        {
            var query = (delegate* unmanaged[Cdecl]<uint, IntPtr>)NativeLibrary.GetExport(_library, "nvapi_QueryInterface");

            static IntPtr QueryOrThrow(delegate* unmanaged[Cdecl]<uint, IntPtr> q, uint id)
            {
                IntPtr p = q(id);
                return p != IntPtr.Zero ? p : throw new GpuException($"NVIDIA: função 0x{id:X8} indisponível neste driver.");
            }

            var initialize = (delegate* unmanaged[Cdecl]<int>)QueryOrThrow(query, ID_Initialize);
            _unload = (delegate* unmanaged[Cdecl]<int>)QueryOrThrow(query, ID_Unload);
            _enumDisplayHandle = (delegate* unmanaged[Cdecl]<uint, IntPtr*, int>)QueryOrThrow(query, ID_EnumNvidiaDisplayHandle);
            _getDisplayName = (delegate* unmanaged[Cdecl]<IntPtr, byte*, int>)QueryOrThrow(query, ID_GetAssociatedNvidiaDisplayName);
            _getDvcInfo = (delegate* unmanaged[Cdecl]<IntPtr, uint, NV_DISPLAY_DVC_INFO*, int>)QueryOrThrow(query, ID_GetDVCInfo);
            _setDvcLevel = (delegate* unmanaged[Cdecl]<IntPtr, uint, int, int>)QueryOrThrow(query, ID_SetDVCLevel);

            Check(initialize(), "NvAPI_Initialize");
        }
        catch
        {
            NativeLibrary.Free(_library);
            throw;
        }
    }

    public IEnumerable<IntPtr> EnumerateDisplayHandles()
    {
        var handles = new List<IntPtr>();
        for (uint i = 0; ; i++)
        {
            IntPtr handle;
            int status = _enumDisplayHandle(i, &handle);
            if (status == NVAPI_END_ENUMERATION) break;
            Check(status, "EnumNvidiaDisplayHandle");
            handles.Add(handle);
        }
        return handles;
    }

    public string GetDisplayName(IntPtr handle)
    {
        byte* buffer = stackalloc byte[64]; // NvAPI_ShortString
        Check(_getDisplayName(handle, buffer), "GetAssociatedNvidiaDisplayName");
        return Marshal.PtrToStringAnsi((IntPtr)buffer) ?? string.Empty;
    }

    public NV_DISPLAY_DVC_INFO GetDvcInfo(IntPtr handle)
    {
        var info = NV_DISPLAY_DVC_INFO.Create();
        Check(_getDvcInfo(handle, 0, &info), "GetDVCInfo");
        return info;
    }

    public void SetDvcLevel(IntPtr handle, int level) =>
        Check(_setDvcLevel(handle, 0, level), "SetDVCLevel");

    private static void Check(int status, string function)
    {
        if (status != NVAPI_OK) throw new GpuException($"NVIDIA: {function} falhou (código {status}).");
    }

    public void Dispose()
    {
        _unload();
        NativeLibrary.Free(_library);
    }
}
