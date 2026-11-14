using System.Runtime.InteropServices;
using System.Windows;

namespace Astronomy.Services;

/// <summary>En bildskärm. Bounds är i fysiska bildpunkter i skrivbordets koordinater.</summary>
public sealed record ScreenInfo(int Number, Int32Rect Bounds, bool Primary, IntPtr Handle)
{
    public string Label => $"Skärm {Number} · {Bounds.Width}×{Bounds.Height}" + (Primary ? " (huvudskärm)" : "");
}

/// <summary>
/// Bildskärmar och skrivbordet: lista skärmar, placera fönster exakt på en skärm och lägga ett fönster
/// bakom skrivbordsikonerna (samma teknik som program för levande skrivbordsbakgrunder använder).
/// </summary>
public static class DesktopScreens
{
    /// <summary>Alla skärmar, numrerade från vänster till höger.</summary>
    public static List<ScreenInfo> All()
    {
        var found = new List<(IntPtr H, Int32Rect R, bool P)>();
        try
        {
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (h, _, _, _) =>
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfo(h, ref mi))
                    found.Add((h, new Int32Rect(mi.rcMonitor.Left, mi.rcMonitor.Top,
                        mi.rcMonitor.Right - mi.rcMonitor.Left, mi.rcMonitor.Bottom - mi.rcMonitor.Top), (mi.dwFlags & 1) != 0));
                return true;
            }, IntPtr.Zero);
        }
        catch (Exception) { /* faller tillbaka nedan */ }

        if (found.Count == 0)
        {
            int w = (int)SystemParameters.PrimaryScreenWidth, h = (int)SystemParameters.PrimaryScreenHeight;
            found.Add((IntPtr.Zero, new Int32Rect(0, 0, w, h), true));
        }
        return found.OrderBy(f => f.R.X).ThenBy(f => f.R.Y)
            .Select((f, i) => new ScreenInfo(i + 1, f.R, f.P, f.H)).ToList();
    }

    /// <summary>Skärmen som ett fönster (oftast huvudfönstret) mest ligger på.</summary>
    public static ScreenInfo ScreenOf(IntPtr hwnd)
    {
        var all = All();
        if (hwnd != IntPtr.Zero)
        {
            var mon = MonitorFromWindow(hwnd, 2 /* MONITOR_DEFAULTTONEAREST */);
            var hit = all.FirstOrDefault(s => s.Handle == mon);
            if (hit is not null) return hit;
        }
        return all.FirstOrDefault(s => s.Primary) ?? all[0];
    }

    /// <summary>Lägger ett fönster exakt över en skärm (fysiska bildpunkter).</summary>
    public static void Place(IntPtr hwnd, Int32Rect r) =>
        SetWindowPos(hwnd, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_SHOWWINDOW);

    /// <summary>
    /// Lägger fönstret bakom skrivbordsikonerna på skärmen <paramref name="r"/>.
    /// Fungerar både med äldre Windows (WorkerW bakom ikonerna) och Windows 11 24H2 och senare (WorkerW inuti Progman).
    /// </summary>
    public static bool AttachBehindIcons(IntPtr hwnd, Int32Rect r)
    {
        try
        {
            var progman = FindWindow("Progman", null);
            if (progman == IntPtr.Zero) return false;
            // Ber Explorer skapa fönstret som ritar skrivbordsbakgrunden (WorkerW).
            SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(1), 0, 1000, out _);
            SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out _);

            // Windows 11 24H2 och senare: ikonerna (SHELLDLL_DefView) och WorkerW ligger inuti Progman.
            var defViewInProgman = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            var workerInProgman = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
            if (defViewInProgman != IntPtr.Zero && workerInProgman != IntPtr.Zero)
            {
                MakeChild(hwnd, progman);
                if (SetParent(hwnd, progman) == IntPtr.Zero && Marshal.GetLastWin32Error() != 0) return false;
                var rc = ToClient(progman, r);
                // Under ikonerna men ovanför den vanliga bakgrundsbilden.
                SetWindowPos(hwnd, defViewInProgman, rc.X, rc.Y, rc.Width, rc.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
                return true;
            }

            // Äldre Windows: WorkerW-fönstret direkt efter det som håller ikonerna.
            IntPtr worker = IntPtr.Zero;
            EnumWindows((top, _) =>
            {
                if (FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                    worker = FindWindowEx(IntPtr.Zero, top, "WorkerW", null);
                return true;
            }, IntPtr.Zero);
            if (worker == IntPtr.Zero) return false;

            MakeChild(hwnd, worker);
            if (SetParent(hwnd, worker) == IntPtr.Zero && Marshal.GetLastWin32Error() != 0) return false;
            var rw = ToClient(worker, r);
            SetWindowPos(hwnd, IntPtr.Zero, rw.X, rw.Y, rw.Width, rw.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_SHOWWINDOW);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Ritar om den vanliga skrivbordsbakgrunden när den levande bakgrunden tas bort.</summary>
    public static void RefreshWallpaper()
    {
        try
        {
            var sb = new System.Text.StringBuilder(520);
            if (SystemParametersInfoGet(0x0073 /* SPI_GETDESKWALLPAPER */, (uint)sb.Capacity, sb, 0))
                SystemParametersInfo(0x0014 /* SPI_SETDESKWALLPAPER */, 0, sb.ToString(), 0);
        }
        catch (Exception) { /* inte kritiskt */ }
    }

    private static void MakeChild(IntPtr hwnd, IntPtr parent)
    {
        // Som barnfönster: ingen ram, inget aktiverat fönster i aktivitetsfältet.
        long style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
        style = (style & ~WS_POPUP) | WS_CHILD;
        SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr(style));
    }

    private static Int32Rect ToClient(IntPtr parent, Int32Rect r)
    {
        var pts = new POINT[] { new() { X = r.X, Y = r.Y } };
        MapWindowPoints(IntPtr.Zero, parent, pts, 1);
        return new Int32Rect(pts[0].X, pts[0].Y, r.Width, r.Height);
    }

    // ---------------------------------------------------------------- Win32

    private const int GWL_STYLE = -16;
    private const long WS_CHILD = 0x40000000L, WS_POPUP = 0x80000000L;
    private const uint SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, SWP_SHOWWINDOW = 0x0040;

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr lprc, IntPtr data);
    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr data);

    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO info);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string cls, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string? title);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc proc, IntPtr data);
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll")] private static extern int MapWindowPoints(IntPtr from, IntPtr to, [In, Out] POINT[] pts, int count);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool SystemParametersInfo(uint action, uint param, string? pv, uint winIni);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SystemParametersInfoW")]
    private static extern bool SystemParametersInfoGet(uint action, uint param, System.Text.StringBuilder pv, uint winIni);
}
