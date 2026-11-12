using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>
/// Solsystemet i 3D med fri kamera. Ritas med egen perspektivprojektion (som en enkel 3D-motor),
/// vilket ger full kontroll över banor, ljussättning, etiketter och skalbyte.
///
/// Koordinatsystemet är heliocentriskt och ekliptiskt (J2000): x mot vårdagjämningspunkten,
/// z mot ekliptikans nordpol. En enhet är 1 AU i verklig skala.
/// </summary>
public sealed class OrbitCanvas : FrameworkElement
{
    // ------------------------------------------------------------ tillstånd

    private double _t;                       // julianska sekel sedan J2000 (TT)
    private readonly Dictionary<BodyInfo, Vec3> _pos = [];   // heliocentriskt, AU
    private Vec3 _moonGeo;                   // månen relativt jorden, AU
    private readonly Dictionary<BodyInfo, Vec3[]> _orbits = [];
    private double _orbitsT = double.NaN;

    /// <summary>0 = verklig skala, 1 = läsbar skala. Animeras mjukt vid byte.</summary>
    private double _readable = 1, _readableTarget = 1;

    // Kamera: kretsar kring en målpunkt
    private Vec3 _target;
    private double _yaw = -60, _pitch = 32, _dist = 16;
    private const double FovDeg = 50;

    public bool ShowOrbits { get; set; } = true;
    public bool ShowNames { get; set; } = true;
    public bool ShowBelt { get; set; } = true;
    public bool ShowEarthLine { get; set; }

    private BodyInfo? _selected;
    public BodyInfo? Selected
    {
        get => _selected;
        set { _selected = value; SelectionChanged?.Invoke(value); InvalidateVisual(); }
    }

    /// <summary>Kameran följer det valda objektet.</summary>
    public bool Follow { get; set; } = true;

    public event Action<BodyInfo?>? SelectionChanged;

    public bool RealScale
    {
        get => _readableTarget < 0.5;
        set
        {
            _readableTarget = value ? 0 : 1;
            EnsureAnimation();
        }
    }

    public OrbitCanvas()
    {
        ClipToBounds = true;
        Focusable = true;
        BuildBelt();
        BuildStars();
    }

    // ------------------------------------------------------------ uppdatering

    public void Update(double t)
    {
        _t = t;
        foreach (var b in SolarSystem.Planets)
            _pos[b] = b.Orbit!.HeliocentricEcliptic(t);
        _pos[SolarSystem.Sun] = new Vec3(0, 0, 0);
        _moonGeo = AstroMath.EquatorialToEcliptic(SolarSystem.MoonGeocentric(t)) * (1 / AstroMath.AuKm);
        _pos[SolarSystem.Moon] = _pos[SolarSystem.Earth] + _moonGeo;

        // Banorna ändras mycket långsamt – räkna om dem när tiden har flyttats mer än ett år.
        if (double.IsNaN(_orbitsT) || Math.Abs(t - _orbitsT) > 0.01) BuildOrbits(t);
        InvalidateVisual();
    }

    /// <summary>Heliocentrisk position (AU) för ett objekt.</summary>
    public Vec3 PositionOf(BodyInfo b) => _pos.TryGetValue(b, out var p) ? p : new Vec3(0, 0, 0);

    private void BuildOrbits(double t)
    {
        _orbitsT = t;
        _orbits.Clear();
        foreach (var b in SolarSystem.Planets)
        {
            var o = b.Orbit!;
            double periodCenturies = o.PeriodYears(t) / 100;
            const int n = 240;
            var pts = new Vec3[n + 1];
            for (int i = 0; i <= n; i++)
                pts[i] = o.HeliocentricEcliptic(t + periodCenturies * i / n);
            _orbits[b] = pts;
        }
    }

    // ------------------------------------------------------------ asteroidbälte och stjärnor

    private readonly List<(double A, double Phase0, double Z, double Size)> _belt = [];
    private readonly List<(Vec3 Dir, double Mag, Color Col)> _stars = [];

