using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Astronomy.Astro;
using Astronomy.Controls;
using Astronomy.Infrastructure;
using Astronomy.Services;

namespace Astronomy.Views;

/// <summary>Hur himlen riktas på skärmarna.</summary>
public enum ScreenView { SameAsApp, Panorama, Zenith }

/// <summary>
/// Stjärnhimlen över en hel skärm, antingen som helskärm (man kan dra, zooma och klicka) eller
/// som levande skrivbordsbakgrund bakom ikonerna. Himlen följer alltid klockan.
/// </summary>
public sealed class SkyScreenWindow : Window
{
    private static readonly CultureInfo Sv = new("sv-SE");

    private readonly SkyCanvas _sky = new();
    private readonly TextBlock _clock = new();
    private readonly TextBlock _hint = new();
    private readonly DispatcherTimer _timer;
    private readonly ScreenInfo _screen;
    public bool IsWallpaper { get; }

    public SkyScreenWindow(ScreenInfo screen, bool wallpaper, double az, double alt, double fov)
    {
        _screen = screen;
        IsWallpaper = wallpaper;

        Title = "Astronomy – stjärnhimlen";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = !wallpaper;
        Background = Brushes.Black;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -32000; Top = -32000; Width = 200; Height = 200; // flyttas till rätt skärm direkt
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        try { Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/Astronomy.ico")); } catch (Exception) { }

        _sky.ViewAz = az;
        _sky.ViewAlt = alt;
        _sky.Fov = fov;
        if (wallpaper) _sky.IsHitTestVisible = false;

        _clock.HorizontalAlignment = HorizontalAlignment.Left;
        _clock.VerticalAlignment = VerticalAlignment.Bottom;
        _clock.Margin = new Thickness(24, 0, 0, wallpaper ? 64 : 20);
        _clock.FontSize = 15;
        _clock.Foreground = new SolidColorBrush(Color.FromArgb(150, 200, 210, 235));
        _clock.IsHitTestVisible = false;

        _hint.Text = "Dra för att titta runt · rulla för att zooma · Esc eller F11 avslutar";
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        _hint.VerticalAlignment = VerticalAlignment.Top;
        _hint.Margin = new Thickness(0, 24, 0, 0);
        _hint.Padding = new Thickness(14, 6, 14, 6);
        _hint.FontSize = 14;
        _hint.Foreground = new SolidColorBrush(Color.FromRgb(220, 228, 245));
        _hint.Background = new SolidColorBrush(Color.FromArgb(150, 10, 16, 32));
        _hint.IsHitTestVisible = false;

        var grid = new Grid();
        grid.Children.Add(_sky);
        grid.Children.Add(_clock);
        if (!wallpaper) grid.Children.Add(_hint);
        Content = grid;

        // Bakgrunden ritas om var 20:e sekund (himlen vrider sig 0,08° på den tiden) för att spara ström.
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(wallpaper ? 20 : 1) };
        _timer.Tick += (_, _) => Recompute();

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            DesktopScreens.Place(hwnd, _screen.Bounds);
        };
        Loaded += (_, _) =>
        {
            Recompute();
            _timer.Start();
            if (!wallpaper)
            {
                Activate();
                _sky.Focus();
                var fade = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(1.2)) { BeginTime = TimeSpan.FromSeconds(4) };
                _hint.BeginAnimation(OpacityProperty, fade);
            }
        };
        Closed += (_, _) => _timer.Stop();
        PreviewKeyDown += (_, e) =>
        {
            if (!IsWallpaper && e.Key is Key.Escape or Key.F11)
            {
                SkyScreens.CloseFullscreen();
                e.Handled = true;
            }
        };
    }

    /// <summary>Lägger fönstret bakom skrivbordsikonerna. Falskt om Windows inte tillät det.</summary>
    public bool AttachToDesktop()
    {
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        return DesktopScreens.AttachBehindIcons(hwnd, _screen.Bounds);
    }

    private void Recompute()
    {
        try
        {
            var city = Cities.Find(AppSettings.Current.City);
            var frame = new SkyFrame(DateTime.UtcNow, city.Lat, city.Lon);
            var bodies = SolarSystem.Compute(frame.T);
            _sky.Update(frame, bodies);
            _clock.Text = $"{city.Name} · {frame.Local.ToString("dddd d MMMM HH:mm", Sv)}";
        }
        catch (Exception ex)
        {
            Log.Error("Himlen på skärmen kunde inte beräknas", ex);
        }
    }
}

/// <summary>Håller ordning på helskärmsfönster och levande bakgrunder.</summary>
public static class SkyScreens
{
    private static readonly List<SkyScreenWindow> Fullscreen = [];
    private static readonly List<SkyScreenWindow> Wallpapers = [];

    public static bool WallpaperActive => Wallpapers.Count > 0;
    public static event Action? Changed;

    /// <summary>Synriktning för varje skärm.</summary>
    public static (double Az, double Alt, double Fov) ViewFor(ScreenView view, int index, int count, double az, double alt, double fov) => view switch
    {
        ScreenView.Zenith => (az, 89.5, 175),
        // Skärmarna bredvid varandra visar var sin bit av horisonten, ungefär sammanhängande.
        ScreenView.Panorama => (az + (index - (count - 1) / 2.0) * Math.Min(fov, 120), alt, Math.Min(fov, 120)),
        _ => (az, alt, fov),
    };

    public static void ShowFullscreen(IReadOnlyList<ScreenInfo> screens, ScreenView view, double az, double alt, double fov)
    {
        CloseFullscreen();
        for (int i = 0; i < screens.Count; i++)
        {
            var (a, h, f) = ViewFor(view, i, screens.Count, az, alt, fov);
            var w = new SkyScreenWindow(screens[i], false, a, h, f);
            Fullscreen.Add(w);
            w.Closed += (_, _) => Fullscreen.Remove(w);
            w.Show();
        }
    }

    public static void CloseFullscreen()
    {
        foreach (var w in Fullscreen.ToList()) w.Close();
        Fullscreen.Clear();
        Application.Current.MainWindow?.Activate();
    }

    /// <summary>Startar levande bakgrund. Returnerar ett felmeddelande, eller null om allt gick bra.</summary>
    public static string? StartWallpaper(IReadOnlyList<ScreenInfo> screens, ScreenView view, double az, double alt, double fov)
    {
        StopWallpaper();
        for (int i = 0; i < screens.Count; i++)
        {
            var (a, h, f) = ViewFor(view, i, screens.Count, az, alt, fov);
            var w = new SkyScreenWindow(screens[i], true, a, h, f);
            w.Show();
            if (!w.AttachToDesktop())
            {
                w.Close();
                StopWallpaper();
                return "Windows tillät inte att himlen lades bakom skrivbordsikonerna på den här datorn. Använd helskärm i stället.";
            }
            Wallpapers.Add(w);
        }
        Log.Info($"Levande bakgrund startad på {screens.Count} skärm(ar)");
        Changed?.Invoke();
        return null;
    }

    public static void StopWallpaper()
    {
        if (Wallpapers.Count == 0) return;
        foreach (var w in Wallpapers.ToList())
        {
            try { w.Close(); } catch (Exception) { }
        }
        Wallpapers.Clear();
        DesktopScreens.RefreshWallpaper();
        Changed?.Invoke();
    }

    /// <summary>Stänger allt (när programmet avslutas).</summary>
    public static void CloseAll()
    {
        foreach (var w in Fullscreen.ToList()) w.Close();
        Fullscreen.Clear();
        StopWallpaper();
    }
}
