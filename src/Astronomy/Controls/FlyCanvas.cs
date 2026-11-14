using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>
/// Flygturen: en kamera som färdas från jorden rakt mot målet genom stjärnornas verkliga 3D-lägen.
/// Varje stjärnas ljusstyrka räknas om efter det nya avståndet (m = M + 5·log₁₀(d / 10 pc)),
/// så stjärnbilderna förvrids och närliggande stjärnor sveper förbi – det är verklig parallax.
/// Tiden är kraftigt hoptryckt: avståndet krymper exponentiellt, så resan går fortast i början och bromsar in mot slutet.
/// </summary>
public sealed class FlyCanvas : FrameworkElement
{
    private const double FovDeg = 70;
    private const double LyPerPc = 3.26156;

    private JourneyTarget? _t;
    // Stjärnorna: läge i ljusår (eller riktning för stjärnor utan känt avstånd), absolut magnitud och färg.
    private double[] _x = [], _y = [], _z = [], _abs = [];
    private bool[] _far = [];
    private Color[] _col = [];
    private double[] _prevX = [], _prevY = [];
    private bool[] _prevOk = [];
    // Solsystemets kroppar (för resor inom solsystemet): läge i ljusår, magnitud på jordavstånd, avstånd då.
    private readonly List<(BodyState B, Vec3 P, double Mag0, double D0)> _bodies = [];

    private double _stopLy;
    private double _u;            // 0 = hemma, 1 = framme
    private int _direction;       // +1 dit, −1 hem, 0 stilla
    private double _duration = 12;
    private readonly Stopwatch _clock = new();
    private double _lastSeconds;
    private bool _hooked;

    private readonly Dictionary<uint, SolidColorBrush> _brushes = [];
    private readonly Dictionary<uint, Pen> _pens = [];
    private Drawing? _dsoArt;

    /// <summary>Kvar till målet (ljusår), hur långt från jorden (ljusår) och fart i ljushastigheter.</summary>
    public double RemainingLy { get; private set; }
    public double FromEarthLy { get; private set; }
    public double SpeedC { get; private set; }
    public double Progress => _u;
    public bool Moving => _direction != 0;

    public event Action? Frame;
    /// <summary>Resan är slut: true = framme vid målet, false = hemma igen.</summary>
    public event Action<bool>? Finished;

    public FlyCanvas()
    {
        ClipToBounds = true;
        Unloaded += (_, _) => Unhook();
    }

    public void Setup(JourneyTarget t, IReadOnlyList<BodyState> bodies)
    {
        _t = t;
        var stars = StarCatalog.Instance.Stars;
        int n = stars.Count;
        _x = new double[n]; _y = new double[n]; _z = new double[n]; _abs = new double[n];
        _far = new bool[n]; _col = new Color[n];
        _prevX = new double[n]; _prevY = new double[n]; _prevOk = new bool[n];
        for (int i = 0; i < n; i++)
        {
            var s = stars[i];
            bool known = s.DistPc > 0 && s.DistPc < 90_000;
            double d = known ? s.DistLy : 1;
            _x[i] = s.Dir.X * d; _y[i] = s.Dir.Y * d; _z[i] = s.Dir.Z * d;
            _far[i] = !known;
            _abs[i] = !known ? s.Mag : !double.IsNaN(s.AbsMag) ? s.AbsMag : s.Mag - 5 * Math.Log10(s.DistPc / 10);
            _col[i] = StarPhysics.ColorFromTemperature(StarPhysics.TemperatureFromBV(s.BV));
        }

        _bodies.Clear();
        if (!t.Interstellar)
            foreach (var b in bodies)
                if (b.Geo.Length > 0)
                    _bodies.Add((b, b.Geo * (Journey.KmPerAu / Journey.KmPerLy), b.Magnitude, b.Geo.Length));

        // Var resan slutar: så nära att målet syns ordentligt.
        _stopLy = t.Dso is not null
            ? t.RadiusLy / Math.Tan(26 * AstroMath.Deg)
            : t.RadiusLy * (t.Body is not null && t.Body.Info.Kind != BodyKind.Sun ? 7 : 14);
        _stopLy = Math.Min(_stopLy, t.DistanceLy * 0.5);
        _duration = t.Interstellar ? 14 : 9;
        if (t.Dso is { } dso)
        {
            double ratio = dso.SizeArcmin > 0 && !double.IsNaN(dso.Size2Arcmin) ? Math.Clamp(dso.Size2Arcmin / dso.SizeArcmin, 0.12, 1) : 1;
            _dsoArt = SkyCanvas.BuildDsoArt(dso, ratio);
        }
        _u = 0;
        Update();
    }

