using System.Runtime.InteropServices;

namespace DiskSpace;

internal static class NativeMethods
{
    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_DISPLAYNAME = 0x000000200;
    private const uint SHGFI_LARGEICON = 0x000000000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool ChangeWindowMessageFilterEx(IntPtr hWnd, uint msg, uint action, IntPtr changeInfo);

    /// <summary>Lets a window receive a message from lower-integrity processes (when this app runs elevated).</summary>
    public static void AllowMessage(IntPtr hwnd, uint msg)
    {
        const uint MSGFLT_ALLOW = 1;
        if (msg != 0) ChangeWindowMessageFilterEx(hwnd, msg, MSGFLT_ALLOW, IntPtr.Zero);
    }

    /// <summary>Id of a system-wide named message (the same in every process); 0 when it cannot be registered.</summary>
    public static uint RegisterMessage(string name) => RegisterWindowMessage(name);

    /// <summary>Posts a message to every top-level window; never waits for the receivers.</summary>
    public static void PostBroadcast(uint msg, IntPtr wParam)
    {
        IntPtr HWND_BROADCAST = 0xFFFF;
        if (msg != 0) PostMessage(HWND_BROADCAST, msg, wParam, IntPtr.Zero);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct COPYDATASTRUCT
    {
        public IntPtr dwData;
        public int cbData;
        public IntPtr lpData;
    }

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, ref COPYDATASTRUCT lParam,
        uint flags, uint timeoutMs, out IntPtr result);

    /// <summary>
    /// Sends WM_COPYDATA (dwData = <paramref name="command"/>) and returns true when the receiver answered non-zero.
    /// Gives up after two seconds so a hung receiver cannot block this app.
    /// </summary>
    public static bool SendCopyData(IntPtr hwnd, int command, byte[] data)
    {
        const uint WM_COPYDATA = 0x004A;
        const uint SMTO_ABORTIFHUNG = 0x0002;
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;

        IntPtr buffer = Marshal.AllocHGlobal(data.Length);
        try
        {
            Marshal.Copy(data, 0, buffer, data.Length);
            var copy = new COPYDATASTRUCT { dwData = command, cbData = data.Length, lpData = buffer };
            return SendMessageTimeout(hwnd, WM_COPYDATA, IntPtr.Zero, ref copy, SMTO_ABORTIFHUNG, 2000, out IntPtr result) != IntPtr.Zero
                   && result != IntPtr.Zero;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>Dark or light title bar (Windows 10 20H1+; ignored on older systems).</summary>
    public static void SetDarkTitleBar(IntPtr hwnd, bool dark)
    {
        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        int value = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int));
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    private const int LVM_SETICONSPACING = 0x1000 + 53;

    public static void SetIconSpacing(IntPtr listView, int cx, int cy) =>
        SendMessage(listView, LVM_SETICONSPACING, IntPtr.Zero, (IntPtr)((cy << 16) | (cx & 0xFFFF)));

    // ---- File size on disk -----------------------------------------------------------------

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetCompressedFileSizeW(string lpFileName, out uint lpFileSizeHigh);

    /// <summary>
    /// Bytes actually allocated on disk for a sparse (or compressed) file, or -1 on failure.
    /// </summary>
    public static long GetAllocatedFileSize(string path)
    {
        // Long-path prefix so paths over MAX_PATH also work.
        string p = path.StartsWith(@"\\", StringComparison.Ordinal) ? path : @"\\?\" + path;
        uint low = GetCompressedFileSizeW(p, out uint high);
        if (low == 0xFFFFFFFF && Marshal.GetLastPInvokeError() != 0)
            return -1;
        return ((long)high << 32) | low;
    }

    // ---- Recycle Bin ----------------------------------------------------------------------

    [StructLayout(LayoutKind.Sequential)] // natural alignment (24 bytes on x64)
    private struct SHQUERYRBINFO
    {
        public int cbSize;
        public long i64Size;
        public long i64NumItems;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBin(string? pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, uint dwFlags);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, IntPtr packageFullName);

    private const int APPMODEL_ERROR_NO_PACKAGE = 15700;

    /// <summary>True when the app runs from an installed MSIX package.</summary>
    public static bool IsPackaged()
    {
        int length = 0;
        return GetCurrentPackageFullName(ref length, IntPtr.Zero) != APPMODEL_ERROR_NO_PACKAGE;
    }

    private const uint SHERB_NOCONFIRMATION = 0x00000001;

    /// <summary>Total size and item count of the Recycle Bin on all drives.</summary>
    public static (long Size, long Count) QueryRecycleBin()
    {
        var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() };
        int hr = SHQueryRecycleBin(null, ref info);
        Marshal.ThrowExceptionForHR(hr);
        return (info.i64Size, info.i64NumItems);
    }

    /// <summary>Empties the Recycle Bin on all drives (caller has already confirmed). Shows the shell's progress UI.</summary>
    public static void EmptyRecycleBin(IntPtr owner)
    {
        int hr = SHEmptyRecycleBin(owner, null, SHERB_NOCONFIRMATION);
        // E_UNEXPECTED is returned when the bin is already empty.
        if (hr < 0 && hr != unchecked((int)0x8000FFFF))
            Marshal.ThrowExceptionForHR(hr);
    }

    /// <summary>Returns the shell's large icon and display name (e.g. "Local Disk (C:)") for a path.</summary>
    public static (Icon? Icon, string? DisplayName) GetShellInfo(string path)
    {
        var info = new SHFILEINFO();
        IntPtr result = SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(),
            SHGFI_ICON | SHGFI_LARGEICON | SHGFI_DISPLAYNAME);
        if (result == IntPtr.Zero)
            return (null, null);

        Icon? icon = null;
        if (info.hIcon != IntPtr.Zero)
        {
            using (var tmp = Icon.FromHandle(info.hIcon))
                icon = (Icon)tmp.Clone();
            DestroyIcon(info.hIcon);
        }
        return (icon, info.szDisplayName);
    }
}
