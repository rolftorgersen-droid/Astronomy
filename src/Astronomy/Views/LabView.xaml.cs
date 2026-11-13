using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Astronomy.Controls;

namespace Astronomy.Views;

/// <summary>Fysiklabb: gravitation och Keplers lagar, svartkroppsstrålning, spektrum och rödförskjutning samt vikt på andra världar.</summary>
public partial class LabView : UserControl
{
    private static readonly CultureInfo Sv = new("sv-SE");
    private bool _ready;
    private DateTime _lastState = DateTime.MinValue;

    public LabView()
    {
        InitializeComponent();

        // --- Gravitation
        Gravity.StateChanged += st =>
        {
            if ((DateTime.UtcNow - _lastState).TotalMilliseconds < 120 && !st.Crashed) return;
            _lastState = DateTime.UtcNow;
            ShowOrbitState(st);
        };
        Loaded += (_, _) =>
        {
            if (_gravityStarted) return;
            _gravityStarted = true;
            Gravity.Launch(1, 2 * Math.PI);
        };
        AddDeep(GDeep,
            "Newtons gravitationslag (1687) säger att två kroppar drar i varandra med en kraft som avtar med kvadraten på avståndet:\n\n" +
            "    F = G · M · m / r²\n\n" +
            "Kraften pekar alltid mot stjärnan (orange pil), men kroppen har också fart i sidled (blå pil). Den faller hela tiden mot stjärnan – men missar. Det är vad en bana är.\n\n" +
            "För en cirkelbana måste gravitationen precis räcka till att böja banan:\n\n" +
            "    v_cirkel = √(G·M / r)     (jorden: 29,8 km/s)\n\n" +
            "Har kroppen √2 gånger så hög fart räcker gravitationen aldrig till att vända den – den flyr:\n\n" +
            "    v_flykt = √(2·G·M / r)     (från jordens bana: 42,1 km/s)\n\n" +
            "Energin avgör banans form: negativ total energi ger en ellips (bunden), noll en parabel och positiv en hyperbel.\n\n" +
            "Keplers tre lagar (1609–1619), som Newton sedan kunde härleda:\n" +
            "1. Banorna är ellipser med solen i ena brännpunkten.\n" +
            "2. En linje från solen till planeten sveper över lika stora ytor på lika lång tid – planeten går fortast närmast solen. De färgade ytorna visar det: varje yta sveps på en tolftedels år.\n" +
            "3. P² = a³ / M – omloppstiden beror bara på banans storlek och stjärnans massa.\n\n" +
            "Lag 2 är egentligen att rörelsemängdsmomentet bevaras, eftersom kraften alltid pekar mot stjärnan.");

        // --- Svartkropp
        foreach (var (name, t) in new (string, double)[]
                 {
                     ("Människa 310 K", 310), ("Glödlampa 2 800 K", 2800), ("Röd dvärg 3 000 K", 3000), ("Solen 5 772 K", 5772),
                     ("Sirius 9 940 K", 9940), ("Rigel 12 100 K", 12100), ("O-stjärna 40 000 K", 40000),
                 })
        {
            var b = new Button { Content = name, Style = (Style)FindResource("GhostButton"), Padding = new Thickness(6, 2, 6, 2), FontSize = 12 };
            double tt = t;
            b.Click += (_, _) => BbTemp.Value = Math.Log10(tt);
            BbPresets.Children.Add(b);
        }
        AddDeep(BbDeep,
            "En svart kropp tar upp all strålning som träffar den och strålar ut enbart efter sin temperatur. Stjärnor är nästan svarta kroppar. " +
            "Max Planck fann formeln år 1900 – och för att få den att stämma måste han anta att ljus sänds ut i små energipaket, kvanta. Det blev början på kvantfysiken:\n\n" +
            "    B(λ, T) = (2hc² / λ⁵) · 1 / (e^(hc / λkT) − 1)\n\n" +
            "Wiens förskjutningslag ger var toppen ligger:\n\n" +
            "    λmax = 2 898 µm·K / T\n\n" +
            "Stefan–Boltzmanns lag ger hur mycket som strålas ut per kvadratmeter (ytan under kurvan):\n\n" +
            "    P / A = σ · T⁴     (σ = 5,67 · 10⁻⁸ W/m²K⁴)\n\n" +
            "Dubblad temperatur ger alltså 16 gånger mer strålning. Därför går de hetare jämförelsekurvorna rakt ut över kanten.\n\n" +
            "Du själv strålar mest vid ≈ 9 µm – i infrarött. Det är därför värmekameror ser människor i mörker. " +
            "Varför finns inga gröna stjärnor? En stjärna med toppen i grönt (≈ 5 800 K, som solen) strålar nästan lika mycket i rött och blått, och blandningen ser vit ut.");

        // --- Spektrum
        foreach (var el in SpectrumCanvas.Elements) SpElement.Items.Add(el.Name);
        SpElement.SelectedIndex = 0;
        foreach (var (name, z) in new (string, double)[]
                 {
                     ("Ingen", 0), ("Andromedagalaxen (närmar sig)", -0.001), ("Virgohopen", 0.0036), ("Comahopen", 0.0231),
                     ("Kvasaren 3C 273", 0.158), ("z = 0,4", 0.4),
                 })
        {
            var b = new Button { Content = name, Style = (Style)FindResource("GhostButton"), Padding = new Thickness(6, 2, 6, 2), FontSize = 12 };
            double zz = z;
            b.Click += (_, _) => SetZ(zz);
            SpPresets.Children.Add(b);
        }
        AddDeep(SpDeep,
            "Varför linjer? Elektronerna i en atom kan bara ha vissa bestämda energier. När en elektron hoppar mellan två nivåer sänds (eller tas upp) en foton med exakt energiskillnaden:\n\n" +
            "    E = h·f = h·c / λ\n\n" +
            "För väte gäller Rydbergs formel, som Bohr förklarade 1913:\n\n" +
            "    1/λ = R · (1/n₁² − 1/n₂²)     (R = 1,097 · 10⁷ m⁻¹)\n\n" +
            "En het, tät stjärna ger ett kontinuerligt spektrum. När ljuset passerar den svalare gasen i stjärnans atmosfär tas just de våglängderna upp – mörka absorptionslinjer " +
            "(Fraunhoferlinjer). En tunn, lysande gas (som en nebulosa) ger i stället ljusa emissionslinjer vid samma våglängder.\n\n" +
            "Dopplereffekten flyttar linjerna: rör sig källan bort sträcks ljuset mot rött, närmar den sig pressas det mot blått:\n\n" +
            "    z = Δλ / λ ≈ v / c     (för små hastigheter)\n\n" +
            "Edwin Hubble visade 1929 att nästan alla galaxer är rödförskjutna, och att ju längre bort de är, desto större är förskjutningen:\n\n" +
            "    v = H₀ · d     (H₀ ≈ 70 km/s per megaparsek)\n\n" +
            "Det betyder att universum expanderar. För avlägsna galaxer är rödförskjutningen egentligen inte en rörelse genom rymden utan att rymden själv har sträckts ut medan ljuset var på väg. " +
            "Andromedagalaxen är ett undantag – den närmar sig oss och krockar med Vintergatan om ungefär 4–5 miljarder år.");

        // --- Vikt
        AddDeep(WDeep,
            "Massa och tyngd är olika saker. Massan (kg) är hur mycket materia du består av och är densamma överallt. Tyngden är kraften gravitationen drar i dig med:\n\n" +
            "    F = m · g\n\n" +
            "Tyngdaccelerationen vid ytan beror på himlakroppens massa och radie:\n\n" +
            "    g = G · M / R²\n\n" +
            "Jupiter är 318 gånger tyngre än jorden men också 11 gånger större, så g blir bara 2,5 gånger jordens. På en neutronstjärna – mer massa än solen i en kula på 24 km – blir g hundra miljarder gånger jordens.\n\n" +
            "Flykthastigheten är farten som behövs för att lämna himlakroppen för gott:\n\n" +
            "    v_flykt = √(2 · G · M / R)\n\n" +
            "Från jorden 11,2 km/s, från månen bara 2,4 km/s – därför kunde Apollos lilla månlandare lyfta hem. För ett svart hål är flykthastigheten större än ljusets.",
            expanded: true);
        BuildWeightTable();

        _ready = true;
        UpdateGravityLabels();
        UpdateBlackbody();
        UpdateSpectrum();
    }

