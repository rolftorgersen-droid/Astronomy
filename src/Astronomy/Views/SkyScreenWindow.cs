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
    private readonly System.Diagnostics.Stopwatch _clockWatch = new();
    private DateTime _startUtc = DateTime.UtcNow;
    private double _rate = 1;
    private readonly List<System.Windows.Controls.Primitives.ToggleButton> _speedChips = [];
    private readonly ScreenInfo _screen;
    private readonly Border _infoCard = new();
    private readonly StackPanel _infoHost = new();
    private SkyFrame? _frame;
    private IReadOnlyList<BodyState> _bodies = [];
    private City _city = Cities.Default;
    private bool _deepExpanded;
    private DateTime _infoBuilt;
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
        FontFamily = (FontFamily)Application.Current.FindResource("UiFont");
        Foreground = (Brush)Application.Current.FindResource("TextBrush");
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -32000; Top = -32000; Width = 200; Height = 200; // flyttas till rätt skärm direkt
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        try { Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/Astronomy.ico")); } catch (Exception) { }

        _sky.ViewAz = az;
        _sky.ViewAlt = alt;
        _sky.Fov = fov;
        _sky.AlwaysNight = AppSettings.Current.ScreenAlwaysNight;
        _sky.Twinkle = !wallpaper && AppSettings.Current.ScreenTwinkle;
        // Helskärmen startar på tiden från Himlen nu och går sedan vidare av sig själv.
        if (!wallpaper && SkyScreens.AppClock?.Invoke() is { } start)
        {
            _startUtc = start.Utc;
            _rate = start.Rate;
        }
        _clockWatch.Start();
        // En stor skärm har plats för fler stjärnor: upp till en knapp magnitud till på en 4K-skärm.
        _sky.ExtraMagnitude = Math.Clamp(Math.Log2(screen.Bounds.Width / 1280.0) * 0.6, 0, 0.9);
        if (wallpaper) _sky.IsHitTestVisible = false;

        _clock.HorizontalAlignment = HorizontalAlignment.Left;
        _clock.VerticalAlignment = VerticalAlignment.Bottom;
        _clock.Margin = new Thickness(24, 0, 0, wallpaper ? 64 : 20);
        _clock.FontSize = 15;
        _clock.Foreground = new SolidColorBrush(Color.FromArgb(150, 200, 210, 235));
        _clock.IsHitTestVisible = false;

        _hint.Text = "Dra för att titta runt · rulla för att zooma · klicka på ett objekt · Esc eller F11 avslutar";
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
        if (!wallpaper)
        {
            grid.Children.Add(_hint);
            grid.Children.Add(BuildToolbar());
            BuildInfoCard();
            grid.Children.Add(_infoCard);
            _sky.SelectionChanged += sel => { if (sel is null) SetFollow(false); else if (_follow) CenterOnSelection(); BuildInfo(); };
            _sky.Panned += () => { if (_follow) SetFollow(false); };
        }
        Content = grid;

        // Bakgrunden ritas om var 20:e sekund (himlen vrider sig 0,08° på den tiden) för att spara ström.
        // Helskärmen uppdateras tio gånger i sekunden, så att tiden och tindrandet rör sig mjukt.
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = wallpaper ? TimeSpan.FromSeconds(20) : TimeSpan.FromMilliseconds(100) };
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
            if (!IsWallpaper && e.Key == Key.Escape && _sky.Selected is not null)
            {
                _sky.Selected = null; // första Esc stänger informationen
                e.Handled = true;
            }
            else if (!IsWallpaper && e.Key is Key.Escape or Key.F11)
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

    // ---------------------------------------------------------------- Verktygsrad

    private DateTime CurrentUtc()
    {
        try { return _startUtc.AddSeconds(_clockWatch.Elapsed.TotalSeconds * _rate); }
        catch (ArgumentOutOfRangeException) { return DateTime.UtcNow; }
    }

    private static readonly (string Name, double Rate)[] Speeds =
        [("Realtid", 1), ("1 min/s", 60), ("10 min/s", 600), ("1 h/s", 3600)];

    private static string SpeedName(double rate) =>
        Speeds.FirstOrDefault(s => s.Rate == rate).Name ?? $"×{rate.ToString("0", Sv)}";

    /// <summary>Byter hastighet utan att himlen hoppar: räknar från tiden som visas nu.</summary>
    private void SetRate(double rate, DateTime? from = null)
    {
        _startUtc = from ?? CurrentUtc();
        _rate = rate;
        _clockWatch.Restart();
        for (int i = 0; i < Speeds.Length; i++) _speedChips[i].IsChecked = Speeds[i].Rate == rate;
        Recompute();
        _sky.Focus();
    }

    private UIElement BuildToolbar()
    {
        var bar = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 24, 20),
        };
        var dark = new System.Windows.Controls.Primitives.ToggleButton
        {
            Content = "Stjärnor även på dagen", Style = (Style)Application.Current.FindResource("ChipToggle"),
            IsChecked = _sky.AlwaysNight, Margin = new Thickness(0, 0, 6, 0),
            ToolTip = "Av: himlen ljusnar och stjärnorna försvinner när solen går upp, som i verkligheten.",
        };
        dark.Click += (_, _) =>
        {
            _sky.AlwaysNight = dark.IsChecked == true;
            AppSettings.Current.ScreenAlwaysNight = _sky.AlwaysNight;
            AppSettings.Current.Save();
            _sky.Focus();
        };
        var magText = new TextBlock
        {
            Text = $"Stjärnor till mag {AppSettings.Current.StarMagLimit.ToString("0.0", Sv)}", Foreground = new SolidColorBrush(Color.FromRgb(200, 210, 235)),
            FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0),
        };
        var mag = new Slider
        {
            Minimum = 2, Maximum = 8, Value = AppSettings.Current.StarMagLimit, Width = 110, TickFrequency = 0.5, IsSnapToTickEnabled = true,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0), Focusable = false,
            ToolTip = "Lägre tal ger färre men tydligare stjärnor",
        };
        mag.ValueChanged += (_, e) =>
        {
            AppSettings.Current.StarMagLimit = e.NewValue;
            magText.Text = $"Stjärnor till mag {e.NewValue.ToString("0.0", Sv)}";
            _sky.InvalidateVisual();
            AppSettings.Current.Save();
        };
        bar.Children.Add(magText);
        bar.Children.Add(mag);
        bar.Children.Add(dark);
        var twinkle = new System.Windows.Controls.Primitives.ToggleButton
        {
            Content = "Tindrande stjärnor", Style = (Style)Application.Current.FindResource("ChipToggle"),
            IsChecked = _sky.Twinkle, Margin = new Thickness(0, 0, 18, 0),
            ToolTip = "Luftens turbulens får stjärnorna att fladdra – mest nära horisonten, där vi ser genom mest luft.",
        };
        twinkle.Click += (_, _) =>
        {
            _sky.Twinkle = twinkle.IsChecked == true;
            AppSettings.Current.ScreenTwinkle = _sky.Twinkle;
            AppSettings.Current.Save();
            _sky.Focus();
        };
        bar.Children.Add(twinkle);

        foreach (var (name, rate) in Speeds)
        {
            var chip = new System.Windows.Controls.Primitives.ToggleButton
            {
                Content = name, Style = (Style)Application.Current.FindResource("ChipToggle"),
                IsChecked = rate == _rate, Margin = new Thickness(0, 0, 4, 0),
                ToolTip = rate == 1 ? "Himlen vrider sig i verklig takt (ett varv per dygn)" : $"Tiden går {name}",
            };
            chip.Click += (_, _) => SetRate(rate);
            _speedChips.Add(chip);
            bar.Children.Add(chip);
        }
        var now = new Button
        {
            Content = "Nu", Style = (Style)Application.Current.FindResource("ToolButton"), Margin = new Thickness(4, 0, 18, 0),
            ToolTip = "Tillbaka till klockan i datorn",
        };
        now.Click += (_, _) => SetRate(1, DateTime.UtcNow);
        bar.Children.Add(now);
        var exit = new Button { Content = "Avsluta helskärm", Style = (Style)Application.Current.FindResource("ToolButton") };
        exit.Click += (_, _) => SkyScreens.CloseFullscreen();
        bar.Children.Add(exit);
        return bar;
    }

    // ---------------------------------------------------------------- Informationspanel

    private void BuildInfoCard()
    {
        _infoCard.HorizontalAlignment = HorizontalAlignment.Right;
        _infoCard.VerticalAlignment = VerticalAlignment.Stretch;
        _infoCard.Width = 400;
        _infoCard.Margin = new Thickness(0, 24, 24, 72);
        _infoCard.CornerRadius = new CornerRadius(12);
        _infoCard.BorderThickness = new Thickness(1);
        _infoCard.BorderBrush = (Brush)Application.Current.FindResource("BorderBrush");
        _infoCard.Background = new SolidColorBrush(Color.FromArgb(225, 20, 27, 49));
        _infoCard.Visibility = Visibility.Collapsed;
        _infoHost.Margin = new Thickness(18, 16, 18, 18);
        _infoCard.Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _infoHost };
    }

    private void BuildInfo()
    {
        _infoBuilt = DateTime.UtcNow;
        var sel = _sky.Selected;
        if (sel is null || _frame is null)
        {
            _infoCard.Visibility = Visibility.Collapsed;
            _sky.RightInset = 0;
            return;
        }

        ObjectInfo info;
        try
        {
            info = sel switch
            {
                { Star: { } st } => ObjectInfoBuilder.ForStar(st, _frame, _city),
                { Body: { } b } => ObjectInfoBuilder.ForBody(_bodies.First(x => ReferenceEquals(x.Info, b)), _frame, _city, _bodies),
                { Dso: { } d } => ObjectInfoBuilder.ForDso(d, _frame, _city),
                { Small: { } sb } => ObjectInfoBuilder.ForSmallBody(sb, _frame, _city),
                { Constellation: { } c } => ObjectInfoBuilder.ForConstellation(c, _frame, _city),
                _ => new ObjectInfo { Title = sel.Name },
            };
        }
        catch (Exception ex)
        {
            Log.Error("Informationen kunde inte tas fram", ex);
            info = new ObjectInfo { Title = sel.Name, Description = "Informationen kunde inte tas fram." };
        }

        var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        _followChip = new System.Windows.Controls.Primitives.ToggleButton
        {
            Content = "Följ hela tiden", Style = (Style)Application.Current.FindResource("ChipToggle"), IsChecked = _follow,
            Margin = new Thickness(0, 0, 6, 6),
            ToolTip = "Håll objektet i mitten medan himlen vrider sig. Dra i himlen för att släppa.",
        };
        _followChip.Click += (_, _) => { SetFollow(_followChip.IsChecked == true); _sky.Focus(); };
        buttons.Children.Add(_followChip);
        var center = new Button { Content = "Centrera en gång", Style = (Style)Application.Current.FindResource("ToolButton"), Margin = new Thickness(0, 0, 6, 6) };
        center.Click += (_, _) => { CenterOnSelection(); _sky.Focus(); };
        buttons.Children.Add(center);
        if (Journey.Create(sel, _bodies, info) is { } trip)
        {
            var fly = new Button { Content = "Flyg dit", Style = (Style)Application.Current.FindResource("PrimaryButton"), Margin = new Thickness(0, 0, 6, 6) };
            fly.Click += (_, _) => FlyWindow.Open(trip, _bodies, this);
            buttons.Children.Add(fly);
        }
        var close = new Button { Content = "Stäng (Esc)", Style = (Style)Application.Current.FindResource("GhostButton"), Margin = new Thickness(0, 0, 0, 6) };
        close.Click += (_, _) => { _sky.Selected = null; _sky.Focus(); };
        buttons.Children.Add(close);

        // Rullningsläget behålls när panelen byggs om för samma objekt.
        var scroll = (ScrollViewer)_infoCard.Child;
        double offset = Equals(_shownSelection, sel) ? scroll.VerticalOffset : 0;
        InfoRenderer.Render(_infoHost, info, _deepExpanded, v => _deepExpanded = v, buttons);
        _shownSelection = sel;
        _infoCard.Visibility = Visibility.Visible;
        // Mitten av himlen är mitten av den fria ytan bredvid panelen – där hamnar det objekt man följer.
        _sky.RightInset = _infoCard.Width + _infoCard.Margin.Right;
        scroll.UpdateLayout();
        scroll.ScrollToVerticalOffset(offset);
    }

    private SkySelection? _shownSelection;
    private bool _follow;
    private System.Windows.Controls.Primitives.ToggleButton? _followChip;

    /// <summary>Vänder blicken mot det valda objektet (varje uppdatering när Följ är på).</summary>
    private void CenterOnSelection()
    {
        if (_sky.Selected is { } sel && _frame is not null && Topocentric.HorizonOf(sel, _frame, _bodies) is { } h)
            _sky.LookAt(SkyFrame.Refract(h));
    }

    private void SetFollow(bool on)
    {
        _follow = on && _sky.Selected is not null;
        if (_followChip is not null) _followChip.IsChecked = _follow;
        if (_follow) CenterOnSelection();
    }

    private void Recompute()
    {
        try
        {
            var city = Cities.Find(AppSettings.Current.City);
            var utc = IsWallpaper ? DateTime.UtcNow : CurrentUtc();
            _sky.TwinkleTime = _clockWatch.Elapsed.TotalSeconds;
            var frame = new SkyFrame(utc, city.Lat, city.Lon);
            var bodies = SolarSystem.Compute(frame.T);
            _city = city; _frame = frame; _bodies = bodies;
            if (_follow) CenterOnSelection();
            _sky.Update(frame, bodies);
            string speed = _rate == 1 ? "" : " · " + SpeedName(_rate);
            _clock.Text = IsWallpaper
                ? $"{city.Name} · {frame.Local.ToString("dddd d MMMM HH:mm", Sv)}"
                : $"{city.Name} · {frame.Local.ToString("dddd d MMMM yyyy HH:mm:ss", Sv)}{speed}";
            // Läget (höjd, riktning …) ändras med tiden – panelen byggs om var 15:e sekund.
            if (!IsWallpaper && _sky.Selected is not null && (DateTime.UtcNow - _infoBuilt).TotalSeconds >= 15) BuildInfo();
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

    /// <summary>Tiden och tidens hastighet på Himlen nu; helskärmen startar där (null = klockan).</summary>
    public static Func<(DateTime Utc, double Rate)>? AppClock { get; set; }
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