    private void BuildBelt()
    {
        var rnd = new Random(42);
        for (int i = 0; i < 1400; i++)
        {
            // Huvudbältet mellan 2,1 och 3,3 AU. Illustration – inte verkliga asteroider.
            double a = 2.1 + 1.2 * Math.Sqrt(rnd.NextDouble());
            _belt.Add((a, rnd.NextDouble() * 360, (rnd.NextDouble() - 0.5) * 0.25 * a * 0.15, rnd.NextDouble()));
        }
    }

    private void BuildStars()
    {
        foreach (var s in StarCatalog.Instance.Stars)
        {
            if (s.Mag > 5.2) break;
            var col = StarPhysics.ColorFromTemperature(StarPhysics.TemperatureFromBV(s.BV));
            _stars.Add((AstroMath.EquatorialToEcliptic(s.Dir), s.Mag, col));
        }
    }

    // ------------------------------------------------------------ skala

    /// <summary>Avstånd i scenen för ett verkligt avstånd från solen. Läsbar skala trycker ihop det yttre solsystemet.</summary>
    private Vec3 ScenePos(Vec3 au)
    {
        double r = au.Length;
        if (r < 1e-12) return au;
        double readable = 2.2 * Math.Sqrt(r);
        double rr = r + (readable - r) * _readable;
        return au * (rr / r);
    }

    private double SceneRadius(BodyInfo b)
    {
        double real = b.RadiusKm / AstroMath.AuKm;
        double readable = b.Kind == BodyKind.Sun ? 0.42 : b.Kind == BodyKind.Moon ? 0.025 : 0.07 * Math.Pow(b.RadiusKm / 6371.0, 0.45);
        return real + (readable - real) * _readable;
    }

    /// <summary>Månens position i scenen: i läsbar skala förstoras avståndet till jorden så att månen syns.</summary>
    private Vec3 MoonScene()
    {
        var earth = ScenePos(_pos[SolarSystem.Earth]);
        double realLen = _moonGeo.Length;
        double readableLen = 0.2;
        double len = realLen + (readableLen - realLen) * _readable;
        return earth + _moonGeo.Normalized() * len;
    }

    private Vec3 SceneOf(BodyInfo b) => b == SolarSystem.Moon ? MoonScene() : ScenePos(PositionOf(b));

    // ------------------------------------------------------------ kamera

    private Vec3 _cam, _f, _r, _u;
    private double _focal, _cx, _cy;

    private void SetupCamera()
    {
        if (Follow && _selected is not null)
        {
            // Mjuk förflyttning mot det valda objektet.
            var goal = SceneOf(_selected);
            _target = _target + (goal - _target) * 0.25;
            if ((goal - _target).Length > 1e-4) EnsureAnimation();
        }
        double y = _yaw * AstroMath.Deg, p = _pitch * AstroMath.Deg;
        var dir = new Vec3(Math.Cos(p) * Math.Cos(y), Math.Cos(p) * Math.Sin(y), Math.Sin(p));
        _cam = _target + dir * _dist;
        _f = (-dir).Normalized();
        _r = _f.Cross(new Vec3(0, 0, 1)).Normalized();
        _u = _r.Cross(_f);
        _cx = ActualWidth / 2;
        _cy = ActualHeight / 2;
        _focal = (ActualHeight / 2) / Math.Tan(FovDeg / 2 * AstroMath.Deg);
    }

    private bool Project(Vec3 world, out Point p, out double depth)
    {
        var v = world - _cam;
        depth = v.Dot(_f);
        if (depth < 1e-6) { p = default; return false; }
        p = new Point(_cx + _focal * v.Dot(_r) / depth, _cy - _focal * v.Dot(_u) / depth);
        return true;
    }

    // ------------------------------------------------------------ animation (skalbyte och kamerafölj)

    private bool _animating;

