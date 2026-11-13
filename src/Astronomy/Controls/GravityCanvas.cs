using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>Uppgifter om banan just nu (visas i panelen bredvid).</summary>
public sealed record OrbitState(double R, double V, double Energy, double Ecc, double A, double PeriodYears, double EscapeV,
    bool Bound, bool Crashed, double SectorArea1, double SectorArea2);

/// <summary>
/// Gravitationssandlåda: en kropp kretsar kring en stjärna enligt Newtons gravitationslag.
/// Dra med musen för att skjuta iväg kroppen (startpunkt och hastighet). Med "Keplers andra lag"
/// färgas ytor som sveps på lika lång tid – och de blir lika stora.
///
/// Enheter: AU, år och solmassor. Då är G·M = 4π²·M (AU³/år²), och jordens fart är 2π AU/år.
/// </summary>
public sealed class GravityCanvas : FrameworkElement
{
    private const double FourPi2 = 4 * Math.PI * Math.PI;
    /// <summary>1 AU/år i km/s.</summary>
    public const double AuPerYearKmS = 4.7406;

    private double _mass = 1;
    private Vec2 _r = new(1, 0), _v = new(0, 2 * Math.PI);
    private double _time;
    private readonly List<(Vec2 P, double T)> _trail = [];
    private bool _crashed;

    private double _pxPerAu = 120;
    private bool _running = true;
    private DateTime _last = DateTime.UtcNow;
    private bool _animating;

    public GravityCanvas()
    {
        ClipToBounds = true;
        Cursor = Cursors.Cross;
        IsVisibleChanged += (_, _) => UpdateAnimation();
    }

    /// <summary>Simulerade år per sekund.</summary>
    public double YearsPerSecond { get; set; } = 0.5;
    public bool ShowSectors { get; set; } = true;
    /// <summary>Tid mellan sektorerna i Keplers andra lag (år).</summary>
    public double SectorYears { get; set; } = 1.0 / 12;

    public double StarMass
    {
        get => _mass;
        set { _mass = value; InvalidateVisual(); }
    }

    public bool Running
    {
        get => _running;
        set { _running = value; _last = DateTime.UtcNow; UpdateAnimation(); }
    }

    public event Action<OrbitState>? StateChanged;

    /// <summary>Startar om med kroppen i (x, 0) AU och farten v (AU/år) rakt "uppåt".</summary>
    public void Launch(double xAu, double vAuPerYear)
    {
        Launch(new Vec2(xAu, 0), new Vec2(0, vAuPerYear));
    }

    public void Launch(Vec2 r, Vec2 v)
    {
        _r = r; _v = v; _time = 0; _crashed = false;
        _trail.Clear();
        _trail.Add((_r, 0));
        double a = r.Length;
        _pxPerAu = Math.Min(ActualWidth, ActualHeight) > 0 ? Math.Min(ActualWidth, ActualHeight) / 2 * 0.8 / Math.Max(1.2, a * 1.3) : 120;
        Running = true;
        Publish();
        InvalidateVisual();
    }

    public void ClearTrail()
    {
        _trail.Clear();
        _trail.Add((_r, _time));
        InvalidateVisual();
    }

    private void UpdateAnimation()
    {
        bool want = IsVisible && _running && !_crashed;
        if (want && !_animating) { _last = DateTime.UtcNow; CompositionTarget.Rendering += OnFrame; _animating = true; }
        else if (!want && _animating) { CompositionTarget.Rendering -= OnFrame; _animating = false; }
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        double dtReal = Math.Min(0.05, (now - _last).TotalSeconds);
        _last = now;
        Step(dtReal * YearsPerSecond);
        InvalidateVisual();
    }

    /// <summary>Stegar fram med "velocity Verlet" och små, avståndsanpassade tidssteg (energin bevaras bra).</summary>
    private void Step(double years)
    {
        double gm = FourPi2 * _mass;
        double done = 0;
        int guard = 0;
        while (done < years && guard++ < 20000)
        {
            double r = _r.Length;
            if (r < 0.01) { _crashed = true; UpdateAnimation(); break; }
            double h = Math.Min(years - done, 0.002 * Math.Pow(r, 1.5) / Math.Sqrt(_mass));
            var acc = _r * (-gm / (r * r * r));
            _v += acc * (h / 2);
            _r += _v * h;
            double r2 = _r.Length;
            var acc2 = _r * (-gm / (r2 * r2 * r2));
            _v += acc2 * (h / 2);
            done += h;
            _time += h;
        }
        if (_trail.Count == 0 || (_trail[^1].P - _r).Length * _pxPerAu > 1.5) _trail.Add((_r, _time));
        if (_trail.Count > 6000) _trail.RemoveRange(0, 1000);
        if (_r.Length > 60) { _running = false; UpdateAnimation(); }
        Publish();
    }

