using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Astronomy.Astro;
using Astronomy.Services;

namespace Astronomy.Controls;

/// <summary>
/// Ritar himlen som en observatör ser den: stjärnor, stjärnbilder, Solen, Månen och planeterna,
/// med horisont och väderstreck. Dra med musen för att titta runt, rulla för att zooma, klicka för att välja.
///
/// Projektionen är stereografisk: den bevarar former (cirklar blir cirklar), så stjärnbilderna
/// ser rätt ut även med stort synfält. Det är samma projektion som används i vridbara stjärnkartor.
/// </summary>
public sealed class SkyCanvas : FrameworkElement
{
    private SkyFrame? _frame;
    private IReadOnlyList<BodyState> _bodies = [];
    private Vec3[] _starH = [];

    private double _az = 180, _alt = 30, _fov = 100;

    /// <summary>Kikare eller teleskop som himlen visas genom (null = blotta ögat).</summary>
    /// <summary>Mörk natthimmel oavsett var solen står (för helskärm och skrivbordsbakgrund).</summary>
    public bool AlwaysNight { get => _alwaysNight; set { _alwaysNight = value; InvalidateVisual(); } }
    private bool _alwaysNight;

    /// <summary>Extra magnituder att visa, t.ex. på en stor skärm med plats för fler stjärnor.</summary>
    public double ExtraMagnitude { get => _extraMag; set { _extraMag = Math.Clamp(value, 0, 1.5); InvalidateVisual(); } }
    private double _extraMag;

    /// <summary>Stjärnorna tindrar (scintillation). Tiden i sekunder sätts med <see cref="TwinkleTime"/>.</summary>
    public bool Twinkle { get; set; }
    public double TwinkleTime { get; set; }

    public Instrument? Eyepiece
    {
        get => _eyepiece;
        set { _eyepiece = value; InvalidateVisual(); }
    }
    private Instrument? _eyepiece;

    /// <summary>Synfältet för hela vyn som gör att okularets cirkel får plats, med plats för text ovanför.</summary>
    public double EyepieceFov(Instrument inst)
    {
        double w = ActualWidth - _rightInset, h = ActualHeight;
        if (w < 100 || h < 100) return inst.FovDeg * 1.25;
        double rrMax = Math.Max(60, Math.Min(w / 2 - 20, h / 2 - 95));
        return inst.FovDeg * (ActualWidth / 2) / rrMax;
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (_eyepiece is { } inst) Fov = EyepieceFov(inst);
    }

    /// <summary>Satelliternas lägen (sätts av vyn vid varje uppdatering).</summary>
    public IReadOnlyList<SatLook> Satellites { get; set; } = [];

    public SkyCanvas()
    {
        ClipToBounds = true;
        Focusable = true;
        Cursor = Cursors.Arrow;
    }

    public event Action<SkySelection?>? SelectionChanged;
    public event Action? ViewChanged;

    /// <summary>Bredd (bildpunkter) som täcks av en panel till höger; synfältets mitt flyttas till den fria ytan.</summary>
    public double RightInset { get => _rightInset; set { _rightInset = Math.Max(0, value); InvalidateVisual(); } }
    private double _rightInset;
    /// <summary>Användaren drog i himlen med musen (inte zoom eller LookAt).</summary>
    public event Action? Panned;

    public double ViewAz { get => _az; set { _az = AstroMath.Norm360(value); InvalidateVisual(); } }
    public double ViewAlt { get => _alt; set { _alt = Math.Clamp(value, -89.5, 89.5); InvalidateVisual(); } }
    public double Fov { get => _fov; set { _fov = Math.Clamp(value, 0.3, 180); InvalidateVisual(); } }

    private SkySelection? _selected;
    public SkySelection? Selected
    {
        get => _selected;
        set { _selected = value; InvalidateVisual(); SelectionChanged?.Invoke(value); }
    }

    /// <summary>Gränsmagnitud just nu (svagaste stjärnan som ritas).</summary>
    public double LimitingMagnitude { get; private set; } = 6;
    /// <summary>Solens höjd (grader) vid senaste uppdateringen.</summary>
    public double SunAltitude { get; private set; } = -90;

    private List<SmallState> _small = [];

    public void Update(SkyFrame frame, IReadOnlyList<BodyState> bodies)
    {
        _frame = frame;
        _bodies = bodies;
        var stars = StarCatalog.Instance.Stars;
        if (_starH.Length != stars.Count) _starH = new Vec3[stars.Count];
        for (int i = 0; i < stars.Count; i++)
            _starH[i] = SkyFrame.Refract(frame.ToHorizon(stars[i].Dir));
        // Kometer, dvärgplaneter och asteroider (banor från JPL och Minor Planet Center)
        try { _small = AppSettings.Current.ShowSmallBodies ? SmallBodyService.Instance.StatesNow(frame, 13) : []; }
        catch (Exception) { _small = []; }
        var sun = bodies.FirstOrDefault(b => b.Info.Kind == BodyKind.Sun);
        if (sun is not null) SunAltitude = SkyFrame.AltAz(Topocentric.Horizon(sun, frame)).AltDeg;
        InvalidateVisual();
    }

    /// <summary>Vänder blicken mot en riktning i horisontsystemet.</summary>
    public void LookAt(Vec3 h)
    {
        var (alt, az) = SkyFrame.AltAz(h);
        _az = az;
        _alt = Math.Clamp(alt, -89.5, 89.5);
        InvalidateVisual();
        ViewChanged?.Invoke();
    }

    /// <summary>Penslar byggs om (t.ex. när nattläget slås av eller på).</summary>
    public void RefreshStyle()
    {
        _brushes.Clear();
        _pens.Clear();
        _dsoArt.Clear();
        InvalidateVisual();
    }

    // =====================================================================
    //  Projektion
    // =====================================================================

    private Vec3 _f, _r, _u;
    private double _scale, _cx, _cy;

    private void SetupCamera()
    {
        _f = SkyFrame.FromAltAz(_alt, _az);
        _r = new Vec3(0, 0, 1).Cross(_f).Normalized();
        _u = _f.Cross(_r);
        double w = Math.Max(1, ActualWidth);
        _cx = Math.Max(1, ActualWidth - _rightInset) / 2;
        _cy = ActualHeight / 2;
        _scale = (w / 2) / (2 * Math.Tan(_fov * AstroMath.Deg / 4));
    }

    /// <summary>Horisontvektor → skärmpunkt. Falskt om punkten ligger för långt bakom betraktaren.</summary>
    private bool Project(Vec3 h, out Point p, double minZ = -0.6)
    {
        double z = h.Dot(_f);
        if (z < minZ) { p = default; return false; }
        double k = 2 / (1 + z);
        p = new Point(_cx + _scale * k * h.Dot(_r), _cy - _scale * k * h.Dot(_u));
        return true;
    }

    /// <summary>Lokal skala (pixlar per radian) i stereografisk projektion.</summary>
    private double LocalScale(Vec3 h) => _scale * 2 / (1 + Math.Max(-0.99, h.Dot(_f)));

    private bool OnScreen(Point p, double margin = 40) =>
        p.X > -margin && p.Y > -margin && p.X < ActualWidth + margin && p.Y < ActualHeight + margin;

    // =====================================================================
    //  Färger och penslar
    // =====================================================================

    private readonly Dictionary<uint, SolidColorBrush> _brushes = [];
    private readonly Dictionary<(uint, double, bool), Pen> _pens = [];

    private static bool Night => AppSettings.Current.NightMode;

    private static Color Tint(Color c)
    {
        if (!Night) return c;
        double l = 0.3 * c.R + 0.59 * c.G + 0.11 * c.B;
        return Color.FromArgb(c.A, (byte)Math.Clamp(l * 1.1, 0, 255), (byte)(l * 0.10), (byte)(l * 0.06));
    }

    private SolidColorBrush GetBrush(Color c)
    {
        c = Tint(c);
        uint key = (uint)(c.A << 24 | c.R << 16 | c.G << 8 | c.B);
        if (!_brushes.TryGetValue(key, out var b))
        {
            b = new SolidColorBrush(c);
            b.Freeze();
            _brushes[key] = b;
        }
        return b;
    }

