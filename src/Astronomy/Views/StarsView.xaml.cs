using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Astronomy.Astro;
using Astronomy.Infrastructure;

namespace Astronomy.Views;

/// <summary>Stjärnors liv: HR-diagram, en simulerad stjärna från gasmoln till slutstadium och Jeansmassan.</summary>
public partial class StarsView : UserControl
{
    private static readonly CultureInfo Sv = new("sv-SE");

    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    private List<Stage> _stages = [];
    private double _mass = 1;
    private double _pos;          // skede + andel (t.ex. 2,5 = halvvägs genom tredje skedet)
    private bool _playing;
    private DateTime _lastTick = DateTime.UtcNow;
    private double _anim;
    private bool _ready, _updatingSlider, _deepExpanded = true;
    private int _shownStage = -1;
    private DateTime _lastInfo = DateTime.MinValue;

    public StarsView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => TitlePanel.Width = e.NewSize.Width < Responsive.NarrowPage ? 220 : 300;
        Hr.SizeChanged += (_, e) => HrHint.Visibility = e.NewSize.Width >= 780 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var (name, m) in new (string, double)[]
                 {
                     ("Röd dvärg 0,2", 0.2), ("Solen 1", 1), ("Sirius 2", 2), ("Vega 2,1", 2.1), ("5 M☉", 5),
                     ("Rigel 15", 15), ("Betelgeuse 18", 18), ("Jätte 40", 40),
                 })
        {
            var b = new Button { Content = name, Style = (Style)FindResource("GhostButton"), Padding = new Thickness(6, 2, 6, 2), FontSize = 12 };
            double mm = m;
            b.Click += (_, _) => MassSlider.Value = Math.Log10(mm);
            Presets.Children.Add(b);
        }

        Hr.StarPicked += ShowPicked;
        _timer.Tick += (_, _) => Tick();
        Loaded += (_, _) => { _lastTick = DateTime.UtcNow; _timer.Start(); };
        Unloaded += (_, _) => _timer.Stop();

        _ready = true;
        SetMass(1, startAt: 2);
        UpdateJeans();
    }

    // =====================================================================
    //  Simulering
    // =====================================================================

    private void SetMass(double m, double startAt)
    {
        _mass = m;
        _stages = StellarEvolution.Track(m);
        _pos = Math.Min(startAt, _stages.Count - 0.001);
        MassText.Text = $"{m.ToString(m < 1 ? "0.00" : m < 10 ? "0.0" : "0", Sv)} solmassor";
        FateText.Text = $"Huvudserien i {StellarEvolution.Years(StellarEvolution.MainSequenceYears(m))}. Slutar som {StellarEvolution.Fate(m)}.";

        StageChips.Children.Clear();
        for (int i = 0; i < _stages.Count; i++)
        {
            int idx = i;
            var chip = new System.Windows.Controls.Primitives.ToggleButton
            {
                Content = $"{i + 1}. {_stages[i].Name}", Style = (Style)FindResource("ChipToggle"),
            };
            chip.Click += (_, _) => { SetPlaying(false); _pos = idx + 0.001; Refresh(force: true); };
            StageChips.Children.Add(chip);
        }
        _updatingSlider = true;
        TimeSlider.Maximum = _stages.Count;
        _updatingSlider = false;
        _shownStage = -1;
        Refresh(force: true);
    }

    /// <summary>Hur många sekunder uppspelningen dröjer i ett skede (långa skeden får lite mer tid).</summary>
    private static double SecondsFor(Stage s) => Math.Clamp(1.3 + 0.32 * Math.Log10(Math.Max(s.Years, 0.01)), 1.6, 5.5);

    private void Tick()
    {
        var now = DateTime.UtcNow;
        double dt = Math.Min(0.1, (now - _lastTick).TotalSeconds);
        _lastTick = now;
        _anim += dt;
        if (_playing && _stages.Count > 0)
        {
            int i = Math.Min((int)_pos, _stages.Count - 1);
            _pos += dt / SecondsFor(_stages[i]);
            if (_pos >= _stages.Count - 0.001)
            {
                _pos = _stages.Count - 0.001;
                SetPlaying(false);
            }
            Refresh(force: false);
        }
        else
        {
            // Pulsarens strålar och liknande animeras även när tiden står still.
            var st = Current(out var f);
            if (st is not null && st.Kind is StageKind.NeutronStar) Visual.Set(st, f, _anim);
        }
    }

    private Stage? Current(out double frac)
    {
        frac = 0;
        if (_stages.Count == 0) return null;
        int i = Math.Min((int)_pos, _stages.Count - 1);
        frac = Math.Clamp(_pos - i, 0, 1);
        return _stages[i];
    }

    private void Refresh(bool force)
    {
        try
        {
            var st = Current(out var frac);
            if (st is null) return;
            int idx = _stages.IndexOf(st);
            Hr.SetTrack(_stages, _pos);
            Visual.Set(st, frac, _anim);

            _updatingSlider = true;
            TimeSlider.Value = _pos;
            _updatingSlider = false;

            for (int i = 0; i < StageChips.Children.Count; i++)
                if (StageChips.Children[i] is System.Windows.Controls.Primitives.ToggleButton tb) tb.IsChecked = i == idx;

            if (force || idx != _shownStage || (DateTime.UtcNow - _lastInfo).TotalSeconds > 0.25)
            {
                _shownStage = idx;
                _lastInfo = DateTime.UtcNow;
                BuildStageInfo(st, idx, frac);
            }
        }
        catch (Exception ex)
        {
            Log.Error("Stjärnsimuleringen kunde inte ritas", ex);
        }
    }

    private void BuildStageInfo(Stage st, int idx, double frac)
    {
        var (t, l) = StellarEvolution.PointAt(st, frac);
        double r = StellarEvolution.RadiusAt(st, frac);
        double age = st.StartAge + st.Years * frac;
        var info = new ObjectInfo
        {
            Title = st.Name,
            Subtitle = $"Skede {idx + 1} av {_stages.Count} · stjärna med {_mass.ToString("0.##", Sv)} solmassor",
            Accent = st.Kind is StageKind.Cloud ? Color.FromRgb(150, 110, 200) : st.Kind is StageKind.BlackHole ? Color.FromRgb(255, 160, 80)
                : StarPhysics.ColorFromTemperature(t > 0 ? t : 5772),
        };
        info.Rows.Add(("Ålder", age < 1 ? "nyss bildad" : StellarEvolution.Years(age)));
        info.Rows.Add(("Skedet varar", StellarEvolution.Years(st.Years) + (st.Kind is StageKind.WhiteDwarf or StageKind.NeutronStar or StageKind.BlackHole ? " och längre" : "")));
        if (st.Kind is StageKind.Cloud)
            info.Rows.Add(("Temperatur", "10–20 K (−260 °C)"));
        else if (st.Kind is not StageKind.BlackHole)
        {
            info.Rows.Add(("Yttemperatur", $"{(t >= 100000 ? "över 100 000" : Math.Round(t / 10) * 10 >= 1000 ? (Math.Round(t / 10) * 10).ToString("N0", Sv) : t.ToString("0", Sv))} K"));
            if (!st.OffDiagram) info.Rows.Add(("Utstrålning", $"{FormatNum(l)} × solens"));
            info.Rows.Add(("Radie", r < 0.05 ? $"{(r * 696340).ToString("N0", Sv)} km" : $"{FormatNum(r)} × solens"));
        }
        else
            info.Rows.Add(("Händelsehorisont", $"radie {((st.FixedRadius ?? 0) * 696340).ToString("N0", Sv)} km"));
        info.Rows.Add(("I kärnan", st.Core));
        info.Description = st.Description;
        if (st.Deep.Length > 0) info.Deep.Add(("Fysiken", st.Deep));
        info.Deep.Add(("Massan avgör allt",
            "En stjärnas öde bestäms nästan helt av massan den föds med:\n\n" +
            "    under 0,5 M☉ → röd dvärg, lever biljoner år\n" +
            "    0,5–8 M☉ → röd jätte → planetarisk nebulosa → vit dvärg\n" +
            "    8–25 M☉ → röd superjätte → supernova → neutronstjärna\n" +
            "    över 25 M☉ → supernova eller direkt kollaps → svart hål\n\n" +
            "Gränserna är ungefärliga och beror också på stjärnans sammansättning och hur mycket massa den blåser bort under livet. " +
            "Dra i massreglaget och spela upp igen för att jämföra."));
        InfoRenderer.Render(StageHost, info, _deepExpanded, v => _deepExpanded = v);
    }

    private static string FormatNum(double x) => x switch
    {
        >= 1000 => (Math.Round(x / 10) * 10).ToString("N0", Sv),
        >= 10 => x.ToString("0", Sv),
        >= 1 => x.ToString("0.0", Sv),
        >= 0.01 => x.ToString("0.00", Sv),
        _ => x.ToString("0.0000", Sv),
    };

    private void SetPlaying(bool on)
    {
        _playing = on;
        PlayIcon.Text = on ? "" : "";
        PlayText.Text = on ? "Paus" : "Spela livet";
        _lastTick = DateTime.UtcNow;
    }

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        if (!_playing && _pos >= _stages.Count - 0.01) _pos = 0;
        SetPlaying(!_playing);
    }

    private void Restart_Click(object sender, RoutedEventArgs e)
    {
        _pos = 0;
        SetPlaying(true);
        Refresh(force: true);
    }

    private void MassSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_ready) return;
        double m = Math.Pow(10, MassSlider.Value);
        m = m < 1 ? Math.Round(m, 2) : m < 10 ? Math.Round(m, 1) : Math.Round(m);
        // Behåll ungefär samma skede (huvudserien om man drar under uppspelning).
        SetMass(m, startAt: _playing ? 2 : Math.Min(_pos, 2.0));
    }

    private void TimeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_ready || _updatingSlider) return;
        SetPlaying(false);
        _pos = Math.Min(TimeSlider.Value, _stages.Count - 0.001);
        Refresh(force: false);
    }

    // =====================================================================
    //  Vald stjärna i diagrammet
    // =====================================================================

    private void ShowPicked(Star? s)
    {
        if (s is null) { PickedCard.Visibility = Visibility.Collapsed; return; }
        PickedCard.Visibility = Visibility.Visible;
        PickedHost.Children.Clear();
        double t = StarPhysics.TemperatureFromBV(s.BV);
        double lumBol = StarPhysics.BolometricLuminosity(s, t);
        double r = StarPhysics.RadiusSolar(lumBol, t);
        var (cls, lum) = StarPhysics.ParseSpectrum(s.Spect);
        var info = new ObjectInfo
        {
            Title = s.DisplayName,
            Subtitle = $"Vald i diagrammet · {Constellations.SwedishName(s.Con)}",
            Accent = StarPhysics.ColorFromTemperature(t),
            Description = string.Join(" ", new[] { StarPhysics.LumClassDescription(lum), StarPhysics.ClassDescription(cls) }.Where(x => x.Length > 0)),
        };
        info.Rows.Add(("Yttemperatur", $"≈ {(Math.Round(t / 50) * 50).ToString("N0", Sv)} K"));
        info.Rows.Add(("Utstrålning", $"{FormatNum(lumBol)} × solens"));
        if (!double.IsNaN(r)) info.Rows.Add(("Radie", $"{FormatNum(r)} × solens"));
        info.Rows.Add(("Avstånd", $"{s.DistLy.ToString(s.DistLy < 100 ? "0.0" : "N0", Sv)} ljusår"));
        if (s.Spect.Length > 0) info.Rows.Add(("Spektraltyp", s.Spect));

        // Följ stjärnan: starta simulatorn med en uppskattad massa i det skede stjärnan är i nu.
        var (mass, stage, note) = StellarEvolution.Estimate(s);
        var follow = new Button
        {
            Style = (Style)FindResource("PrimaryButton"), Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Left,
            Content = $"Följ {s.DisplayName} genom livet",
            ToolTip = $"Startar simulatorn med ≈ {mass.ToString("0.#", Sv)} solmassor",
        };
        follow.Click += (_, _) => FollowStar(mass, stage);
        var panel = new StackPanel();
        panel.Children.Add(follow);
        panel.Children.Add(new TextBlock
        {
            Text = $"Uppskattad massa ≈ {mass.ToString("0.#", Sv)} solmassor. {note}",
            Style = (Style)FindResource("Muted"), FontSize = 11.5, Margin = new Thickness(0, 6, 0, 0),
        });
        InfoRenderer.Render(PickedHost, info, false, _ => { }, panel);
        RightScroll.ScrollToTop();
    }

    /// <summary>Startar simulatorn med en stjärna av given massa, placerad i rätt skede – och spelar upp resten av livet.</summary>
    private void FollowStar(double mass, StageKind kind)
    {
        double m = mass < 1 ? Math.Round(mass, 2) : mass < 10 ? Math.Round(mass, 1) : Math.Round(mass);
        _ready = false;
        MassSlider.Value = Math.Log10(m);
        _ready = true;
        var track = StellarEvolution.Track(m);
        int idx = track.FindIndex(st => st.Kind == kind);
        if (idx < 0) idx = track.FindIndex(st => st.Kind == StageKind.MainSequence);
        SetPlaying(false);
        SetMass(m, startAt: Math.Max(0, idx) + 0.5);
    }

    // =====================================================================
    //  Sök och zoom i diagrammet
    // =====================================================================

    private void StarSearch_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Enter) return;
        FindStar();
        e.Handled = true;
    }

    private void StarSearch_Click(object sender, RoutedEventArgs e) => FindStar();

    private void ResetZoom_Click(object sender, RoutedEventArgs e) => Hr.ResetZoom();

    private void FindStar()
    {
        var q = StarSearch.Text.Trim();
        if (q.Length == 0) return;
        bool Usable(Star s) => !double.IsNaN(s.Lum) && s.Lum > 0 && s.DistPc > 0 && !double.IsNaN(s.BV);
        var stars = StarCatalog.Instance.Stars;
        var hit = stars.FirstOrDefault(s => Usable(s) && s.Proper.Equals(q, StringComparison.OrdinalIgnoreCase))
                  ?? stars.FirstOrDefault(s => Usable(s) && s.BayerName.Equals(q, StringComparison.OrdinalIgnoreCase))
                  ?? stars.FirstOrDefault(s => Usable(s) && s.Proper.StartsWith(q, StringComparison.OrdinalIgnoreCase));
        if (hit is null)
        {
            MessageBox.Show($"Hittade ingen stjärna som heter \"{q}\" i diagrammet.\n\nPröva till exempel Betelgeuse, Rigel, Vega, Sirius eller Aldebaran.",
                AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        Hr.FocusStar(hit);
    }

    // =====================================================================
    //  Jeansmassan
    // =====================================================================

    private void Jeans_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_ready) UpdateJeans();
    }

    private bool _jeansDeepBuilt;

    private void UpdateJeans()
    {
        const double k = 1.380649e-23, G = 6.674e-11, mH = 1.6735e-27, mu = 2.33, mSun = 1.989e30, year = 3.156e7;
        double temp = JTemp.Value;
        double n = Math.Pow(10, JDens.Value) * 1e6;          // per m³
        double cloud = Math.Pow(10, JMass.Value);             // solmassor
        double rho = n * mu * mH;
        double mJ = Math.Pow(5 * k * temp / (G * mu * mH), 1.5) * Math.Sqrt(3 / (4 * Math.PI * rho)) / mSun;
        double tff = Math.Sqrt(3 * Math.PI / (32 * G * rho)) / year;

        JTempText.Text = $"{temp:0} K ({temp - 273.15:0} °C)";
        JDensText.Text = $"{FormatPow(Math.Pow(10, JDens.Value))} molekyler/cm³";
        JMassText.Text = $"{FormatPow(cloud)} solmassor";

        bool collapse = cloud > mJ;
        JResult.Text = collapse ? "Molnet kollapsar – stjärnor bildas!" : "Molnet är stabilt – trycket vinner";
        JResult.Foreground = (Brush)FindResource(collapse ? "GoodBrush" : "WarnBrush");
        JDetail.Text = $"Jeansmassan är {FormatPow(mJ)} solmassor. " +
                       (collapse
                           ? $"Molnet är {FormatPow(cloud / mJ)} gånger tyngre och faller ihop på ungefär {StellarEvolution.Years(tff)} (frifallstiden). Det splittras i många klumpar – en hel stjärnhop."
                           : $"Molnet behöver {FormatPow(mJ / cloud)} gånger mer massa, bli kallare eller tätare för att kollapsa. En stötvåg från en supernova kan pressa ihop det.");

        if (!_jeansDeepBuilt)
        {
            _jeansDeepBuilt = true;
            var body = new StackPanel();
            InfoRenderer.AddRichText(body,
                "James Jeans räknade 1902 ut när gravitationen vinner över gasens värmerörelse. Lägesenergin måste vara större än rörelseenergin. Det ger Jeansmassan:\n\n" +
                "    M_J = (5kT / (G·μ·m_H))^(3/2) · (3 / (4πρ))^(1/2)\n\n" +
                "Varmare gas (större T) rör sig snabbare och står emot bättre – Jeansmassan växer. Tätare gas (större ρ) gör gravitationen starkare – Jeansmassan minskar. " +
                "Därför bildas stjärnor i de kallaste och tätaste molnen, som Orionnebulosan.\n\n" +
                "μ = 2,33 är medelmassan per partikel i ett moln av vätemolekyler och helium, uttryckt i väteatommassor.");
            JDeep.Children.Add(new Expander
            {
                Header = new TextBlock { Text = "Fördjupning – fysiken bakom", FontWeight = FontWeights.SemiBold, FontSize = 13 },
                Content = body, Margin = new Thickness(0, 10, 0, 0),
            });
        }
    }

    private static string FormatPow(double x) => x switch
    {
        >= 1e6 => $"{x / 1e6:0.#} miljoner",
        >= 1000 => (Math.Round(x / 10) * 10).ToString("N0", Sv),
        >= 10 => x.ToString("0", Sv),
        >= 1 => x.ToString("0.0", Sv),
        _ => x.ToString("0.00", Sv),
    };
}