    private void EnsureAnimation()
    {
        if (_animating) return;
        _animating = true;
        CompositionTarget.Rendering += OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        bool busy = false;
        if (Math.Abs(_readable - _readableTarget) > 1e-3)
        {
            _readable += (_readableTarget - _readable) * 0.12;
            busy = true;
        }
        else _readable = _readableTarget;

        if (Follow && _selected is not null && (SceneOf(_selected) - _target).Length > 1e-4) busy = true;
        InvalidateVisual();
        if (!busy)
        {
            CompositionTarget.Rendering -= OnFrame;
            _animating = false;
        }
    }

    // ------------------------------------------------------------ ritning

    private static readonly Typeface Face = new(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface FaceN = new(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    private FormattedText Text(string s, double size, Color c, bool bold = true) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, bold ? Face : FaceN, size, Frozen(c), VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private readonly Dictionary<uint, SolidColorBrush> _brushes = [];
    private SolidColorBrush Frozen(Color c)
    {
        uint key = (uint)(c.A << 24 | c.R << 16 | c.G << 8 | c.B);
        if (!_brushes.TryGetValue(key, out var b)) { b = new SolidColorBrush(c); b.Freeze(); _brushes[key] = b; }
        return b;
    }
    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Clamp(a * 255, 0, 255), c.R, c.G, c.B);

    private readonly List<(Point P, double R, BodyInfo B)> _hits = [];

    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        if (bounds.Width < 2 || bounds.Height < 2) return;
        dc.DrawRectangle(Frozen(Color.FromRgb(3, 5, 12)), null, bounds);
        if (_pos.Count == 0) return;
        SetupCamera();
        _hits.Clear();

        // --- Stjärnor i bakgrunden (oändligt långt bort: bara riktningen räknas)
        foreach (var (dir, mag, col) in _stars)
        {
            double z = dir.Dot(_f);
            if (z <= 0.05) continue;
            var p = new Point(_cx + _focal * dir.Dot(_r) / z, _cy - _focal * dir.Dot(_u) / z);
            if (!bounds.Contains(p)) continue;
            double r = Math.Max(0.5, 1.9 - 0.3 * mag);
            dc.DrawEllipse(Frozen(A(col, Math.Clamp(0.95 - mag * 0.13, 0.25, 0.95))), null, p, r, r);
        }

        // --- Ekliptikans plan: svaga ringar var 5:e AU (verklig) eller vid 1, 5, 10, 20, 30 AU
        var gridPen = new Pen(Frozen(A(Color.FromRgb(70, 90, 140), 0.18)), 1);
        gridPen.Freeze();
        foreach (double au in new[] { 1.0, 5.0, 10.0, 20.0, 30.0 })
            DrawRing(dc, au, gridPen);

        // --- Banor
        if (ShowOrbits)
            foreach (var b in SolarSystem.Planets)
            {
                bool sel = b == _selected;
                var pen = new Pen(Frozen(A(b.Color, sel ? 0.85 : 0.38)), sel ? 1.8 : 1.1);
                pen.Freeze();
                DrawPolyline(dc, _orbits[b].Select(ScenePos), pen);
            }

        // --- Asteroidbältet
        if (ShowBelt)
        {
            double years = _t * 100;
            var beltBrush = Frozen(A(Color.FromRgb(170, 160, 140), 0.55));
            foreach (var (a, ph, z, size) in _belt)
            {
                double ang = (ph + 360 * years / Math.Pow(a, 1.5)) * AstroMath.Deg;
                var w = ScenePos(new Vec3(a * Math.Cos(ang), a * Math.Sin(ang), z));
                if (!Project(w, out var p, out _) || !bounds.Contains(p)) continue;
                double r = 0.6 + size * 0.7;
                dc.DrawEllipse(beltBrush, null, p, r, r);
            }
        }

        // --- Linje jorden → vald planet (visar varför planeter ibland går baklänges)
        if (ShowEarthLine && _selected is { } selB && selB != SolarSystem.Earth && selB != SolarSystem.Sun)
        {
            var e = SceneOf(SolarSystem.Earth);
            var s = SceneOf(selB);
            if (Project(e, out var pe, out _) && Project(s, out var ps, out _))
            {
                var linePen = new Pen(Frozen(A(Color.FromRgb(34, 211, 238), 0.8)), 1.4) { DashStyle = new DashStyle([5, 4], 0) };
                linePen.Freeze();
                // Förläng linjen bortom planeten: det är så vi ser den mot stjärnorna.
                var far = e + (s - e).Normalized() * 400;
                if (Project(far, out var pf, out _)) dc.DrawLine(linePen, pe, pf); else dc.DrawLine(linePen, pe, ps);
            }
        }

        // --- Solen och planeterna, längst bort först
        var sunScene = new Vec3(0, 0, 0);
        Project(sunScene, out var sunScreen, out _);
        var bodies = new List<(BodyInfo B, Vec3 W, Point P, double Depth, double R)>();
        foreach (var b in SolarSystem.Planets.Append(SolarSystem.Sun).Append(SolarSystem.Moon))
        {
            var w = SceneOf(b);
            if (!Project(w, out var p, out var depth)) continue;
            double r = _focal * SceneRadius(b) / depth;
            bodies.Add((b, w, p, depth, r));
        }
        foreach (var (b, w, p, depth, r) in bodies.OrderByDescending(x => x.Depth))
        {
            if (b == SolarSystem.Sun)
            {
                double rs = Math.Max(4, r);
                var glow = new RadialGradientBrush(A(Color.FromRgb(255, 220, 130), 0.55), A(Color.FromRgb(255, 170, 60), 0));
                glow.Freeze();
                dc.DrawEllipse(glow, null, p, rs * 5, rs * 5);
                var core = new RadialGradientBrush(Color.FromRgb(255, 252, 230), Color.FromRgb(255, 200, 90)) { GradientOrigin = new Point(0.45, 0.4) };
                core.Freeze();
                dc.DrawEllipse(core, null, p, rs, rs);
                _hits.Add((p, Math.Max(rs, 8), b));
                continue;
            }
            double rp = Math.Max(b == SolarSystem.Moon ? 1.5 : 2.2, r);
            if (b == SolarSystem.Saturn) DrawSaturnRings(dc, w, SceneRadius(b), depth, back: true);
            DrawPlanet(dc, b, w, p, rp, sunScene);
            if (b == SolarSystem.Saturn) DrawSaturnRings(dc, w, SceneRadius(b), depth, back: false);
            if (b == _selected)
            {
                var selPen = new Pen(Frozen(Color.FromRgb(34, 211, 238)), 1.6);
                selPen.Freeze();
                dc.DrawEllipse(null, selPen, p, rp + 7, rp + 7);
            }
            _hits.Add((p, Math.Max(rp, 7), b));
        }

        // --- Namn
        if (ShowNames)
            foreach (var (b, _, p, _, r) in bodies)
            {
                if (b == SolarSystem.Moon && _readable < 0.5 && b != _selected) continue;
                var c = b == SolarSystem.Sun ? Color.FromRgb(255, 230, 160) : Color.FromRgb(
                    (byte)((b.Color.R + 255) / 2), (byte)((b.Color.G + 255) / 2), (byte)((b.Color.B + 255) / 2));
                var ft = Text(b.Name, b == _selected ? 14 : 12, c);
                double rr = Math.Max(b == SolarSystem.Sun ? 4 : 2.2, r);
                dc.DrawText(ft, new Point(p.X + rr + 5, p.Y - ft.Height / 2));
            }

        // --- Skala och hjälptext
        string scale = _readable > 0.5
            ? "Läsbar skala: avstånden är hoptryckta (√r) och planeterna kraftigt förstorade"
            : "Verklig skala: avstånd och storlekar stämmer – planeterna är mindre än en pixel";
        var info = Text(scale + "  ·  Dra för att vrida · högerklick-dra för att flytta · rulla för att zooma",
            11.5, A(Color.FromRgb(200, 210, 235), 0.75), bold: false);
        dc.DrawText(info, new Point(12, ActualHeight - info.Height - 10));
    }

