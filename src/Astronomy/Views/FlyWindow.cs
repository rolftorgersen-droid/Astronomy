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
using Astronomy.Services;

namespace Astronomy.Views;

/// <summary>
/// Flyg dit: en resa i helskärm från jorden till en stjärna, nebulosa, galax eller planet – på några sekunder,
/// med en panel som visar hur lång tid resan skulle ta på riktigt.
/// </summary>
public sealed class FlyWindow : Window
{
    private static readonly CultureInfo Sv = new("sv-SE");

    private readonly JourneyTarget _target;
    private readonly ScreenInfo _screen;
    private readonly FlyCanvas _fly = new();
    private readonly TextBlock _liveDist = new(), _liveSpeed = new(), _liveLight = new();
    private readonly StackPanel _arrival = new() { Visibility = Visibility.Collapsed };
    private readonly Button _again = new(), _home = new();
    private readonly TextBlock _orbitHint = new()
    {
        Text = "Dra med musen för att flyga runt · rulla för att komma närmare",
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 26),
        Padding = new Thickness(14, 6, 14, 6), FontSize = 14, IsHitTestVisible = false, Opacity = 0,
        Foreground = new SolidColorBrush(Color.FromRgb(220, 228, 245)), Background = new SolidColorBrush(Color.FromArgb(150, 10, 16, 32)),
    };

    public static void Open(JourneyTarget target, IReadOnlyList<BodyState> bodies, Window? from)
    {
        var screen = DesktopScreens.ScreenOf(from is null ? IntPtr.Zero : new WindowInteropHelper(from).Handle);
        var w = new FlyWindow(target, bodies, screen);
        if (from is not null && from.IsVisible) w.Owner = from;
        w.Show();
    }

    private FlyWindow(JourneyTarget target, IReadOnlyList<BodyState> bodies, ScreenInfo screen)
    {
        _target = target;
        _screen = screen;
        Title = $"Resa till {target.Name}";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Background = Brushes.Black;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -32000; Top = -32000; Width = 200; Height = 200;
        FontFamily = (FontFamily)Application.Current.FindResource("UiFont");
        Foreground = (Brush)Application.Current.FindResource("TextBrush");
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

        _fly.Setup(target, bodies);
        _fly.Frame += UpdateLive;
        _fly.Finished += OnFinished;

        var grid = new Grid();
        grid.Children.Add(_fly);
        grid.Children.Add(BuildPanel());
        grid.Children.Add(BuildButtons());
        grid.Children.Add(BuildHint());
        grid.Children.Add(_orbitHint);
        Content = grid;

        SourceInitialized += (_, _) => DesktopScreens.Place(new WindowInteropHelper(this).Handle, _screen.Bounds);
        Loaded += (_, _) =>
        {
            Activate();
            UpdateLive();
            // En kort paus på jorden innan avfärden.
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.8) };
            t.Tick += (_, _) => { t.Stop(); _fly.Start(+1); UpdateButtons(); };
            t.Start();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        };
    }

    // ---------------------------------------------------------------- Panelen

    private static Style Res(string key) => (Style)Application.Current.FindResource(key);

    private UIElement BuildPanel()
    {
        var host = new StackPanel { Margin = new Thickness(20, 18, 20, 20) };
        host.Children.Add(new TextBlock { Text = $"Resa till {_target.Name}", FontSize = 22, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        host.Children.Add(new TextBlock
        {
            Text = (_target.Star is not null ? char.ToUpper(Journey.StarType(_target.Temperature, _target.RadiusSolar)[0]) + Journey.StarType(_target.Temperature, _target.RadiusSolar)[1..] + " · " : "")
                   + $"Avstånd från jorden: {Journey.Distance(_target.DistanceLy)}", Style = Res("Muted"), Margin = new Thickness(0, 4, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        });

        // Det som ändras under resan
        var live = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(120, 34, 211, 238)), CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 14, 12), Margin = new Thickness(0, 14, 0, 0),
        };
        var liveStack = new StackPanel();
        _liveDist.FontSize = 15; _liveDist.FontWeight = FontWeights.SemiBold; _liveDist.TextWrapping = TextWrapping.Wrap;
        _liveSpeed.FontSize = 13; _liveSpeed.TextWrapping = TextWrapping.Wrap; _liveSpeed.Margin = new Thickness(0, 4, 0, 0);
        _liveLight.FontSize = 13; _liveLight.TextWrapping = TextWrapping.Wrap; _liveLight.Margin = new Thickness(0, 4, 0, 0);
        liveStack.Children.Add(_liveDist);
        liveStack.Children.Add(_liveSpeed);
        liveStack.Children.Add(_liveLight);
        live.Child = liveStack;
        host.Children.Add(live);

        host.Children.Add(new TextBlock { Text = "SÅ LÅNG TID TAR RESAN PÅ RIKTIGT", Style = Res("Label"), Margin = new Thickness(0, 18, 0, 6) });
        host.Children.Add(InfoRenderer.Table(Journey.TravelTimes(_target)));
        host.Children.Add(new TextBlock
        {
            Text = Journey.LightFact(_target), TextWrapping = TextWrapping.Wrap, FontSize = 13, LineHeight = 19, Margin = new Thickness(0, 12, 0, 0),
        });
        if (_target.Interstellar)
        {
            host.Children.Add(new TextBlock { Text = "OM VI KUNDE FÄRDAS NÄSTAN SOM LJUSET", Style = Res("Label"), Margin = new Thickness(0, 18, 0, 6) });
            InfoRenderer.AddRichText(host, Journey.Relativity(_target));
        }

        // Visas när vi är framme
        _arrival.Children.Add(new TextBlock { Text = "FRAMME", Style = Res("Label"), Margin = new Thickness(0, 18, 0, 6) });
        var size = Journey.SizeComparison(_target);
        if (size.Length > 0)
            _arrival.Children.Add(new TextBlock { Text = size, TextWrapping = TextWrapping.Wrap, FontSize = 14, LineHeight = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) });
        if (_target.Description.Length > 0)
            _arrival.Children.Add(new TextBlock { Text = _target.Description, TextWrapping = TextWrapping.Wrap, FontSize = 13, LineHeight = 19 });
        if (_target.Body is { } photoBody && PlanetPhotos.For(photoBody.Info.Id) is { } planetPhoto)
            _arrival.Children.Add(new TextBlock
            {
                Text = $"Foto: {planetPhoto.Credit}. Fritt att använda.",
                TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Opacity = 0.7, Margin = new Thickness(0, 8, 0, 0),
            });
        if (_target.Dso is { } dsoTarget && Astronomy.Controls.DsoPhotos.For(dsoTarget.M) is { } photoInfo)
            _arrival.Children.Add(new TextBlock
            {
                Text = $"Bild: {photoInfo.Credit} ({photoInfo.Source}, CC BY 4.0).",
                TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Opacity = 0.7, Margin = new Thickness(0, 8, 0, 0),
            });
        if (_target.Facts.Count > 0)
        {
            var t = InfoRenderer.Table(_target.Facts);
            t.Margin = new Thickness(0, 10, 0, 0);
            _arrival.Children.Add(t);
        }
        if (_target.ExoPlanets.Count > 0)
        {
            _arrival.Children.Add(new TextBlock { Text = "PLANETERNA", Style = Res("Label"), Margin = new Thickness(0, 16, 0, 6) });
            var sb = new System.Text.StringBuilder();
            foreach (var p in _target.ExoPlanets)
            {
                sb.Append($"{p.Name} – {p.Kind}\n");
                sb.Append($"· {p.A.ToString("0.000", Sv)} AE från stjärnan");
                if (!double.IsNaN(p.PeriodDays)) sb.Append($" · ett varv på {(p.PeriodDays < 2 ? (p.PeriodDays * 24).ToString("0", Sv) + " timmar" : p.PeriodDays.ToString("0.#", Sv) + " dygn")}");
                if (!double.IsNaN(p.Teq)) sb.Append($" · ≈ {(p.Teq - 273).ToString("0", Sv)} °C");
                if (p.InHabitableZone) sb.Append(" · i den beboeliga zonen");
                sb.Append($" · upptäckt {p.Year} ({p.Method})\n\n");
            }
            sb.Append("Banorna visas lutade så att de syns. Från jorden ser vi många av dessa system nästan från kanten – därför passerar planeterna framför stjärnan, och det är så de upptäcktes (transitmetoden). Det gröna bandet är den beboeliga zonen, där flytande vatten är möjligt. Planeterna är förstorade; en sekund motsvarar ett dygn.");
            InfoRenderer.AddRichText(_arrival, sb.ToString());
        }
        if (_target.Body is { } pb && Moons.Describe(pb.Info.Id, pb.Info.Name) is { Length: > 0 } moonText)
        {
            _arrival.Children.Add(new TextBlock { Text = "MÅNARNA", Style = Res("Label"), Margin = new Thickness(0, 16, 0, 6) });
            InfoRenderer.AddRichText(_arrival, moonText);
        }
        _arrival.Children.Add(new TextBlock
        {
            Text = "Resan i programmet går mycket fortare än ljuset – men vägen, avstånden och hur stjärnorna flyttar sig och ljusnar är på riktigt.",
            Style = Res("Muted"), TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 12, 0, 0),
        });
        host.Children.Add(_arrival);

        return new Border
        {
            Width = 430, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(24, 24, 0, 24), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1),
            BorderBrush = (Brush)Application.Current.FindResource("BorderBrush"),
            Background = new SolidColorBrush(Color.FromArgb(215, 20, 27, 49)),
            Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = host },
        };
    }

    private UIElement BuildButtons()
    {
        var bar = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 24, 22),
        };
        _again.Style = Res("ToolButton"); _again.Margin = new Thickness(0, 0, 6, 0);
        _again.Click += (_, _) => { _fly.Start(+1); UpdateButtons(); };
        _home.Style = Res("ToolButton"); _home.Margin = new Thickness(0, 0, 6, 0); _home.Content = "Flyg hem till jorden";
        _home.Click += (_, _) => { _arrival.Visibility = Visibility.Collapsed; _fly.Start(-1); UpdateButtons(); };
        var close = new Button { Content = "Stäng (Esc)", Style = Res("PrimaryButton") };
        close.Click += (_, _) => Close();
        bar.Children.Add(_again);
        bar.Children.Add(_home);
        bar.Children.Add(close);
        UpdateButtons();
        return bar;
    }

    private UIElement BuildHint()
    {
        var hint = new TextBlock
        {
            Text = _target.Interstellar ? "Stjärnorna ligger på sina verkliga avstånd – se hur de närmaste sveper förbi" : "Resan går genom solsystemet",
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 24, 0, 0),
            Padding = new Thickness(14, 6, 14, 6), FontSize = 14, IsHitTestVisible = false,
            Foreground = new SolidColorBrush(Color.FromRgb(220, 228, 245)), Background = new SolidColorBrush(Color.FromArgb(150, 10, 16, 32)),
        };
        hint.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromSeconds(1.5)) { BeginTime = TimeSpan.FromSeconds(6) });
        return hint;
    }

    private void UpdateButtons()
    {
        bool atHome = _fly.Progress <= 0, arrived = _fly.Progress >= 1;
        _again.Content = atHome ? $"Flyg till {_target.Name}" : "Flyg vidare";
        _again.Visibility = !_fly.Moving && !arrived ? Visibility.Visible : Visibility.Collapsed;
        _home.Visibility = !_fly.Moving && !atHome ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnFinished(bool arrived)
    {
        if (arrived)
        {
            _arrival.Visibility = Visibility.Visible;
            // Galaxer och nebulosor visas som de ser ut härifrån (riktig bild) – där går det bara att zooma.
            _orbitHint.Text = _target.Dso is not null || (_target.Body is { } hb && PlanetPhotos.For(hb.Info.Id) is not null)
                ? "Rulla med musen för att komma närmare eller längre bort"
                : "Dra med musen för att flyga runt · rulla för att komma närmare";
            var show = new DoubleAnimationUsingKeyFrames();
            show.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.4))));
            show.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(6))));
            show.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(7.5))));
            _orbitHint.BeginAnimation(OpacityProperty, show);
        }
        UpdateButtons();
    }

    private void UpdateLive()
    {
        double from = _fly.FromEarthLy, left = _fly.RemainingLy;
        _liveDist.Text = _fly.Progress >= 1
            ? $"Framme vid {_target.Name}!"
            : _fly.Progress <= 0 && !_fly.Moving ? $"På jorden – {Journey.Distance(_target.DistanceLy)} kvar" : $"Kvar: {Journey.Distance(left)}";
        _liveSpeed.Text = _fly.Moving ? "Fart: " + SpeedText(_fly.SpeedC) : "Fart: stilla";
        double lightSeconds = from * Journey.KmPerLy / 299_792.458;
        _liveLight.Text = from <= 0
            ? "Ljuset själv skulle behöva " + Journey.Duration(_target.DistanceKm / 299_792.458) + " för hela resan."
            : $"Avverkat {Journey.Distance(from)} – ljuset hade behövt {Journey.Duration(lightSeconds)} för den sträckan.";
    }

    private static string SpeedText(double c) => c switch
    {
        < 1e-3 => $"{(c * 299_792.458).ToString("N0", Sv)} km/s",
        < 1 => $"{(c * 100).ToString("0", Sv)} % av ljusets hastighet",
        < 1000 => $"{c.ToString("N0", Sv)} gånger ljusets hastighet",
        < 1e6 => $"{(c / 1000).ToString("N0", Sv)} tusen gånger ljusets hastighet",
        < 1e9 => $"{(c / 1e6).ToString("0.#", Sv)} miljoner gånger ljusets hastighet",
        _ => $"{(c / 1e9).ToString("0.#", Sv)} miljarder gånger ljusets hastighet",
    };
}
