using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Astronomy.Astro;
using Astronomy.Infrastructure;

namespace Astronomy.Views;

/// <summary>Exoplaneter: katalogen med planetsystem, alla upptäckter i ett diagram och labb för upptäcktsmetoderna.</summary>
public partial class ExoplanetsView : UserControl
{
    private static readonly CultureInfo Sv = new("sv-SE");
    private bool _ready;
    private bool _deepExpanded;

    private static readonly (string Name, double R, double T)[] StarTypes =
    [
        ("Solen (G2V, 5 772 K)", 1.0, 5772),
        ("Röd dvärg som TRAPPIST-1 (M8, 2 560 K)", 0.12, 2560),
        ("Röd dvärg (M3, 3 400 K)", 0.4, 3400),
        ("Orange dvärg (K2, 5 000 K)", 0.75, 5000),
        ("Vit stjärna (A0, 9 600 K)", 2.4, 9600),
    ];

    public ExoplanetsView()
    {
        InitializeComponent();
        var all = ExoplanetCatalog.All;
        CountText.Text = $"{all.Count.ToString("N0", Sv)} bekräftade planeter · Open Exoplanet Catalogue";

        foreach (var f in new[] { "Alla planeter", "I beboelig zon", "Jordlika och superjordar", "Gasjättar", "Transitmetoden", "Radialhastighet",
                                  "Direkt avbildning", "Mikrolinsning", "Närmast (inom 50 ljusår)" })
            FilterBox.Items.Add(f);
        FilterBox.SelectedIndex = 0;
        foreach (var s in new[] { "Närmast först", "Namn", "Nyast upptäckt", "Äldst upptäckt", "Minst först", "Störst först" })
            SortBox.Items.Add(s);
        SortBox.SelectedIndex = 0;
        foreach (var (name, _, _) in StarTypes) TrStar.Items.Add(name);
        TrStar.SelectedIndex = 0;

        Scatter.PlanetPicked += p => ShowScatterInfo(p);

        _ready = true;
        ApplyFilter();
        var start = all.FirstOrDefault(p => p.Name == "TRAPPIST-1 e") ?? all.FirstOrDefault();
        if (start is not null) PlanetList.SelectedItem = start;
        BuildScatterText();
        UpdateTransit();
        UpdateRv();
    }

    // =====================================================================
    //  Flikar
    // =====================================================================

    private void Tab_Checked(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        CatalogPage.Visibility = TabCatalog.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ScatterPage.Visibility = TabScatter.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        TransitPage.Visibility = TabTransit.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        RvPage.Visibility = TabRv.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    // =====================================================================
    //  Katalog
    // =====================================================================

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        if (_ready) ApplyFilter();
    }

    private void ApplyFilter()
    {
        try
        {
            IEnumerable<Exoplanet> q = ExoplanetCatalog.All;
            var text = SearchBox.Text.Trim();
            if (text.Length > 0)
                q = q.Where(p => p.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || p.Star.Contains(text, StringComparison.OrdinalIgnoreCase));
            q = FilterBox.SelectedIndex switch
            {
                1 => q.Where(p => p.InHabitableZone),
                2 => q.Where(p => p.Kind is "Jordlik stenplanet" or "Superjord"),
                3 => q.Where(p => p.Kind == "Gasjätte"),
                4 => q.Where(p => p.Method == "transit"),
                5 => q.Where(p => p.Method == "RV"),
                6 => q.Where(p => p.Method == "imaging"),
                7 => q.Where(p => p.Method == "microlensing"),
                8 => q.Where(p => p.DistLy <= 50),
                _ => q,
            };
            static double Size(Exoplanet p) => !double.IsNaN(p.RadiusEarth) ? p.RadiusEarth : !double.IsNaN(p.MassEarth) ? Math.Cbrt(p.MassEarth) : double.NaN;
            q = SortBox.SelectedIndex switch
            {
                1 => q.OrderBy(p => p.Name, StringComparer.Create(Sv, true)),
                2 => q.OrderByDescending(p => p.Year).ThenBy(p => p.Name),
                3 => q.Where(p => p.Year > 0).OrderBy(p => p.Year).ThenBy(p => p.Name),
                4 => q.Where(p => !double.IsNaN(Size(p))).OrderBy(Size),
                5 => q.Where(p => !double.IsNaN(Size(p))).OrderByDescending(Size),
                _ => q.OrderBy(p => double.IsNaN(p.DistPc) ? double.MaxValue : p.DistPc),
            };
            var list = q.ToList();
            var keep = PlanetList.SelectedItem;
            PlanetList.ItemsSource = list;
            ListCount.Text = $"{list.Count.ToString("N0", Sv)} planeter";
            if (keep is Exoplanet k && list.Contains(k)) PlanetList.SelectedItem = k;
        }
        catch (Exception ex)
        {
            Log.Error("Exoplanetlistan kunde inte filtreras", ex);
        }
    }

