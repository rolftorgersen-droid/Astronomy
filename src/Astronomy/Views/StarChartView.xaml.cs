using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Astronomy.Astro;
using Astronomy.Controls;
using Astronomy.Services;
using Microsoft.Win32;

namespace Astronomy.Views;

/// <summary>Utskrivbar stjärnkarta för vald stad och kväll.</summary>
public partial class StarChartView : UserControl
{
    private static readonly CultureInfo Sv = new("sv-SE");
    private bool _ready;

    public StarChartView()
    {
        InitializeComponent();
        foreach (var c in Cities.All) CityBox.Items.Add(c);
        CityBox.SelectedItem = Cities.Find(AppSettings.Current.City);

        var today = DateTime.Now.Date;
        for (int d = 0; d < 60; d++)
        {
            var day = today.AddDays(d);
            string label = d switch { 0 => "I kväll", 1 => "I morgon kväll", _ => day.ToString("ddd d MMM", Sv) };
            DateBox.Items.Add(new ComboBoxItem { Content = d < 2 ? $"{label} ({day.ToString("d MMM", Sv)})" : label, Tag = day });
        }
        DateBox.SelectedIndex = 0;

        // Klockslag från 17:00 till 04:00 nästa morgon
        for (int m = 17 * 60; m <= 28 * 60; m += 30)
        {
            var t = TimeSpan.FromMinutes(m);
            TimeBox.Items.Add(new ComboBoxItem { Content = $"{t.Hours % 24:00}:{t.Minutes:00}", Tag = t });
        }

        foreach (double mag in new[] { 4.0, 4.5, 5.0, 5.5, 6.0 })
        {
            string hint = mag switch { 4.0 => " – stadsljus", 5.0 => " – förort", 6.0 => " – mörk landsbygd", _ => "" };
            MagBox.Items.Add(new ComboBoxItem { Content = $"Magnitud {mag.ToString("0.0", Sv)}{hint}", Tag = mag });
        }
        MagBox.SelectedIndex = 2;

        _ready = true;
        SelectDarkTime();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && CityBox.SelectedItem is City c && c.Name != AppSettings.Current.City)
                CityBox.SelectedItem = Cities.Find(AppSettings.Current.City);
        };
    }

    private DateTime SelectedDay => DateBox.SelectedItem is ComboBoxItem { Tag: DateTime d } ? d : DateTime.Now.Date;
    private City SelectedCity => CityBox.SelectedItem as City ?? Cities.Default;

    private static DateTime LocalToUtc(DateTime local)
    {
        try { return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), TimeZoneInfo.Local); }
        catch (ArgumentException) { return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local.AddHours(1), DateTimeKind.Unspecified), TimeZoneInfo.Local); }
    }

    /// <summary>Solens höjd i grader vid en tidpunkt.</summary>
    private static double SunAltitude(DateTime utc, City city)
    {
        var f = new SkyFrame(utc, city.Lat, city.Lon);
        var sun = SolarSystem.ComputeBody(SolarSystem.All.First(b => b.Kind == BodyKind.Sun), f.T);
        return Math.Asin(Math.Clamp(Topocentric.Horizon(sun, f).Z, -1, 1)) / AstroMath.Deg;
    }

    /// <summary>Väljer första halvtimmen efter att det blivit mörkt (solen 12° under horisonten) den valda kvällen.</summary>
    private void SelectDarkTime()
    {
        var city = SelectedCity;
        int best = -1;
        double lowest = 90;
        int lowestIdx = 0;
        for (int i = 0; i < TimeBox.Items.Count; i++)
        {
            var t = (TimeSpan)((ComboBoxItem)TimeBox.Items[i]).Tag;
            double alt = SunAltitude(LocalToUtc(SelectedDay + t), city);
            if (alt < lowest) { lowest = alt; lowestIdx = i; }
            if (best < 0 && alt < -12) best = i;
        }
        if (best >= 0)
        {
            DarkText.Text = $"Mörkt nog för stjärnorna från ungefär kl. {((ComboBoxItem)TimeBox.Items[best]).Content} (solen 12° under horisonten).";
        }
        else
        {
            best = lowestIdx;
            DarkText.Text = lowest < -6
                ? "Det blir aldrig riktigt mörkt den här natten – ljusa sommarnätter. Kartan visar den mörkaste tiden."
                : "Solen går knappt ned den här natten, så bara de ljusaste stjärnorna och planeterna syns.";
        }
        _ready = false;
        TimeBox.SelectedIndex = best;
        _ready = true;
        Redraw();
    }

    private ChartOptions? Options()
    {
        if (TimeBox.SelectedItem is not ComboBoxItem { Tag: TimeSpan t }) return null;
        double mag = MagBox.SelectedItem is ComboBoxItem { Tag: double m } ? m : 5.0;
        return new ChartOptions(LocalToUtc(SelectedDay + t), SelectedCity, StyleDark.IsChecked == true,
            ShowLines.IsChecked == true, ShowConNames.IsChecked == true, ShowStarNames.IsChecked == true,
            ShowMessier.IsChecked == true, ShowPlanets.IsChecked == true, mag);
    }

    private void Redraw()
    {
        if (!_ready) return;
        try { Preview.Options = Options(); StatusText.Text = ""; }
        catch (Exception ex) { StatusText.Text = "Kunde inte rita kartan: " + ex.Message; }
    }

    private void Option_Changed(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        if (ReferenceEquals(sender, CityBox)) SelectDarkTime(); else Redraw();
    }

    private void Date_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) SelectDarkTime();
    }

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        var o = Options();
        if (o is null) return;
        try
        {
            var pd = new PrintDialog();
            if (pd.ShowDialog() != true) return;
            double w = pd.PrintableAreaWidth, h = pd.PrintableAreaHeight;
            var page = ChartRenderer.A4;
            double k = Math.Min(w / page.Width, h / page.Height);
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen())
            {
                dc.PushTransform(new TranslateTransform((w - page.Width * k) / 2, (h - page.Height * k) / 2));
                dc.PushTransform(new ScaleTransform(k, k));
                ChartRenderer.Render(dc, page, o);
                dc.Pop();
                dc.Pop();
            }
            pd.PrintVisual(v, $"Stjärnkarta {o.City.Name} {SelectedDay.ToString("yyyy-MM-dd", Sv)}");
            StatusText.Text = "Kartan skickades till skrivaren.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Utskriften misslyckades: " + ex.Message;
        }
    }

    private void SavePng_Click(object sender, RoutedEventArgs e)
    {
        var o = Options();
        if (o is null) return;
        var dlg = new SaveFileDialog
        {
            Filter = "PNG-bild (*.png)|*.png",
            FileName = $"Stjärnkarta {o.City.Name} {SelectedDay.ToString("yyyy-MM-dd", Sv)}.png",
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            const double dpi = 200;
            var page = ChartRenderer.A4;
            var bmp = new RenderTargetBitmap((int)(page.Width * dpi / 96), (int)(page.Height * dpi / 96), dpi, dpi, PixelFormats.Pbgra32);
            bmp.Render(ChartRenderer.CreatePage(o, page));
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using var fs = File.Create(dlg.FileName);
            enc.Save(fs);
            StatusText.Text = "Sparad: " + dlg.FileName;
        }
        catch (Exception ex)
        {
            StatusText.Text = "Kunde inte spara bilden: " + ex.Message;
        }
    }
}