    private (double A1, double A2) LastSectorAreas()
    {
        if (_trail.Count < 3 || SectorYears <= 0) return (double.NaN, double.NaN);
        int k = (int)Math.Floor(_time / SectorYears);
        double Area(int idx)
        {
            double t0 = idx * SectorYears, t1 = (idx + 1) * SectorYears;
            double area = 0;
            Vec2? prev = null;
            foreach (var (p, t) in _trail)
            {
                if (t < t0 || t > t1) continue;
                if (prev is { } q) area += 0.5 * Math.Abs(q.X * p.Y - q.Y * p.X);
                prev = p;
            }
            return area;
        }
        return k >= 2 ? (Area(k - 2), Area(k - 1)) : (double.NaN, double.NaN);
    }

    private void Publish()
    {
        double gm = FourPi2 * _mass;
        double r = _r.Length, v = _v.Length;
        double energy = v * v / 2 - gm / r;
        // Excentricitetsvektorn: e = ((v² − GM/r)·r − (r·v)·v) / GM
        var ev = (_r * (v * v - gm / r) - _v * _r.Dot(_v)) * (1 / gm);
        double a = energy < 0 ? -gm / (2 * energy) : double.PositiveInfinity;
        double period = energy < 0 ? Math.Sqrt(a * a * a / _mass) : double.NaN;
        var (a1, a2) = LastSectorAreas();
        StateChanged?.Invoke(new OrbitState(r, v, energy, ev.Length, a, period, Math.Sqrt(2 * gm / r), energy < 0, _crashed, a1, a2));
    }

    // ------------------------------------------------------------ ritning

