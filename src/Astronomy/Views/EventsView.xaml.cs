using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Astronomy.Astro;
using Astronomy.Infrastructure;
using Astronomy.Services;

namespace Astronomy.Views;

/// <summary>Kommande astronomiska händelser för vald ort – uträknade i programmet.</summary>
public partial class EventsView : UserControl
{
    private static readonly CultureInfo Sv = new("sv-SE");
    private List<AstroEvent> _events = [];
    private AstroEvent? _selected;
    private Border? _selectedRow;
    private bool _ready;
    private int _computeId;

    public EventsView()
    {
        InitializeComponent();
        PeriodBox.Items.Add("Kommande 12 månader");
        int year = DateTime.Now.Year;
        for (int y = year; y <= year + 3; y++) PeriodBox.Items.Add(y.ToString(CultureInfo.InvariantCulture));
        PeriodBox.SelectedIndex = 0;
        _ready = true;
        // Orten kan ha ändrats på himlen – räkna om när sidan visas.
        IsVisibleChanged += (_, _) => { if (IsVisible && _city != AppSettings.Current.City) Recompute(); };
        ShowEmptyDetail();
    }

    private string _city = "";

    private void PeriodBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) Recompute();
    }

    private async void Recompute()
    {
        var city = Cities.Find(AppSettings.Current.City);
        _city = city.Name;
        DateTime from, to;
        if (PeriodBox.SelectedIndex <= 0)
        {
            from = DateTime.UtcNow.Date;
            to = from.AddDays(366);
            SubText.Text = $"Kommande 12 månader sett från {city.Name} – allt räknat i programmet";
        }
        else
        {
            int y = int.Parse((string)PeriodBox.SelectedItem, CultureInfo.InvariantCulture);
            from = new DateTime(y, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(-1);
            to = new DateTime(y + 1, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(1);
            SubText.Text = $"Året {y} sett från {city.Name} – allt räknat i programmet";
        }

        int id = ++_computeId;
        BusyText.Visibility = Visibility.Visible;
        BusyText.Text = "Räknar fram händelserna …";
        EventList.Children.Clear();
        var progress = new Progress<string>(s => { if (id == _computeId) BusyText.Text = s; });
        try
        {
            var events = await Task.Run(() => AstroEvents.Compute(from, to, city, progress));
            if (id != _computeId) return;
            if (PeriodBox.SelectedIndex > 0)
            {
                int y = int.Parse((string)PeriodBox.SelectedItem, CultureInfo.InvariantCulture);
                events = events.Where(ev => ev.Local.Year == y).ToList();
            }
            _events = events;
            BusyText.Visibility = Visibility.Collapsed;
            BuildList();
        }
        catch (Exception ex)
        {
            Log.Error("Händelserna kunde inte räknas fram", ex);
            BusyText.Text = "Händelserna kunde inte räknas fram. Se loggen under Om Astronomy.";
        }
    }

    private void Cat_Click(object sender, RoutedEventArgs e) => BuildList();

    private bool Shown(EventCategory c) => c switch
    {
        EventCategory.Moon => CatMoon.IsChecked == true,
        EventCategory.Sun => CatSun.IsChecked == true,
        EventCategory.Planets => CatPlanets.IsChecked == true,
        EventCategory.Eclipse => CatEclipse.IsChecked == true,
        _ => CatMeteors.IsChecked == true,
    };

    public static Color CategoryColor(EventCategory c) => c switch
    {
        EventCategory.Moon => Color.FromRgb(225, 225, 215),
        EventCategory.Sun => Color.FromRgb(255, 210, 100),
        EventCategory.Planets => Color.FromRgb(34, 211, 238),
        EventCategory.Eclipse => Color.FromRgb(248, 113, 113),
        _ => Color.FromRgb(167, 139, 250),
    };

    private void BuildList()
    {
        EventList.Children.Clear();
        _selectedRow = null;
        string month = "";
        var now = DateTime.UtcNow;
        Border? firstFuture = null;
        foreach (var ev in _events.Where(e => Shown(e.Category)))
        {
            var local = ev.Local;
            var m = local.ToString("MMMM yyyy", Sv);
            if (m != month)
            {
                month = m;
                EventList.Children.Add(new TextBlock
                {
                    Text = char.ToUpper(m[0], Sv) + m[1..], Style = (Style)FindResource("H2"), FontSize = 15,
                    Margin = new Thickness(6, EventList.Children.Count == 0 ? 2 : 18, 0, 6),
                });
            }
            var row = MakeRow(ev);
            if (firstFuture is null && ev.Utc >= now) firstFuture = row;
            EventList.Children.Add(row);
        }
        if (EventList.Children.Count == 0)
            EventList.Children.Add(new TextBlock { Text = "Inga händelser med de valda kategorierna.", Style = (Style)FindResource("Muted"), Margin = new Thickness(8) });
        // Rulla fram till den första kommande händelsen.
        if (firstFuture is not null && PeriodBox.SelectedIndex > 0)
            Dispatcher.BeginInvoke(() => firstFuture.BringIntoView(), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private Border MakeRow(AstroEvent ev)
    {
        var local = ev.Local;
        bool past = ev.Utc < DateTime.UtcNow;
        var row = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 8, 10, 8), Cursor = Cursors.Hand, Background = Brushes.Transparent, Opacity = past ? 0.55 : 1 };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var date = new StackPanel();
        date.Children.Add(new TextBlock { Text = local.Day.ToString(CultureInfo.InvariantCulture), FontSize = 20, FontWeight = FontWeights.SemiBold });
        date.Children.Add(new TextBlock { Text = $"{local.ToString("ddd", Sv)} {local:HH:mm}", Style = (Style)FindResource("Muted"), FontSize = 11 });
        grid.Children.Add(date);

        var dot = new Ellipse { Width = 10, Height = 10, Fill = new SolidColorBrush(CategoryColor(ev.Category)), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 8, 0, 0) };
        Grid.SetColumn(dot, 1);
        grid.Children.Add(dot);

        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = ev.Title, FontSize = 14, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = ev.Visibility, Style = (Style)FindResource("Muted"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        Grid.SetColumn(text, 2);
        grid.Children.Add(text);
        row.Child = grid;

        var hover = (Brush)FindResource("HoverBrush");
        var selBrush = (Brush)FindResource("Surface2Brush");
        row.MouseEnter += (_, _) => { if (row != _selectedRow) row.Background = hover; };
        row.MouseLeave += (_, _) => { if (row != _selectedRow) row.Background = Brushes.Transparent; };
        row.MouseLeftButtonUp += (_, _) =>
        {
            if (_selectedRow is not null) _selectedRow.Background = Brushes.Transparent;
            _selectedRow = row;
            row.Background = selBrush;
            ShowDetail(ev);
        };
        return row;
    }

    private void ShowEmptyDetail()
    {
        DetailHost.Children.Clear();
        DetailHost.Children.Add(new TextBlock { Text = "Välj en händelse", Style = (Style)FindResource("H2"), FontSize = 17 });
        DetailHost.Children.Add(new TextBlock
        {
            Style = (Style)FindResource("Muted"), FontSize = 13, Margin = new Thickness(0, 8, 0, 0),
            Text = "Här visas månens faser, förmörkelser, dagjämningar och solstånd, när planeterna står som bäst, när de möts på himlen och meteorskurarnas maximum.\n\n" +
                   "Allt räknas fram i programmet med samma modeller som himlen. Tiderna gäller din tidszon, och synligheten gäller orten du har valt under Himlen nu.\n\n" +
                   "Klicka på en händelse och tryck Visa på himlen för att se den.",
        });
    }

    private void ShowDetail(AstroEvent ev)
    {
        _selected = ev;
        var local = ev.Local;
        var info = new ObjectInfo
        {
            Title = ev.Title,
            Subtitle = char.ToUpper(local.ToString("dddd d MMMM yyyy 'kl.' HH:mm", Sv)[0], Sv) + local.ToString("dddd d MMMM yyyy 'kl.' HH:mm", Sv)[1..],
            Accent = CategoryColor(ev.Category),
            Description = ev.Text,
        };
        info.Rows.Add(("Från din ort", ev.Visibility));
        var (h, t) = AstroEvents.Deep(ev.DeepKey);
        if (h.Length > 0) info.Deep.Add((h, t));

        var buttons = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        if (ev.Target is not null)
        {
            var show = new Button { Style = (Style)FindResource("PrimaryButton"), HorizontalAlignment = HorizontalAlignment.Left };
            var viewLocal = TimeZoneInfo.ConvertTimeFromUtc(ev.ViewUtc, TimeZoneInfo.Local);
            show.Content = $"Visa på himlen ({viewLocal.ToString("d MMM HH:mm", Sv)})";
            show.Click += (_, _) => MainWindow.Instance.ShowSkyAt(ev.ViewUtc, ev.Target);
            buttons.Children.Add(show);
        }
        InfoRenderer.Render(DetailHost, info, true, _ => { }, buttons);
    }
}
