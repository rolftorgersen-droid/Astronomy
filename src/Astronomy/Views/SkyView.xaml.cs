using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Astronomy.Astro;
using Astronomy.Infrastructure;
using Astronomy.Services;

namespace Astronomy.Views;

/// <summary>Himlen just nu – eller vid vilken tid som helst – för vald ort.</summary>
public partial class SkyView : UserControl
{
    private static readonly CultureInfo Sv = new("sv-SE");

    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    private DateTime _simUtc = DateTime.UtcNow;
    private bool _live = true;
    private bool _playing;
    private double _speed = 3600;
    private DateTime _lastTick = DateTime.UtcNow;
    private DateTime _lastRecompute = DateTime.MinValue;
    private DateTime _infoBuiltReal = DateTime.MinValue;
    private DateTime _infoBuiltSim = DateTime.MinValue;
    private bool _deepExpanded;
    private bool _follow;
    private bool _loading = true;

    /// <summary>I smala fönster får sökraden en egen rad, så att knapparna för vad som visas inte staplas på höjden.</summary>
    private void FitPage(double width)
    {
        bool narrow = width < Responsive.NarrowPage;
        DockPanel.SetDock(SearchPanel, narrow ? Dock.Top : Dock.Right);
        SearchPanel.Margin = new Thickness(0, 0, 0, narrow ? 8 : 0);
        DatePanel.MinWidth = narrow ? 250 : 330;
    }

    /// <summary>När himlen är liten göms hjälptexter som annars hamnar ovanpå knapparna.</summary>
    private void FitSky(double width)
    {
        static Visibility Show(bool show) => show ? Visibility.Visible : Visibility.Collapsed;
        HintText.Opacity = width >= 820 ? 1 : 0;   // Visibility styrs av om man börjat titta runt
        LookLabel.Visibility = Show(width >= 600);
        FullscreenButtonText.Visibility = WallpaperButtonText.Visibility = Show(width >= 800);
    }

    private City _city = Cities.Default;
    private SkyFrame _frame;
    private List<BodyState> _bodies;

    public SkyView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => FitPage(e.NewSize.Width);
        Sky.SizeChanged += (_, e) => FitSky(e.NewSize.Width);
        var s = AppSettings.Current;

        _city = Cities.Find(s.City);
        CityBox.ItemsSource = Cities.All;
        CityBox.SelectedItem = _city;

        ChipLines.IsChecked = s.ShowConstellationLines;
        ChipMilkyWay.IsChecked = s.ShowMilkyWay;
        ChipSmall.IsChecked = s.ShowSmallBodies;
        MagSlider.Value = s.StarMagLimit;
        MagText.Text = s.StarMagLimit.ToString("0.0", CultureInfo.GetCultureInfo("sv-SE"));
        MwSlider.Value = s.MilkyWayStrength;
        ChipConNames.IsChecked = s.ShowConstellationNames;
        ChipStarNames.IsChecked = s.ShowStarNames;
        ChipEcliptic.IsChecked = s.ShowEcliptic;
        ChipDso.IsChecked = s.ShowDeepSky;
        ChipSat.IsChecked = s.ShowSatellites;
        ChipAltAz.IsChecked = s.ShowAltAzGrid;
        ChipEq.IsChecked = s.ShowEquatorialGrid;
        ChipBelow.IsChecked = s.ShowBelowHorizon;
        ChipRealistic.IsChecked = s.RealisticSky;
        ChipNight.IsChecked = s.NightMode;

        foreach (var (text, sec) in new (string, double)[]
                 {
                     ("Realtid", 1), ("1 minut / sekund", 60), ("10 minuter / sekund", 600), ("1 timme / sekund", 3600),
                     ("6 timmar / sekund", 21600), ("1 dygn / sekund", 86400), ("1 vecka / sekund", 604800),
                     ("Baklänges 1 h/s", -3600), ("Baklänges 1 dygn/s", -86400),
                 })
            SpeedBox.Items.Add(new ComboBoxItem { Content = text, Tag = sec });
        SpeedBox.SelectedIndex = 3;

        foreach (var inst in Instrument.All) InstrumentBox.Items.Add(inst?.Short ?? "Blotta ögat");
        InstrumentBox.SelectedIndex = 0;

