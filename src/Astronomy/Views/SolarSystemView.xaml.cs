using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Astronomy.Astro;
using Astronomy.Infrastructure;

namespace Astronomy.Views;

/// <summary>Solsystemet i 3D: planeternas verkliga lägen, banor och fysik.</summary>
public partial class SolarSystemView : UserControl
{
    private static readonly CultureInfo Sv = new("sv-SE");

    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    private DateTime _simUtc = DateTime.UtcNow;
    private bool _live = true, _playing;
    private double _daysPerSecond = 7;
    private DateTime _lastTick = DateTime.UtcNow, _lastInfo = DateTime.MinValue;
    private bool _deepExpanded;

    public SolarSystemView()
    {
        InitializeComponent();
        foreach (var (text, d) in new (string, double)[]
                 {
                     ("1 dygn / sekund", 1), ("1 vecka / sekund", 7), ("1 månad / sekund", 30.44), ("1 år / sekund", 365.25),
                     ("10 år / sekund", 3652.5), ("Baklänges 1 månad/s", -30.44),
                 })
            SpeedBox.Items.Add(new ComboBoxItem { Content = text, Tag = d });
        SpeedBox.SelectedIndex = 2;

        foreach (var b in SolarSystem.Planets.Prepend(SolarSystem.Sun).Append(SolarSystem.Moon))
        {
            var btn = new Button { Content = b.Name, Style = (Style)FindResource("ToolButton"), Margin = new Thickness(0, 0, 6, 6) };
            var body = b;
            btn.Click += (_, _) => Scene.FocusOn(body);
            Jump.Children.Add(btn);
        }

        Scene.SelectionChanged += _ => { _lastInfo = DateTime.MinValue; BuildInfo(); };
        _timer.Tick += (_, _) => Tick();
        Loaded += (_, _) => { _lastTick = DateTime.UtcNow; _timer.Start(); Recompute(true); };
        Unloaded += (_, _) => _timer.Stop();
        Recompute(true);
    }

    private double T => new SkyFrame(_simUtc, 0, 0).T;

    private void Tick()
    {
        var now = DateTime.UtcNow;
        var dt = (now - _lastTick).TotalSeconds;
        _lastTick = now;
        if (_live)
        {
            if ((now - _lastInfo).TotalSeconds < 5) return;
            _simUtc = now;
        }
        else if (_playing)
        {
            try { _simUtc = _simUtc.AddDays(dt * _daysPerSecond); }
            catch (ArgumentOutOfRangeException) { SetPlaying(false); }
            if (_simUtc.Year is < 1700 or > 2300) { SetPlaying(false); _simUtc = _simUtc.Year < 1700 ? new DateTime(1700, 1, 1, 0, 0, 0, DateTimeKind.Utc) : new DateTime(2300, 1, 1, 0, 0, 0, DateTimeKind.Utc); }
        }
        else return;
        Recompute(false);
    }

    private void Recompute(bool force)
    {
        try
        {
            Scene.Update(T);
            var local = TimeZoneInfo.ConvertTimeFromUtc(_simUtc, TimeZoneInfo.Local);
            var text = local.ToString(_playing ? "d MMMM yyyy" : "dddd d MMMM yyyy  HH:mm", Sv);
            DateText.Text = char.ToUpper(text[0], Sv) + text[1..];
            LiveBadge.Visibility = _live ? Visibility.Visible : Visibility.Collapsed;
            if (force || (DateTime.UtcNow - _lastInfo).TotalSeconds >= 0.5) BuildInfo();
        }
        catch (Exception ex)
        {
            Log.Error("Solsystemet kunde inte beräknas", ex);
        }
    }

    private void BuildInfo()
    {
        _lastInfo = DateTime.UtcNow;
        var sel = Scene.Selected;
        if (sel is null)
        {
            InfoHost.Children.Clear();
            InfoHost.Children.Add(new TextBlock { Text = "Välj en planet", Style = (Style)FindResource("H2"), FontSize = 17 });
            InfoHost.Children.Add(new TextBlock
            {
                Style = (Style)FindResource("Muted"), FontSize = 13, Margin = new Thickness(0, 8, 0, 0),
                Text = "Klicka på en planet (eller välj den ovanför) för att flyga dit och se banan, farten och fysiken bakom.\n\n" +
                       "Tryck Spela och se planeterna gå runt solen – de inre snabbt, de yttre långsamt, precis som Keplers lagar säger.\n\n" +
                       "Pröva Verklig skala: då förstår man varför rymden kallas rymd.",
            });
            return;
        }
        try
        {
            var info = ObjectInfoBuilder.ForOrbitView(sel, T, Scene.PositionOf(sel), Scene.PositionOf(SolarSystem.Earth));
            InfoRenderer.Render(InfoHost, info, _deepExpanded, v => _deepExpanded = v);
        }
        catch (Exception ex)
        {
            Log.Error("Planetinformationen kunde inte tas fram", ex);
        }
    }

    // ------------------------------------------------------------ knappar

    private void Step_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } || !double.TryParse(tag, NumberStyles.Float, CultureInfo.InvariantCulture, out var days)) return;
        if (_live) _simUtc = DateTime.UtcNow;
        _live = false;
        try { _simUtc = _simUtc.AddDays(days); } catch (ArgumentOutOfRangeException) { }
        Recompute(true);
    }

    private void Now_Click(object sender, RoutedEventArgs e)
    {
        _live = true;
        SetPlaying(false);
        _simUtc = DateTime.UtcNow;
        Recompute(true);
    }

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        if (_live) { _simUtc = DateTime.UtcNow; _live = false; }
        SetPlaying(!_playing);
        Recompute(true);
    }

    private void SetPlaying(bool on)
    {
        _playing = on;
        PlayIcon.Text = on ? "" : "";
        PlayText.Text = on ? "Paus" : "Spela";
        _lastTick = DateTime.UtcNow;
    }

    private void SpeedBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SpeedBox.SelectedItem is ComboBoxItem { Tag: double d }) _daysPerSecond = d;
    }

    private void Chip_Click(object sender, RoutedEventArgs e)
    {
        Scene.ShowOrbits = ChipOrbits.IsChecked == true;
        Scene.ShowNames = ChipNames.IsChecked == true;
        Scene.ShowBelt = ChipBelt.IsChecked == true;
        Scene.ShowEarthLine = ChipLine.IsChecked == true;
        if (sender == ChipReal)
        {
            Scene.RealScale = ChipReal.IsChecked == true;
            if (Scene.Selected is { } b) Scene.FocusOn(b); else Scene.Overview(inner: false);
        }
        Scene.InvalidateVisual();
    }

    private void All_Click(object sender, RoutedEventArgs e) => Scene.Overview(inner: false);
    private void Inner_Click(object sender, RoutedEventArgs e) => Scene.Overview(inner: true);
}