    private Pen GetPen(Color c, double thickness, bool dashed = false)
    {
        c = Tint(c);
        uint key = (uint)(c.A << 24 | c.R << 16 | c.G << 8 | c.B);
        if (!_pens.TryGetValue((key, thickness, dashed), out var p))
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            p = new Pen(b, thickness);
            if (dashed) p.DashStyle = new DashStyle([4, 4], 0);
            p.Freeze();
            _pens[(key, thickness, dashed)] = p;
        }
        return p;
    }

    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Clamp(a * 255, 0, 255), c.R, c.G, c.B);
    private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);
    private static Color Lerp(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb((byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t),
            (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    }

    private static readonly Typeface UiFace = new(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface UiFaceBold = new(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private FormattedText Text(string s, double size, Color c, bool bold = false) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, bold ? UiFaceBold : UiFace, size, GetBrush(c),
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

    // =====================================================================
    //  Ritning
    // =====================================================================

    private readonly List<(Point P, double R, SkySelection Sel, int Priority)> _hits = [];
    private readonly List<Rect> _labelRects = [];

    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        if (bounds.Width < 2 || bounds.Height < 2) return;
        SetupCamera();
        _hits.Clear();
        _labelRects.Clear();

        var s = AppSettings.Current;
        double sunAlt = _alwaysNight ? -90 : SunAltitude;
        // I kikaren/teleskopet visas himlen som när det är mörkt; dagsljuset nämns i en rad under synfältet.
        bool daylightInScope = _eyepiece is not null && sunAlt > -12;
        if (_eyepiece is not null) sunAlt = -90;

        // --- Himlens färg efter solens höjd (dag, borgerlig/nautisk/astronomisk skymning, natt)
        Color night = Rgb(4, 6, 14), astro = Rgb(8, 14, 34), naut = Rgb(16, 32, 70), civil = Rgb(46, 84, 140), day = Rgb(70, 130, 200);
        Color sky = sunAlt switch
        {
            < -18 => night,
            < -12 => Lerp(night, astro, (sunAlt + 18) / 6),
            < -6 => Lerp(astro, naut, (sunAlt + 12) / 6),
            < 0 => Lerp(naut, civil, (sunAlt + 6) / 6),
            _ => Lerp(civil, day, sunAlt / 8),
        };
        var skyBrush = new LinearGradientBrush(Tint(Lerp(sky, Colors.Black, 0.25)), Tint(Lerp(sky, Colors.White, 0.06)), 90);
        skyBrush.Freeze();
        dc.DrawRectangle(skyBrush, null, bounds);

        if (_frame is null) return;

        // --- Gränsmagnitud: dagsljuset och synfältet bestämmer hur svaga stjärnor som syns
        double darkLim = 6.2 + _extraMag;
        double lim = darkLim;
        if (s.RealisticSky)
        {
            lim = sunAlt switch
            {
                < -18 => darkLim,
                < -12 => 4.6 + 1.6 * (-12 - sunAlt) / 6,
                < -6 => 2.2 + 2.4 * (-6 - sunAlt) / 6,
                < 0 => -1.0 + 3.2 * (-sunAlt) / 6,
                _ => -3.5,
            };
        }
        if (_eyepiece is { } inst)
        {
            // Ett instrument samlar mer ljus: +5·log₁₀(D / 7 mm) magnituder jämfört med ögats pupill.
            lim = Math.Min(inst.LimitMag, lim + 5 * Math.Log10(inst.ApertureMm / 7.0));
        }
        else
        {
            double fovLim = _fov <= 60 ? 6.2 : _fov >= 150 ? 5.2 : 5.2 + (150 - _fov) / 90;
            lim = Math.Min(lim, fovLim + _extraMag);
            lim = Math.Min(lim, s.StarMagLimit);   // användarens eget val
        }
        LimitingMagnitude = lim;
        double zoomF = Math.Clamp(Math.Pow(90 / _fov, 0.3), 0.85, 1.9);

        // --- Vintergatan
        if (s.ShowMilkyWay && s.MilkyWayStrength > 0.01 && _eyepiece is null) DrawMilkyWay(dc, bounds, sunAlt, s);

        // --- Rutnät och ekliptika
        if (s.ShowAltAzGrid) DrawAltAzGrid(dc);
        if (s.ShowEquatorialGrid) DrawEquatorialGrid(dc);
        if (s.ShowEcliptic) DrawEcliptic(dc);

        // --- Stjärnbildslinjer
        var stars = StarCatalog.Instance.Stars;
        if (s.ShowConstellationLines && _eyepiece is null)
        {
            var linePen = GetPen(A(Rgb(90, 140, 210), sunAlt > -6 ? 0.25 : 0.45), 1.1);
            foreach (var con in Constellations.All)
                foreach (var poly in con.Lines)
                    for (int i = 0; i + 1 < poly.Length; i++)
                    {
                        var h1 = _starH[poly[i]];
                        var h2 = _starH[poly[i + 1]];
                        if (!s.ShowBelowHorizon && h1.Z < -0.02 && h2.Z < -0.02) continue;
                        if (Project(h1, out var p1, -0.3) && Project(h2, out var p2, -0.3) && (OnScreen(p1, 400) || OnScreen(p2, 400)))
                            dc.DrawLine(linePen, p1, p2);
                    }
        }

        // --- Stjärnor (svagast först, så att ljusa stjärnor hamnar överst)
        for (int i = stars.Count - 1; i >= 0; i--)
        {
            var st = stars[i];
            if (st.Mag > lim) continue;
            var h = _starH[i];
            if (!s.ShowBelowHorizon && h.Z < -0.01) continue;
            if (!Project(h, out var p) || !OnScreen(p, 10)) continue;
            double r = _eyepiece is null ? StarRadius(st.Mag) * zoomF : Math.Max(0.8, 0.6 + 0.45 * (lim + 0.5 - st.Mag));
            double alpha = Math.Clamp((lim - st.Mag) / 1.2 + 0.35, 0.3, 1);
            if (Twinkle && _eyepiece is null && st.Mag < 5)
            {
                // Scintillation: luftens turbulens får stjärnljuset att fladdra, mest nära horisonten.
                double low = 1 - Math.Clamp(h.Z, 0, 1);
                double amp = 0.10 + 0.50 * low * low;
                uint hash = (uint)i * 2654435761u;
                double ph = (hash & 0xFFFF) / 65536.0 * 2 * Math.PI;
                double fr = 1.2 + ((hash >> 16) & 0xFF) / 255.0 * 2.5;
                double tw = 0.5 + 0.5 * Math.Sin(ph + TwinkleTime * fr) * Math.Sin(1.7 * ph + TwinkleTime * fr * 0.61);
                alpha = Math.Round(alpha * (1 - amp * tw) * 24) / 24;
            }
            var col = StarPhysics.ColorFromTemperature(StarPhysics.TemperatureFromBV(st.BV));
            if (st.Mag < 1.5)
            {
                var glow = new RadialGradientBrush(Tint(A(col, 0.35 * alpha)), Tint(A(col, 0)));
                glow.Freeze();
                dc.DrawEllipse(glow, null, p, r * 3.2, r * 3.2);
            }
            if (_eyepiece is { FocalMm: > 0 } && st.Mag < lim - 5)
            {
                // Spegelteleskop: fästet för fångspegeln ger fyra strålar ut från ljusa stjärnor.
                double len = r * (3 + 1.2 * (lim - 5 - st.Mag));
                var spike = GetPen(A(col, 0.35 * alpha), Math.Max(0.6, r * 0.18));
                dc.DrawLine(spike, new Point(p.X - len, p.Y), new Point(p.X + len, p.Y));
                dc.DrawLine(spike, new Point(p.X, p.Y - len), new Point(p.X, p.Y + len));
                var halo = new RadialGradientBrush(Tint(A(col, 0.30 * alpha)), Tint(A(col, 0)));
                halo.Freeze();
                dc.DrawEllipse(halo, null, p, r * 3, r * 3);
            }
            dc.DrawEllipse(GetBrush(A(col, alpha)), null, p, r, r);
            _hits.Add((p, Math.Max(r, 3), new SkySelection(Star: st), st.Mag < 2.5 ? 1 : 0));
        }

        // --- Djuprymdsobjekt (Messier)
        var dsoLabels = new List<(DeepSkyObject D, Point P, double R)>();
        if ((s.ShowDeepSky || _eyepiece is not null) && (!s.RealisticSky || sunAlt < -8))
        {
            foreach (var d in DeepSky.All)
            {
                var h = SkyFrame.Refract(_frame.ToHorizon(d.Dir));
                if (!s.ShowBelowHorizon && h.Z < -0.01) continue;
                if (!Project(h, out var p) || !OnScreen(p, 60)) continue;
                double sizeDeg = double.IsNaN(d.SizeArcmin) ? 0 : d.SizeArcmin / 60;
                double r = Math.Clamp(sizeDeg / 2 * AstroMath.Deg * LocalScale(h), _eyepiece is null ? 7 : 4.5, 260);
                if (_eyepiece is not null) DrawDsoBlob(dc, d, p, r, lim);
                else DrawDsoArt(dc, d, h, p, r, lim);
                dsoLabels.Add((d, p, r));
                _hits.Add((p, Math.Max(r, 6), new SkySelection(Dso: d), 2));
            }
        }

        // --- Kometer, dvärgplaneter och asteroider
        if (s.ShowSmallBodies) DrawSmallBodies(dc, lim, s);

        // --- Solen, månen och planeterna
        var sunBody = _bodies.FirstOrDefault(b => b.Info.Kind == BodyKind.Sun);
        var bodyPos = new List<(BodyState B, Vec3 H, Point P, double R)>();
        foreach (var b in _bodies.OrderByDescending(b => b.DistanceAu))
        {
            var h = SkyFrame.Refract(Topocentric.Horizon(b, _frame));
            if (!s.ShowBelowHorizon && h.Z < -0.02) continue;
            if (b.Info.Kind == BodyKind.Planet && b.Magnitude > lim + 1.5) continue;
            if (!Project(h, out var p) || !OnScreen(p, 60)) continue;
            double r;
            switch (b.Info.Kind)
            {
                case BodyKind.Sun:
                    r = Math.Max(7, b.AngularRadiusDeg * AstroMath.Deg * LocalScale(h));
                    var sg = new RadialGradientBrush(Tint(A(Rgb(255, 230, 150), 0.55)), Tint(A(Rgb(255, 200, 80), 0)));
                    sg.Freeze();
                    dc.DrawEllipse(sg, null, p, r * 4, r * 4);
                    dc.DrawEllipse(GetBrush(Rgb(255, 236, 160)), null, p, r, r);
                    break;
                case BodyKind.Moon:
                    r = Math.Max(7, b.AngularRadiusDeg * AstroMath.Deg * LocalScale(h));
                    if (r < 14 || !DrawRealBody(dc, b, h, p, r, sunBody)) DrawMoon(dc, b, h, p, r, sunBody);
                    break;
                default:
                    r = Math.Max(2.2, StarRadius(b.Magnitude) * zoomF + 0.6);
                    double pr = b.AngularRadiusDeg * AstroMath.Deg * LocalScale(h);
                    // Inzoomat (som i ett teleskop) ritas planeten nära sin riktiga storlek i stället för som en stor ljuspunkt.
                    if (_fov < 6) r = Math.Min(r, 2.5 + 0.5 * _fov);
                    r = Math.Max(r, pr);
                    if (pr >= 4 && DrawRealBody(dc, b, h, p, pr, sunBody))
                    {
                        // Planeten med riktig yta, fas och ringar – som i ett teleskop.
                        if (b.Info.Id == "jupiter") DrawGalilean(dc, b, h, p, pr, pr);
                        break;
                    }
                    var pg = new RadialGradientBrush(Tint(A(b.Info.Color, 0.35)), Tint(A(b.Info.Color, 0)));
                    pg.Freeze();
                    dc.DrawEllipse(pg, null, p, r * 2.6, r * 2.6);
                    dc.DrawEllipse(GetBrush(b.Info.Color), null, p, r, r);
                    if (b.Info.Id == "saturn" && r >= 2.5)
                        dc.DrawEllipse(null, GetPen(A(b.Info.Color, 0.8), Math.Max(1, r * 0.25)), p, r * 2.1, r * 0.75);
                    if (b.Info.Id == "jupiter") DrawGalilean(dc, b, h, p, pr, r);
                    break;
            }
            bodyPos.Add((b, h, p, r));
            _hits.Add((p, Math.Max(r, 5), new SkySelection(Body: b.Info), 3));
        }

        // --- Satelliter (ritas före marken, så att de under horisonten döljs)
        var satLabels = new List<(SatLook L, Point P)>();
        if (s.ShowSatellites)
        {
            foreach (var look in Satellites)
            {
                if (look.AltDeg < -1 && !s.ShowBelowHorizon) continue;
                var h = SkyFrame.Refract(look.Horizon);
                if (!Project(h, out var p) || !OnScreen(p, 20)) continue;
                bool station = look.Sat == SatelliteService.Instance.Iss || look.Sat == SatelliteService.Instance.Tiangong;
                var col = look.Sunlit ? (station ? Rgb(255, 255, 255) : Rgb(200, 220, 255)) : Rgb(90, 100, 120);
                double r = station ? 4 : 2.2;
                if (station && look.Sunlit)
                {
                    var g = new RadialGradientBrush(Tint(A(col, 0.6)), Tint(A(col, 0)));
                    g.Freeze();
                    dc.DrawEllipse(g, null, p, 12, 12);
                }
                dc.DrawEllipse(GetBrush(col), null, p, r, r);
                if (station) DrawSatTrack(dc, look.Sat);
                satLabels.Add((look, p));
                _hits.Add((p, 8, new SkySelection(Sat: look.Sat), 3));
            }
        }

        // --- Marken
        DrawGround(dc, bounds, sunAlt, s.ShowBelowHorizon);

        // --- Etiketter: planeter först (viktigast), sedan stjärnor och stjärnbilder
        foreach (var (b, h, p, r) in bodyPos)
        {
            if (h.Z < -0.02 && !s.ShowBelowHorizon) continue;
            var c = b.Info.Kind == BodyKind.Planet ? Lerp(b.Info.Color, Colors.White, 0.3) : Rgb(240, 236, 220);
            TryLabel(dc, b.Info.Name, p, r, 13, c, bold: true, force: true);
        }

        foreach (var (look, p) in satLabels)
        {
            if (look.AltDeg < 0 && !s.ShowBelowHorizon) continue;
            bool station = look.Sat == SatelliteService.Instance.Iss || look.Sat == SatelliteService.Instance.Tiangong;
            if (!station && _fov > 80) continue;
            string name = look.Sat == SatelliteService.Instance.Iss ? "ISS" : look.Sat == SatelliteService.Instance.Tiangong ? "Tiangong" : look.Name;
            TryLabel(dc, name, p, station ? 5 : 3, station ? 12.5 : 10.5, look.Sunlit ? Rgb(225, 235, 255) : Rgb(120, 130, 150), bold: station, force: station);
        }

        foreach (var (d, p, r) in dsoLabels)
        {
            bool named = d.Swedish.Length > 0;
            if (_fov > 110 && !(named && d.Mag < 5)) continue;
            if (_fov > 60 && !named && d.Mag > 7) continue;
            TryLabel(dc, _fov < 60 || !named ? d.DisplayName : d.Swedish, p, r, 11, DsoColor(d.Kind));
        }

        if (s.ShowStarNames)
        {
            double nameLim = _fov > 120 ? 1.3 : _fov > 70 ? 2.0 : _fov > 35 ? 2.8 : 4.0;
            for (int i = 0; i < stars.Count; i++)
            {
                var st = stars[i];
                if (st.Mag > nameLim || st.Mag > lim) break; // listan är sorterad efter magnitud
                var h = _starH[i];
                if (!s.ShowBelowHorizon && h.Z < -0.01) continue;
                string name = st.Proper.Length > 0 ? st.Proper : _fov < 40 ? st.BayerName : "";
                if (name.Length == 0) continue;
                if (!Project(h, out var p) || !OnScreen(p, 0)) continue;
                TryLabel(dc, name, p, StarRadius(st.Mag) * zoomF, 11.5, Rgb(170, 190, 225));
            }
        }

        if (s.ShowConstellationNames && _eyepiece is null)
        {
            foreach (var con in Constellations.All)
            {
                var h = SkyFrame.Refract(_frame.ToHorizon(con.Center));
                if (!s.ShowBelowHorizon && h.Z < 0.02) continue;
                if (!Project(h, out var p, -0.2) || !OnScreen(p, 0)) continue;
                var ft = Text(con.Swedish.ToUpperInvariant(), 10.5, A(Rgb(120, 150, 205), sunAlt > -6 ? 0.55 : 0.8));
                var rect = new Rect(p.X - ft.Width / 2, p.Y - ft.Height / 2, ft.Width, ft.Height);
                if (_labelRects.Any(x => x.IntersectsWith(rect))) continue;
                _labelRects.Add(rect);
                dc.DrawText(ft, rect.TopLeft);
                _hits.Add((p, 4, new SkySelection(Constellation: con), -1));
            }
        }

        DrawCardinals(dc);

        // --- Markering av valt objekt
        if (_selected is not null && Topocentric.HorizonOf(_selected, _frame, _bodies) is { } selH)
        {
            var sh = _selected.Constellation is null ? SkyFrame.Refract(selH) : selH;
            if (Project(sh, out var p, -0.3))
            {
                double rr = 14;
                var hit = _hits.FirstOrDefault(x => x.Sel.Same(_selected));
                if (hit.Sel is not null) rr = Math.Max(14, hit.R + 8);
                var pen = GetPen(Rgb(34, 211, 238), 1.6);
                dc.DrawEllipse(null, pen, p, rr, rr);
                dc.DrawLine(pen, new Point(p.X - rr - 8, p.Y), new Point(p.X - rr - 2, p.Y));
                dc.DrawLine(pen, new Point(p.X + rr + 2, p.Y), new Point(p.X + rr + 8, p.Y));
                dc.DrawLine(pen, new Point(p.X, p.Y - rr - 8), new Point(p.X, p.Y - rr - 2));
                dc.DrawLine(pen, new Point(p.X, p.Y + rr + 2), new Point(p.X, p.Y + rr + 8));
            }
        }

        // --- Okularets synfält: mörkt utanför cirkeln
        if (_eyepiece is { } ep)
        {
            double rr = _scale * 2 * Math.Tan(ep.FovDeg / 4 * AstroMath.Deg);
            var big = bounds;
            big.Inflate(10, 10);
            var mask = Geometry.Combine(new RectangleGeometry(big), new EllipseGeometry(new Point(_cx, _cy), rr, rr), GeometryCombineMode.Exclude, null);
            // Mjuk mörkning mot synfältets kant, som i ett riktigt okular.
            var vig = new RadialGradientBrush { RadiusX = 0.5, RadiusY = 0.5 };
            vig.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.82));
            vig.GradientStops.Add(new GradientStop(Color.FromArgb(150, 0, 0, 0), 0.98));
            vig.GradientStops.Add(new GradientStop(Color.FromArgb(255, 2, 2, 4), 1));
            vig.Freeze();
            dc.DrawEllipse(vig, null, new Point(_cx, _cy), rr, rr);
            dc.DrawGeometry(GetBrush(Rgb(2, 2, 4)), null, mask);
            dc.DrawEllipse(null, GetPen(A(Rgb(80, 90, 110), 0.8), 2), new Point(_cx, _cy), rr, rr);
            DrawSkyDirections(dc, rr);
            // Text ovanför synfältet: instrumentet, riktningen och (på dagen) att bilden visar natthimlen.
            var et = Text($"{ep.Name} · synfält {ep.FovDeg.ToString("0.0#", CultureInfo.GetCultureInfo("sv-SE"))}° · förstoring {ep.Magnification}×", 12, Rgb(200, 210, 235), bold: true);
            string where = $"Pekar mot {CompassWord(_az)} ({_az:0}°) · {_alt:0}° över horisonten";
            if (daylightInScope) where += "\nDet är ljust ute nu – bilden visar hur det ser ut när det är mörkt";
            var wt = Text(where, 12, Rgb(170, 185, 215));
            wt.TextAlignment = TextAlignment.Center;
            double top = Math.Max(50, _cy - rr - 8 - et.Height - wt.Height - 2);
            dc.DrawText(et, new Point(_cx - et.Width / 2, top));
            dc.DrawText(wt, new Point(_cx, top + et.Height + 2));
        }

        // --- Svävande namn vid muspekaren
        if (_hover is not null && _hoverPoint is { } hp)
        {
            var ft = Text(_hover.Name, 12, Rgb(232, 236, 248), bold: true);
            var rect = new Rect(hp.X + 14, hp.Y + 10, ft.Width + 14, ft.Height + 6);
            dc.DrawRoundedRectangle(GetBrush(A(Rgb(20, 27, 49), 0.92)), GetPen(Rgb(38, 48, 79), 1), rect, 6, 6);
            dc.DrawText(ft, new Point(rect.X + 7, rect.Y + 3));
        }

        DrawCompass(dc);

        // --- Synfält och riktning i nedre vänstra hörnet
        var info = Text($"Synfält {_fov:0}°  ·  Blick mot {AstroMath.CompassName(_az)} ({_az:0}°), höjd {_alt:0}°  ·  Stjärnor till mag {lim:0.0}",
            11.5, A(Rgb(200, 210, 235), 0.75));
        dc.DrawText(info, new Point(12, ActualHeight - info.Height - 10));
    }

    /// <summary>Rymdstationens väg över himlen ±5 minuter.</summary>
    private void DrawSatTrack(DrawingContext dc, Sgp4 sat)
    {
        if (_frame is null) return;
        var pts = new List<Vec3>();
        for (int sec = -300; sec <= 300; sec += 15)
        {
            var l = SatelliteService.Look(sat, _frame.Utc.AddSeconds(sec), _frame.LatitudeDeg, _frame.LongitudeDeg);
            if (l is not null) pts.Add(SkyFrame.Refract(l.Horizon));
        }
        DrawCurve(dc, pts, GetPen(A(Rgb(220, 230, 255), 0.45), 1.2, dashed: true), !AppSettings.Current.ShowBelowHorizon);
    }

    /// <summary>Djuprymdsobjekt som de ser ut i ett okular: svaga, gråaktiga dimfläckar (ögat ser inga färger i mörker).</summary>
    private void DrawDsoBlob(DrawingContext dc, DeepSkyObject d, Point p, double r, double lim)
    {
        if (double.IsNaN(d.Mag) || d.Mag > lim + 1.5) return;
        // Ytljusstyrkan avgör hur tydlig fläcken blir: samma ljus utspritt på större yta ger svagare sken.
        double area = Math.Max(1, (double.IsNaN(d.SizeArcmin) ? 3 : d.SizeArcmin) * (double.IsNaN(d.Size2Arcmin) ? (double.IsNaN(d.SizeArcmin) ? 3 : d.SizeArcmin) : d.Size2Arcmin));
        double surface = d.Mag + 2.5 * Math.Log10(area);
        double a = Math.Clamp((lim + 6 - surface) / 8, 0.08, 0.75);
        var col = d.Kind is DsoKind.OpenCluster or DsoKind.DoubleStar or DsoKind.Asterism ? Rgb(220, 225, 240) : Rgb(200, 205, 215);
        if (d.Kind is DsoKind.OpenCluster or DsoKind.Asterism or DsoKind.DoubleStar or DsoKind.StarCloud) a *= 0.35; // stjärnorna själva syns redan
        var blob = new RadialGradientBrush(Tint(A(col, a)), Tint(A(col, 0)));
        blob.Freeze();
        double ratio = d.Kind == DsoKind.Galaxy && !double.IsNaN(d.Size2Arcmin) && d.SizeArcmin > 0 ? Math.Clamp(d.Size2Arcmin / d.SizeArcmin, 0.25, 1) : 1;
        dc.DrawEllipse(blob, null, p, r * 1.2, Math.Max(2, r * 1.2 * ratio));
        if (d.Kind is DsoKind.GlobularCluster or DsoKind.Galaxy or DsoKind.PlanetaryNebula)
        {
            var core = new RadialGradientBrush(Tint(A(col, Math.Min(0.9, a * 1.6))), Tint(A(col, 0)));
            core.Freeze();
            dc.DrawEllipse(core, null, p, Math.Max(2, r * 0.35), Math.Max(2, r * 0.35 * ratio));
        }
    }

    // =====================================================================
    //  Kometer, dvärgplaneter och asteroider
    // =====================================================================

    private void DrawSmallBodies(DrawingContext dc, double lim, AppSettings s)
    {
        if (_frame is null) return;
        foreach (var st in _small)
        {
            var b = st.Body;
            bool selected = _selected?.Small == b;
            // Svaga kroppar visas bara när man zoomat in (eller har valt dem).
            double show = lim + (_fov < 15 ? 5 : _fov < 40 ? 2.5 : 0.8);
            if (!selected && (double.IsNaN(st.Magnitude) || st.Magnitude > show)) continue;
            var h = SkyFrame.Refract(_frame.ToHorizon(st.Dir));
            if (!s.ShowBelowHorizon && h.Z < -0.01 && !selected) continue;
            if (!Project(h, out var p) || !OnScreen(p, 200)) continue;
            double r = Math.Max(1.6, StarRadius(st.Magnitude) * 0.9);
            if (b.Kind == SmallKind.Comet)
            {
                // Svansen pekar bort från solen: en punkt en bit ut längs linjen sol → komet, sedd från jorden.
                double len = Math.Clamp(0.02 + (11 - st.Magnitude) * 0.015, 0.01, 0.25) / Math.Max(0.3, st.SunDistance);
                var tailGeo = st.Geo + st.Helio.Normalized() * len;
                var th = SkyFrame.Refract(_frame.ToHorizon(tailGeo.Normalized()));
                if (Project(th, out var tp, -0.99))
                {
                    var v = tp - p;
                    if (v.Length > 3)
                    {
                        var tail = new LinearGradientBrush(Tint(A(Rgb(170, 220, 255), 0.55)), Tint(A(Rgb(170, 220, 255), 0)),
                            new Point(0, 0), new Point(1, 0)) { MappingMode = BrushMappingMode.Absolute, StartPoint = p, EndPoint = tp };
                        tail.Freeze();
                        var n = new Vector(-v.Y, v.X); n.Normalize();
                        double wHead = r * 1.2, wEnd = Math.Max(r * 3, v.Length * 0.18);
                        var g = new StreamGeometry();
                        using (var ctx = g.Open())
                        {
                            ctx.BeginFigure(p + n * wHead, true, true);
                            ctx.LineTo(tp + n * wEnd, false, false);
                            ctx.LineTo(tp - n * wEnd, false, false);
                            ctx.LineTo(p - n * wHead, false, false);
                        }
                        g.Freeze();
                        dc.DrawGeometry(tail, null, g);
                    }
                }
                var coma = new RadialGradientBrush(Tint(A(Rgb(160, 240, 200), 0.85)), Tint(A(Rgb(120, 220, 190), 0)));
                coma.Freeze();
                dc.DrawEllipse(coma, null, p, r * 3, r * 3);
                dc.DrawEllipse(GetBrush(Rgb(225, 255, 240)), null, p, r * 0.7, r * 0.7);
            }
            else
            {
                dc.DrawEllipse(GetBrush(A(Rgb(215, 200, 170), 0.95)), null, p, r, r);
            }
            _hits.Add((p, Math.Max(r * 2, 6), new SkySelection(Small: b), 2));
            if (selected || b.Kind == SmallKind.Dwarf || st.Magnitude < lim - 0.5 || _fov < 40)
                TryLabel(dc, b.Name, p, r * (b.Kind == SmallKind.Comet ? 3 : 1), 11,
                    b.Kind == SmallKind.Comet ? Rgb(160, 235, 205) : Rgb(215, 200, 170), force: selected);
        }
    }

    // =====================================================================
    //  Vintergatan
    // =====================================================================

    private System.Windows.Media.Imaging.WriteableBitmap? _mwBmp;
    private string _mwKey = "";

    /// <summary>
    /// Vintergatan ur ESO:s panorama. Den tonar fram när solen sjunker under −8° (nautisk skymning) och syns fullt
    /// vid astronomiskt mörker, och dämpas nära horisonten där ljuset går genom mer luft.
    /// </summary>
    private void DrawMilkyWay(DrawingContext dc, Rect bounds, double sunAlt, AppSettings s)
    {
        if (_frame is null) return;
        double darkness = s.RealisticSky ? Math.Clamp((-sunAlt - 8) / 10, 0, 1) : 1;
        // Bilden har inte detaljer nog för stark förstoring: tona bort den under ≈ 10° synfält.
        darkness *= Math.Clamp((_fov - 3) / 7, 0, 1);
        if (darkness <= 0.01) return;
        double step = 2 / Display.Scale;   // halva upplösningen i skärmens riktiga punkter
        int w = (int)Math.Ceiling(bounds.Width / step), h = (int)Math.Ceiling(bounds.Height / step);
        bool below = s.ShowBelowHorizon;
        // Ritas bara om när vyn, tiden (per halvminut) eller ljuset ändrats.
        string key = $"{_az:F3}|{_alt:F3}|{_fov:F3}|{w}|{h}|{_frame.Utc.Ticks / 300_000_000}|{darkness:F2}|{Night}|{below}|{_rightInset}|{s.MilkyWayStrength:F2}";
        if (key != _mwKey || _mwBmp is null)
        {
            var m = _frame.ToHorizonMatrix.Transposed; // horisont → J2000
            var f = _f; var r = _r; var u = _u;
            double scale = _scale, cx = _cx, cy = _cy;
            _mwBmp = MilkyWay.Render(w, h, (x, y) =>
            {
                double X = (x * step - cx) / scale, Y = -(y * step - cy) / scale;
                double rho2 = X * X + Y * Y;
                double z = (4 - rho2) / (4 + rho2), fac = 4 / (4 + rho2);
                var hv = f * z + (r * X + u * Y) * fac;
                if (hv.Z < 0 && !below) return null;
                // Luften dämpar ljuset nära horisonten.
                double light = hv.Z <= 0 ? 0.35 : Math.Pow(Math.Min(1, hv.Z * 2.5 + 0.08), 0.6);
                return (m.Apply(hv), light);
            }, 1.15 * darkness * Math.Clamp(s.MilkyWayStrength, 0, 1), Night, _mwBmp);
            _mwKey = key;
        }
        if (_mwBmp is not null) dc.DrawImage(_mwBmp, new Rect(0, 0, w * step, h * step));
    }

    // =====================================================================
    //  Messierobjekten som bilder: galaxer, hopar och nebulosor ritade som de ser ut på fotografier
    // =====================================================================

    private readonly Dictionary<int, Drawing> _dsoArt = [];

    /// <summary>
    /// Ritar ett Messierobjekt som en mjuk bild i stället för en atlassymbol. Formen, storleken och vridningen
    /// kommer från katalogen; färgerna är de som fotografier visar (ögat ser dem gråa – se kikarvyn).
    /// </summary>
    private void DrawDsoArt(DrawingContext dc, DeepSkyObject d, Vec3 h, Point p, double r, double lim)
    {
        // Ytljusstyrkan: samma ljus utspritt på en större yta ger ett svagare sken.
        double s1 = double.IsNaN(d.SizeArcmin) ? 4 : d.SizeArcmin, s2 = double.IsNaN(d.Size2Arcmin) ? s1 : d.Size2Arcmin;
        double surface = (double.IsNaN(d.Mag) ? 9 : d.Mag) + 2.5 * Math.Log10(Math.Max(1, s1 * s2));
        double opacity = Math.Clamp((lim + 9.5 - surface) / 7, 0.45, 1);
        double ratio = d.SizeArcmin > 0 && !double.IsNaN(d.Size2Arcmin) ? Math.Clamp(d.Size2Arcmin / d.SizeArcmin, 0.12, 1) : 1;

        if (!_dsoArt.TryGetValue(d.M, out var art))
        {
            art = BuildDsoArt(d, ratio);
            _dsoArt[d.M] = art;
        }

        double angle = DsoScreenAngle(d, h, p);
        dc.PushOpacity(opacity);
        dc.PushTransform(new MatrixTransform(Matrix.Identity * ScaleRotate(r, angle, p)));
        dc.DrawDrawing(art);
        dc.Pop();
        DrawDsoStars(dc, d, p, r, ratio, angle);
        dc.Pop();
    }

    private static Matrix ScaleRotate(double r, double angleDeg, Point p)
    {
        var m = Matrix.Identity;
        m.Scale(r, r);
        m.Rotate(angleDeg);
        m.Translate(p.X, p.Y);
        return m;
    }

    /// <summary>Storaxelns vinkel på skärmen: positionsvinkeln räknas från norr mot öster på himlen.</summary>
    private double DsoScreenAngle(DeepSkyObject d, Vec3 h, Point p)
    {
        if (_frame is null) return 0;
        double pa = double.IsNaN(d.AngleDeg) ? (d.M * 47) % 180 : d.AngleDeg;
        var n = SkyFrame.Refract(_frame.ToHorizon(Vec3.FromSpherical(d.RaDeg, Math.Min(89.9, d.DecDeg + 0.2))));
        var e = SkyFrame.Refract(_frame.ToHorizon(Vec3.FromSpherical(d.RaDeg + 0.2 / Math.Max(0.05, Math.Cos(d.DecDeg * AstroMath.Deg)), d.DecDeg)));
        if (!Project(n, out var pn, -0.99) || !Project(e, out var pe, -0.99)) return -pa;
        var vn = pn - p; var ve = pe - p;
        if (vn.Length < 1e-6 || ve.Length < 1e-6) return -pa;
        vn.Normalize(); ve.Normalize();
        double c = Math.Cos(pa * AstroMath.Deg), s = Math.Sin(pa * AstroMath.Deg);
        var axis = vn * c + ve * s;
        return Math.Atan2(axis.Y, axis.X) * AstroMath.Rad;
    }

    private static RadialGradientBrush Glow(params (double Offset, Color C)[] stops)
    {
        var b = new RadialGradientBrush { GradientOrigin = new Point(0.5, 0.5) };
        foreach (var (o, c) in stops) b.GradientStops.Add(new GradientStop(Tint(c), o));
        b.Freeze();
        return b;
    }

    /// <summary>Bilden i enhetsmått (radie 1, storaxeln längs x). Sparas per objekt.</summary>
    internal static Drawing BuildDsoArt(DeepSkyObject d, double ratio)
    {
        var g = new DrawingGroup();
        var rnd = new Random(d.M * 7919);
        void Ell(Brush b, double cx, double cy, double rx, double ry) =>
            g.Children.Add(new GeometryDrawing(b, null, new EllipseGeometry(new Point(cx, cy), rx, ry)));

        switch (d.Kind)
        {
            case DsoKind.Galaxy:
            {
                // Halo, skiva med gulaktig kärna och blåare utkanter, och för spiraler några rosa stjärnbildningsområden.
                Ell(Glow((0, A(Rgb(255, 236, 210), 0.35)), (1, A(Rgb(200, 210, 255), 0))), 0, 0, 1.3, 1.3 * Math.Max(ratio, 0.18));
                Ell(Glow((0, A(Rgb(255, 238, 200), 0.95)), (0.18, A(Rgb(255, 225, 180), 0.7)), (0.55, A(Rgb(190, 205, 255), 0.28)), (1, A(Rgb(150, 170, 255), 0))),
                    0, 0, 1, Math.Max(ratio, 0.1));
                if (ratio > 0.3)
                {
                    var knot = Glow((0, A(Rgb(255, 130, 170), 0.55)), (1, A(Rgb(255, 130, 170), 0)));
                    for (int i = 0; i < 7; i++)
                    {
                        double t = rnd.NextDouble() * 2 * Math.PI, rr = 0.35 + rnd.NextDouble() * 0.5;
                        Ell(knot, rr * Math.Cos(t), rr * Math.Sin(t) * ratio, 0.07, 0.07 * Math.Max(ratio, 0.4));
                    }
                }
                else
                {
                    // Galaxer som vi ser från kanten har ett mörkt stoftband (som Sombrerogalaxen).
                    var dust = new SolidColorBrush(Color.FromArgb(150, 10, 8, 12)); dust.Freeze();
                    Ell(dust, 0, ratio * 0.08, 0.85, Math.Max(0.02, ratio * 0.16));
                }
                Ell(Glow((0, A(Colors.White, 0.95)), (1, A(Rgb(255, 240, 210), 0))), 0, 0, 0.16, 0.16 * Math.Max(ratio, 0.5));
                break;
            }
            case DsoKind.GlobularCluster:
                // Ett tätt klot av hundratusentals gamla, gulaktiga stjärnor.
                Ell(Glow((0, A(Rgb(255, 240, 215), 0.85)), (0.25, A(Rgb(255, 228, 190), 0.55)), (0.6, A(Rgb(255, 220, 180), 0.15)), (1, A(Rgb(255, 220, 180), 0))), 0, 0, 1, 1);
                break;
            case DsoKind.OpenCluster or DsoKind.StarCloud:
                Ell(Glow((0, A(Rgb(200, 215, 255), d.Kind == DsoKind.StarCloud ? 0.35 : 0.14)), (1, A(Rgb(200, 215, 255), 0))), 0, 0, 1, 1);
                break;
            case DsoKind.PlanetaryNebula:
                // En gasring som en döende stjärna kastat av sig: blågrön inuti (syre), röd ytterkant (väte).
                Ell(Glow((0, A(Rgb(120, 220, 230), 0.25)), (0.45, A(Rgb(110, 230, 210), 0.55)), (0.72, A(Rgb(150, 235, 200), 0.85)),
                         (0.86, A(Rgb(240, 110, 120), 0.6)), (1, A(Rgb(240, 110, 120), 0))), 0, 0, 1, Math.Max(ratio, 0.6));
                Ell(Glow((0, A(Colors.White, 0.9)), (1, A(Colors.White, 0))), 0, 0, 0.08, 0.08);
                break;
            case DsoKind.SupernovaRemnant:
                // Krabbnebulosan: rödorange trådar runt ett blåaktigt sken från pulsaren.
                for (int i = 0; i < 9; i++)
                {
                    double t = rnd.NextDouble() * 2 * Math.PI, rr = 0.2 + rnd.NextDouble() * 0.55;
                    Ell(Glow((0, A(Rgb(250, 140, 90), 0.55)), (1, A(Rgb(250, 120, 80), 0))), rr * Math.Cos(t), rr * Math.Sin(t) * ratio, 0.45, 0.35);
                }
                Ell(Glow((0, A(Rgb(170, 190, 255), 0.7)), (1, A(Rgb(170, 190, 255), 0))), 0, 0, 0.55, 0.45);
                break;
            case DsoKind.DoubleStar or DsoKind.Asterism:
                break; // bara stjärnorna
            default:
            {
                // Emissionsnebulosa: moln av glödande väte (rosarött) med blågröna partier och mörka stoftstråk.
                var palette = new[] { Rgb(245, 95, 125), Rgb(235, 110, 160), Rgb(250, 130, 120), Rgb(120, 200, 215) };
                for (int i = 0; i < 11; i++)
                {
                    double t = rnd.NextDouble() * 2 * Math.PI, rr = Math.Sqrt(rnd.NextDouble()) * 0.6;
                    var c = palette[i % 7 == 3 ? 3 : rnd.Next(3)];
                    double size = 0.3 + rnd.NextDouble() * 0.5;
                    Ell(Glow((0, A(c, 0.45)), (0.5, A(c, 0.2)), (1, A(c, 0))), rr * Math.Cos(t), rr * Math.Sin(t) * ratio, size, size * (0.6 + rnd.NextDouble() * 0.6));
                }
                var lane = new SolidColorBrush(Color.FromArgb(70, 6, 6, 12)); lane.Freeze();
                for (int i = 0; i < 2; i++)
                {
                    double t = rnd.NextDouble() * 2 * Math.PI;
                    Ell(lane, 0.45 * Math.Cos(t), 0.45 * Math.Sin(t), 0.35, 0.07);
                }
                break;
            }
        }
        g.Freeze();
        return g;
    }

    /// <summary>Stjärnorna i hopar ritas i bildpunkter (inte skalade), och bara när objektet är tillräckligt stort.</summary>
    private void DrawDsoStars(DrawingContext dc, DeepSkyObject d, Point p, double r, double ratio, double angle)
    {
        int n = d.Kind switch
        {
            DsoKind.GlobularCluster => r < 12 ? 0 : (int)Math.Min(220, r * 3),
            DsoKind.OpenCluster or DsoKind.ClusterNebula => (int)Math.Clamp(r * 1.2, 6, 90),
            DsoKind.StarCloud => r < 15 ? 0 : (int)Math.Min(250, r * 2),
            DsoKind.DoubleStar => 2,
            DsoKind.Asterism => 4,
            _ => 0,
        };
        if (n == 0) return;
        var rnd = new Random(d.M * 104729);
        bool globular = d.Kind == DsoKind.GlobularCluster;
        double ca = Math.Cos(angle * AstroMath.Deg), sa = Math.Sin(angle * AstroMath.Deg);
        for (int i = 0; i < n; i++)
        {
            double rr = globular
                ? Math.Min(1.1, Math.Abs(Gauss(rnd)) * 0.38)   // tätast i mitten
                : Math.Sqrt(rnd.NextDouble()) * 0.95;
            double t = rnd.NextDouble() * 2 * Math.PI;
            double x = rr * Math.Cos(t), y = rr * Math.Sin(t) * (globular ? 1 : Math.Max(ratio, 0.6));
            var q = new Point(p.X + r * (x * ca - y * sa), p.Y + r * (x * sa + y * ca));
            double size = globular ? 0.55 + rnd.NextDouble() * 0.6 : 0.7 + rnd.NextDouble() * rnd.NextDouble() * 1.6;
            var col = globular ? Rgb(255, 232, 200) : rnd.NextDouble() < 0.8 ? Rgb(205, 220, 255) : Rgb(255, 225, 180);
            dc.DrawEllipse(GetBrush(A(col, 0.55 + rnd.NextDouble() * 0.4)), null, q, size, size);
        }
    }

    private static double Gauss(Random rnd) =>
        Math.Sqrt(-2 * Math.Log(1 - rnd.NextDouble())) * Math.Cos(2 * Math.PI * rnd.NextDouble());

    private static Color DsoColor(DsoKind k) => k switch
    {
        DsoKind.Galaxy => Rgb(255, 170, 120),
        DsoKind.GlobularCluster or DsoKind.OpenCluster or DsoKind.Asterism or DsoKind.DoubleStar or DsoKind.StarCloud => Rgb(250, 215, 110),
        DsoKind.PlanetaryNebula => Rgb(110, 220, 230),
        _ => Rgb(130, 220, 150),
    };

    private static double StarRadius(double mag) => Math.Max(0.75, 0.55 + 0.62 * (6.5 - mag));

    private void TryLabel(DrawingContext dc, string text, Point p, double r, double size, Color c, bool bold = false, bool force = false)
    {
        var ft = Text(text, size, c, bold);
        var rect = new Rect(p.X + r + 4, p.Y - ft.Height / 2, ft.Width, ft.Height);
        if (!force && _labelRects.Any(x => x.IntersectsWith(rect))) return;
        _labelRects.Add(rect);
        dc.DrawText(ft, rect.TopLeft);
    }

    /// <summary>Månen med rätt fas: den belysta sidan vänds mot solen.</summary>
    private static string CompassWord(double az)
    {
        string[] w = ["norr", "nordost", "öster", "sydost", "söder", "sydväst", "väster", "nordväst"];
        return w[(int)Math.Round(AstroMath.Norm360(az) / 45) % 8];
    }

    /// <summary>
    /// Ritar en planet eller månen med riktig yta, fas och (för Saturnus) ringar, när den är stor nog på skärmen.
    /// Räknas i ekvatoriella koordinater (högerhänt system) så att ytan inte blir spegelvänd.
    /// </summary>
    private bool DrawRealBody(DrawingContext dc, BodyState b, Vec3 h, Point p, double pr, BodyState? sun)
    {
        if (_frame is null || pr < 4) return false;
        var frame = _frame;
        var dirEq = b.Geo.Normalized();
        var h0 = frame.ToHorizon(dirEq);
        var camR = frame.FromHorizon(_r);
        var camU = frame.FromHorizon(_u);
        var center = b.Geo * AstroMath.AuKm;
        var toCam = dirEq * -1;
        var toSun = sun is null ? toCam : (sun.Geo - b.Geo).Normalized();
        bool Proj(Vec3 w, out Point q, out double depth)
        {
            depth = w.Length;
            var hw = (h + frame.ToHorizon(w.Normalized()) - h0).Normalized();
            return Project(hw, out q, -0.99);
        }
        PlanetRenderer.Draw(dc, b.Info, p, pr, center, b.Info.RadiusKm, PlanetRenderer.PoleEquatorial(b.Info.Id), toSun, toCam, Proj, camR, camU);
        return true;
    }

    /// <summary>Himmelsnorr (N) och öster (Ö) markerade på okularets kant – så vänds bilden i ett teleskop.</summary>
    private void DrawSkyDirections(DrawingContext dc, double rr)
    {
        if (_frame is null) return;
        var fEq = _frame.FromHorizon(_f);
        var east = new Vec3(0, 0, 1).Cross(fEq);
        if (east.Length < 1e-6) return;
        east = east.Normalized();
        var north = fEq.Cross(east);
        var c = new Point(_cx, _cy);
        foreach (var (v, name) in new[] { (north, "N"), (east, "Ö") })
        {
            var step = (_f + _frame.ToHorizon(v) * 1e-4).Normalized();
            if (!Project(step, out var q, -0.99)) continue;
            var d = q - c;
            if (d.Length < 1e-9) continue;
            d.Normalize();
            var pen = GetPen(A(Rgb(34, 211, 238), 0.85), 1.6);
            dc.DrawLine(pen, c + d * (rr - 10), c + d * rr);
            var ft = Text(name, 13, Rgb(34, 211, 238), bold: true);
            var at = c + d * (rr - 20);   // innanför kanten, så att texten ovanför synfältet inte skyms
            dc.DrawText(ft, new Point(at.X - ft.Width / 2, at.Y - ft.Height / 2));
        }
    }

    /// <summary>En liten kompass uppe till höger: åt vilket håll och hur högt man tittar, med synfältet som en kil.</summary>
    private void DrawCompass(DrawingContext dc)
    {
        double R = 30;
        var c = new Point(Math.Max(1, ActualWidth - _rightInset) - R - 18, R + 62);
        if (c.X < 200) return;
        dc.DrawEllipse(GetBrush(A(Rgb(12, 18, 36), 0.78)), GetPen(A(Rgb(90, 110, 150), 0.7), 1), c, R, R);
        Point At(double azDeg, double rad)
        {
            double a = azDeg * AstroMath.Deg;
            return new Point(c.X + rad * Math.Sin(a), c.Y - rad * Math.Cos(a));
        }
        // Synfältet som en kil i blickriktningen (kartvy: norr upp, öster till höger)
        double half = Math.Min(_fov, 300) / 2;
        var wedge = new StreamGeometry();
        using (var ctx = wedge.Open())
        {
            ctx.BeginFigure(c, true, true);
            ctx.LineTo(At(_az - half, R - 3), false, false);
            ctx.ArcTo(At(_az + half, R - 3), new Size(R - 3, R - 3), 0, half * 2 > 180, SweepDirection.Clockwise, false, false);
        }
        wedge.Freeze();
        dc.DrawGeometry(GetBrush(A(Rgb(34, 211, 238), 0.30)), null, wedge);
        dc.DrawLine(GetPen(Rgb(34, 211, 238), 2), c, At(_az, R - 4));
        foreach (var (az, n) in new[] { (0.0, "N"), (90.0, "O"), (180.0, "S"), (270.0, "V") })
        {
            var ft = Text(n, 10.5, az == 0 ? Rgb(248, 113, 113) : Rgb(190, 200, 222), bold: true);
            var q = At(az, R - 9);
            dc.DrawText(ft, new Point(q.X - ft.Width / 2, q.Y - ft.Height / 2));
        }
        var t = Text($"{CompassWord(_az)} {_az:0}°\nhöjd {_alt:0}°", 11, Rgb(210, 218, 236), bold: true);
        t.TextAlignment = TextAlignment.Center;
        dc.DrawText(t, new Point(c.X, c.Y + R + 4));
    }

    /// <summary>
    /// Jupiters fyra stora månar på sina verkliga platser, när man har zoomat in så mycket att de går att skilja från
    /// planeten – precis som de syns i en kikare eller ett litet teleskop. En måne bakom Jupiter ritas inte.
    /// </summary>
    private void DrawGalilean(DrawingContext dc, BodyState jup, Vec3 h, Point p, double diskR, double drawnR)
    {
        if (_frame is null) return;
        var pole = PlanetRenderer.PoleEquatorial("jupiter");
        var offs = Moons.Galilean(_frame.JdTt, jup.Geo * -1, pole);
        var j0 = _frame.ToHorizon(jup.Geo.Normalized());
        // Io är närmast: syns den inte skild från planeten är det ingen idé att rita någon av dem.
        double rjPx = 71_492 / jup.DistanceKm * LocalScale(h);
        if (rjPx * 5.9 < Math.Max(diskR, 2) + 3) return;
        bool labels = rjPx * 26 > 90;
        for (int i = 0; i < 4; i++)
        {
            var geo = jup.Geo + offs[i] * (1 / AstroMath.AuKm);
            var hm = (h + _frame.ToHorizon(geo.Normalized()) - j0).Normalized();
            if (!Project(hm, out var mp)) continue;
            bool behind = offs[i].Dot(jup.Geo) > 0;   // längre bort än Jupiter
            if (behind && (mp - p).Length < Math.Max(diskR, 1)) continue;
            double mr = Math.Max(1.4, Math.Min(3, rjPx * 0.035));
            dc.DrawEllipse(GetBrush(A(Rgb(235, 225, 200), 0.35)), null, mp, mr * 2.2, mr * 2.2);
            dc.DrawEllipse(GetBrush(Rgb(240, 232, 210)), null, mp, mr, mr);
            if (labels) TryLabel(dc, Moons.GalileanNames[i], mp, mr, 10.5, Rgb(190, 200, 220));
        }
    }

    private void DrawMoon(DrawingContext dc, BodyState moon, Vec3 h, Point p, double r, BodyState? sun)
    {
        dc.DrawEllipse(GetBrush(Rgb(52, 54, 60)), null, p, r, r);
        if (sun is null || _frame is null) return;

        // Riktningen mot solen på skärmen: ta ett litet steg från månen längs storcirkeln mot solen.
        var sunH = Topocentric.Horizon(sun, _frame);
        var d = sunH - h * h.Dot(sunH);
        double angle = 0;
        if (d.Length > 1e-9 && Project((h + d.Normalized() * 0.01).Normalized(), out var q, -0.99))
            angle = Math.Atan2(q.Y - p.Y, q.X - p.X) * AstroMath.Rad;

        double i = moon.PhaseAngleDeg;
        double rx = r * Math.Abs(Math.Cos(i * AstroMath.Deg));
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            // Belyst halvcirkel mot +x, sedan terminatorn (en halv ellips) tillbaka.
            ctx.BeginFigure(new Point(0, -r), true, true);
            ctx.ArcTo(new Point(0, r), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
            ctx.ArcTo(new Point(0, -r), new Size(Math.Max(0.01, rx), r), 0, false,
                i < 90 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, false, false);
        }
        var tg = new TransformGroup();
        tg.Children.Add(new RotateTransform(angle));
        tg.Children.Add(new TranslateTransform(p.X, p.Y));
        g.Transform = tg;
        g.Freeze();
        var mg = new RadialGradientBrush(Tint(A(Rgb(240, 240, 225), 0.3)), Tint(A(Rgb(240, 240, 225), 0)));
        mg.Freeze();
        dc.DrawEllipse(mg, null, p, r * 2.4, r * 2.4);
        dc.DrawGeometry(GetBrush(Rgb(236, 234, 220)), null, g);
    }

    /// <summary>
    /// Marken. Horisonten är en storcirkel, och i stereografisk projektion blir den en cirkel på skärmen
    /// (eller en rak linje när blicken är exakt vågrät). Ritas som en geometri i stället för punkt för punkt.
    /// </summary>
    private void DrawGround(DrawingContext dc, Rect bounds, double sunAlt, bool seeThrough)
    {
        Color nightG = Rgb(10, 16, 14), dayG = Rgb(38, 54, 40);
        var ground = Lerp(nightG, dayG, (sunAlt + 8) / 12);
        var brush = GetBrush(A(ground, seeThrough ? 0.55 : 1));
        var linePen = GetPen(Rgb(70, 110, 90), 1.4);

        double sa = Math.Sin(_alt * AstroMath.Deg);
        var big = bounds;
        big.Inflate(50, 50);
        if (Math.Abs(sa) < 0.03)
        {
            double y = _cy + _scale * 2 * Math.Tan(_alt * AstroMath.Deg / 2);
            dc.DrawRectangle(brush, null, new Rect(big.Left, y, big.Width, Math.Max(0, big.Bottom - y)));
            dc.DrawLine(linePen, new Point(big.Left, y), new Point(big.Right, y));
            return;
        }
        double cy = _cy - _scale * 2 * Math.Cos(_alt * AstroMath.Deg) / sa;
        double rad = _scale * 2 / Math.Abs(sa);
        var circle = new EllipseGeometry(new Point(_cx, cy), rad, rad);
        Geometry g = sa > 0
            ? Geometry.Combine(new RectangleGeometry(big), circle, GeometryCombineMode.Exclude, null)
            : circle;
        dc.DrawGeometry(brush, null, g);
        dc.DrawEllipse(null, linePen, new Point(_cx, cy), rad, rad);
    }

    private void DrawCardinals(DrawingContext dc)
    {
        string[] names = ["N", "NO", "O", "SO", "S", "SV", "V", "NV"];
        for (int i = 0; i < 8; i++)
        {
            var h = SkyFrame.FromAltAz(0, i * 45);
            if (!Project(h, out var p, -0.2) || !OnScreen(p, 0)) continue;
            bool main = i % 2 == 0;
            var ft = Text(names[i], main ? 17 : 12.5, main ? Rgb(232, 236, 248) : Rgb(150, 170, 160), bold: main);
            // Håll bokstaven ovanför raden med synfält till vänster och knapparna till höger.
            double buttons = ActualWidth >= 800 ? 310 : 110;
            double bottom = ActualHeight - (p.X > ActualWidth - buttons ? 52 : 34);
            dc.DrawText(ft, new Point(p.X - ft.Width / 2, Math.Min(p.Y + 6, bottom - ft.Height)));
        }
    }

    // ---------------------------------------------------------- linjer på himlen

    /// <summary>Ritar en kurva genom horisontvektorer, och bryter den där den försvinner bakom betraktaren.</summary>
    private void DrawCurve(DrawingContext dc, IEnumerable<Vec3> points, Pen pen, bool hideBelowHorizon)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            bool open = false;
            Point last = default;
            foreach (var h in points)
            {
                Point p = default;
                bool ok = (!hideBelowHorizon || h.Z >= -0.005) && Project(h, out p, -0.4);
                if (ok && open && (Math.Abs(p.X - last.X) > ActualWidth || Math.Abs(p.Y - last.Y) > ActualHeight)) ok = false;
                if (!ok) { open = false; continue; }
                if (!open) { ctx.BeginFigure(p, false, false); open = true; }
                else ctx.LineTo(p, true, false);
                last = p;
            }
        }
        g.Freeze();
        dc.DrawGeometry(null, pen, g);
    }

    private void DrawAltAzGrid(DrawingContext dc)
    {
        var pen = GetPen(A(Rgb(80, 160, 120), 0.35), 0.8);
        for (int alt = 15; alt < 90; alt += 15)
            DrawCurve(dc, Enumerable.Range(0, 181).Select(k => SkyFrame.FromAltAz(alt, k * 2.0)), pen, false);
        for (int az = 0; az < 360; az += 30)
            DrawCurve(dc, Enumerable.Range(0, 46).Select(k => SkyFrame.FromAltAz(k * 2.0, az)), pen, false);
        for (int alt = 15; alt < 90; alt += 15)
            if (Project(SkyFrame.FromAltAz(alt, _az), out var p) && OnScreen(p, 0))
                dc.DrawText(Text($"{alt}°", 10, A(Rgb(110, 190, 150), 0.8)), new Point(p.X + 3, p.Y - 14));
    }

    private void DrawEquatorialGrid(DrawingContext dc)
    {
        if (_frame is null) return;
        var pen = GetPen(A(Rgb(120, 120, 220), 0.35), 0.8);
        var eqPen = GetPen(A(Rgb(150, 150, 255), 0.6), 1.2);
        var toJ2000 = _frame.Precession.Transposed;
        Vec3 H(double raDeg, double decDeg) => SkyFrame.Refract(_frame.ToHorizon(toJ2000.Apply(Vec3.FromSpherical(raDeg, decDeg))));
        bool hide = !AppSettings.Current.ShowBelowHorizon;
        for (int dec = -60; dec <= 80; dec += 20)
            DrawCurve(dc, Enumerable.Range(0, 181).Select(k => H(k * 2.0, dec)), dec == 0 ? eqPen : pen, hide);
        for (int ra = 0; ra < 24; ra += 2)
            DrawCurve(dc, Enumerable.Range(0, 81).Select(k => H(ra * 15.0, -80 + k * 2.0)), pen, hide);
        for (int ra = 0; ra < 24; ra += 2)
        {
            var h = H(ra * 15.0, 0);
            if ((!hide || h.Z > 0) && Project(h, out var p) && OnScreen(p, 0))
                dc.DrawText(Text($"{ra}h", 10, A(Rgb(160, 160, 255), 0.85)), new Point(p.X + 3, p.Y + 2));
        }
    }

    private void DrawEcliptic(DrawingContext dc)
    {
        if (_frame is null) return;
        var pen = GetPen(A(Rgb(250, 200, 80), 0.5), 1.1, dashed: true);
        bool hide = !AppSettings.Current.ShowBelowHorizon;
        Vec3 H(double lon) => SkyFrame.Refract(_frame.ToHorizon(AstroMath.EclipticToEquatorial(Vec3.FromSpherical(lon, 0))));
        DrawCurve(dc, Enumerable.Range(0, 181).Select(k => H(k * 2.0)), pen, hide);
        // Etikett där ekliptikan syns närmast mitten av bilden
        Point? best = null;
        double bestD = double.MaxValue;
        for (int k = 0; k < 360; k += 5)
        {
            var h = H(k);
            if (hide && h.Z < 0.03) continue;
            if (!Project(h, out var p) || !OnScreen(p, -40)) continue;
            double dd = Math.Abs(p.X - _cx) + Math.Abs(p.Y - _cy) * 0.3;
            if (dd < bestD) { bestD = dd; best = p; }
        }
        if (best is { } bp)
            dc.DrawText(Text("Ekliptikan", 10.5, A(Rgb(250, 200, 80), 0.8)), new Point(bp.X + 4, bp.Y + 2));
    }

    // =====================================================================
    //  Mus
    // =====================================================================

    private Point _downPoint;
    private double _downAz, _downAlt;
    private bool _dragging, _mouseDown;
    private SkySelection? _hover;
    private Point? _hoverPoint;

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        _downPoint = e.GetPosition(this);
        _downAz = _az;
        _downAlt = _alt;
        _dragging = false;
        _mouseDown = true;
        CaptureMouse();
        if (e.ClickCount == 2)
        {
            var pick = Pick(_downPoint);
            if (pick is not null && _frame is not null && Topocentric.HorizonOf(pick, _frame, _bodies) is { } h)
            {
                Selected = pick;
                LookAt(h);
            }
        }
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var pos = e.GetPosition(this);
        if (_mouseDown && e.LeftButton == MouseButtonState.Pressed)
        {
            var d = pos - _downPoint;
            if (!_dragging && d.Length > 4) { _dragging = true; Cursor = Cursors.SizeAll; }
            if (_dragging)
            {
                double degPerPx = _fov / Math.Max(1, ActualWidth);
                _az = AstroMath.Norm360(_downAz - d.X * degPerPx);
                _alt = Math.Clamp(_downAlt + d.Y * degPerPx, -89.5, 89.5);
                _hover = null;
                InvalidateVisual();
                ViewChanged?.Invoke();
                Panned?.Invoke();
            }
            return;
        }

        var hov = Pick(pos);
        bool changed = !(hov is null ? _hover is null : hov.Same(_hover));
        if (changed)
        {
            _hover = hov;
            Cursor = hov is null ? Cursors.Arrow : Cursors.Hand;
        }
        _hoverPoint = pos;
        // Rita om bara när namnet ska visas, flyttas eller tas bort.
        if (changed || _hover is not null) InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hover is not null) { _hover = null; InvalidateVisual(); }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!_mouseDown) return;
        _mouseDown = false;
        ReleaseMouseCapture();
        Cursor = Cursors.Arrow;
        if (!_dragging && e.ClickCount == 1)
            Selected = Pick(e.GetPosition(this));
        _dragging = false;
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        Fov = _fov * (e.Delta > 0 ? 0.87 : 1 / 0.87);
        ViewChanged?.Invoke();
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        double step = _fov / 12;
        switch (e.Key)
        {
            case Key.Left: ViewAz = _az - step; break;
            case Key.Right: ViewAz = _az + step; break;
            case Key.Up: ViewAlt = _alt + step; break;
            case Key.Down: ViewAlt = _alt - step; break;
            case Key.Add: case Key.OemPlus: Fov = _fov * 0.87; break;
            case Key.Subtract: case Key.OemMinus: Fov = _fov / 0.87; break;
            default: return;
        }
        ViewChanged?.Invoke();
        e.Handled = true;
    }

    /// <summary>Närmaste objekt under muspekaren (planeter går före stjärnor).</summary>
    private SkySelection? Pick(Point pos)
    {
        SkySelection? best = null;
        double bestScore = double.MaxValue;
        foreach (var (p, r, sel, prio) in _hits)
        {
            double d = (p - pos).Length;
            double reach = Math.Max(r + 6, prio < 0 ? 30 : 10);
            if (d > reach) continue;
            double score = d - prio * 6;
            if (score < bestScore) { bestScore = score; best = sel; }
        }
        return best;
    }
}