    private void PlanetList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PlanetList.SelectedItem is not Exoplanet p) return;
        PlanetList.ScrollIntoView(p);
        SystemView.Show(p);
        Scatter.Selected = p;
        try
        {
            WrapPanel? buttons = null;
            if (Journey.ForExoSystem(p) is { } trip)
            {
                buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 4) };
                var fly = new Button { Content = $"Flyg till {p.Star}", Style = (Style)FindResource("PrimaryButton"), ToolTip = "Res till stjärnan och se planeterna i sina banor" };
                fly.Click += (_, _) => FlyWindow.Open(trip, SolarSystem.Compute(new SkyFrame(DateTime.UtcNow, 59.33, 18.07).T), Window.GetWindow(this));
                buttons.Children.Add(fly);
            }
            InfoRenderer.Render(InfoHost, ObjectInfoBuilder.ForExoplanet(p), _deepExpanded, v => _deepExpanded = v, buttons);
        }
        catch (Exception ex)
        {
            Log.Error("Exoplanetinformationen kunde inte visas", ex);
        }
    }

    /// <summary>Visar en planet i katalogfliken (även om filtret just nu döljer den).</summary>
    private void OpenInCatalog(Exoplanet p)
    {
        if (PlanetList.ItemsSource is IEnumerable<Exoplanet> items && !items.Contains(p))
        {
            SearchBox.Text = "";
            FilterBox.SelectedIndex = 0;
            ApplyFilter();
        }
        TabCatalog.IsChecked = true;
        PlanetList.SelectedItem = p;
    }

    // =====================================================================
    //  Alla upptäckter
    // =====================================================================

    private void Axis_Checked(object sender, RoutedEventArgs e)
    {
        if (_ready) Scatter.ShowRadius = AxisRadius.IsChecked == true;
    }

    private void BuildScatterText()
    {
        ScatterText.Children.Clear();
        InfoRenderer.AddRichText(ScatterText,
            "Varje prick är en planet, färgad efter hur den hittades. Solsystemets planeter är gula ringar.\n\n" +
            "Se hur metoderna hittar olika sorters planeter: transitmetoden (blå) hittar framför allt planeter nära sin stjärna – " +
            "ju närmare, desto större chans att banan råkar gå rakt framför stjärnan sett från oss, och desto oftare sker passagen. " +
            "Radialhastighet (orange) hittar tunga planeter, eftersom de drar mest i stjärnan. Direkt avbildning (rosa) ser bara unga, heta jättar långt från sin stjärna.\n\n" +
            "Det kallas urvalseffekter: diagrammet visar vad vi kan upptäcka, inte hur planetsystem i allmänhet ser ut. " +
            "En kopia av vårt solsystem skulle vara mycket svår att hitta med dagens teknik – jorden ligger i ett nästan tomt hörn.\n\n" +
            "Klicka på en prick för att se planeten.");
        ScatterInfo.Children.Add(new TextBlock { Text = "Ingen planet vald", Style = (Style)FindResource("Muted"), FontSize = 13 });
    }

    private void ShowScatterInfo(Exoplanet p)
    {
        var open = new Button
        {
            Content = "Visa systemet", Style = (Style)FindResource("PrimaryButton"),
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0),
        };
        open.Click += (_, _) => OpenInCatalog(p);
        var info = ObjectInfoBuilder.ForExoplanet(p);
        info.Deep.Clear();
        InfoRenderer.Render(ScatterInfo, info, false, _ => { }, open);
    }

    // =====================================================================
    //  Labb: transit
    // =====================================================================

    private void Transit_Changed(object sender, RoutedEventArgs e)
    {
        if (_ready) UpdateTransit();
    }

    private void TrPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string t } && double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var r))
            TrRadius.Value = Math.Log10(r);
    }

    private bool _trDeepBuilt;

    private void UpdateTransit()
    {
        double rp = Math.Pow(10, TrRadius.Value);
        var (_, rs, ts) = StarTypes[Math.Max(0, TrStar.SelectedIndex)];
        double b = TrImpact.Value;
        Transit.Set(rp, rs, ts, b);
        TrRadiusText.Text = $"{rp.ToString(rp < 10 ? "0.00" : "0.0", Sv)} jordradier";
        TrImpactText.Text = b < 0.05 ? "mitt över" : b > 1 + Transit.K ? "missar stjärnan" : b.ToString("0.00", Sv);
        double k = Transit.K;
        TrResult.Text = Transit.Depth <= 0
            ? "Planeten passerar ovanför stjärnan sett från oss – ingen transit. Bara banor som råkar ligga nästan i vår synlinje ger transiter."
            : $"Rp / R★ = {k.ToString("0.0000", Sv)}\nDjup ≈ (Rp/R★)² = {(k * k * 100).ToString(k * k < 0.001 ? "0.0000" : "0.000", Sv)} %\n" +
              $"Uppmätt i simuleringen: {(Transit.Depth * 100).ToString(Transit.Depth < 0.001 ? "0.0000" : "0.000", Sv)} %" +
              (b > 0.7 ? "\nPlaneten går nära kanten där stjärnan är mörkare – därför blir djupet mindre." : "");

        if (!_trDeepBuilt)
        {
            _trDeepBuilt = true;
            var body = new StackPanel();
            InfoRenderer.AddRichText(body,
                "Hur mycket ljuset minskar beror på hur stor del av stjärnskivan planeten täcker:\n\n" +
                "    djup ≈ (R_planet / R★)²\n\n" +
                "Jupiter framför solen ger 1 %, jorden bara 0,0084 % – som en mygga framför en strålkastare. Pröva jorden framför en röd dvärg: " +
                "stjärnan är så liten att samma planet ger ett mycket större djup. Därför har man hittat många jordstora planeter runt röda dvärgar, som TRAPPIST-1.\n\n" +
                "Randförmörkning: stjärnans kant ser mörkare ut, eftersom vi där ser in i svalare, högre lager. Det ger ljuskurvan dess rundade botten.\n\n" +
                "Sannolikheten att en slumpvis lutad bana ger transit är ungefär R★ / a. För jorden sett från en annan stjärna är den bara 0,5 %. " +
                "Därför bevakade Kepler-teleskopet 150 000 stjärnor samtidigt i fyra år.\n\n" +
                "När planeten passerar kan stjärnljuset också gå genom planetens atmosfär. James Webb-teleskopet har på så sätt mätt koldioxid, vatten och andra molekyler i exoplaneters atmosfärer.");
            TrDeep.Children.Add(new Expander
            {
                Header = new TextBlock { Text = "Fördjupning – fysiken bakom", FontWeight = FontWeights.SemiBold, FontSize = 13 },
                Content = body, Margin = new Thickness(0, 14, 0, 0),
            });
        }
    }

    // =====================================================================
    //  Labb: radialhastighet
    // =====================================================================

    private void Rv_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_ready) UpdateRv();
    }

    private void RvPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string t }) return;
        var v = t.Split(';').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        _ready = false;
        RvMass.Value = Math.Log10(v[0]);
        RvDist.Value = Math.Log10(v[1]);
        RvStar.Value = v[2];
        _ready = true;
        UpdateRv();
    }

    private bool _rvDeepBuilt;

    private void UpdateRv()
    {
        double mpEarth = Math.Pow(10, RvMass.Value);
        double a = Math.Pow(10, RvDist.Value);
        double ms = RvStar.Value;
        double pYears = Math.Sqrt(a * a * a / ms);
        double k = 28.43 * (mpEarth / Exoplanet.EarthMassesPerJupiter) * Math.Pow(ms, -2.0 / 3) * Math.Pow(pYears, -1.0 / 3);
        Rv.K = k;

        RvMassText.Text = mpEarth < 300 ? $"{mpEarth.ToString(mpEarth < 10 ? "0.00" : "0", Sv)} jordmassor" : $"{(mpEarth / Exoplanet.EarthMassesPerJupiter).ToString("0.00", Sv)} Jupitermassor";
        RvDistText.Text = $"{a.ToString(a < 0.1 ? "0.000" : "0.00", Sv)} AU";
        RvStarText.Text = $"{ms.ToString("0.00", Sv)} solmassor";

        string period = pYears < 0.05 ? $"{(pYears * 365.25).ToString("0.0", Sv)} dygn" : pYears < 2 ? $"{(pYears * 365.25).ToString("0", Sv)} dygn" : $"{pYears.ToString("0.0", Sv)} år";
        string detect = k >= 1 ? "Mätbart med dagens bästa spektrografer (HARPS, ESPRESSO når under 1 m/s)."
            : k >= 0.1 ? "Mycket svårt – på gränsen för de allra bästa instrumenten. Stjärnans egen aktivitet stör mer än så."
            : "För litet för dagens instrument.";
        RvResult.Text = $"Omloppstid P = √(a³/M★) = {period}\nStjärnans hastighet K ≈ {Fmt(k)} m/s ({Fmt(k * 3.6)} km/h)\n{detect}";

        if (!_rvDeepBuilt)
        {
            _rvDeepBuilt = true;
            var body = new StackPanel();
            InfoRenderer.AddRichText(body,
                "Planeten och stjärnan går runt den gemensamma tyngdpunkten. Rörelsemängden är lika stor åt båda hållen, så M★·v★ = M_p·v_p – " +
                "en tung stjärna rör sig mycket långsamt. Ur Keplers och Newtons lagar följer (för cirkulär bana sedd från sidan):\n\n" +
                "    K = 28,4 m/s · (M_p / M_J) · (M★ / M☉)^(−2/3) · (P / 1 år)^(−1/3)\n\n" +
                "Hastigheten mäts med dopplereffekten: ljuset från en stjärna som närmar sig pressas ihop mot blått, och från en som avlägsnar sig sträcks det mot rött:\n\n" +
                "    Δλ / λ = v / c\n\n" +
                "Med v = 12,5 m/s (Jupiter–solen) blir förskjutningen 4 · 10⁻⁸ av våglängden – en tusendel av en atoms storlek på spektrografens detektor. " +
                "Därför mäter man tusentals linjer samtidigt och kalibrerar mot laserfrekvenskammar.\n\n" +
                "Michel Mayor och Didier Queloz hittade 1995 den första planeten runt en solliknande stjärna, 51 Pegasi b, med den här metoden och fick Nobelpriset i fysik 2019.\n\n" +
                "Vi vet inte hur banan lutar, så metoden ger minimimassan M·sin i.");
            RvDeep.Children.Add(new Expander
            {
                Header = new TextBlock { Text = "Fördjupning – fysiken bakom", FontWeight = FontWeights.SemiBold, FontSize = 13 },
                Content = body, Margin = new Thickness(0, 14, 0, 0),
            });
        }
    }

    private static string Fmt(double v) => v switch
    {
        >= 100 => v.ToString("N0", Sv),
        >= 1 => v.ToString("0.0", Sv),
        >= 0.01 => v.ToString("0.00", Sv),
        _ => v.ToString("0.0000", Sv),
    };
}
