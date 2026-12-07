using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace VibranceCM.Core.Gpu.Amd;

/// <summary>Acesso mínimo à AMD Display Library (ADL), que vem com o driver Radeon.</summary>
internal sealed unsafe class Adl : IDisposable
{
    public const int ADL_OK = 0;
    public const int ADL_MAX_PATH = 256;
    public const int ADL_DISPLAY_COLOR_SATURATION = 1 << 2;
    public const int ADL_DISPLAY_DISPLAYINFO_DISPLAYCONNECTED = 0x1;
    public const int ADL_DISPLAY_DISPLAYINFO_DISPLAYMAPPED = 0x2;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public struct AdapterInfo
    {
        public int iSize;
        public int iAdapterIndex;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = ADL_MAX_PATH)] public string strUDID;
        public int iBusNumber;
        public int iDeviceNumber;
        public int iFunctionNumber;
        public int iVendorID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = ADL_MAX_PATH)] public string strAdapterName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = ADL_MAX_PATH)] public string strDisplayName;
        public int iPresent;
        public int iExist;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = ADL_MAX_PATH)] public string strDriverPath;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = ADL_MAX_PATH)] public string strDriverPathExt;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = ADL_MAX_PATH)] public string strPNPString;
        public int iOSDisplayIndex;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public struct DisplayInfo
    {
        public int iDisplayLogicalIndex;
        public int iDisplayPhysicalIndex;
        public int iDisplayLogicalAdapterIndex;
        public int iDisplayPhysicalAdapterIndex;
        public int iDisplayControllerIndex;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = ADL_MAX_PATH)] public string strDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = ADL_MAX_PATH)] public string strDisplayManufacturerName;
        public int iDisplayType;
        public int iDisplayOutputType;
        public int iDisplayConnector;
        public int iDisplayInfoMask;
        public int iDisplayInfoValue;
    }

    public readonly record struct ColorInfo(int Current, int Default, int Min, int Max, int Step);

    private readonly IntPtr _library;
    private readonly delegate* unmanaged[Cdecl]<int> _destroy;
    private readonly delegate* unmanaged[Cdecl]<int*, int> _numberOfAdapters;
    private readonly delegate* unmanaged[Cdecl]<IntPtr, int, int> _adapterInfo;
    private readonly delegate* unmanaged[Cdecl]<int, int*, IntPtr*, int, int> _displayInfo;
    private readonly delegate* unmanaged[Cdecl]<int, int, int, int*, int*, int*, int*, int*, int> _colorGet;
    private readonly delegate* unmanaged[Cdecl]<int, int, int, int, int> _colorSet;

    public Adl()
    {
        string dll = Environment.Is64BitProcess ? "atiadlxx.dll" : "atiadlxy.dll";
        if (!NativeLibrary.TryLoad(dll, out _library))
            throw new GpuException($"AMD: {dll} não encontrada (driver Radeon ausente).");

        try
        {
            var create = (delegate* unmanaged[Cdecl]<delegate* unmanaged[Stdcall]<int, IntPtr>, int, int>)Export("ADL_Main_Control_Create");
            _destroy = (delegate* unmanaged[Cdecl]<int>)Export("ADL_Main_Control_Destroy");
            _numberOfAdapters = (delegate* unmanaged[Cdecl]<int*, int>)Export("ADL_Adapter_NumberOfAdapters_Get");
            _adapterInfo = (delegate* unmanaged[Cdecl]<IntPtr, int, int>)Export("ADL_Adapter_AdapterInfo_Get");
            _displayInfo = (delegate* unmanaged[Cdecl]<int, int*, IntPtr*, int, int>)Export("ADL_Display_DisplayInfo_Get");
            _colorGet = (delegate* unmanaged[Cdecl]<int, int, int, int*, int*, int*, int*, int*, int>)Export("ADL_Display_Color_Get");
            _colorSet = (delegate* unmanaged[Cdecl]<int, int, int, int, int>)Export("ADL_Display_Color_Set");

            // 1 = enumerar apenas adaptadores conectados.
            Check(create(&Malloc, 1), "ADL_Main_Control_Create");
        }
        catch
        {
            NativeLibrary.Free(_library);
            throw;
        }
    }

    private IntPtr Export(string name) =>
        NativeLibrary.TryGetExport(_library, name, out var p) ? p : throw new GpuException($"AMD: {name} ausente no driver.");

    /// <summary>Callback de alocação que a ADL usa para devolver listas; liberamos com FreeHGlobal.</summary>
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static IntPtr Malloc(int size) => Marshal.AllocHGlobal(size);

    public List<AdapterInfo> GetAdapters()
    {
        int count;
        Check(_numberOfAdapters(&count), "ADL_Adapter_NumberOfAdapters_Get");
        var result = new List<AdapterInfo>(count);
        if (count <= 0) return result;

        int itemSize = Marshal.SizeOf<AdapterInfo>();
        IntPtr buffer = Marshal.AllocHGlobal(itemSize * count);
        try
        {
            new Span<byte>((void*)buffer, itemSize * count).Clear();
            for (int i = 0; i < count; i++)
                Marshal.WriteInt32(buffer + i * itemSize, itemSize); // iSize
            Check(_adapterInfo(buffer, itemSize * count), "ADL_Adapter_AdapterInfo_Get");
            for (int i = 0; i < count; i++)
                result.Add(Marshal.PtrToStructure<AdapterInfo>(buffer + i * itemSize));
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
        return result;
    }

    public List<DisplayInfo> GetDisplays(int adapterIndex)
    {
        int count;
        IntPtr list = IntPtr.Zero;
        var result = new List<DisplayInfo>();
        try
        {
            if (_displayInfo(adapterIndex, &count, &list, 0) != ADL_OK || list == IntPtr.Zero)
                return result;
            int itemSize = Marshal.SizeOf<DisplayInfo>();
            for (int i = 0; i < count; i++)
                result.Add(Marshal.PtrToStructure<DisplayInfo>(list + i * itemSize));
        }
        finally
        {
            if (list != IntPtr.Zero) Marshal.FreeHGlobal(list);
        }
        return result;
    }

    public ColorInfo GetSaturation(int adapterIndex, int displayIndex)
    {
        int cur, def, min, max, step;
        Check(_colorGet(adapterIndex, displayIndex, ADL_DISPLAY_COLOR_SATURATION, &cur, &def, &min, &max, &step),
              "ADL_Display_Color_Get");
        return new ColorInfo(cur, def, min, max, step);
    }

    public void SetSaturation(int adapterIndex, int displayIndex, int value) =>
        Check(_colorSet(adapterIndex, displayIndex, ADL_DISPLAY_COLOR_SATURATION, value), "ADL_Display_Color_Set");

    private static void Check(int status, string function)
    {
        if (status != ADL_OK) throw new GpuException($"AMD: {function} falhou (código {status}).");
    }

    public void Dispose()
    {
        _destroy();
        NativeLibrary.Free(_library);
    }
}
