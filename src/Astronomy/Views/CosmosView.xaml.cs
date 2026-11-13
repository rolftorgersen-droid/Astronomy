using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Astronomy.Controls;

namespace Astronomy.Views;

/// <summary>Kosmologi: universums skala, Big Bang, expansionen och mörk materia.</summary>
public partial class CosmosView : UserControl
{
    private static readonly CultureInfo Sv = new("sv-SE");
    private readonly DispatcherTimer _travel = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private bool _ready;

    public CosmosView()
    {
        InitializeComponent();
        _travel.Tick += (_, _) =>
        {
            if (ScaleSlider.Value >= ScaleSlider.Maximum - 0.001) { StopTravel(); return; }
            ScaleSlider.Value = Math.Min(ScaleSlider.Maximum, ScaleSlider.Value + 0.025);
        };
        Timeline.SelectionChanged += ShowEpoch;
        IsVisibleChanged += (_, _) => { if (!IsVisible) StopTravel(); };

        AddDeep(ExpDeep,
            "Edwin Hubble mätte 1929 avstånden till galaxer med cepheider och jämförde med Vesto Sliphers rödförskjutningar. Sambandet blev Hubbles lag:\n\n" +
            "    v = H₀ · d\n\n" +
            "Det betyder inte att vi är i centrum. Om rymden själv växer likformigt ser varje observatör alla andra fly – snabbare ju längre bort. Det visar rutnätet till höger: klicka på vilken galax som helst.\n\n" +
            "Spolar man filmen baklänges möts allt i en punkt. Tiden dit är ungefär 1/H₀:\n\n" +
            "    t ≈ 1 / H₀ = 977,8 / H₀ miljarder år   (H₀ i km/s/Mpc)\n\n" +
            "Med H₀ = 70 blir det ≈ 14 miljarder år, nära den uppmätta åldern 13,8 miljarder år (som räknar med att expansionen först bromsades och sedan accelererade).\n\n" +
            "Hubblespänningen: mätningar av närliggande galaxer ger H₀ ≈ 73, medan bakgrundsstrålningen ger 67,4. Skillnaden är större än mätfelen – kanske ett tecken på ny fysik. Det är en av kosmologins stora olösta frågor just nu.\n\n" +
            "1998 upptäckte två forskarlag (bland dem Saul Perlmutter, Brian Schmidt och Adam Riess) med supernovor att expansionen accelererar. De fick Nobelpriset 2011.");

        AddDeep(DarkDeep,
            "I ett solsystem går de yttre planeterna långsammare, eftersom nästan all massa sitter i mitten (Kepler: v ∝ 1/√r). Om galaxens massa satt där stjärnorna och gasen syns borde de yttre stjärnorna gå långsammare på samma sätt. " +
            "Vera Rubin mätte på 1970-talet att kurvorna i stället är platta. Farten säger hur mycket massa som finns innanför:\n\n" +
            "    M(r) = v² · r / G\n\n" +
            "Med v = 220 km/s och r = 50 000 ljusår blir det ≈ 2 · 10¹¹ solmassor – mycket mer än stjärnorna och gasen. Fritz Zwicky såg samma sak redan 1933 i Comahopen.\n\n" +
            "Mörk materia märks bara genom gravitationen: den lyser inte, absorberar inte ljus och har inte hittats i några partikelexperiment ännu. Den syns också i gravitationslinser och i bakgrundsstrålningens mönster.\n\n" +
            "Mörk energi är något annat: en egenskap hos själva rymden som får expansionen att accelerera. Vad den är vet ingen.");

        BuildPie();
        _ready = true;
        UpdateScaleText();
        ShowEpoch(Timeline.Selected);
        UpdateH0();
        UpdateDark();
    }

    private static void AddDeep(Panel host, string text)
    {
        var body = new StackPanel();
        InfoRenderer.AddRichText(body, text);
        host.Children.Add(new Expander
        {
            Header = new TextBlock { Text = "Fördjupning – fysiken bakom", FontWeight = FontWeights.SemiBold, FontSize = 13 },
            Content = body, Margin = new Thickness(0, 14, 0, 0),
        });
    }

    private void Tab_Checked(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        StopTravel();
        Show(Scale, ScalePanel, TabScale.IsChecked == true);
        Show(Timeline, BigBangPanel, TabBigBang.IsChecked == true);
        Show(Expansion, ExpansionPanel, TabExpansion.IsChecked == true);
        Show(Rotation, DarkPanel, TabDark.IsChecked == true);
    }

    private static void Show(UIElement canvas, UIElement panel, bool on)
    {
        canvas.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        panel.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
    }

    // ------------------------------------------------------------ skala

