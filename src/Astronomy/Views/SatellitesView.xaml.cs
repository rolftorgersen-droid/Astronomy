using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Astronomy.Astro;
using Astronomy.Infrastructure;
using Astronomy.Services;

namespace Astronomy.Views;

/// <summary>ISS och Tiangong: var de är just nu, markspår, och när de syns från din stad.</summary>
public partial class SatellitesView : UserControl
{
    private static readonly CultureInfo Sv = new("sv-SE");
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _ready, _deepExpanded;
    private int _passId;

    public SatellitesView()
    {
        InitializeComponent();
        StationBox.Items.Add("ISS");
        StationBox.Items.Add("Tiangong");
        StationBox.SelectedIndex = 0;
        _timer.Tick += (_, _) => UpdateNow();
        SatelliteService.Instance.Updated += () => Dispatcher.BeginInvoke(() => { UpdateAll(); });
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) { _timer.Start(); _ = SatelliteService.Instance.EnsureLoadedAsync(); UpdateAll(); }
            else _timer.Stop();
        };
        _ready = true;
    }

    private Sgp4? Selected => StationBox.SelectedIndex == 1 ? SatelliteService.Instance.Tiangong : SatelliteService.Instance.Iss;
    private City City => Cities.Find(AppSettings.Current.City);

    private void StationBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) UpdateAll();
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => _ = SatelliteService.Instance.EnsureLoadedAsync(forceDownload: true);

    private void UpdateAll()
    {
        var svc = SatelliteService.Instance;
        StatusText.Text = svc.Status;
        Map.Stations = new[] { svc.Iss, svc.Tiangong }.Where(s => s is not null).Cast<Sgp4>().ToList();
        Map.City = City;
        UpdateNow();
        ComputePasses();
    }

    private void UpdateNow()
    {
        Map.Utc = DateTime.UtcNow;
        Map.InvalidateVisual();
        var sat = Selected;
        NowHost.Children.Clear();
        if (sat is null)
        {
            NowHost.Children.Add(new TextBlock
            {
                Text = SatelliteService.Instance.Loading ? "Hämtar satellitdata …" : "Ingen satellitdata ännu. Programmet behöver internet första gången för att hämta banelementen från CelesTrak.",
                Style = (Style)FindResource("Muted"), FontSize = 13,
            });
            return;
        }
        var city = City;
        var look = SatelliteService.Look(sat, DateTime.UtcNow, city.Lat, city.Lon);
        if (look is null) return;
        var rows = new List<(string, string)>
        {
            ("Just nu över", $"{Math.Abs(look.SubLatDeg).ToString("0.0", Sv)}° {(look.SubLatDeg >= 0 ? "N" : "S")}, {Math.Abs(look.SubLonDeg).ToString("0.0", Sv)}° {(look.SubLonDeg >= 0 ? "O" : "V")}"),
            ("Höjd över jorden", $"{look.HeightKm.ToString("N0", Sv)} km"),
            ("Fart", $"{look.SpeedKmS.ToString("0.00", Sv)} km/s – ett varv på {sat.Tle.PeriodMinutes.ToString("0.0", Sv)} minuter"),
            ($"Från {city.Name}", look.AltDeg > 0 ? $"över horisonten! {look.AltDeg.ToString("0", Sv)}° högt i {AstroMath.CompassName(look.AzDeg)}" + (look.Sunlit ? "" : " (i jordens skugga)") : $"under horisonten ({look.RangeKm.ToString("N0", Sv)} km bort)"),
        };
        var grid = InfoRenderer.Table(rows);
        NowHost.Children.Add(grid);

        if ((DateTime.UtcNow - _lastInfo).TotalSeconds > 10)
        {
            _lastInfo = DateTime.UtcNow;
            var info = ObjectInfoBuilder.ForSatellite(look, city);
            info.Rows.Clear();
            InfoRenderer.Render(InfoHost, info, _deepExpanded, v => _deepExpanded = v);
        }
    }

    private DateTime _lastInfo = DateTime.MinValue;

    private async void ComputePasses()
    {
        var sat = Selected;
        var city = City;
        int id = ++_passId;
        PassList.Children.Clear();
        _lastInfo = DateTime.MinValue; // bygg om informationen för vald station
        PassesTitle.Text = $"ÖVERFLYGNINGAR ÖVER {city.Name.ToUpper(Sv)} – 10 DYGN";
        if (sat is null) return;
        PassList.Children.Add(new TextBlock { Text = "Räknar …", Style = (Style)FindResource("Muted"), Margin = new Thickness(6) });
        try
        {
            var passes = await Task.Run(() => SatelliteService.Passes(sat, DateTime.UtcNow.AddMinutes(-10), 10, city));
            if (id != _passId) return;
            PassList.Children.Clear();
            if (passes.Count == 0)
            {
                PassList.Children.Add(new TextBlock { Text = "Inga överflygningar högre än 10° de närmaste tio dygnen.", Style = (Style)FindResource("Muted"), Margin = new Thickness(6), TextWrapping = TextWrapping.Wrap });
                return;
            }
            PassList.Children.Add(new TextBlock
            {
                Text = "Gröna syns med blotta ögat: mörk himmel och satelliten belyst av solen.",
                Style = (Style)FindResource("Muted"), FontSize = 11.5, Margin = new Thickness(6, 2, 6, 8), TextWrapping = TextWrapping.Wrap,
            });
            foreach (var p in passes) PassList.Children.Add(PassRow(p));
        }
        catch (Exception ex)
        {
            Log.Error("Överflygningar kunde inte räknas", ex);
        }
    }

    private Border PassRow(SatPass p)
    {
        var start = p.StartUtc.ToLocalTime();
        var row = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 6, 8, 6), Cursor = Cursors.Hand, Background = Brushes.Transparent };
        var sp = new StackPanel();
        var head = new DockPanel();
        var badge = new Border
        {
            CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            Background = (Brush)FindResource(p.Visible ? "GoodBrush" : "Surface2Brush"),
            Child = new TextBlock { Text = p.Visible ? "syns" : "syns inte", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = p.Visible ? Brushes.Black : (Brush)FindResource("MutedBrush") },
        };
        DockPanel.SetDock(badge, Dock.Right);
        head.Children.Add(badge);
        head.Children.Add(new TextBlock { Text = $"{start.ToString("ddd d MMM", Sv)}  {start:HH:mm}–{p.EndUtc.ToLocalTime():HH:mm}", FontWeight = FontWeights.SemiBold, FontSize = 13.5 });
        sp.Children.Add(head);
        string detail = $"Från {AstroMath.CompassName(p.StartAz)} till {AstroMath.CompassName(p.EndAz)}, högst {p.MaxAlt.ToString("0", Sv)}° kl. {p.MaxUtc.ToLocalTime():HH:mm}";
        if (p.Visible) detail += $" · magnitud {p.BestMagnitude.ToString("0.0", Sv)}";
        else detail += " · i dagsljus eller jordens skugga";
        sp.Children.Add(new TextBlock { Text = detail, Style = (Style)FindResource("Muted"), FontSize = 12, TextWrapping = TextWrapping.Wrap });
        row.Child = sp;
        var hover = (Brush)FindResource("HoverBrush");
        row.MouseEnter += (_, _) => row.Background = hover;
        row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
        row.ToolTip = "Klicka för att se överflygningen på himlen";
        row.MouseLeftButtonUp += (_, _) => MainWindow.Instance.ShowSkyAt(p.VisibleFromUtc ?? p.MaxUtc, new SkySelection(Sat: p.Sat));
        return row;
    }
}
