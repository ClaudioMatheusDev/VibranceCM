using System.Runtime.InteropServices;

namespace VibranceCM.Core.Display;

/// <summary>
/// Implementação com EnumDisplaySettings/ChangeDisplaySettingsEx. As trocas usam CDS_FULLSCREEN,
/// que é temporário: a resolução do Windows salva no registro nunca é alterada,
/// e restaurar é só pedir ao Windows o modo do registro de volta.
/// </summary>
public sealed class DisplayModeService : IDisplayModeService
{
    private const int ENUM_CURRENT_SETTINGS = -1;
    private const int DM_BITSPERPEL = 0x40000;
    private const int DM_PELSWIDTH = 0x80000;
    private const int DM_PELSHEIGHT = 0x100000;
    private const int DM_DISPLAYFREQUENCY = 0x400000;
    private const uint CDS_FULLSCREEN = 0x4;
    private const int DISP_CHANGE_SUCCESSFUL = 0;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
        public int dmICMMethod;
        public int dmICMIntent;
        public int dmMediaType;
        public int dmDitherType;
        public int dmReserved1;
        public int dmReserved2;
        public int dmPanningWidth;
        public int dmPanningHeight;

        public static DEVMODE Create() => new()
        {
            dmDeviceName = string.Empty,
            dmFormName = string.Empty,
            dmSize = (short)Marshal.SizeOf<DEVMODE>(),
        };
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettingsEx(string deviceName, ref DEVMODE devMode, IntPtr hwnd, uint flags, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettingsEx(string deviceName, IntPtr devMode, IntPtr hwnd, uint flags, IntPtr lParam);

    public DisplayMode? GetCurrent(string deviceName)
    {
        var mode = DEVMODE.Create();
        return EnumDisplaySettings(deviceName, ENUM_CURRENT_SETTINGS, ref mode)
            ? new DisplayMode(mode.dmPelsWidth, mode.dmPelsHeight, mode.dmDisplayFrequency)
            : null;
    }

    public IReadOnlyList<DisplayMode> GetSupportedModes(string deviceName)
    {
        var modes = new HashSet<DisplayMode>();
        var mode = DEVMODE.Create();
        for (int i = 0; EnumDisplaySettings(deviceName, i, ref mode); i++)
        {
            if (mode.dmBitsPerPel == 32)
                modes.Add(new DisplayMode(mode.dmPelsWidth, mode.dmPelsHeight, mode.dmDisplayFrequency));
        }
        return modes.OrderByDescending(m => m.Width).ThenByDescending(m => m.Height).ThenByDescending(m => m.Frequency).ToList();
    }

    public bool TrySet(string deviceName, DisplayMode target, out string? error)
    {
        var mode = DEVMODE.Create();
        if (!EnumDisplaySettings(deviceName, ENUM_CURRENT_SETTINGS, ref mode))
        {
            error = $"Não foi possível ler o modo atual de {deviceName}.";
            return false;
        }

        mode.dmPelsWidth = target.Width;
        mode.dmPelsHeight = target.Height;
        mode.dmBitsPerPel = 32;
        mode.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_BITSPERPEL;
        if (target.Frequency > 0)
        {
            mode.dmDisplayFrequency = target.Frequency;
            mode.dmFields |= DM_DISPLAYFREQUENCY;
        }

        int result = ChangeDisplaySettingsEx(deviceName, ref mode, IntPtr.Zero, CDS_FULLSCREEN, IntPtr.Zero);
        error = result == DISP_CHANGE_SUCCESSFUL ? null : $"O monitor {deviceName} recusou {target} (código {result}).";
        return error is null;
    }

    public void Restore(string deviceName) =>
        ChangeDisplaySettingsEx(deviceName, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
}