    private void ScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_ready) return;
        Scale.LogWidth = ScaleSlider.Value;
        UpdateScaleText();
    }

    private void UpdateScaleText()
    {
        double w = Math.Pow(10, ScaleSlider.Value);
        // Det största landmärke som får plats i bilden
        var lm = ScaleCanvas.Landmarks.LastOrDefault(l => l.DiameterM <= w * 1.05) ?? ScaleCanvas.Landmarks[0];
        ScaleTitle.Text = lm.Name;
        ScaleText.Text = lm.About + $"\n\nBildens bredd: {ScaleCanvas.FormatLength(w)}. Ljuset tar {ScaleCanvas.LightTime(w)} att korsa den.";
    }

    private void Travel_Click(object sender, RoutedEventArgs e)
    {
        if (_travel.IsEnabled) { StopTravel(); return; }
        if (ScaleSlider.Value >= ScaleSlider.Maximum - 0.01) ScaleSlider.Value = ScaleSlider.Minimum;
        _travel.Start();
        TravelButton.Content = "Stanna";
    }

    private void StopTravel()
    {
        _travel.Stop();
        TravelButton.Content = "Res ut";
    }

    private void Home_Click(object sender, RoutedEventArgs e)
    {
        StopTravel();
        ScaleSlider.Value = 7.3;
    }

    // ------------------------------------------------------------ Big Bang

    private void ShowEpoch(int i)
    {
        var ep = TimelineCanvas.Epochs[i];
        EpochHost.Children.Clear();
        var info = new Astro.ObjectInfo
        {
            Title = ep.Name,
            Subtitle = FormatTime(ep.Seconds) + " efter Big Bang",
            Accent = Color.FromRgb(34, 211, 238),
            Description = ep.Text,
        };
        info.Rows.Add(("Temperatur", ep.Temperature));
        switch (ep.Name)
        {
            case "Universum blir genomskinligt":
                info.Deep.Add(("Den kosmiska bakgrundsstrålningen",
                    "Ljuset från det här ögonblicket har färdats i 13,8 miljarder år. Under tiden har rymden vuxit 1 100 gånger, och ljusets våglängd har sträckts lika mycket. Temperaturen följer\n\n" +
                    "    T = 2,725 K · (1 + z)     (z = 1 100 ger ≈ 3 000 K)\n\n" +
                    "I dag är strålningen 2,725 K. Wiens lag ger toppen vid λ = 2,898 mm·K / 2,725 K = 1,06 mm – mikrovågor. " +
                    "Arno Penzias och Robert Wilson hittade den av en slump 1965 som ett envist brus i en antenn, och fick Nobelpriset 1978. " +
                    "Satelliterna COBE, WMAP och Planck har kartlagt små variationer på en hundratusendel – fröna till alla galaxer."));
                break;
            case "De första atomkärnorna":
                info.Deep.Add(("Big Bang-nukleosyntesen",
                    "Neutroner sönderfaller med en halveringstid på ≈ 10 minuter, så det var bråttom. När temperaturen sjunkit under ≈ 10⁹ K kunde deuterium överleva, och nästan alla kvarvarande neutroner hamnade i helium-4. " +
                    "Med en neutron på sju protoner blir massandelen helium\n\n" +
                    "    Y = 2·(n/p) / (1 + n/p) = 2·(1/7) / (1 + 1/7) = 0,25\n\n" +
                    "– precis vad vi mäter i de äldsta stjärnorna och gasmolnen."));
                break;
            case "I dag":
                info.Deep.Add(("Hur vet vi åldern?",
                    "Flera oberoende metoder ger samma svar: universums expansion (Hubblekonstanten och bakgrundsstrålningens mönster ger 13,8 miljarder år), " +
                    "de äldsta klotformiga stjärnhoparna (12–13 miljarder år, se Stjärnors liv) och de äldsta vita dvärgarnas avsvalning."));
                break;
            case "Inflationen":
                info.Deep.Add(("Varför tror man på inflationen?",
                    "Bakgrundsstrålningen har samma temperatur åt alla håll med en hundratusendels noggrannhet – även från områden som aldrig hunnit utbyta ljus med varandra. " +
                    "Inflationen förklarar det: de var i kontakt före den snabba expansionen. Den förklarar också varför rymden är så nära platt."));
                break;
        }
        InfoRenderer.Render(EpochHost, info, true, _ => { });
    }

    private static string FormatTime(double s)
    {
        const double year = 3.156e7;
        return s switch
        {
            < 1e-3 => $"10^{Math.Log10(s).ToString("0", Sv)} sekunder",
            < 60 => $"{s.ToString("0.##", Sv)} sekunder",
            < 3600 => $"{(s / 60).ToString("0", Sv)} minuter",
            < year * 1e6 => $"{(s / year).ToString("N0", Sv)} år",
            < year * 1e9 => $"{(s / year / 1e6).ToString("N0", Sv)} miljoner år",
            _ => $"{(s / year / 1e9).ToString("0.#", Sv)} miljarder år",
        };
    }

    // ------------------------------------------------------------ expansion

    private void H0Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_ready) UpdateH0();
    }

    private void UpdateH0()
    {
        double h0 = Math.Round(H0Slider.Value);
        Expansion.H0 = h0;
        H0Text.Text = $"{h0.ToString("0", Sv)} km/s per Mpc";
        double age = 977.8 / h0;
        double fit = ExpansionCanvas.FitH0();
        H0Result.Text = $"Universums ålder ≈ 1/H₀ = 977,8 / {h0.ToString("0", Sv)} = {age.ToString("0.0", Sv)} miljarder år.\n" +
                        $"Bästa linjen genom galaxhoparna (streckad) ger H₀ ≈ {fit.ToString("0", Sv)}.\n" +
                        $"En galax 100 Mpc (326 miljoner ljusår) bort flyr med {(h0 * 100).ToString("N0", Sv)} km/s.";
    }

    // ------------------------------------------------------------ mörk materia

    private void DarkCheck_Click(object sender, RoutedEventArgs e)
    {
        Rotation.DarkMatter = DarkCheck.IsChecked == true;
        UpdateDark();
    }

    private void UpdateDark()
    {
        double r = 25;
        double vVis = RotationCanvas.VVisible(r), vTot = Rotation.VTotal(r);
        double vIn = Rotation.VTotal(8);
        double massVis = vVis * vVis * r / 4.302e-6, massTot = Math.Sqrt(RotationCanvas.VVisible(r) * RotationCanvas.VVisible(r) + RotationCanvas.VHalo(r) * RotationCanvas.VHalo(r));
        massTot = massTot * massTot * r / 4.302e-6;
        DarkResult.Text = (Rotation.DarkMatter
            ? $"Stjärnan längst ut (gul och röd ring: 26 000 och 82 000 ljusår från centrum) går {vTot.ToString("0", Sv)} km/s – nästan lika fort som den inre ({vIn.ToString("0", Sv)} km/s). Så ser det ut i verkligheten."
            : $"Utan mörk materia skulle stjärnan längst ut gå bara {vVis.ToString("0", Sv)} km/s, mot {vIn.ToString("0", Sv)} km/s längre in. De vita prickarna – mätningarna – stämmer inte.") +
            $"\n\nMassa innanför 82 000 ljusår: synlig ≈ {(massVis / 1e10).ToString("0", Sv)} · 10¹⁰ M☉, total enligt farten ≈ {(massTot / 1e10).ToString("0", Sv)} · 10¹⁰ M☉.";
    }

    private void BuildPie()
    {
        (string Name, double Pct, Color Col, string Text)[] parts =
        [
            ("Mörk energi", 68.3, Color.FromRgb(70, 120, 220), "Får expansionen att accelerera"),
            ("Mörk materia", 26.8, Color.FromRgb(167, 139, 250), "Märks bara genom gravitationen"),
            ("Vanlig materia", 4.9, Color.FromRgb(250, 204, 21), "Allt vi kan se: stjärnor, gas, planeter, du"),
        ];
        var bar = new Grid { Height = 22, Margin = new Thickness(0, 0, 0, 10) };
        foreach (var (_, pct, _, _) in parts) bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(pct, GridUnitType.Star) });
        for (int i = 0; i < parts.Length; i++)
        {
            var b = new Border { Background = new SolidColorBrush(parts[i].Col), CornerRadius = new CornerRadius(i == 0 ? 6 : 0, i == parts.Length - 1 ? 6 : 0, i == parts.Length - 1 ? 6 : 0, i == 0 ? 6 : 0) };
            Grid.SetColumn(b, i);
            bar.Children.Add(b);
        }
        PieHost.Children.Add(bar);
        foreach (var (name, pct, col, text) in parts)
        {
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var dot = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(col), Margin = new Thickness(0, 4, 8, 0), VerticalAlignment = VerticalAlignment.Top };
            row.Children.Add(dot);
            row.Children.Add(new TextBlock { Text = $"{name} {pct.ToString("0.0", Sv)} % – {text}", TextWrapping = TextWrapping.Wrap, FontSize = 12.5 });
            PieHost.Children.Add(row);
        }
        PieHost.Children.Add(new TextBlock { Text = "Enligt Planck-satellitens mätningar (2018).", Style = (Style)FindResource("Muted"), FontSize = 11.5, Margin = new Thickness(0, 6, 0, 0) });
    }
}