    private void DrawPlanet(DrawingContext dc, BodyInfo b, Vec3 w, Point p, double r, Vec3 sun)
    {
        // Fas: vinkeln Sol–planet–kamera avgör hur mycket av den belysta sidan vi ser.
        var toSun = (sun - w).Normalized();
        var toCam = (_cam - w).Normalized();
        double phase = Math.Acos(Math.Clamp(toSun.Dot(toCam), -1, 1)) * AstroMath.Rad;

        // Riktningen mot solen på skärmen
        double angle = 0;
        var step = w + toSun * Math.Max(1e-6, SceneRadius(b) * 2);
        if (Project(step, out var q, out _)) angle = Math.Atan2(q.Y - p.Y, q.X - p.X) * AstroMath.Rad;

        var dark = Color.FromRgb((byte)(b.Color.R * 0.12), (byte)(b.Color.G * 0.12), (byte)(b.Color.B * 0.14));
        dc.DrawEllipse(Frozen(dark), null, p, r, r);

        double rx = r * Math.Abs(Math.Cos(phase * AstroMath.Deg));
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(new Point(0, -r), true, true);
            ctx.ArcTo(new Point(0, r), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
            ctx.ArcTo(new Point(0, -r), new Size(Math.Max(0.01, rx), r), 0, false,
                phase < 90 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, false, false);
        }
        var tg = new TransformGroup();
        tg.Children.Add(new RotateTransform(angle));
        tg.Children.Add(new TranslateTransform(p.X, p.Y));
        g.Transform = tg;
        g.Freeze();

        var lit = new RadialGradientBrush(Color.FromRgb(
                (byte)Math.Min(255, b.Color.R + 30), (byte)Math.Min(255, b.Color.G + 30), (byte)Math.Min(255, b.Color.B + 30)), b.Color)
        { Center = new Point(0.5, 0.5), GradientOrigin = new Point(0.5, 0.5) };
        lit.Freeze();
        dc.DrawGeometry(lit, null, g);

        if (r > 6)
        {
            var atm = new Pen(Frozen(A(b.Color, 0.35)), 1);
            atm.Freeze();
            dc.DrawEllipse(null, atm, p, r + 0.5, r + 0.5);
        }
    }

