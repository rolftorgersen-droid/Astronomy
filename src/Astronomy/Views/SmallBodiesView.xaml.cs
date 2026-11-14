using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Astronomy.Astro;
using Astronomy.Services;

namespace Astronomy.Views;

/// <summary>Kometer som syns just nu och solsystemets dvärgplaneter och kända asteroider.</summary>
public partial class SmallBodiesView : UserControl
{
    private static readonly CultureInfo Sv = new("sv-SE");
    private SmallBody? _selected;
    private bool _deep;

    public SmallBodiesView()
    {
        InitializeComponent();
        SmallBodyService.Instance.Updated += () => Dispatcher.BeginInvoke(Build);
        Loaded += (_, _) => { _ = SmallBodyService.Instance.EnsureLoadedAsync(); Build(); };
        IsVisibleChanged += (_, _) => { if (IsVisible) Build(); };
    }

    private static City CityNow => Cities.Find(AppSettings.Current.City);

    private void Refresh_Click(object sender, RoutedEventArgs e) => _ = SmallBodyService.Instance.EnsureLoadedAsync(force: true);

    private void Build()
    {
        var svc = SmallBodyService.Instance;
        StatusText.Text = svc.Status;
        ListHost.Children.Clear();
        var city = CityNow;
        var f = new SkyFrame(DateTime.UtcNow, city.Lat, city.Lon);

        var comets = svc.Comets.Select(c => c.State(f)).Where(s => !double.IsNaN(s.Magnitude) && s.Magnitude < 15)
            .OrderBy(s => s.Magnitude).Take(40).ToList();
        AddHeading("KOMETER JUST NU", comets.Count == 0
            ? (svc.Loading ? "Hämtar …" : "Inga kometer är ljusare än magnitud 15 just nu.")
            : "Ljusast först. Kometers ljusstyrka är svår att förutsäga – de kan blossa upp eller falla sönder.");
        foreach (var s in comets) AddRow(s, f);

        var dw = svc.Dwarfs.Select(d => d.State(f)).ToList();
        AddHeading("DVÄRGPLANETER OCH ASTEROIDER", dw.Count == 0 ? (svc.Loading ? "Hämtar …" : "Inga banor – kontrollera internetanslutningen.") : "");
        foreach (var s in dw.Where(x => x.Body.Kind == SmallKind.Dwarf)) AddRow(s, f);
        foreach (var s in dw.Where(x => x.Body.Kind == SmallKind.Asteroid).OrderBy(x => x.Magnitude)) AddRow(s, f);

        if (_selected is null) ShowEmpty(); else ShowInfo(_selected);
    }

    private void AddHeading(string text, string sub)
    {
        ListHost.Children.Add(new TextBlock { Text = text, Style = (Style)FindResource("Label"), Margin = new Thickness(6, ListHost.Children.Count == 0 ? 4 : 18, 0, 4) });
        if (sub.Length > 0) ListHost.Children.Add(new TextBlock { Text = sub, Style = (Style)FindResource("Muted"), FontSize = 12, Margin = new Thickness(6, 0, 0, 6), TextWrapping = TextWrapping.Wrap });
    }

    private void AddRow(SmallState s, SkyFrame f)
    {
        var b = s.Body;
        var (alt, az) = SkyFrame.AltAz(f.ToHorizon(s.Dir));
        string see = double.IsNaN(s.Magnitude) ? "" : s.Magnitude switch { < 6 => "blotta ögat", < 9 => "kikare", < 12 => "litet teleskop", _ => "stort teleskop" };
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 2) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
        var name = new StackPanel();
        name.Children.Add(new TextBlock { Text = b.Name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        name.Children.Add(new TextBlock { Text = $"{s.EarthDistance.ToString("0.00", Sv)} AU från jorden · {s.SunDistance.ToString("0.00", Sv)} AU från solen", Style = (Style)FindResource("Muted"), FontSize = 11.5 });
        grid.Children.Add(name);
        var mag = new TextBlock { Text = double.IsNaN(s.Magnitude) ? "–" : $"mag {s.Magnitude.ToString("0.0", Sv)}", VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(mag, 1); grid.Children.Add(mag);
        var vis = new TextBlock { Text = see, VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("MutedBrush") };
        Grid.SetColumn(vis, 2); grid.Children.Add(vis);
        var pos = new TextBlock
        {
            Text = alt > 0 ? $"{alt.ToString("0", Sv)}° över horisonten" : "under horisonten", VerticalAlignment = VerticalAlignment.Center,
            Foreground = alt > 0 ? (Brush)FindResource("GoodBrush") : (Brush)FindResource("MutedBrush"),
        };
        Grid.SetColumn(pos, 3); grid.Children.Add(pos);

        var row = new Border
        {
            Child = grid, Padding = new Thickness(10, 7, 10, 7), CornerRadius = new CornerRadius(8), Cursor = Cursors.Hand,
            Background = ReferenceEquals(b, _selected) ? (Brush)FindResource("Surface2Brush") : Brushes.Transparent,
        };
        row.MouseLeftButtonUp += (_, _) => { _selected = b; Build(); };
        row.MouseEnter += (_, _) => { if (!ReferenceEquals(b, _selected)) row.Background = (Brush)FindResource("HoverBrush"); };
        row.MouseLeave += (_, _) => { if (!ReferenceEquals(b, _selected)) row.Background = Brushes.Transparent; };
        ListHost.Children.Add(row);
    }

    private void ShowEmpty()
    {
        InfoHost.Children.Clear();
        InfoHost.Children.Add(new TextBlock { Text = "Välj en komet eller dvärgplanet", Style = (Style)FindResource("H2"), FontSize = 17 });
        InfoHost.Children.Add(new TextBlock
        {
            Style = (Style)FindResource("Muted"), Margin = new Thickness(0, 8, 0, 0), FontSize = 13, TextWrapping = TextWrapping.Wrap,
            Text = "Banorna hämtas från NASA/JPL:s småkroppsdatabas och IAU:s Minor Planet Center, och lägena räknas ut i programmet med Keplers lagar. " +
                   "Kometerna listas efter hur ljusa de är just nu – de flesta kräver teleskop, men ibland dyker det upp en som syns med blotta ögat.",
        });
    }

    private void ShowInfo(SmallBody b)
    {
        var city = CityNow;
        var f = new SkyFrame(DateTime.UtcNow, city.Lat, city.Lon);
        var info = ObjectInfoBuilder.ForSmallBody(b, f, city);
        var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 4) };
        var sky = new Button { Content = "Visa på himlen", Style = (Style)FindResource("ToolButton"), Margin = new Thickness(0, 0, 6, 6) };
        sky.Click += (_, _) => MainWindow.Instance.ShowSkyAt(DateTime.UtcNow, new SkySelection(Small: b));
        buttons.Children.Add(sky);
        if (Journey.Create(new SkySelection(Small: b), SolarSystem.Compute(f.T), info) is { } trip)
        {
            var fly = new Button { Content = "Flyg dit", Style = (Style)FindResource("PrimaryButton"), Margin = new Thickness(0, 0, 6, 6) };
            fly.Click += (_, _) => FlyWindow.Open(trip, SolarSystem.Compute(f.T), Window.GetWindow(this));
            buttons.Children.Add(fly);
        }
        InfoRenderer.Render(InfoHost, info, _deep, v => _deep = v, buttons);
    }
}
