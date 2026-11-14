using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Astronomy.Astro;
using Astronomy.Services;

namespace Astronomy.Views;

/// <summary>
/// I kväll: när det blir mörkt, molnprognosen timme för timme, månen och vad som är värt att titta på –
/// planeter, ljusa stjärnor, djuprymdsobjekt, kometer och ISS – med bästa tid och riktning.
/// </summary>
public partial class TonightView : UserControl
{
    private static readonly CultureInfo Sv = new("sv-SE");
    private int _runId;
    private string _builtFor = "";

    public TonightView()
    {
        InitializeComponent();
        Loaded += (_, _) => Build();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && _builtFor != $"{AppSettings.Current.City}|{DateTime.Now:yyyyMMddHH}") Build();
        };
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => Build();

    private static string T(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.Local).ToString("HH:mm", Sv);

    private async void Build()
    {
        int id = ++_runId;
        var city = Cities.Find(AppSettings.Current.City);
        _builtFor = $"{city.Name}|{DateTime.Now:yyyyMMddHH}";
        TitleText.Text = $"I kväll i {city.Name}";
        SubText.Text = "Räknar fram kvällens himmel …";
        Host.Children.Clear();

        _ = SmallBodyService.Instance.EnsureLoadedAsync();
        _ = SatelliteService.Instance.EnsureLoadedAsync();
        var now = DateTime.UtcNow;
        TonightPlan plan;
        List<SatPass> iss = [];
        try
        {
            var f = new SkyFrame(now, city.Lat, city.Lon);
            var comets = SmallBodyService.Instance.All.Select(b => b.State(f)).ToList();
            plan = await Task.Run(() => TonightPlanner.Compute(city, now, comets));
            if (SatelliteService.Instance.Iss is { } issSat)
                iss = await Task.Run(() => SatelliteService.Passes(issSat, plan.DarkStartUtc.AddHours(-2), 1, city)
                    .Where(p => p.Visible && p.MaxUtc < plan.DarkEndUtc.AddHours(1)).ToList());
        }
        catch (Exception ex)
        {
            SubText.Text = "Kvällen kunde inte räknas ut: " + ex.Message;
            return;
        }
        if (id != _runId) return;

        var darkLocal = TimeZoneInfo.ConvertTimeFromUtc(plan.DarkStartUtc, TimeZoneInfo.Local);
        SubText.Text = $"{char.ToUpper(darkLocal.ToString("dddd d MMMM", Sv)[0])}{darkLocal.ToString("dddd d MMMM", Sv)[1..]} · mörkt {T(plan.DarkStartUtc)}–{T(plan.DarkEndUtc)} ({plan.DarkKind})";

        // --- Översikt: mörker, månen och väder
        var top = new WrapPanel();
        top.Children.Add(Card("MÖRKER", $"{T(plan.DarkStartUtc)} – {T(plan.DarkEndUtc)}", plan.DarkKind, 260));
        string moonText = plan.MoonMaxAltInDark < 0 ? "Månen är under horisonten hela natten – perfekt för svaga objekt."
            : plan.MoonUpFraction < 0.25 ? "Månen står uppe bara en kort stund när det är mörkt – resten av natten är himlen mörk."
            : plan.MoonIllum > 0.6 ? "Ljus måne som bleker svaga nebulosor och galaxer. Planeter, månen själv och ljusa stjärnhopar går bra."
            : plan.MoonIllum > 0.25 ? "Halvmåne – svaga galaxer blir svåra medan den står uppe."
            : "Smal måne som stör lite.";
        string moonTimes = (plan.MoonUpUtc is { } mu ? $"upp {T(mu)} " : "") + (plan.MoonDownUtc is { } md ? $"ned {T(md)}" : "");
        top.Children.Add(Card("MÅNEN", $"{(plan.MoonIllum * 100).ToString("0", Sv)} % belyst {moonTimes}", moonText, 340));
        var weatherCard = Card("MOLN", "Hämtar prognos …", "", 520);
        top.Children.Add(weatherCard);
        Host.Children.Add(top);
        _ = FillWeatherAsync(weatherCard, city, plan, id);

        // --- Listor
        Section("PLANETER", "Planeterna som står över horisonten när det är mörkt.", plan.Planets);
        Section("ISS", "", []);
        if (iss.Count == 0)
            Host.Children.Add(Muted(SatelliteService.Instance.Iss is null ? "Satellitdata har inte hämtats ännu." : "Ingen synlig passage av ISS i kväll."));
        foreach (var p in iss)
            Host.Children.Add(Row("Rymdstationen ISS", $"syns {T(p.VisibleFromUtc ?? p.StartUtc)}–{T(p.VisibleToUtc ?? p.EndUtc)}, högst {p.MaxAlt.ToString("0", Sv)}° kl. {T(p.MaxUtc)}",
                $"från {TonightPlanner.Direction(p.StartAz)} mot {TonightPlanner.Direction(p.EndAz)} · ljusstyrka {p.BestMagnitude.ToString("0.0", Sv)}",
                p.MaxUtc, new SkySelection(Sat: p.Sat)));
        if (plan.Comets.Count > 0) Section("KOMETER OCH DVÄRGPLANETER", "Ljusare än magnitud 11 och högt nog på himlen.", plan.Comets);
        Section("LJUSA STJÄRNOR", "Lätta att hitta – bra att börja med.", plan.Stars);
        Section("I KIKARE OCH TELESKOP", "Messierobjekt som står högt i kväll, ljusast först.", plan.DeepSky);
    }

    private async Task FillWeatherAsync(Border card, City city, TonightPlan plan, int id)
    {
        var (hours, source) = await WeatherService.GetCloudsAsync(city);
        if (id != _runId) return;
        var stack = (StackPanel)card.Child;
        stack.Children.Clear();
        stack.Children.Add(new TextBlock { Text = "MOLN", Style = (Style)FindResource("Label"), Margin = new Thickness(0, 0, 0, 6) });
        var from = plan.DarkStartUtc.AddHours(-2);
        var to = plan.DarkEndUtc.AddHours(1);
        var night = hours.Where(h => h.Utc >= from && h.Utc <= to).ToList();
        if (night.Count == 0)
        {
            stack.Children.Add(new TextBlock { Text = hours.Count == 0 ? "Prognosen kunde inte hämtas (kräver internet)." : "Prognosen räcker inte till i kväll.", TextWrapping = TextWrapping.Wrap });
            return;
        }
        var dark = night.Where(h => h.Utc >= plan.DarkStartUtc && h.Utc <= plan.DarkEndUtc).ToList();
        double avg = dark.Count > 0 ? dark.Average(h => h.CloudPct) : night.Average(h => h.CloudPct);
        // Längsta sammanhängande period med under 30 % moln under mörkret
        DateTime? bs = null, be = null, cs = null; TimeSpan best = TimeSpan.Zero;
        foreach (var h in dark)
        {
            if (h.CloudPct < 30) { cs ??= h.Utc; if (h.Utc - cs.Value + TimeSpan.FromHours(1) > best) { best = h.Utc - cs.Value + TimeSpan.FromHours(1); bs = cs; be = h.Utc.AddHours(1); } }
            else cs = null;
        }
        string verdict = bs is not null && best >= TimeSpan.FromHours(2) ? $"Klart {T(bs.Value)}–{T(be!.Value)}"
            : avg < 40 ? "Växlande molnighet" : avg < 75 ? "Mest molnigt – kanske glimtar" : "Mulet – en kväll för Flyg dit";
        stack.Children.Add(new TextBlock { Text = verdict, FontSize = 17, FontWeight = FontWeights.SemiBold });

        // Stapeldiagram: molnighet timme för timme
        var bars = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0), Height = 70 };
        foreach (var h in night)
        {
            bool inDark = h.Utc >= plan.DarkStartUtc && h.Utc <= plan.DarkEndUtc;
            var col = new StackPanel { Width = 26, Margin = new Thickness(0, 0, 2, 0) };
            double hh = Math.Max(2, h.CloudPct / 100 * 50);
            var c = h.CloudPct < 30 ? Color.FromRgb(52, 211, 153) : h.CloudPct < 70 ? Color.FromRgb(251, 191, 36) : Color.FromRgb(148, 163, 184);
            col.Children.Add(new Border { Height = 50 - hh });
            col.Children.Add(new Border { Height = hh, Background = new SolidColorBrush(Color.FromArgb((byte)(inDark ? 255 : 110), c.R, c.G, c.B)), CornerRadius = new CornerRadius(3, 3, 0, 0),
                ToolTip = $"{T(h.Utc)}: {h.CloudPct.ToString("0", Sv)} % moln" + (h.TempC is { } tc ? $", {tc.ToString("0", Sv)} °C" : "") });
            col.Children.Add(new TextBlock { Text = TimeZoneInfo.ConvertTimeFromUtc(h.Utc, TimeZoneInfo.Local).ToString("HH", Sv), FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center, Foreground = (Brush)FindResource("MutedBrush") });
            bars.Children.Add(col);
        }
        stack.Children.Add(bars);
        double? temp = night.FirstOrDefault(h => h.Utc >= plan.DarkStartUtc)?.TempC;
        stack.Children.Add(new TextBlock
        {
            Text = $"Moln timme för timme (mörkare staplar = när det är mörkt). Prognos: {source}" + (temp is { } t ? $" · {t.ToString("0", Sv)} °C när det blir mörkt – klä dig varmt" : ""),
            Style = (Style)FindResource("Muted"), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0),
        });
    }

    // ---------------------------------------------------------------- Byggstenar

    private Border Card(string label, string big, string text, double width)
    {
        var s = new StackPanel();
        s.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("Label"), Margin = new Thickness(0, 0, 0, 6) });
        s.Children.Add(new TextBlock { Text = big, FontSize = 17, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        if (text.Length > 0) s.Children.Add(new TextBlock { Text = text, Style = (Style)FindResource("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), FontSize = 12.5 });
        return new Border { Style = (Style)FindResource("Card"), Child = s, Width = width, Margin = new Thickness(0, 0, 14, 14), VerticalAlignment = VerticalAlignment.Stretch };
    }

    private TextBlock Muted(string text) => new() { Text = text, Style = (Style)FindResource("Muted"), Margin = new Thickness(4, 0, 0, 6), TextWrapping = TextWrapping.Wrap };

    private void Section(string label, string sub, List<TonightItem> items)
    {
        Host.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("Label"), Margin = new Thickness(4, 14, 0, 4) });
        if (sub.Length > 0) Host.Children.Add(Muted(sub));
        if (items.Count == 0 && label != "ISS") Host.Children.Add(Muted("Inget i kväll."));
        foreach (var it in items)
        {
            string when = $"bäst kl. {T(it.BestUtc)}, {it.BestAlt.ToString("0", Sv)}° högt i {TonightPlanner.Direction(it.BestAz)}";
            string extra = $"{it.Kind} · magnitud {it.Magnitude.ToString("0.0", Sv)} · syns med {it.See}"
                + (it.RiseUtc is { } r ? $" · går upp {T(r)}" : "") + (it.SetUtc is { } s ? $" · går ned {T(s)}" : "");
            Host.Children.Add(Row(it.Name, when, extra, it.BestUtc, it.Target));
        }
    }

    private Border Row(string name, string when, string extra, DateTime viewUtc, SkySelection target)
    {
        var dp = new DockPanel();
        var btn = new Button { Content = "Visa på himlen", Style = (Style)FindResource("ToolButton"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        btn.Click += (_, _) => MainWindow.Instance.ShowSkyAt(viewUtc, target);
        DockPanel.SetDock(btn, Dock.Right);
        dp.Children.Add(btn);
        var s = new StackPanel();
        var head = new TextBlock { TextWrapping = TextWrapping.Wrap };
        head.Inlines.Add(new System.Windows.Documents.Run(name) { FontWeight = FontWeights.SemiBold });
        head.Inlines.Add(new System.Windows.Documents.Run("  " + when) { Foreground = (Brush)FindResource("GoodBrush") });
        s.Children.Add(head);
        s.Children.Add(new TextBlock { Text = extra, Style = (Style)FindResource("Muted"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        dp.Children.Add(s);
        return new Border { Style = (Style)FindResource("Card"), Child = dp, Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 8) };
    }
}
