using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Astronomy.Infrastructure;

/// <summary>Win32-hjälp: fönsterstorlek efter skärmen, mörk titelrad och att öppna länkar.</summary>
public static class Native
{
    /// <summary>
    /// Ger fönstret en storlek som får plats på skärmen där muspekaren är och centrerar det där, så att
    /// titelraden (med minimera/stäng) alltid syns – oavsett upplösning, skalning och skärmformat.
    /// Anropas i SourceInitialized.
    /// </summary>
    public static void FitAndCenter(Window w, double preferredWidth, double preferredHeight, double margin = 0.94)
    {
        try
        {
            GetCursorPos(out var p);
            var mon = MonitorFromPoint(p, MONITOR_DEFAULTTONEAREST);
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(mon, ref info)) return;
            var work = info.rcWork;
            int workW = work.Right - work.Left, workH = work.Bottom - work.Top;
            if (workW <= 0 || workH <= 0) return;

            double scale = 1;
            try { if (GetDpiForMonitor(mon, 0, out var dx, out _) == 0 && dx > 0) scale = dx / 96.0; }
            catch { /* äldre Windows */ }

            double maxW = workW / scale * margin, maxH = workH / scale * margin;

            // Minsta storlek får aldrig vara större än skärmen.
            w.MinWidth = Math.Min(w.MinWidth, maxW);
            w.MinHeight = Math.Min(w.MinHeight, maxH);
            w.Width = Math.Min(preferredWidth, maxW);
            w.Height = Math.Min(preferredHeight, maxH);

            CenterOn(w, work);
            // En gång till när fönstret har fått sin slutliga storlek (t.ex. vid annan skalning).
            w.Dispatcher.BeginInvoke(() => CenterOn(w, work), System.Windows.Threading.DispatcherPriority.Loaded);
        }
        catch (Exception ex)
        {
            Log.Error("Fönstret kunde inte anpassas till skärmen", ex);
        }
    }

    private static void CenterOn(Window w, RECT work)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        if (hwnd == IntPtr.Zero || w.WindowState != WindowState.Normal) return;
        GetWindowRect(hwnd, out var r);
        int workW = work.Right - work.Left, workH = work.Bottom - work.Top;
        int pw = Math.Min(r.Right - r.Left, workW), ph = Math.Min(r.Bottom - r.Top, workH);
        int x = work.Left + (workW - pw) / 2, y = work.Top + (workH - ph) / 2;
        SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOSIZE);
    }

    /// <summary>Visar fönstret och lägger det överst, även om det var minimerat.</summary>
    public static void BringToFront(Window w)
    {
        if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
        w.Show();
        w.Activate();
        // Windows låter inte alltid ett program ta fokus – Topmost en kort stund hjälper.
        w.Topmost = true;
        w.Topmost = false;
        w.Focus();
    }

    /// <summary>Mörk titelrad i Windows 10 (20H1+) och Windows 11, med egen färg i Windows 11.</summary>
    public static void UseDarkTitleBar(Window w, int captionColorRef)
    {
        try
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            int on = 1;
            if (DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, 19, ref on, sizeof(int)); // äldre Windows 10
            DwmSetWindowAttribute(hwnd, 35, ref captionColorRef, sizeof(int)); // Windows 11: titelradsfärg
        }
        catch
        {
            // Ingen fara – standardtitelrad används.
        }
    }

    /// <summary>Öppnar en webbadress, fil eller mapp med Windows standardprogram.</summary>
    public static void Open(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Error($"Kunde inte öppna {target}", ex); }
    }

    // ------------------------------------------------------------------ Win32

    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const uint SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT p, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFO info);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr mon, int type, out uint dpiX, out uint dpiY);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
