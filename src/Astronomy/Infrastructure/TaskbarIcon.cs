using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Astronomy.Infrastructure;

/// <summary>
/// Sätter fönstrets ikoner direkt via Win32 (WM_SETICON + klassikon) i exakt rätt storlek för
/// aktuell skärmskalning. Det gör att aktivitetsfältet alltid visar programmets ikon, även i fall
/// där WPF:s egen hantering av Window.Icon inte når fram till aktivitetsfältet.
/// </summary>
public static class TaskbarIcon
{
    private const string ResourceUri = "pack://application:,,,/Assets/Astronomy.ico";

    private const int WM_SETICON = 0x0080;
    private const int ICON_SMALL = 0, ICON_BIG = 1;
    private const int IMAGE_ICON = 1;
    private const uint LR_LOADFROMFILE = 0x0010;
    private const int SM_CXICON = 11, SM_CXSMICON = 49;
    private const int GCLP_HICON = -14, GCLP_HICONSM = -34;

    // Ikonerna hålls vid liv under hela programmets livstid.
    private static IntPtr _big, _small;

    public static void Apply(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            if (_big == IntPtr.Zero)
            {
                var path = ExtractIconFile();
                if (path is null) return;

                uint dpi = 96;
                try { dpi = GetDpiForWindow(hwnd); } catch { /* äldre Windows */ }
                int big = Metric(SM_CXICON, dpi), small = Metric(SM_CXSMICON, dpi);

                _big = LoadImage(IntPtr.Zero, path, IMAGE_ICON, big, big, LR_LOADFROMFILE);
                _small = LoadImage(IntPtr.Zero, path, IMAGE_ICON, small, small, LR_LOADFROMFILE);
            }

            if (_big != IntPtr.Zero)
            {
                SendMessage(hwnd, WM_SETICON, (IntPtr)ICON_BIG, _big);
                SetClassLongPtr(hwnd, GCLP_HICON, _big);
            }
            if (_small != IntPtr.Zero)
            {
                SendMessage(hwnd, WM_SETICON, (IntPtr)ICON_SMALL, _small);
                SetClassLongPtr(hwnd, GCLP_HICONSM, _small);
            }
        }
        catch
        {
            // Ikonen är inte kritisk – WPF:s Window.Icon finns kvar som reserv.
        }
    }

    /// <summary>LoadImage kräver en fil, så ikonen från resurserna sparas i %LocalAppData%\Astronomy.</summary>
    private static string? ExtractIconFile()
    {
        var info = Application.GetResourceStream(new Uri(ResourceUri));
        if (info is null) return null;

        using var ms = new MemoryStream();
        using (var s = info.Stream) s.CopyTo(ms);
        var bytes = ms.ToArray();

        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Astronomy");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"app-{AppInfo.Version}.ico");
        if (!File.Exists(path) || new FileInfo(path).Length != bytes.Length)
            File.WriteAllBytes(path, bytes);
        return path;
    }

    private static int Metric(int index, uint dpi)
    {
        try { return GetSystemMetricsForDpi(index, dpi); }
        catch { return GetSystemMetrics(index); }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadImage(IntPtr hinst, string name, int type, int cx, int cy, uint fuLoad);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", EntryPoint = "SetClassLongPtrW")]
    private static extern IntPtr SetClassLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int nIndex, uint dpi);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);
}