    /// <summary>Startar resan dit (+1) eller hem (−1).</summary>
    public void Start(int direction)
    {
        _direction = direction;
        Array.Clear(_prevOk);
        _clock.Restart();
        _lastSeconds = 0;
        Hook();
    }

    private void Hook()
    {
        if (_hooked) return;
        CompositionTarget.Rendering += OnRendering;
        _hooked = true;
    }

    private void Unhook()
    {
        if (!_hooked) return;
        CompositionTarget.Rendering -= OnRendering;
        _hooked = false;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (_direction == 0) { Unhook(); return; }
        double now = _clock.Elapsed.TotalSeconds;
        double dt = Math.Min(0.1, now - _lastSeconds);
        _lastSeconds = now;
        double before = RemainingLy;
        _u = Math.Clamp(_u + _direction * dt / _duration, 0, 1);
        Update();
        if (dt > 0) SpeedC = Math.Abs(before - RemainingLy) / dt * Journey.SecondsPerYear; // ljusår per sekund → gånger c
        Frame?.Invoke();
        if ((_direction > 0 && _u >= 1) || (_direction < 0 && _u <= 0))
        {
            bool arrived = _direction > 0;
            _direction = 0;
            SpeedC = 0;
            Unhook();
            Frame?.Invoke();
            Finished?.Invoke(arrived);
        }
    }

    private static double Ease(double u) => u * u * u * (u * (u * 6 - 15) + 10); // mjuk start och inbromsning

    private void Update()
    {
        if (_t is null) return;
        double D = _t.DistanceLy;
        // Avståndet kvar krymper exponentiellt: lika lång tid för varje tiopotens.
        RemainingLy = D * Math.Pow(_stopLy / D, Ease(_u));
        FromEarthLy = D - RemainingLy;
        InvalidateVisual();
    }

    // ---------------------------------------------------------------- Ritning

    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(Brushes.Black, null, bounds);
        if (_t is null || bounds.Width < 10) return;

        var f = _t.Dir;
        var north = Math.Abs(f.Z) > 0.98 ? new Vec3(1, 0, 0) : new Vec3(0, 0, 1);
        var r = f.Cross(north).Normalized();
        var up = r.Cross(f);
        // Kameran står på linjen jorden–målet.
        var cam = f * FromEarthLy;
        double focal = bounds.Width / 2 / Math.Tan(FovDeg / 2 * AstroMath.Deg);
        double cx = bounds.Width / 2, cy = bounds.Height / 2;
        bool fast = SpeedC > 0;

        // --- Stjärnorna
        var stars = StarCatalog.Instance.Stars;
        for (int i = 0; i < _x.Length; i++)
        {
            if (_t.Star is not null && ReferenceEquals(stars[i], _t.Star)) continue; // målet ritas för sig
            double vx, vy, vz, mag;
            if (_far[i]) { vx = _x[i]; vy = _y[i]; vz = _z[i]; mag = _abs[i]; }
            else
            {
                vx = _x[i] - cam.X; vy = _y[i] - cam.Y; vz = _z[i] - cam.Z;
                double d = Math.Sqrt(vx * vx + vy * vy + vz * vz);
                if (d < 1e-9) continue;
                mag = _abs[i] + 5 * Math.Log10(d / LyPerPc) - 5;
            }
            double z = vx * f.X + vy * f.Y + vz * f.Z;
            if (z <= 1e-12 || mag > 6.8) { _prevOk[i] = false; continue; }
            double sx = cx + focal * (vx * r.X + vy * r.Y + vz * r.Z) / z;
            double sy = cy - focal * (vx * up.X + vy * up.Y + vz * up.Z) / z;
            if (sx < -50 || sy < -50 || sx > bounds.Width + 50 || sy > bounds.Height + 50) { _prevOk[i] = false; continue; }

            double rad = Math.Clamp(0.55 + 0.5 * (6.8 - mag), 0.6, 7);
            double alpha = Math.Clamp((6.8 - mag) / 2 + 0.3, 0.3, 1);
            var col = _col[i];
            // Fartstrimmor: stjärnan dras ut längs sin väg över skärmen.
            if (fast && _prevOk[i])
            {
                double dx = sx - _prevX[i], dy = sy - _prevY[i];
                if (dx * dx + dy * dy > 9 && dx * dx + dy * dy < 250_000)
                    dc.DrawLine(GetPen(A(col, alpha * 0.6), Math.Max(0.6, rad * 0.9)), new Point(_prevX[i], _prevY[i]), new Point(sx, sy));
            }
            if (mag < 0.5)
            {
                double glow = rad * (2.5 + Math.Min(6, (0.5 - mag) * 0.8));
                var gb = new RadialGradientBrush(A(col, 0.4 * alpha), A(col, 0));
                gb.Freeze();
                dc.DrawEllipse(gb, null, new Point(sx, sy), glow, glow);
            }
            dc.DrawEllipse(GetBrush(A(col, alpha)), null, new Point(sx, sy), rad, rad);
            _prevX[i] = sx; _prevY[i] = sy; _prevOk[i] = true;
        }

