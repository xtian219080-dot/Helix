using System.Runtime.InteropServices;
using System.Text;

namespace Helix.Desktop.Native;

internal static class Win32Interop
{
    public const int WM_HOTKEY = 0x0312;
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const int WS_EX_NOACTIVATE = 0x08000000;
    public const int WS_EX_TOPMOST = 0x00000008;

    public const uint MOD_ALT = 0x0001;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_NOREPEAT = 0x4000;

    public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    public const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
    public const int DWMWCP_ROUND = 2;
    public const int DWMSBT_TRANSIENTWINDOW = 3; // Acrylic

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DATA_BLOB
    {
        public int cbData;
        public IntPtr pbData;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct CREDENTIAL
    {
        public uint Flags;
        public uint Type;
        public string TargetName;
        public string? Comment;
        public long LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string? UserName;
    }

    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    // User32
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern IntPtr GetShellWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll")] public static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
    [DllImport("user32.dll")] public static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MONITORINFO lpmi);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string? lpClassName, string? lpWindowName);
    [DllImport("user32.dll")] public static extern int GetWindowLongW(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] public static extern int SetWindowLongW(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll")] public static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);
    [DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [DllImport("user32.dll")] public static extern IntPtr SendMessageW(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);
    public const uint PW_RENDERFULLCONTENT = 0x00000002;

    public static readonly IntPtr HWND_TOPMOST = new(-1);
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_SHOWWINDOW = 0x0040;

    // GDI32
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRectRgn(int x1, int y1, int x2, int y2);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int cx, int cy);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr hObject);

    // DWM
    public const int DWMWA_CLOAK = 13;
    public const int DWMWA_BORDER_COLOR = 34;
    public const int DWMWCP_DONOTROUND = 1;
    public const uint DWMWA_COLOR_NONE = 0xFFFFFFFE;

    [StructLayout(LayoutKind.Sequential)]
    public struct MARGINS { public int Left, Right, Top, Bottom; }

    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref uint pvAttribute, int cbAttribute);
    [DllImport("dwmapi.dll")] public static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

    /// <summary>
    /// Cloaks or uncloaks a window at the DWM compositor level (Windows 8/10/11).
    /// While cloaked, WPF layout, WebView2 Chromium rendering, CSS and Canvas rAF execute normally
    /// while zero pixels are shown on screen until deterministic firstPaintReady arrives.
    /// Returns true if DWM accepted the attribute.
    /// </summary>
    public static bool SetDwmCloak(IntPtr hwnd, bool cloak)
    {
        if (hwnd == IntPtr.Zero) return false;
        int val = cloak ? 1 : 0;
        return DwmSetWindowAttribute(hwnd, DWMWA_CLOAK, ref val, sizeof(int)) == 0;
    }

    public static void ApplyRectClipRegion(IntPtr hwnd, int x1, int y1, int x2, int y2)
    {
        if (hwnd == IntPtr.Zero || x2 <= x1 || y2 <= y1) return;
        IntPtr rgn = CreateRectRgn(x1, y1, x2, y2);
        if (rgn != IntPtr.Zero && SetWindowRgn(hwnd, rgn, true) == 0)
            DeleteObject(rgn);
    }

    public static void ClearClipRegion(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        _ = SetWindowRgn(hwnd, IntPtr.Zero, true);
    }

    /// <summary>
    /// Enables true per-pixel alpha transparency for a frameless HWND-hosted WebView2 window on Windows 10/11
    /// with ZERO black corners, ZERO gray Windows 11 8px backdrop, and ZERO 1px window border.
    /// </summary>
    public static void EnableTransparentFramelessDwm(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        int noRound = DWMWCP_DONOTROUND;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref noRound, sizeof(int));
        uint noBorder = DWMWA_COLOR_NONE;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref noBorder, sizeof(uint));
        var margins = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        _ = DwmExtendFrameIntoClientArea(hwnd, ref margins);
    }

    // Kernel32
    [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageNameW(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr hObject);
    [DllImport("kernel32.dll")] public static extern IntPtr LocalFree(IntPtr hMem);

    // Crypt32 (DPAPI — matches v0.14.1 CryptProtectData/CryptUnprotectData)
    [DllImport("crypt32.dll", SetLastError = true)]
    public static extern bool CryptProtectData(ref DATA_BLOB pDataIn, IntPtr szDataDescr, IntPtr pOptionalEntropy, IntPtr pvReserved, IntPtr pPromptStruct, uint dwFlags, out DATA_BLOB pDataOut);

    [DllImport("crypt32.dll", SetLastError = true)]
    public static extern bool CryptUnprotectData(ref DATA_BLOB pDataIn, IntPtr ppszDataDescr, IntPtr pOptionalEntropy, IntPtr pvReserved, IntPtr pPromptStruct, uint dwFlags, out DATA_BLOB pDataOut);

    // Advapi32 (Windows Credential Manager)
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool CredReadW(string target, uint type, uint reservedFlag, out IntPtr credentialPtr);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool CredWriteW(ref CREDENTIAL userCredential, uint flags);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool CredDeleteW(string target, uint type, uint flags);

    [DllImport("advapi32.dll")]
    public static extern void CredFree(IntPtr cred);

    public static byte[]? DpapiProtect(byte[] plain)
    {
        var input = new DATA_BLOB { cbData = plain.Length, pbData = Marshal.AllocHGlobal(plain.Length) };
        try
        {
            Marshal.Copy(plain, 0, input.pbData, plain.Length);
            if (!CryptProtectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out var output))
                return null;
            try
            {
                byte[] result = new byte[output.cbData];
                Marshal.Copy(output.pbData, result, 0, output.cbData);
                return result;
            }
            finally { LocalFree(output.pbData); }
        }
        finally { Marshal.FreeHGlobal(input.pbData); }
    }

    public static byte[]? DpapiUnprotect(byte[] encrypted)
    {
        var input = new DATA_BLOB { cbData = encrypted.Length, pbData = Marshal.AllocHGlobal(encrypted.Length) };
        try
        {
            Marshal.Copy(encrypted, 0, input.pbData, encrypted.Length);
            if (!CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out var output))
                return null;
            try
            {
                byte[] result = new byte[output.cbData];
                Marshal.Copy(output.pbData, result, 0, output.cbData);
                return result;
            }
            finally { LocalFree(output.pbData); }
        }
        finally { Marshal.FreeHGlobal(input.pbData); }
    }

    public static string? GetProcessImagePath(uint pid)
    {
        if (pid == 0) return null;
        IntPtr hProc = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
        if (hProc == IntPtr.Zero) return null;
        try
        {
            var sb = new StringBuilder(512);
            uint len = (uint)sb.Capacity;
            return QueryFullProcessImageNameW(hProc, 0, sb, ref len) ? sb.ToString() : null;
        }
        finally { CloseHandle(hProc); }
    }

    public static string GetWindowTitle(IntPtr hwnd)
    {
        var sb = new StringBuilder(256);
        int n = GetWindowTextW(hwnd, sb, sb.Capacity);
        return n > 0 ? sb.ToString() : "";
    }

    public static uint GetIdleMilliseconds()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref info)) return 0;
        return unchecked((uint)Environment.TickCount - info.dwTime);
    }

    public static bool IsWindowFullscreen(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || hwnd == GetShellWindow()) return false;
        if (!GetWindowRect(hwnd, out var rect)) return false;
        IntPtr mon = MonitorFromWindow(hwnd, 2);
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfoW(mon, ref mi)) return false;
        return rect.Left <= mi.rcMonitor.Left && rect.Top <= mi.rcMonitor.Top &&
               rect.Right >= mi.rcMonitor.Right && rect.Bottom >= mi.rcMonitor.Bottom;
    }

    public static bool HasVisibleWindowForExe(string exePath)
    {
        bool found = false;
        EnumWindows((hWnd, _) =>
        {
            if (!IsWindowVisible(hWnd)) return true;
            GetWindowThreadProcessId(hWnd, out uint pid);
            string? path = GetProcessImagePath(pid);
            if (!string.IsNullOrEmpty(path) && path.Equals(exePath, StringComparison.OrdinalIgnoreCase))
            {
                found = true;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    public static bool FocusExistingWindowForExe(string exePath)
    {
        bool focused = false;
        EnumWindows((hWnd, _) =>
        {
            if (!IsWindowVisible(hWnd)) return true;
            GetWindowThreadProcessId(hWnd, out uint pid);
            string? path = GetProcessImagePath(pid);
            if (!string.IsNullOrEmpty(path) && path.Equals(exePath, StringComparison.OrdinalIgnoreCase))
            {
                ShowWindow(hWnd, 9 /* SW_RESTORE */);
                SetForegroundWindow(hWnd);
                focused = true;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return focused;
    }

    public static (bool Found, uint Pid, IntPtr Hwnd, string WindowTitle, string ProcessPath) FindVisibleWindowByExeOrName(string exePathOrHint)
    {
        string targetFile = System.IO.Path.GetFileNameWithoutExtension(exePathOrHint);
        bool found = false;
        uint matchedPid = 0;
        IntPtr matchedHwnd = IntPtr.Zero;
        string matchedTitle = "";
        string matchedPath = "";

        EnumWindows((hWnd, _) =>
        {
            if (!IsWindowVisible(hWnd)) return true;
            GetWindowThreadProcessId(hWnd, out uint pid);
            string? path = GetProcessImagePath(pid);
            string title = GetWindowTitle(hWnd);
            bool pathExact = !string.IsNullOrEmpty(path) && path.Equals(exePathOrHint, StringComparison.OrdinalIgnoreCase);
            bool nameMatch = !string.IsNullOrEmpty(targetFile) && !string.IsNullOrEmpty(path) &&
                             System.IO.Path.GetFileNameWithoutExtension(path).Equals(targetFile, StringComparison.OrdinalIgnoreCase);
            bool titleMatch = !string.IsNullOrEmpty(targetFile) && targetFile.Length >= 4 &&
                              !string.IsNullOrEmpty(title) && title.IndexOf(targetFile, StringComparison.OrdinalIgnoreCase) >= 0;

            if (pathExact || nameMatch || titleMatch)
            {
                found = true;
                matchedPid = pid;
                matchedHwnd = hWnd;
                matchedTitle = title;
                matchedPath = path ?? "";
                return false;
            }
            return true;
        }, IntPtr.Zero);

        return (found, matchedPid, matchedHwnd, matchedTitle, matchedPath);
    }

    public static void ApplyRoundedRegion(IntPtr hwnd, int pixelWidth, int pixelHeight, int cornerRadiusPx)
    {
        if (hwnd == IntPtr.Zero || pixelWidth <= 0 || pixelHeight <= 0) return;
        int d = Math.Min(cornerRadiusPx * 2, Math.Min(pixelWidth, pixelHeight));
        IntPtr rgn = CreateRoundRectRgn(0, 0, pixelWidth + 1, pixelHeight + 1, d, d);
        if (rgn != IntPtr.Zero)
        {
            // OS owns the region after successful SetWindowRgn; only delete on failure
            if (SetWindowRgn(hwnd, rgn, true) == 0)
                DeleteObject(rgn);
        }
    }

    public static void ApplyModernDwmStyle(IntPtr hwnd, bool tryAcrylic = false)
    {
        if (hwnd == IntPtr.Zero) return;
        int dark = 1;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
        int corner = DWMWCP_ROUND;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
        if (tryAcrylic)
        {
            int backdrop = DWMSBT_TRANSIENTWINDOW;
            _ = DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
        }
    }

    public static bool IsAnyLegacyHelixRunning()
    {
        string[] legacyTitles =
        [
            "Helix Strand 0.14.1", "Helix Strand 0.14", "Helix Strand 0.13.2",
            "Helix Strand 0.13.1", "Helix Strand 0.13", "Helix Strand 0.12",
            "Helix Strand 0.11", "Helix Strand 0.10", "Helix Strand 0.9.1", "Helix Strand 0.9"
        ];
        return legacyTitles.Any(t => FindWindowW(t, t) != IntPtr.Zero);
    }
}
