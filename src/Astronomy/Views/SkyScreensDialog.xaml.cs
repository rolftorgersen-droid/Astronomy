using System.Windows;
using System.Windows.Controls.Primitives;
using Astronomy.Services;

namespace Astronomy.Views;

/// <summary>Val av helskärm eller levande skrivbordsbakgrund, och på vilka skärmar.</summary>
public partial class SkyScreensDialog : Window
{
    private readonly List<(ToggleButton Button, ScreenInfo Screen)> _screens = [];
    private readonly double _az, _alt, _fov;

    public SkyScreensDialog(double az, double alt, double fov, bool wallpaper)
    {
        InitializeComponent();
        _az = az; _alt = alt; _fov = fov;

        var owner = Application.Current.MainWindow;
        var current = DesktopScreens.ScreenOf(owner is null ? IntPtr.Zero : new System.Windows.Interop.WindowInteropHelper(owner).Handle);
        var all = DesktopScreens.All();
        foreach (var s in all)
        {
            var b = new ToggleButton
            {
                Content = s.Label,
                Style = (Style)FindResource("ChipToggle"),
                IsChecked = all.Count == 1 || wallpaper || s.Handle == current.Handle,
            };
            b.Click += (_, _) => UpdateState();
            ScreenPanel.Children.Add(b);
            _screens.Add((b, s));
        }
        if (all.Count < 2) ViewPanorama.IsEnabled = false;

        if (wallpaper) ModeWall.IsChecked = true;
        AlwaysNightToggle.IsChecked = AppSettings.Current.ScreenAlwaysNight;
        UpdateState();
        SkyScreens.Changed += UpdateState;
        Closed += (_, _) => SkyScreens.Changed -= UpdateState;
    }

    private void Option_Changed(object sender, RoutedEventArgs e)
    {
        UpdateState();
    }

    private void UpdateState()
    {
        if (ModeText is null || StartButton is null || StopButton is null) return;
        bool wall = ModeWall.IsChecked == true;
        ModeText.Text = wall
            ? "Himlen läggs bakom ikonerna på skrivbordet och uppdateras av sig själv. Den finns kvar så länge Astronomy är igång – minimera programmet, så lever himlen vidare där bakom."
            : "Himlen fyller skärmen och går att dra i, zooma och klicka på. Esc eller F11 tar dig tillbaka.";
        StartButton.Content = wall ? (SkyScreens.WallpaperActive ? "Byt bakgrund" : "Starta bakgrunden") : "Visa i helskärm";
        StartButton.IsEnabled = _screens.Any(s => s.Button.IsChecked == true);
        StopButton.Visibility = SkyScreens.WallpaperActive ? Visibility.Visible : Visibility.Collapsed;
    }

    private ScreenView View => ViewPanorama.IsChecked == true ? ScreenView.Panorama : ViewZenith.IsChecked == true ? ScreenView.Zenith : ScreenView.SameAsApp;

    private void Start_Click(object sender, RoutedEventArgs e)
    {
        AppSettings.Current.ScreenAlwaysNight = AlwaysNightToggle.IsChecked == true;
        AppSettings.Current.Save();
        var chosen = _screens.Where(s => s.Button.IsChecked == true).Select(s => s.Screen).ToList();
        if (chosen.Count == 0) return;
        if (ModeWall.IsChecked == true)
        {
            var error = SkyScreens.StartWallpaper(chosen, View, _az, _alt, _fov);
            if (error is not null)
            {
                ErrorText.Text = error;
                ErrorText.Visibility = Visibility.Visible;
                return;
            }
            Close();
        }
        else
        {
            Close();
            SkyScreens.ShowFullscreen(chosen, View, _az, _alt, _fov);
        }
    }

    private void Stop_Click(object sender, RoutedEventArgs e) => SkyScreens.StopWallpaper();
}