        Sky.ViewAz = s.ViewAz;
        Sky.ViewAlt = s.ViewAlt;
        Sky.Fov = s.ViewFov;
        Sky.SelectionChanged += _ => { HintText.Visibility = Visibility.Collapsed; BuildInfo(); };
        Sky.ViewChanged += () => HintText.Visibility = Visibility.Collapsed;
        SkyScreens.Changed += UpdateWallpaperButton;
        // Stillastående tid går vidare i realtid i helskärm; uppspelad tid behåller sin hastighet.
        SkyScreens.AppClock = () => (_live ? DateTime.UtcNow : _simUtc, !_live && _playing ? _speed : 1);
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F11) { ShowFullscreenHere(); e.Handled = true; }
        };

        _frame = new SkyFrame(_simUtc, _city.Lat, _city.Lon);
        _bodies = SolarSystem.Compute(_frame.T);

        _timer.Tick += (_, _) => Tick();
        Loaded += (_, _) =>
        {
            _lastTick = DateTime.UtcNow;
            _timer.Start();
            Recompute(force: true);
            _ = SatelliteService.Instance.EnsureLoadedAsync();
            _ = SmallBodyService.Instance.EnsureLoadedAsync();
        };
        SatelliteService.Instance.Updated += () => Dispatcher.BeginInvoke(() => Recompute(force: true));
        SmallBodyService.Instance.Updated += () => Dispatcher.BeginInvoke(() => Recompute(force: true));
        Unloaded += (_, _) => { _timer.Stop(); SaveState(); };

        _loading = false;
        Recompute(force: true);
    }

    /// <summary>Visar himlen vid en viss tid och väljer (och centrerar) ett objekt.</summary>
    public void GoTo(DateTime utc, SkySelection? target)
    {
        _live = false;
        SetPlaying(false);
        _simUtc = utc;
        Recompute(force: true);
        if (target is not null) SelectAndCenter(target);
    }

    /// <summary>Sparar blickriktning och val (anropas också när programmet stängs).</summary>
    public void SaveState()
    {
        var s = AppSettings.Current;
        s.ViewAz = Sky.ViewAz;
        s.ViewAlt = Sky.ViewAlt;
        s.ViewFov = Sky.Fov;
        s.City = _city.Name;
        s.Save();
    }

    // =====================================================================
    //  Tid
    // =====================================================================

    private void Tick()
    {
        var now = DateTime.UtcNow;
        var dt = now - _lastTick;
        _lastTick = now;

        if (_live)
        {
            if ((now - _lastRecompute).TotalSeconds < 1) return;
            _simUtc = now;
        }
        else if (_playing)
        {
            try { _simUtc = _simUtc.AddSeconds(dt.TotalSeconds * _speed); }
            catch (ArgumentOutOfRangeException) { SetPlaying(false); }
            if (_simUtc.Year < 1600 || _simUtc.Year > 2400)
            {
                _simUtc = _simUtc.Year < 1600 ? new DateTime(1600, 1, 1, 0, 0, 0, DateTimeKind.Utc) : new DateTime(2400, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                SetPlaying(false);
            }
        }
        else return;
        Recompute(force: false);
    }

    private void Recompute(bool force)
    {
        try
        {
            _lastRecompute = DateTime.UtcNow;
            _frame = new SkyFrame(_simUtc, _city.Lat, _city.Lon);
            _bodies = SolarSystem.Compute(_frame.T);
            if (_follow && Sky.Selected is { } sel && Topocentric.HorizonOf(sel, _frame, _bodies) is { } h)
                Sky.LookAt(SkyFrame.Refract(h));
            Sky.Satellites = AppSettings.Current.ShowSatellites ? ComputeSatellites() : [];
            Sky.Update(_frame, _bodies);
            UpdateHeader();

            // Panelerna byggs om när tiden har ändrats märkbart, men högst en gång per sekund.
            bool due = (DateTime.UtcNow - _infoBuiltReal).TotalSeconds >= 1 && Math.Abs((_simUtc - _infoBuiltSim).TotalSeconds) >= 30;
            if (force || due)
            {
                BuildInfo();
                BuildBodyList();
                BuildStatus();
            }
        }
        catch (Exception ex)
        {
            Log.Error("Himlen kunde inte beräknas", ex);
        }
    }

    private List<SatLook> ComputeSatellites()
    {
        var list = new List<SatLook>();
        var sats = SatelliteService.Instance.All;
        if (sats.Count == 0) return list;
        var sun = SatelliteService.SunDir(_frame);
        foreach (var sat in sats)
            if (SatelliteService.Look(sat, _simUtc, _city.Lat, _city.Lon, sun) is { } look && look.AltDeg > -5)
                list.Add(look);
        return list;
    }

    private void UpdateHeader()
    {
        var local = _frame.Local;
        var text = local.ToString("dddd d MMMM yyyy  HH:mm:ss", Sv);
        DateText.Text = char.ToUpper(text[0], Sv) + text[1..];
        LiveBadge.Visibility = _live ? Visibility.Visible : Visibility.Collapsed;

        var parts = new List<string> { _city.Name, Twilight(Sky.SunAltitude) };
        if (_playing) parts.Add($"Tiden går: {((ComboBoxItem)SpeedBox.SelectedItem).Content}");
        if (local.Year is < 1800 or > 2050) parts.Add("⚠ planetlägena är osäkra utanför åren 1800–2050");
        SubText.Text = string.Join("  ·  ", parts);
        UpdateDaylight();

        if (!DateInput.IsKeyboardFocusWithin)
            DateInput.Text = local.ToString("yyyy-MM-dd HH:mm", Sv);
    }

    private bool _daylightHidden;

    /// <summary>Visar en förklaring när dagsljuset döljer stjärnorna, så att det inte ser ut som ett fel.</summary>
    private void UpdateDaylight()
    {
        double sun = Sky.SunAltitude;
        bool show = AppSettings.Current.RealisticSky && sun > -6 && Sky.Eyepiece is null && _tour is null && !_daylightHidden;
        DaylightPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (show)
            DaylightText.Text = sun >= 0
                ? "Solen är uppe, så stjärnorna syns inte – precis som i verkligheten."
                : "Himlen är fortfarande ljus, så bara de allra ljusaste stjärnorna syns.";
    }

    private void ShowStars_Click(object sender, RoutedEventArgs e)
    {
        ChipRealistic.IsChecked = false;
        Chip_Click(ChipRealistic, e);
    }

    private void HideDaylight_Click(object sender, RoutedEventArgs e)
    {
        _daylightHidden = true;
        UpdateDaylight();
    }

    private static string Twilight(double sunAlt) => sunAlt switch
    {
        >= 0 => "Dag",
        >= -6 => "Borgerlig skymning",
        >= -12 => "Nautisk skymning",
        >= -18 => "Astronomisk skymning",
        _ => "Natt",
    };

    private void Step_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } || !int.TryParse(tag, CultureInfo.InvariantCulture, out var minutes)) return;
        if (_live) _simUtc = DateTime.UtcNow;
        _live = false;
        try { _simUtc = _simUtc.AddMinutes(minutes); } catch (ArgumentOutOfRangeException) { }
        Recompute(force: true);
    }

    private void Now_Click(object sender, RoutedEventArgs e)
    {
        _live = true;
        SetPlaying(false);
        _simUtc = DateTime.UtcNow;
        Recompute(force: true);
    }

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        if (_live) { _simUtc = DateTime.UtcNow; _live = false; }
        SetPlaying(!_playing);
        Recompute(force: true);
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
        if (SpeedBox.SelectedItem is ComboBoxItem { Tag: double sec }) _speed = sec;
    }

    private void DateInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        string[] formats = ["yyyy-MM-dd HH:mm", "yyyy-MM-dd H:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd", "yyyy-MM-dd HH"];
        if (DateTime.TryParseExact(DateInput.Text.Trim(), formats, Sv, DateTimeStyles.None, out var local) && local.Year is >= 1600 and <= 2400)
        {
            try
            {
                _simUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), TimeZoneInfo.Local);
            }
            catch (ArgumentException)
            {
                // Tiden finns inte (sommartidsomställningen) – ta timmen efter.
                _simUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local.AddHours(1), DateTimeKind.Unspecified), TimeZoneInfo.Local);
            }
            _live = false;
            SetPlaying(false);
            Keyboard.ClearFocus();
            Recompute(force: true);
        }
        else
        {
            MessageBox.Show("Skriv datum och tid som 2026-12-24 20:00 (åren 1600–2400).", AppInfo.Name,
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        e.Handled = true;
    }

    // =====================================================================
    //  Plats, visning och sök
    // =====================================================================

    private void CityBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CityBox.SelectedItem is not City c) return;
        _city = c;
        if (_loading) return;
        AppSettings.Current.City = c.Name;
        AppSettings.Current.Save();
        Recompute(force: true);
    }

    private void Chip_Click(object sender, RoutedEventArgs e)
    {
        var s = AppSettings.Current;
        s.ShowConstellationLines = ChipLines.IsChecked == true;
        s.ShowMilkyWay = ChipMilkyWay.IsChecked == true;
        s.ShowSmallBodies = ChipSmall.IsChecked == true;
        s.ShowConstellationNames = ChipConNames.IsChecked == true;
        s.ShowStarNames = ChipStarNames.IsChecked == true;
        s.ShowEcliptic = ChipEcliptic.IsChecked == true;
        s.ShowDeepSky = ChipDso.IsChecked == true;
        s.ShowSatellites = ChipSat.IsChecked == true;
        s.ShowAltAzGrid = ChipAltAz.IsChecked == true;
        s.ShowEquatorialGrid = ChipEq.IsChecked == true;
        s.ShowBelowHorizon = ChipBelow.IsChecked == true;
        s.RealisticSky = ChipRealistic.IsChecked == true;
        s.NightMode = ChipNight.IsChecked == true;
        s.Save();
        Sky.RefreshStyle();
        if (ReferenceEquals(sender, ChipRealistic)) _daylightHidden = false;
        UpdateDaylight();
    }

    private double _fovBeforeInstrument = 100;

    private void InstrumentBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        var inst = Instrument.All[Math.Max(0, InstrumentBox.SelectedIndex)];
        if (inst is not null && Sky.Eyepiece is null) _fovBeforeInstrument = Sky.Fov;
        Sky.Eyepiece = inst;
        Sky.Fov = inst is null ? _fovBeforeInstrument : Sky.EyepieceFov(inst);
        UpdateDaylight();
        HintText.Visibility = Visibility.Collapsed;
        BuildInstrumentCard(inst);
    }

    private void BuildInstrumentCard(Instrument? inst)
    {
        InstrumentCard.Visibility = inst is null ? Visibility.Collapsed : Visibility.Visible;
        if (inst is null) return;
        var info = new ObjectInfo { Title = inst.Name, Subtitle = "Så här ser himlen ut genom instrumentet", Accent = Color.FromRgb(200, 210, 235) };
        info.Rows.Add(("Öppning", $"{inst.ApertureMm} mm"));
        info.Rows.Add(("Förstoring", $"{inst.Magnification}×"));
        info.Rows.Add(("Synfält", $"{inst.FovDeg.ToString("0.0#", Sv)}° ({(inst.FovDeg / 0.52).ToString("0.#", Sv)} fullmånar)"));
        info.Rows.Add(("Ljusinsamling", $"{inst.LightGain.ToString("N0", Sv)} gånger ögat"));
        info.Rows.Add(("Svagaste stjärnor", $"magnitud ≈ {inst.LimitMag.ToString("0.0", Sv)} (programmets katalog går till 8)"));
        info.Rows.Add(("Upplösning", $"≈ {inst.DawesArcsec.ToString("0.0", Sv)}″ (ögat ≈ 60″)"));
        info.Description = inst.FocalMm > 0
            ? "Pröva Orionnebulosan (M42), Andromedagalaxen (M31), Plejaderna (M45) eller Jupiter. Nebulosor och galaxer ser ut som gråa dimfläckar – ögat ser inte färger i mörker; färgerna på foton kommer från lång exponering."
            : "En kikare är perfekt för stora objekt: Plejaderna, Andromedagalaxen, Vintergatans stjärnfält och månens kratrar. Förstoringen är liten, så synfältet är stort och bilden ljusstark.";
        info.Deep.Add(("Förstoring och synfält",
            "Ett teleskops förstoring är objektivets brännvidd delat med okularets:\n\n" +
            "    förstoring = f_objektiv / f_okular" + (inst.FocalMm > 0 ? $" = {inst.FocalMm} / {inst.EyepieceMm} = {inst.Magnification}×" : "") + "\n\n" +
            "Synfältet blir ungefär okularets skenbara synfält delat med förstoringen. Mer förstoring ger alltså mindre synfält – och mörkare bild."));
        info.Deep.Add(("Öppningen är viktigast",
            "Hur mycket ljus som samlas beror på öppningens area. Jämfört med ögats pupill (≈ 7 mm i mörker):\n\n" +
            $"    (D / 7 mm)² = ({inst.ApertureMm} / 7)² ≈ {inst.LightGain.ToString("N0", Sv)}\n\n" +
            $"Varje faktor 2,512 i ljus ger en magnitud till: 5 · log₁₀({inst.ApertureMm}/7) ≈ {(5 * Math.Log10(inst.ApertureMm / 7.0)).ToString("0.0", Sv)} magnituder svagare än blotta ögat.\n\n" +
            "Öppningen bestämmer också den finaste detalj som kan ses (ljusets böjning, diffraktion). Dawes gräns:\n\n" +
            $"    θ ≈ 116″ / D(mm) = {inst.DawesArcsec.ToString("0.00", Sv)}″\n\n" +
            $"Utgångspupillen är {inst.ExitPupilMm.ToString("0.0", Sv)} mm – ljusknippet som går in i ögat. Är den större än din pupill går ljus förlorat."));
        InfoRenderer.Render(InstrumentHost, info, false, _ => { });
    }

    // ---------------------------------------------------------------- Helskärm och skrivbordsbakgrund

    private void Fullscreen_Click(object sender, RoutedEventArgs e)
    {
        if (DesktopScreens.All().Count > 1) OpenScreensDialog(wallpaper: false);
        else ShowFullscreenHere();
    }

    private void Wallpaper_Click(object sender, RoutedEventArgs e) => OpenScreensDialog(wallpaper: true);

    private void ShowFullscreenHere()
    {
        var win = Window.GetWindow(this);
        var screen = DesktopScreens.ScreenOf(win is null ? IntPtr.Zero : new System.Windows.Interop.WindowInteropHelper(win).Handle);
        SkyScreens.ShowFullscreen([screen], ScreenView.SameAsApp, Sky.ViewAz, Sky.ViewAlt, Sky.Fov);
    }

    private void OpenScreensDialog(bool wallpaper)
    {
        var dlg = new SkyScreensDialog(Sky.ViewAz, Sky.ViewAlt, Sky.Fov, wallpaper) { Owner = Window.GetWindow(this) };
        dlg.ShowDialog();
    }

    private void UpdateWallpaperButton() =>
        WallpaperButtonText.Text = SkyScreens.WallpaperActive ? "Bakgrunden är på" : "Skrivbordsbakgrund";

    // ---------------------------------------------------------------- Guidade turer

    private Tour? _tour;
    private int _tourStep;

    public void StartTour(Tour tour)
    {
        _tour = tour;
        _tourStep = 0;
        TourPanel.Visibility = Visibility.Visible;
        ApplyTourStep();
        UpdateDaylight();
    }

    private void ApplyTourStep()
    {
        if (_tour is null) return;
        var st = _tour.Steps[_tourStep];
        var target = st.Target?.Invoke();
        if (st.Time is not null) GoTo(st.Time(), target);
        else if (target is not null) SelectAndCenter(target);
        if (target is null) Sky.Selected = null;
        if (!double.IsNaN(st.Az)) Sky.ViewAz = st.Az;
        if (!double.IsNaN(st.Alt)) Sky.ViewAlt = st.Alt;
        if (!double.IsNaN(st.Fov)) Sky.Fov = st.Fov;
        HintText.Visibility = Visibility.Collapsed;
        TourStepText.Text = $"{_tour.Title.ToUpperInvariant()} · STEG {_tourStep + 1} AV {_tour.Steps.Count}";
        TourTitle.Text = st.Title;
        TourText.Text = st.Text;
        TourPrev.IsEnabled = _tourStep > 0;
        TourNext.Content = _tourStep < _tour.Steps.Count - 1 ? "Nästa →" : "Klar";
        TourFly.Visibility = st.OfferFly && target is not null && Journey.Create(target, _bodies, null) is not null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void TourPrev_Click(object sender, RoutedEventArgs e) { if (_tourStep > 0) { _tourStep--; ApplyTourStep(); } }

    private void TourNext_Click(object sender, RoutedEventArgs e)
    {
        if (_tour is null) return;
        if (_tourStep < _tour.Steps.Count - 1) { _tourStep++; ApplyTourStep(); }
        else TourEnd_Click(sender, e);
    }

    private void TourFly_Click(object sender, RoutedEventArgs e)
    {
        if (_tour?.Steps[_tourStep].Target?.Invoke() is { } t && Journey.Create(t, _bodies, BuildInfoFor(t)) is { } trip)
            FlyWindow.Open(trip, _bodies, Window.GetWindow(this));
    }

    private ObjectInfo? BuildInfoFor(SkySelection sel)
    {
        try
        {
            return sel switch
            {
                { Star: { } s } => ObjectInfoBuilder.ForStar(s, _frame, _city),
                { Dso: { } d } => ObjectInfoBuilder.ForDso(d, _frame, _city),
                { Body: { } b } => ObjectInfoBuilder.ForBody(_bodies.First(x => ReferenceEquals(x.Info, b)), _frame, _city, _bodies),
                _ => null,
            };
        }
        catch (Exception) { return null; }
    }

    private void TourEnd_Click(object sender, RoutedEventArgs e)
    {
        _tour = null;
        TourPanel.Visibility = Visibility.Collapsed;
        UpdateDaylight();
    }

    private void MagSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (MagText is null) return;
        AppSettings.Current.StarMagLimit = e.NewValue;
        MagText.Text = e.NewValue.ToString("0.0", CultureInfo.GetCultureInfo("sv-SE"));
        Sky?.InvalidateVisual();
        AppSettings.Current.Save();
    }

    private void MwSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        AppSettings.Current.MilkyWayStrength = e.NewValue;
        Sky?.InvalidateVisual();
        AppSettings.Current.Save();
    }

    private void Look_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag }) return;
        switch (tag)
        {
            case "zenith": Sky.ViewAlt = 89.5; Sky.Fov = Math.Max(Sky.Fov, 120); break;
            case "all": Sky.ViewAlt = 35; Sky.Fov = 170; break;
            default:
                Sky.ViewAz = double.Parse(tag, CultureInfo.InvariantCulture);
                Sky.ViewAlt = 25;
                break;
        }
        HintText.Visibility = Visibility.Collapsed;
    }

    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        Search();
        e.Handled = true;
    }

    private void Search_Click(object sender, RoutedEventArgs e) => Search();

    private static readonly Dictionary<string, string> BodyAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sol"] = "sun", ["solen"] = "sun", ["sun"] = "sun", ["måne"] = "moon", ["månen"] = "moon", ["moon"] = "moon",
        ["merkurius"] = "mercury", ["mercury"] = "mercury", ["venus"] = "venus", ["mars"] = "mars",
        ["jupiter"] = "jupiter", ["saturnus"] = "saturn", ["saturn"] = "saturn", ["uranus"] = "uranus",
        ["neptunus"] = "neptune", ["neptune"] = "neptune",
    };

    private void Search()
    {
        var q = SearchBox.Text.Trim();
        if (q.Length == 0) return;
        SkySelection? found = null;

        if (q.Equals("ISS", StringComparison.OrdinalIgnoreCase) || q.StartsWith("rymdstation", StringComparison.OrdinalIgnoreCase))
            found = SatelliteService.Instance.Iss is { } iss ? new SkySelection(Sat: iss) : null;
        if (q.Equals("Tiangong", StringComparison.OrdinalIgnoreCase))
            found = SatelliteService.Instance.Tiangong is { } css ? new SkySelection(Sat: css) : null;
        if (found is null && BodyAliases.TryGetValue(q, out var id))
            found = new SkySelection(Body: SolarSystem.All.First(b => b.Id == id));

        var stars = StarCatalog.Instance.Stars;
        found ??= stars.FirstOrDefault(s => s.Proper.Equals(q, StringComparison.OrdinalIgnoreCase)) is { } st1 ? new SkySelection(Star: st1) : null;
        found ??= Constellations.All.FirstOrDefault(c =>
                c.Swedish.Equals(q, StringComparison.OrdinalIgnoreCase) || c.Latin.Equals(q, StringComparison.OrdinalIgnoreCase) ||
                c.Abbr.Equals(q, StringComparison.OrdinalIgnoreCase)) is { } con1 ? new SkySelection(Constellation: con1) : null;
        found ??= DeepSky.Find(q) is { } dso ? new SkySelection(Dso: dso) : null;
        found ??= stars.FirstOrDefault(s =>
                s.BayerName.Equals(q, StringComparison.OrdinalIgnoreCase) ||
                (s.Hip > 0 && q.Equals($"HIP {s.Hip}", StringComparison.OrdinalIgnoreCase))) is { } st2 ? new SkySelection(Star: st2) : null;
        found ??= stars.FirstOrDefault(s => s.Proper.StartsWith(q, StringComparison.OrdinalIgnoreCase)) is { } st3 ? new SkySelection(Star: st3) : null;
        found ??= Constellations.All.FirstOrDefault(c => c.Swedish.StartsWith(q, StringComparison.OrdinalIgnoreCase) ||
                                                          c.Latin.StartsWith(q, StringComparison.OrdinalIgnoreCase)) is { } con2
            ? new SkySelection(Constellation: con2) : null;

        if (found is null)
        {
            MessageBox.Show($"Hittade inget som heter \"{q}\".\n\nPröva till exempel Vega, Sirius, Mars, Månen, Orion, M42 eller Andromedagalaxen.",
                AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        SelectAndCenter(found);
    }

    private void SelectAndCenter(SkySelection sel)
    {
        Sky.Selected = sel;
        if (Topocentric.HorizonOf(sel, _frame, _bodies) is { } h)
        {
            Sky.LookAt(SkyFrame.Refract(h));
            if (Sky.Eyepiece is null && sel.Body is null && sel.Constellation is null) Sky.Fov = Math.Min(Sky.Fov, sel.Dso is { SizeArcmin: > 0 } d ? Math.Max(8, d.SizeArcmin / 60 * 8) : 70);
        }
    }

    // =====================================================================
    //  Informationspanelen
    // =====================================================================

    private void BuildInfo()
    {
        _infoBuiltReal = DateTime.UtcNow;
        _infoBuiltSim = _simUtc;
        InfoHost.Children.Clear();
        var sel = Sky.Selected;
        if (sel is null)
        {
            InfoHost.Children.Add(new TextBlock { Text = "Välj ett objekt", Style = (Style)FindResource("H2"), FontSize = 17 });
            InfoHost.Children.Add(new TextBlock
            {
                Style = (Style)FindResource("Muted"), Margin = new Thickness(0, 8, 0, 0), FontSize = 13,
                Text = "Klicka på en stjärna, planet eller stjärnbild på himlen – eller sök efter den ovanför. " +
                       "Här visas var den står, när den går upp och ned och vad den är för något.\n\n" +
                       "Under Fördjupning finns fysiken bakom, med formler och uträkningar för just det objektet.",
            });
            return;
        }

        ObjectInfo info;
        try
        {
            info = sel switch
            {
                { Star: { } s } => ObjectInfoBuilder.ForStar(s, _frame, _city),
                { Body: { } b } => ObjectInfoBuilder.ForBody(_bodies.First(x => ReferenceEquals(x.Info, b)), _frame, _city, _bodies),
                { Dso: { } d } => ObjectInfoBuilder.ForDso(d, _frame, _city),
                { Small: { } sb } => ObjectInfoBuilder.ForSmallBody(sb, _frame, _city),
                { Sat: { } sat } => SatelliteService.Look(sat, _simUtc, _city.Lat, _city.Lon) is { } look
                    ? ObjectInfoBuilder.ForSatellite(look, _city) : new ObjectInfo { Title = sat.Tle.Name, Description = "Läget kan inte räknas ut – banelementen är för gamla." },
                { Constellation: { } c } => ObjectInfoBuilder.ForConstellation(c, _frame, _city),
                _ => new ObjectInfo { Title = sel.Name },
            };
        }
        catch (Exception ex)
        {
            Log.Error("Informationen kunde inte tas fram", ex);
            InfoHost.Children.Add(new TextBlock { Text = sel.Name, Style = (Style)FindResource("H2") });
            InfoHost.Children.Add(new TextBlock { Text = "Informationen kunde inte tas fram.", Style = (Style)FindResource("Muted") });
            return;
        }

        // Rubrik med färgprick
        var head = new DockPanel();
        head.Children.Add(new Ellipse
        {
            Width = 14, Height = 14, Margin = new Thickness(0, 4, 10, 0), VerticalAlignment = VerticalAlignment.Top,
            Fill = new SolidColorBrush(info.Accent),
        });
        head.Children.Add(new TextBlock { Text = info.Title, FontSize = 20, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        InfoHost.Children.Add(head);
        if (info.Subtitle.Length > 0)
            InfoHost.Children.Add(new TextBlock { Text = info.Subtitle, Style = (Style)FindResource("Muted"), Margin = new Thickness(24, 2, 0, 0) });

        // Knappar
        var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 4) };
        var center = new Button { Content = "Centrera", Style = (Style)FindResource("ToolButton"), Margin = new Thickness(0, 0, 6, 6) };
        center.Click += (_, _) => SelectAndCenter(sel);
        buttons.Children.Add(center);
        var follow = new ToggleButton { Content = "Följ när tiden går", Style = (Style)FindResource("ChipToggle"), IsChecked = _follow, Margin = new Thickness(0, 0, 6, 6) };
        follow.Click += (_, _) => { _follow = follow.IsChecked == true; if (_follow) SelectAndCenter(sel); };
        buttons.Children.Add(follow);
        if (Journey.Create(sel, _bodies, info) is { } trip)
        {
            var fly = new Button { Content = "Flyg dit", Style = (Style)FindResource("PrimaryButton"), Margin = new Thickness(0, 0, 6, 6), ToolTip = "Res till objektet – och se hur lång tid det skulle ta på riktigt" };
            fly.Click += (_, _) => FlyWindow.Open(trip, _bodies, Window.GetWindow(this));
            buttons.Children.Add(fly);
        }
        var clear = new Button { Content = "Avmarkera", Style = (Style)FindResource("GhostButton"), Margin = new Thickness(0, 0, 0, 6) };
        clear.Click += (_, _) => { _follow = false; Sky.Selected = null; };
        buttons.Children.Add(clear);
        InfoHost.Children.Add(buttons);

        InfoHost.Children.Add(Table(info.Rows));
        if (info.Facts.Count > 0)
        {
            InfoHost.Children.Add(new TextBlock { Text = "FAKTA", Style = (Style)FindResource("Label"), Margin = new Thickness(0, 14, 0, 6) });
            InfoHost.Children.Add(Table(info.Facts));
        }
        if (info.Description.Length > 0)
            InfoHost.Children.Add(new TextBlock
            {
                Text = info.Description, TextWrapping = TextWrapping.Wrap, FontSize = 13, LineHeight = 19,
                Foreground = (Brush)FindResource("TextBrush"), Margin = new Thickness(0, 14, 0, 0),
            });

        foreach (var (heading, text) in info.Sections)
        {
            InfoHost.Children.Add(new TextBlock { Text = heading, Style = (Style)FindResource("Label"), Margin = new Thickness(0, 16, 0, 6) });
            var sec = new StackPanel();
            InfoRenderer.AddRichText(sec, text);
            InfoHost.Children.Add(sec);
        }
        if (info.Deep.Count > 0)
        {
            var body = new StackPanel { Margin = new Thickness(2, 4, 2, 0) };
            foreach (var (heading, text) in info.Deep)
            {
                body.Children.Add(new TextBlock { Text = heading, Style = (Style)FindResource("H2"), Margin = new Thickness(0, 12, 0, 6) });
                AddRichText(body, text);
            }
            var exp = new Expander
            {
                Header = new TextBlock { Text = "Fördjupning – fysiken bakom", FontWeight = FontWeights.SemiBold, FontSize = 13.5 },
                Content = body, IsExpanded = _deepExpanded, Margin = new Thickness(0, 16, 0, 0),
            };
            exp.Expanded += (_, _) => _deepExpanded = true;
            exp.Collapsed += (_, _) => _deepExpanded = false;
            InfoHost.Children.Add(exp);
        }
    }

    /// <summary>Text där rader som börjar med fyra mellanslag är formler (visas i eget typsnitt).</summary>
    private void AddRichText(Panel host, string text)
    {
        var para = new List<string>();
        void Flush()
        {
            var t = string.Join("\n", para).Trim('\n');
            para.Clear();
            if (t.Length == 0) return;
            host.Children.Add(new TextBlock
            {
                Text = t, TextWrapping = TextWrapping.Wrap, FontSize = 12.5, LineHeight = 18.5,
                Foreground = (Brush)FindResource("MutedBrush"), Margin = new Thickness(0, 0, 0, 8),
            });
        }
        foreach (var line in text.Split('\n'))
        {
            if (line.StartsWith("    "))
            {
                Flush();
                host.Children.Add(new Border
                {
                    Background = (Brush)FindResource("Surface2Brush"), CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 8),
                    Child = new TextBlock
                    {
                        Text = line.Trim(), FontFamily = (FontFamily)FindResource("MonoFont"), FontSize = 13,
                        Foreground = (Brush)FindResource("AccentBrush"), TextWrapping = TextWrapping.Wrap,
                    },
                });
            }
            else para.Add(line);
        }
        Flush();
    }

    private Grid Table(List<(string Label, string Value)> rows)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(132) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int i = 0; i < rows.Count; i++)
        {
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var l = new TextBlock { Text = rows[i].Label, Style = (Style)FindResource("Muted"), Margin = new Thickness(0, 3, 8, 3) };
            var v = new TextBlock { Text = rows[i].Value, TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(0, 3, 0, 3) };
            Grid.SetRow(l, i);
            Grid.SetRow(v, i);
            Grid.SetColumn(v, 1);
            g.Children.Add(l);
            g.Children.Add(v);
        }
        return g;
    }

    // =====================================================================
    //  Solsystemslistan och himmelsstatus
    // =====================================================================

    private void BuildBodyList()
    {
        BodyList.Children.Clear();
        foreach (var b in _bodies)
        {
            var h = SkyFrame.Refract(Topocentric.Horizon(b, _frame));
            var (alt, az) = SkyFrame.AltAz(h);
            bool up = alt > 0;

            var row = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 7, 10, 7), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            var hover = (Brush)FindResource("HoverBrush");
            row.MouseEnter += (_, _) => row.Background = hover;
            row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
            var info = b.Info;
            row.MouseLeftButtonUp += (_, _) => SelectAndCenter(new SkySelection(Body: info));

            var dp = new DockPanel();
            var right = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right };
            DockPanel.SetDock(right, Dock.Right);
            right.Children.Add(new TextBlock
            {
                Text = up ? $"{alt.ToString("0", Sv)}° {AstroMath.CompassName(az)}" : "under horisonten",
                FontSize = 12.5, HorizontalAlignment = HorizontalAlignment.Right,
                Foreground = up ? (Brush)FindResource("GoodBrush") : (Brush)FindResource("MutedBrush"),
            });
            dp.Children.Add(right);

            dp.Children.Add(new Ellipse
            {
                Width = 10, Height = 10, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center,
                Fill = new SolidColorBrush(info.Color),
            });
            var mid = new StackPanel();
            mid.Children.Add(new TextBlock { Text = info.Name, FontSize = 13.5, FontWeight = FontWeights.SemiBold });
            string sub = info.Kind switch
            {
                BodyKind.Sun => $"{b.DistanceAu.ToString("0.000", Sv)} AU bort",
                BodyKind.Moon => $"{SolarSystem.MoonPhaseName(SolarSystem.MoonPhaseAngle(_frame.T))} · {(b.Illuminated * 100).ToString("0", Sv)} % belyst",
                _ => $"mag {b.Magnitude.ToString("0.0", Sv)} · {b.DistanceAu.ToString("0.00", Sv)} AU bort",
            };
            mid.Children.Add(new TextBlock { Text = sub, Style = (Style)FindResource("Muted"), FontSize = 11.5 });
            dp.Children.Add(mid);
            row.Child = dp;
            BodyList.Children.Add(row);
        }
    }

    private DateTime _statusDate = DateTime.MinValue;
    private string _statusCity = "";
    private RiseSetResult? _sunRs;

    private void BuildStatus()
    {
        StatusHost.Children.Clear();
        var local = _frame.Local;
        if (_sunRs is null || local.Date != _statusDate || _statusCity != _city.Name)
        {
            _statusDate = local.Date;
            _statusCity = _city.Name;
            _sunRs = RiseSet.Compute(local, _city.Lat, _city.Lon, fr =>
            {
                var sun = SolarSystem.ComputeBody(SolarSystem.Sun, fr.T);
                return SkyFrame.AltAz(fr.ToHorizon(sun.Geo.Normalized())).AltDeg;
            }, -0.833);
        }
        var rs = _sunRs!;
        string sunText = rs.AlwaysUp ? "Midnattssol – solen går inte ned i dag"
            : rs.NeverUp ? "Polarnatt – solen går inte upp i dag"
            : $"upp {rs.Rise?.ToString("HH:mm", Sv) ?? "–"} · ned {rs.Set?.ToString("HH:mm", Sv) ?? "–"}";

        var rows = new List<(string, string)>
        {
            ("Ljusläge", Twilight(Sky.SunAltitude) + $" (solen {Sky.SunAltitude.ToString("0", Sv)}°)"),
            ("Solen i dag", sunText),
            ("Plats", $"{_city.Name}: {Math.Abs(_city.Lat).ToString("0.00", Sv)}° N, {Math.Abs(_city.Lon).ToString("0.00", Sv)}° O"),
            ("Svagaste stjärnor", $"magnitud {Sky.LimitingMagnitude.ToString("0.0", Sv)}"),
            ("Lokal stjärntid", _frame.LstText),
            ("Juliansk dag", _frame.JdUt.ToString("0.0000", CultureInfo.InvariantCulture)),
        };
        StatusHost.Children.Add(Table(rows));

        var body = new StackPanel();
        AddRichText(body,
            "Stjärntiden är vilken rektascension som står i söder just nu. Stjärnorna kommer tillbaka till samma läge efter ett stjärndygn, " +
            "23 h 56 min 4 s – fyra minuter kortare än ett soldygn, eftersom jorden också går runt solen. Därför går varje stjärna upp " +
            "fyra minuter tidigare för varje dag, och vinterns stjärnbilder är andra än sommarens.\n\n" +
            "    stjärntid = 280,46° + 360,9856° · (JD − 2 451 545) + longitud\n\n" +
            "Den julianska dagen (JD) är ett löpande dagnummer som astronomer använder för att slippa kalendrar och tidszoner. " +
            "Dag 0 började vid middagstid den 1 januari 4713 f.Kr.\n\n" +
            "Skymningen delas in efter hur långt under horisonten solen står: borgerlig (0–6°), nautisk (6–12°) och astronomisk (12–18°). " +
            "Först när solen är mer än 18° under horisonten är himlen helt mörk. I södra Sverige blir det aldrig astronomiskt mörkt runt midsommar.");
        StatusHost.Children.Add(new Expander
        {
            Header = new TextBlock { Text = "Om tid och skymning", FontWeight = FontWeights.SemiBold, FontSize = 13 },
            Content = body, Margin = new Thickness(0, 12, 0, 0),
        });
    }
}