    /// <summary>Saturnus ringar i ringplanet (polen RA 40,59°, Dek 83,54°). Bakre halvan ritas före planeten, främre efter.</summary>
    private void DrawSaturnRings(DrawingContext dc, Vec3 center, double planetR, double centerDepth, bool back)
    {
        var pole = AstroMath.EquatorialToEcliptic(Vec3.FromSpherical(40.589, 83.537));
        var a = pole.Cross(new Vec3(0, 0, 1)).Normalized();
        var bb = pole.Cross(a).Normalized();
        double inner = planetR * 1.24, outer = planetR * 2.27;
        const int n = 72;
        var brush = Frozen(A(Color.FromRgb(225, 205, 160), 0.55));
        for (int i = 0; i < n; i++)
        {
            double t0 = 2 * Math.PI * i / n, t1 = 2 * Math.PI * (i + 1) / n;
            var d0 = a * Math.Cos(t0) + bb * Math.Sin(t0);
            var d1 = a * Math.Cos(t1) + bb * Math.Sin(t1);
            var mid = center + (d0 + d1) * (0.5 * (inner + outer) / 2);
            bool isBack = (mid - _cam).Dot(_f) > centerDepth;
            if (isBack != back) continue;
            if (!Project(center + d0 * inner, out var p0, out _) || !Project(center + d0 * outer, out var p1, out _) ||
                !Project(center + d1 * outer, out var p2, out _) || !Project(center + d1 * inner, out var p3, out _)) continue;
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(p0, true, true);
                ctx.LineTo(p1, false, false);
                ctx.LineTo(p2, false, false);
                ctx.LineTo(p3, false, false);
            }
            g.Freeze();
            dc.DrawGeometry(brush, null, g);
        }
    }

    private void DrawRing(DrawingContext dc, double au, Pen pen)
    {
        const int n = 120;
        DrawPolyline(dc, Enumerable.Range(0, n + 1).Select(i =>
        {
            double ang = 2 * Math.PI * i / n;
            return ScenePos(new Vec3(au * Math.Cos(ang), au * Math.Sin(ang), 0));
        }), pen);
    }

    private void DrawPolyline(DrawingContext dc, IEnumerable<Vec3> pts, Pen pen)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            bool open = false;
            foreach (var w in pts)
            {
                Point p = default;
                bool ok = Project(w, out p, out _);
                if (!ok) { open = false; continue; }
                if (!open) { ctx.BeginFigure(p, false, false); open = true; }
                else ctx.LineTo(p, true, false);
            }
        }
        g.Freeze();
        dc.DrawGeometry(null, pen, g);
    }

    // ------------------------------------------------------------ kamerastyrning

    /// <summary>Visar hela solsystemet (eller de inre planeterna).</summary>
    public void Overview(bool inner)
    {
        Selected = null;
        _target = new Vec3(0, 0, 0);
        _dist = inner ? (_readableTarget > 0.5 ? 7 : 4) : (_readableTarget > 0.5 ? 18 : 70);
        _pitch = 35;
        InvalidateVisual();
    }

    /// <summary>Väljer ett objekt och zoomar in på det.</summary>
    public void FocusOn(BodyInfo b)
    {
        Selected = b;
        Follow = true;
        // Storleken i den skala vi är på väg till (skalbytet animeras).
        double save = _readable;
        _readable = _readableTarget;
        double r = SceneRadius(b);
        _readable = save;
        _dist = b == SolarSystem.Sun ? (_readableTarget > 0.5 ? 6 : 0.1) : Math.Max(r * 14, _readableTarget > 0.5 ? 0.9 : 0.002);
        EnsureAnimation();
    }

    private Point _down;
    private double _downYaw, _downPitch;
    private Vec3 _downTarget;
    private bool _dragging, _left, _right;

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        _down = e.GetPosition(this);
        _downYaw = _yaw;
        _downPitch = _pitch;
        _downTarget = _target;
        _dragging = false;
        _left = e.ChangedButton == MouseButton.Left;
        _right = e.ChangedButton == MouseButton.Right;
        CaptureMouse();
        if (_left && e.ClickCount == 2 && Pick(_down) is { } b) FocusOn(b);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_left && !_right) return;
        var d = e.GetPosition(this) - _down;
        if (!_dragging && d.Length > 4) _dragging = true;
        if (!_dragging) return;
        if (_left)
        {
            _yaw = _downYaw - d.X * 0.35;
            _pitch = Math.Clamp(_downPitch + d.Y * 0.35, -89, 89);
        }
        else
        {
            // Flytta målpunkten i bildplanet (kameran slutar följa).
            Follow = false;
            double k = _dist / _focal;
            _target = _downTarget - _r * (d.X * k) + _u * (d.Y * k);
        }
        InvalidateVisual();
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        ReleaseMouseCapture();
        if (_left && !_dragging && e.ChangedButton == MouseButton.Left && e.ClickCount == 1)
        {
            var b = Pick(e.GetPosition(this));
            if (b is not null) { Selected = b; Follow = true; EnsureAnimation(); }
        }
        _left = _right = false;
        _dragging = false;
        e.Handled = true;
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        _dist = Math.Clamp(_dist * (e.Delta > 0 ? 0.85 : 1 / 0.85), 1e-4, 400);
        InvalidateVisual();
        e.Handled = true;
    }

    private BodyInfo? Pick(Point pos)
    {
        BodyInfo? best = null;
        double bestD = double.MaxValue;
        foreach (var (p, r, b) in _hits)
        {
            double d = (p - pos).Length;
            if (d <= r + 6 && d < bestD) { bestD = d; best = b; }
        }
        return best;
    }
}