        // --- Solsystemets kroppar (vid resor inom solsystemet)
        foreach (var (b, p, mag0, d0) in _bodies)
        {
            if (_t.Body is not null && ReferenceEquals(b.Info, _t.Body.Info)) continue;
            var v = p - cam;
            double z = v.Dot(f);
            if (z <= 0) continue;
            double d = v.Length;
            double mag = mag0 + 5 * Math.Log10(d / Math.Max(1e-12, d0 * (Journey.KmPerAu / Journey.KmPerLy)));
            var sp = new Point(cx + focal * v.Dot(r) / z, cy - focal * v.Dot(up) / z);
            double pr = focal * Math.Tan(Math.Min(1.4, Math.Atan(b.Info.RadiusKm / Journey.KmPerLy / d)));
            if (b.Info.Kind == BodyKind.Sun) DrawStarDisk(dc, sp, pr, 5772, mag);
            else if (mag < 6.5 || pr > 1.5) DrawBodyDisk(dc, b, sp, Math.Max(pr, Math.Clamp(0.6 + 0.5 * (6.5 - mag), 0.8, 5)), cam, p, f, r, up);
        }

        // --- Målet
        var target = _t.Dir * _t.DistanceLy;
        var tv = target - cam;
        double td = Math.Max(tv.Length, 1e-15);
        var tp = new Point(cx, cy);
        double angR = Math.Atan(_t.RadiusLy / td);
        double tpr = focal * Math.Tan(Math.Min(angR, 1.4));
        if (_t.Dso is not null && _dsoArt is not null)
        {
            double size = Math.Max(4, tpr);
            double opacity = Math.Clamp(0.35 + 0.65 * _u, 0.35, 1);
            dc.PushOpacity(opacity);
            var m = Matrix.Identity;
            m.Scale(size, size);
            m.Rotate(-25);
            m.Translate(tp.X, tp.Y);
            dc.PushTransform(new MatrixTransform(m));
            dc.DrawDrawing(_dsoArt);
            dc.Pop();
            dc.Pop();
        }
        else if (_t.Body is { } body && body.Info.Kind != BodyKind.Sun)
        {
            double mag = body.Magnitude + 5 * Math.Log10(td / Math.Max(1e-15, _t.DistanceLy));
            DrawBodyDisk(dc, body, tp, Math.Max(tpr, Math.Clamp(0.6 + 0.5 * (6.5 - mag), 1.2, 6)), cam, target, f, r, up);
        }
        else
        {
            double mag = (double.IsNaN(_t.AbsMag) ? 0 : _t.AbsMag) + 5 * Math.Log10(td / LyPerPc) - 5;
            DrawStarDisk(dc, tp, tpr, _t.Temperature, mag);
        }
    }

    /// <summary>En stjärna sedd på nära håll: en skiva med randmörkning och ett sken runt omkring.</summary>
    private void DrawStarDisk(DrawingContext dc, Point p, double pr, double temp, double mag)
    {
        var col = StarPhysics.ColorFromTemperature(double.IsNaN(temp) ? 6000 : temp);
        double point = Math.Clamp(0.55 + 0.5 * (6.8 - mag), 1.2, 9);
        double glow = Math.Max(point * 4, pr * 2.6) + Math.Clamp(-mag, 0, 30) * 6;
        var gb = new RadialGradientBrush();
        gb.GradientStops.Add(new GradientStop(A(col, 0.75), 0));
        gb.GradientStops.Add(new GradientStop(A(col, 0.25), 0.25));
        gb.GradientStops.Add(new GradientStop(A(col, 0), 1));
        gb.Freeze();
        dc.DrawEllipse(gb, null, p, glow, glow);
        if (pr > 2)
        {
            // Randmörkning: skivan är ljusast i mitten, eftersom vi ser djupare och varmare lager där.
            var disk = new RadialGradientBrush();
            disk.GradientStops.Add(new GradientStop(Colors.White, 0));
            disk.GradientStops.Add(new GradientStop(Lerp(Colors.White, col, 0.6), 0.6));
            disk.GradientStops.Add(new GradientStop(Lerp(col, Colors.Black, 0.25), 1));
            disk.Freeze();
            dc.DrawEllipse(disk, null, p, pr, pr);
        }
        else dc.DrawEllipse(GetBrush(Lerp(Colors.White, col, 0.4)), null, p, point, point);
    }

    /// <summary>En planet eller måne: belyst från solens håll.</summary>
    private void DrawBodyDisk(DrawingContext dc, BodyState b, Point sp, double pr, Vec3 cam, Vec3 pos, Vec3 f, Vec3 r, Vec3 up)
    {
        var col = b.Info.Color;
        // Solens riktning sett från kroppen, utlagd på skärmen.
        var sunPos = (b.Geo - b.Helio) * (Journey.KmPerAu / Journey.KmPerLy); // Helio = kroppen − solen
        var toSun = (sunPos - pos).Normalized();
        double sxv = toSun.Dot(r), syv = -toSun.Dot(up);
        double len = Math.Sqrt(sxv * sxv + syv * syv);
        var brush = new RadialGradientBrush
        {
            GradientOrigin = len > 1e-6 ? new Point(0.5 + 0.38 * sxv / len, 0.5 + 0.38 * syv / len) : new Point(0.5, 0.5),
            Center = new Point(0.5, 0.5), RadiusX = 0.75, RadiusY = 0.75,
        };
        brush.GradientStops.Add(new GradientStop(Lerp(col, Colors.White, 0.25), 0));
        brush.GradientStops.Add(new GradientStop(col, 0.45));
        brush.GradientStops.Add(new GradientStop(Lerp(col, Colors.Black, 0.85), 1));
        brush.Freeze();
        dc.DrawEllipse(brush, null, sp, pr, pr);
        if (b.Info.Id == "saturn" && pr > 4)
            dc.DrawEllipse(null, GetPen(A(Color.FromRgb(225, 205, 160), 0.7), Math.Max(1, pr * 0.18)), sp, pr * 2.1, pr * 0.55);
    }

    // ---------------------------------------------------------------- Penslar

    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Clamp(a * 255, 0, 255), c.R, c.G, c.B);
    private static Color Lerp(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb((byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    }

    private SolidColorBrush GetBrush(Color c)
    {
        c.A = (byte)(c.A & 0xF8);
        uint key = (uint)(c.A << 24 | c.R << 16 | c.G << 8 | c.B);
        if (!_brushes.TryGetValue(key, out var b))
        {
            b = new SolidColorBrush(c);
            b.Freeze();
            if (_brushes.Count > 20000) _brushes.Clear();
            _brushes[key] = b;
        }
        return b;
    }

    private Pen GetPen(Color c, double w)
    {
        c.A = (byte)(c.A & 0xF0);
        w = Math.Round(w * 2) / 2;
        uint key = (uint)(c.A << 24 | c.R << 16 | c.G << 8 | c.B) ^ (uint)(w * 2) * 2654435761u;
        if (!_pens.TryGetValue(key, out var p))
        {
            p = new Pen(GetBrush(c), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            p.Freeze();
            if (_pens.Count > 20000) _pens.Clear();
            _pens[key] = p;
        }
        return p;
    }
}