    private bool _gravityStarted;

    private static void AddDeep(Panel host, string text, bool expanded = false)
    {
        var body = new StackPanel();
        InfoRenderer.AddRichText(body, text);
        host.Children.Add(new Expander
        {
            Header = new TextBlock { Text = "Fördjupning – fysiken bakom", FontWeight = FontWeights.SemiBold, FontSize = 13 },
            Content = body, Margin = new Thickness(0, 14, 0, 0), IsExpanded = expanded,
        });
    }

    private void Tab_Checked(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        GravityPage.Visibility = TabGravity.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        BlackbodyPage.Visibility = TabBlackbody.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SpectrumPage.Visibility = TabSpectrum.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        WeightPage.Visibility = TabWeight.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    // =====================================================================
    //  Gravitation
    // =====================================================================

    private void GravPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string t }) return;
        var v = t.Split(';').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        // Värdena gäller en stjärna på 1 solmassa – skala farten så att banans form blir densamma.
        Gravity.Launch(v[0], v[1] * Math.Sqrt(Gravity.StarMass));
    }

    private void GMass_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_ready) return;
        Gravity.StarMass = GMass.Value;
        UpdateGravityLabels();
    }

    private void GSpeed_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_ready) return;
        Gravity.YearsPerSecond = Math.Pow(10, GSpeed.Value);
        UpdateGravityLabels();
    }

    private void UpdateGravityLabels()
    {
        GMassText.Text = $"{GMass.Value.ToString("0.0", Sv)} solmassor";
        double yps = Math.Pow(10, GSpeed.Value);
        GSpeedText.Text = yps < 1 ? $"{(yps * 12).ToString("0.0", Sv)} månader per sekund" : $"{yps.ToString("0.0", Sv)} år per sekund";
        Gravity.YearsPerSecond = yps;
    }

    private void GSectors_Click(object sender, RoutedEventArgs e) => Gravity.ShowSectors = GSectors.IsChecked == true;
    private void GPause_Click(object sender, RoutedEventArgs e) => Gravity.Running = !Gravity.Running;
    private void GClear_Click(object sender, RoutedEventArgs e) => Gravity.ClearTrail();

    private void ShowOrbitState(OrbitState s)
    {
        double k = GravityCanvas.AuPerYearKmS;
        var rows = new List<(string, string)>
        {
            ("Avstånd", $"{s.R.ToString("0.000", Sv)} AU"),
            ("Fart", $"{(s.V * k).ToString("0.0", Sv)} km/s"),
            ("Flykthastighet här", $"{(s.EscapeV * k).ToString("0.0", Sv)} km/s"),
            ("Banans form", s.Crashed ? "kraschade i stjärnan" : !s.Bound ? (Math.Abs(s.Ecc - 1) < 0.02 ? "parabel – flyr precis" : "hyperbel – flyr för gott") : s.Ecc < 0.02 ? "cirkel" : "ellips"),
            ("Excentricitet e", s.Ecc.ToString("0.000", Sv)),
        };
        if (s.Bound)
        {
            rows.Add(("Halva storaxeln a", $"{s.A.ToString("0.000", Sv)} AU"));
            rows.Add(("Omloppstid P", s.PeriodYears < 2 ? $"{(s.PeriodYears * 365.25).ToString("0", Sv)} dygn" : $"{s.PeriodYears.ToString("0.00", Sv)} år"));
            rows.Add(("Kontroll: a³/M", $"{(Math.Pow(s.A, 3) / Gravity.StarMass).ToString("0.000", Sv)} = P² = {(s.PeriodYears * s.PeriodYears).ToString("0.000", Sv)}"));
        }
        if (!double.IsNaN(s.SectorArea1) && Gravity.ShowSectors)
            rows.Add(("Två senaste ytorna", $"{s.SectorArea1.ToString("0.0000", Sv)} och {s.SectorArea2.ToString("0.0000", Sv)} AU²"));
        GState.Children.Clear();
        GState.Children.Add(InfoRenderer.Table(rows));
    }

    // =====================================================================
    //  Svartkropp
    // =====================================================================

    private void BbTemp_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_ready) UpdateBlackbody();
    }

    private void BbCompare_Click(object sender, RoutedEventArgs e) => Blackbody.Compare = BbCompare.IsChecked == true;

    private void UpdateBlackbody()
    {
        double t = Math.Pow(10, BbTemp.Value);
        t = t < 1000 ? Math.Round(t) : Math.Round(t / 10) * 10;
        Blackbody.Temperature = t;
        BbTempText.Text = $"{t.ToString("N0", Sv)} K ({(t - 273.15).ToString("N0", Sv)} °C)";
        double peak = BlackbodyCanvas.WienPeakNm(t);
        string where = peak < 380 ? "i ultraviolett" : peak > 750 ? "i infrarött" : $"i synligt ljus ({ColorName(peak)})";
        double flux = 5.670374419e-8 * Math.Pow(t, 4);
        string fluxText = flux >= 1e6 ? $"{(flux / 1e6).ToString("0.0", Sv)} MW per m²" : flux >= 1e3 ? $"{(flux / 1e3).ToString("0.0", Sv)} kW per m²" : $"{flux.ToString("0", Sv)} W per m²";
        double rel = Math.Pow(t / 5772, 4);
        var sc = Astro.StarPhysics.ColorFromTemperature(t);
        string colorWord = sc.B > sc.R + 10 ? "blåvit" : sc.R > sc.B + 60 ? "orange–röd" : sc.R > sc.B + 15 ? "gulvit" : "vit";
        BbResult.Text = $"Toppen ligger vid λmax = 2 898 µm·K / {t.ToString("N0", Sv)} K = {(peak >= 1000 ? (peak / 1000).ToString("0.00", Sv) + " µm" : peak.ToString("N0", Sv) + " nm")} – {where}.\n" +
                        $"Utstrålning σT⁴ = {fluxText} – {(rel >= 0.01 ? rel.ToString(rel < 10 ? "0.00" : "N0", Sv) : rel.ToString("0.0E+0", Sv))} gånger solytan.\n" +
                        (t < 900 ? "Kroppen syns inte – den glöder bara i infrarött." : $"Färgen för ögat: {colorWord}.");
    }

    private static string ColorName(double nm) => nm switch
    {
        < 450 => "violett",
        < 495 => "blått",
        < 570 => "grönt",
        < 590 => "gult",
        < 620 => "orange",
        _ => "rött",
    };

    // =====================================================================
    //  Spektrum
    // =====================================================================

    private bool _settingZ;

    private void SpElement_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        Spectrum.ElementIndex = SpElement.SelectedIndex;
        UpdateSpectrum();
    }

    private void SpMode_Checked(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        Spectrum.Emission = SpEmission.IsChecked == true;
    }

    private void SpZ_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_ready || _settingZ) return;
        Spectrum.Z = 0.5 * SpZ.Value * SpZ.Value;
        UpdateSpectrum();
    }

    private void SetZ(double z)
    {
        _settingZ = true;
        SpZ.Value = Math.Sqrt(Math.Max(0, z) / 0.5);
        _settingZ = false;
        Spectrum.Z = z;
        UpdateSpectrum();
    }

    private void UpdateSpectrum()
    {
        double z = Spectrum.Z;
        SpZText.Text = z.ToString("0.0000", Sv);
        double c = 299_792.458;
        // Relativistisk dopplerformel: (1 + z)² = (1 + β) / (1 − β)
        double q = (1 + z) * (1 + z);
        double v = c * (q - 1) / (q + 1);
        string dir = z < 0 ? "närmar sig oss" : z > 0 ? "avlägsnar sig" : "står still i förhållande till oss";
        string text = $"Hastighet: {Math.Abs(v).ToString("N0", Sv)} km/s – källan {dir}.";
        if (z > 0)
        {
            double dMpc = v / 70;
            double dMly = dMpc * 3.2616;
            text += $"\nHubbles lag d = v / H₀ ger ≈ {(dMly >= 1000 ? (dMly / 1000).ToString("0.0", Sv) + " miljarder" : dMly.ToString("N0", Sv) + " miljoner")} ljusår." +
                    (z > 0.1 ? "\n(Vid så stora z behövs en kosmologisk modell – värdet är en grov uppskattning.)" : "");
            var el = SpectrumCanvas.Elements[Spectrum.ElementIndex];
            var (nm, label) = el.Lines[^1];
            text += $"\nLinjen vid {nm.ToString("0.0", Sv)} nm{(label.Length > 0 ? $" ({label})" : "")} hamnar vid {(nm * (1 + z)).ToString("0.0", Sv)} nm.";
        }
        SpResult.Text = text;
    }

    // =====================================================================
    //  Vikt
    // =====================================================================

    private static readonly (string Name, double Gm, double RKm, string Note)[] Bodies =
    [
        ("Merkurius", 2.2032e13, 2439.7, ""),
        ("Venus", 3.24859e14, 6051.8, ""),
        ("Jorden", 3.986004e14, 6371.0, ""),
        ("Månen", 4.9048695e12, 1737.4, ""),
        ("Mars", 4.282837e13, 3389.5, ""),
        ("Ceres (dvärgplanet)", 6.26325e10, 469.7, ""),
        ("Jupiter", 1.26686534e17, 69911, "vid molntopparna – ingen fast yta"),
        ("Saturnus", 3.7931187e16, 58232, "vid molntopparna – ingen fast yta"),
        ("Uranus", 5.793939e15, 25362, "vid molntopparna"),
        ("Neptunus", 6.836529e15, 24622, "vid molntopparna"),
        ("Pluto (dvärgplanet)", 8.71e11, 1188.3, ""),
        ("Solen", 1.32712440018e20, 696340, "vid ytan (fotosfären)"),
        ("Vit dvärg (Sirius B)", 1.02 * 1.32712440018e20, 5800, ""),
        ("Neutronstjärna", 1.4 * 1.32712440018e20, 12, ""),
    ];

    private void WMass_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_ready) BuildWeightTable();
    }

    private void BuildWeightTable()
    {
        if (!double.TryParse(WMass.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var mass) || mass <= 0 || mass > 100000)
            mass = 75;
        WTable.Children.Clear();
        double gEarth = 3.986004e14 / Math.Pow(6371e3, 2);

        var head = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        SetColumns(head);
        AddCell(head, 0, "Himlakropp", true);
        AddCell(head, 1, "Tyngdacceleration", true);
        AddCell(head, 2, "Du känns som", true);
        AddCell(head, 3, "Hopp (50 cm här)", true);
        AddCell(head, 4, "Flykthastighet", true);
        WTable.Children.Add(head);

        foreach (var (name, gm, rKm, note) in Bodies)
        {
            double r = rKm * 1000;
            double g = gm / (r * r);
            double rel = g / gEarth;
            double vesc = Math.Sqrt(2 * gm / r) / 1000;
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            SetColumns(row);
            AddCell(row, 0, name + (note.Length > 0 ? "\n" + note : ""), name == "Jorden");
            AddCell(row, 1, $"{Fmt(g)} m/s² ({Fmt(rel)} × jorden)");
            AddCell(row, 2, rel > 1000 ? $"{FmtBig(mass * rel)} kg – du skulle krossas" : $"{(mass * rel).ToString(mass * rel < 10 ? "0.0" : "N0", Sv)} kg");
            double jump = 0.5 / rel;
            AddCell(row, 3, jump >= 1 ? $"{jump.ToString("0.0", Sv)} m" : jump >= 0.01 ? $"{(jump * 100).ToString("0", Sv)} cm" : jump >= 1e-5 ? $"{(jump * 1000).ToString("0.00", Sv)} mm" : "omöjligt");
            AddCell(row, 4, vesc >= 10000 ? $"{FmtBig(vesc)} km/s ({(vesc / 299_792.458 * 100).ToString("0", Sv)} % av ljusfarten)" : $"{vesc.ToString(vesc < 10 ? "0.00" : "N1", Sv)} km/s");

            // Stapel som visar g (logaritmiskt, eftersom skillnaderna är enorma)
            double w = Math.Clamp(18 + 40 * Math.Log10(Math.Max(rel, 0.01) * 100), 4, 600);
            var bar = new Border
            {
                Height = 4, Width = w, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left,
                Background = (Brush)FindResource(name == "Jorden" ? "GoodBrush" : "AccentBrush"), Margin = new Thickness(0, 2, 0, 6), Opacity = 0.7,
            };
            var wrap = new StackPanel();
            wrap.Children.Add(row);
            wrap.Children.Add(bar);
            WTable.Children.Add(wrap);
        }
        WTable.Children.Add(new TextBlock
        {
            Text = "Stapeln visar tyngdaccelerationen i logaritmisk skala – varje steg åt höger är tio gånger mer.",
            Style = (Style)FindResource("Muted"), FontSize = 11.5, Margin = new Thickness(0, 8, 0, 0),
        });
    }

    private static void SetColumns(Grid g)
    {
        foreach (var w in new[] { 1.4, 1.6, 1.4, 1.0, 1.6 })
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
    }

    private void AddCell(Grid g, int col, string text, bool bold = false)
    {
        var tb = new TextBlock
        {
            Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(0, 0, 10, 0),
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = (Brush)FindResource(bold ? "TextBrush" : "MutedBrush"),
        };
        if (col > 0 && !bold) tb.Foreground = (Brush)FindResource("TextBrush");
        Grid.SetColumn(tb, col);
        g.Children.Add(tb);
    }

    private static string Fmt(double v) => v switch
    {
        >= 1e6 => v.ToString("0.0E+0", Sv),
        >= 100 => v.ToString("N0", Sv),
        >= 10 => v.ToString("0.0", Sv),
        _ => v.ToString("0.00", Sv),
    };

    private static string FmtBig(double v) => v switch
    {
        >= 1e12 => $"{(v / 1e12).ToString("0.#", Sv)} biljoner",
        >= 1e9 => $"{(v / 1e9).ToString("0.#", Sv)} miljarder",
        >= 1e6 => $"{(v / 1e6).ToString("0.#", Sv)} miljoner",
        _ => v.ToString("N0", Sv),
    };
}