    private Point Screen(Vec2 p) => new(ActualWidth / 2 + p.X * _pxPerAu, ActualHeight / 2 - p.Y * _pxPerAu);
    private Vec2 World(Point s) => new((s.X - ActualWidth / 2) / _pxPerAu, -(s.Y - ActualHeight / 2) / _pxPerAu);

    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Clamp(a * 255, 0, 255), c.R, c.G, c.B);
    private static SolidColorBrush S(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    private static Pen Pn(Color c, double w, bool dash = false)
    {
        var p = new Pen(S(c), w);
        if (dash) p.DashStyle = new DashStyle([4, 4], 0);
        p.Freeze();
        return p;
    }
    private FormattedText T(string s, double size, Color c, bool bold = false) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
            size, S(c), VisualTreeHelper.GetDpi(this).PixelsPerDip);

    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(S(Color.FromRgb(4, 6, 14)), null, bounds);
        if (bounds.Width < 100) return;
        var sv = CultureInfo.GetCultureInfo("sv-SE");
        var center = Screen(new Vec2(0, 0));

        // Rutnät: ringar varje AU
        for (int au = 1; au * _pxPerAu < Math.Max(bounds.Width, bounds.Height); au++)
        {
            dc.DrawEllipse(null, Pn(A(Color.FromRgb(60, 80, 130), 0.3), 1), center, au * _pxPerAu, au * _pxPerAu);
            dc.DrawText(T($"{au} AU", 10, A(Color.FromRgb(120, 140, 190), 0.7)), new Point(center.X + au * _pxPerAu + 3, center.Y + 2));
        }

        // Keplers andra lag: färgade sektorer
        if (ShowSectors && _trail.Count > 2 && SectorYears > 0)
        {
            int kNow = (int)Math.Floor(_time / SectorYears);
            int first = Math.Max(0, kNow - 24);
            for (int k = first; k <= kNow; k++)
            {
                double t0 = k * SectorYears, t1 = (k + 1) * SectorYears;
                var g = new StreamGeometry();
                bool any = false;
                using (var ctx = g.Open())
                {
                    ctx.BeginFigure(center, true, true);
                    foreach (var (p, t) in _trail)
                    {
                        if (t < t0 || t > t1) continue;
                        ctx.LineTo(Screen(p), false, false);
                        any = true;
                    }
                }
                if (!any) continue;
                g.Freeze();
                var col = k % 2 == 0 ? Color.FromRgb(34, 211, 238) : Color.FromRgb(139, 92, 246);
                dc.DrawGeometry(S(A(col, k == kNow ? 0.12 : 0.22)), null, g);
            }
        }

        // Spåret
        if (_trail.Count > 1)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(Screen(_trail[0].P), false, false);
                for (int i = 1; i < _trail.Count; i++) ctx.LineTo(Screen(_trail[i].P), true, false);
                ctx.LineTo(Screen(_r), true, false);
            }
            g.Freeze();
            dc.DrawGeometry(null, Pn(A(Color.FromRgb(200, 215, 245), 0.7), 1.4), g);
        }

        // Stjärnan
        double starR = 8 + 4 * Math.Log(1 + _mass);
        var glow = new RadialGradientBrush(A(Color.FromRgb(255, 225, 140), 0.7), A(Color.FromRgb(255, 190, 90), 0));
        glow.Freeze();
        dc.DrawEllipse(glow, null, center, starR * 3, starR * 3);
        dc.DrawEllipse(S(Color.FromRgb(255, 236, 170)), null, center, starR, starR);

        // Kroppen, hastighets- och kraftpilar
        var body = Screen(_r);
        if (!_crashed)
        {
            double vScale = 8; // px per AU/år
            DrawArrow(dc, body, new Point(body.X + _v.X * vScale, body.Y - _v.Y * vScale), Color.FromRgb(34, 211, 238));
            var toStar = (_r * -1).Normalized();
            double f = Math.Min(60, 25 / Math.Max(0.3, _r.Length * _r.Length) * _mass);
            DrawArrow(dc, body, new Point(body.X + toStar.X * f, body.Y - toStar.Y * f), Color.FromRgb(251, 146, 60));
            dc.DrawEllipse(S(Color.FromRgb(110, 170, 255)), Pn(Colors.White, 1.2), body, 6, 6);
        }
        else
        {
            var ft = T("Kroppen störtade in i stjärnan!", 16, Color.FromRgb(255, 120, 100), true);
            dc.DrawText(ft, new Point(center.X - ft.Width / 2, center.Y + 30));
        }

        // Pågående dragning
        if (_dragStart is { } ds && _dragNow is { } dn)
        {
            dc.DrawEllipse(S(Color.FromRgb(110, 170, 255)), null, ds, 6, 6);
            DrawArrow(dc, ds, dn, Color.FromRgb(250, 204, 21));
            double v = (dn - ds).Length / DragPxPerUnit;
            var ft = T($"{(v * AuPerYearKmS).ToString("0.0", sv)} km/s", 12, Color.FromRgb(250, 204, 21), true);
            dc.DrawText(ft, new Point(dn.X + 8, dn.Y - 8));
        }

        var legend = T("Blå pil: hastighet   Orange pil: gravitationskraft   Dra med musen för att skjuta iväg en ny kropp · rulla för att zooma",
            11, A(Color.FromRgb(200, 210, 235), 0.7));
        dc.DrawText(legend, new Point(10, bounds.Height - legend.Height - 6));
    }

    private static void DrawArrow(DrawingContext dc, Point a, Point b, Color c)
    {
        var d = b - a;
        if (d.Length < 3) return;
        var pen = Pn(c, 2.2);
        dc.DrawLine(pen, a, b);
        d.Normalize();
        var n = new Vector(-d.Y, d.X);
        dc.DrawLine(pen, b, b - d * 9 + n * 5);
        dc.DrawLine(pen, b, b - d * 9 - n * 5);
    }

    // ------------------------------------------------------------ mus

    private const double DragPxPerUnit = 8; // px per AU/år när man drar
    private Point? _dragStart, _dragNow;

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _dragStart = e.GetPosition(this);
        _dragNow = _dragStart;
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragStart is null) return;
        _dragNow = e.GetPosition(this);
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        ReleaseMouseCapture();
        if (_dragStart is { } ds && _dragNow is { } dn)
        {
            var r = World(ds);
            var d = dn - ds;
            var v = new Vec2(d.X / DragPxPerUnit, -d.Y / DragPxPerUnit);
            if (r.Length > 0.05)
            {
                double keep = _pxPerAu;
                Launch(r, v);
                _pxPerAu = keep;
            }
        }
        _dragStart = _dragNow = null;
        InvalidateVisual();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        _pxPerAu = Math.Clamp(_pxPerAu * (e.Delta > 0 ? 1.15 : 1 / 1.15), 4, 2000);
        InvalidateVisual();
        e.Handled = true;
    }
}

/// <summary>Enkel 2D-vektor.</summary>
public readonly record struct Vec2(double X, double Y)
{
    public double Length => Math.Sqrt(X * X + Y * Y);
    public Vec2 Normalized() { var l = Length; return l > 0 ? new Vec2(X / l, Y / l) : this; }
    public double Dot(Vec2 o) => X * o.X + Y * o.Y;
    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 a, double k) => new(a.X * k, a.Y * k);
}
