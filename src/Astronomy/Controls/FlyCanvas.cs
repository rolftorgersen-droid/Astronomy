using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Astronomy.Astro;
using Astronomy.Services;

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
    private DsoModel? _dsoModel;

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
            : t.RadiusLy * (t.Body is null || t.Body.Info.Kind == BodyKind.Sun ? 14
                : Moons.Of(t.Body.Info.Id).Count > 0 ? 10 : 7); // lite längre bort vid planeter med månar, så att de syns
        // Exoplanetsystem: så långt bort att den yttersta banan ryms i bild.
        if (t.ExoPlanets.Count > 0)
            _stopLy = Math.Max(_stopLy, t.ExoPlanets.Max(x => x.A) * 2.6 * Journey.KmPerAu / Journey.KmPerLy);
        _stopLy = Math.Min(_stopLy, t.DistanceLy * 0.5);
        _duration = t.Interstellar ? 14 : 9;
        if (t.Dso is { } dso)
        {
            double ratio = dso.SizeArcmin > 0 && !double.IsNaN(dso.Size2Arcmin) ? Math.Clamp(dso.Size2Arcmin / dso.SizeArcmin, 0.12, 1) : 1;
            _dsoArt = SkyCanvas.BuildDsoArt(dso, ratio);
            try { _dsoModel = new DsoModel(dso, () => Dispatcher.BeginInvoke(new Action(InvalidateVisual))); } catch (Exception) { _dsoModel = null; }
        }
        // Riktigt foto av planeten/månen läses in i förväg, så att det är klart när vi kommer fram.
        if (t.Body is { } photoBody && PlanetPhotos.For(photoBody.Info.Id) is not null)
            Task.Run(() => PlanetPhotos.Load(photoBody.Info.Id));
        _u = 0;
        _orbitDist = _stopLy;
        Update();
    }

    /// <summary>Startar resan dit (+1) eller hem (−1).</summary>
    // ---------------------------------------------------------------- Flyga runt målet när man är framme

    private double _yaw, _pitch, _orbitDist;
    private bool _dragging;
    private Point _dragFrom;

    /// <summary>Framme och stilla: musen flyger runt målet.</summary>
    public bool Orbiting => _t is not null && _direction == 0 && _u >= 1;

    private double MinOrbit => _t is null ? 1 : _t.Dso is not null ? _t.RadiusLy * 0.6
        : _t.RadiusLy * (_t.Body?.Info.Id == "saturn" ? 2.6 : 1.35);

    protected override void OnMouseLeftButtonDown(System.Windows.Input.MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        // Galaxer, nebulosor och planeter med riktigt foto vrids inte – fotot visar dem från ett håll.
        if (!Orbiting || _t?.Dso is not null || (_t?.Body is { } bb && PlanetPhotos.For(bb.Info.Id) is not null)) return;
        _dragging = true;
        _dragFrom = e.GetPosition(this);
        CaptureMouse();
        Cursor = System.Windows.Input.Cursors.SizeAll;
    }

    protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_dragging) return;
        var p = e.GetPosition(this);
        var d = p - _dragFrom;
        _dragFrom = p;
        _yaw -= d.X * 0.006;
        _pitch = Math.Clamp(_pitch + d.Y * 0.006, -1.5, 1.5);
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(System.Windows.Input.MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!_dragging) return;
        _dragging = false;
        ReleaseMouseCapture();
        Cursor = System.Windows.Input.Cursors.Arrow;
    }

    protected override void OnMouseWheel(System.Windows.Input.MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!Orbiting) return;
        _orbitDist = Math.Clamp(_orbitDist * Math.Pow(0.88, e.Delta / 120.0), MinOrbit, _stopLy * 8);
        InvalidateVisual();
        e.Handled = true;
    }

    /// <summary>Hoppar direkt till en punkt på resan (0 = jorden, 1 = framme), och väl framme till en vy runt målet.</summary>
    public void JumpTo(double u, double yaw = 0, double pitch = 0, double distFactor = 1)
    {
        _direction = 0;
        _u = Math.Clamp(u, 0, 1);
        _yaw = yaw; _pitch = pitch; _orbitDist = _stopLy * distFactor;
        Update();
    }

    public void Start(int direction)
    {
        _yaw = 0; _pitch = 0; _orbitDist = _stopLy;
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
        if (_direction == 0)
        {
            // Framme vid ett exoplanetsystem: fortsätt rita så att planeterna rör sig.
            if (_t is { ExoPlanets.Count: > 0 } && _u >= 1) { InvalidateVisual(); return; }
            Unhook(); return;
        }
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
            if (!(arrived && _t is { ExoPlanets.Count: > 0 })) Unhook();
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
        // Kameran står på linjen jorden–målet …
        var cam = f * FromEarthLy;
        if (Orbiting)
        {
            // … eller, väl framme, var som helst runt målet – och tittar alltid mot det.
            double cp = Math.Cos(_pitch), sp0 = Math.Sin(_pitch), cyw = Math.Cos(_yaw), syw = Math.Sin(_yaw);
            var d = (-f * (cp * cyw) + r * (cp * syw) + up * sp0).Normalized();
            var tgt = _t.Dir * _t.DistanceLy;
            cam = tgt + d * _orbitDist;
            var nf = (-d);
            var nr = nf.Cross(up * Math.Cos(_pitch) + f * Math.Sin(_pitch)).Normalized();
            if (nr.Length < 0.5) nr = r;
            up = nr.Cross(nf);
            r = nr;
            f = nf;
        }
        double focal = bounds.Width / 2 / Math.Tan(FovDeg / 2 * AstroMath.Deg);
        double cx = bounds.Width / 2, cy = bounds.Height / 2;
        bool fast = SpeedC > 0;
        _camPos = cam; _camF = f; _camR = r; _camU = up; _focal = focal; _cxs = cx; _cys = cy;

        // --- Vintergatan i bakgrunden. Panoramat är taget härifrån, så det tonar bort när vi lämnar solens grannskap.
        double mwFade = Math.Clamp(1 - (cam.Length - 2000) / 25000, 0, 1);
        mwFade *= Math.Clamp(AppSettings.Current.MilkyWayStrength, 0, 1) / 0.8;
        if (mwFade > 0.01 && AppSettings.Current.ShowMilkyWay) DrawMilkyWay(dc, bounds, f, r, up, focal, cx, cy, mwFade);

        // --- Stjärnorna (lika många som användaren valt på himlen, plus lite till eftersom vi är i rymden utan luft)
        double flyLim = Math.Min(6.8, AppSettings.Current.StarMagLimit + 0.6);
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
            if (z <= 1e-12 || mag > flyLim) { _prevOk[i] = false; continue; }
            double sx = cx + focal * (vx * r.X + vy * r.Y + vz * r.Z) / z;
            double sy = cy - focal * (vx * up.X + vy * up.Y + vz * up.Z) / z;
            if (sx < -50 || sy < -50 || sx > bounds.Width + 50 || sy > bounds.Height + 50) { _prevOk[i] = false; continue; }

            double rad = Math.Clamp(0.55 + 0.5 * (6.8 - mag), 0.6, 7);
            double alpha = Math.Clamp((flyLim - mag) / 2 + 0.3, 0.3, 1);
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
        if (_t.Small is { } small)
        {
            DrawSmallTarget(dc, small, target, tp, tpr, cam);
        }
        else if (_t.Dso is not null && _dsoModel is not null && _dsoModel.Draw(dc, new Size(ActualWidth, ActualHeight), target,
                     _t.RadiusLy, cam, f, r, up, focal, Math.Clamp(0.45 + 0.55 * _u, 0.45, 1)))
        {
            // Den färdigräknade bilden av objektet, utlagd i rymden och sedd från kameran.
        }
        else if (_t.Dso is not null && _dsoArt is not null)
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
            double bpr = Math.Max(tpr, Math.Clamp(0.6 + 0.5 * (6.5 - mag), 1.2, 6));
            DrawMoons(dc, body, target, tp, bpr, behind: true);
            // Sista biten av resan tonar det riktiga fotot in över klotet.
            var photoInfo = PlanetPhotos.For(body.Info.Id);
            double pw = photoInfo is null ? 0 : Math.Clamp((_u - 0.86) / 0.12, 0, 1);
            var photo = pw > 0 ? PlanetPhotos.Load(body.Info.Id) : null;
            if (photo is null) pw = 0;
            if (pw < 1)
            {
                dc.PushOpacity(1 - pw);
                DrawBodyDisk(dc, body, tp, bpr, cam, target, f, r, up);
                dc.Pop();
            }
            if (photo is not null && photoInfo is not null && pw > 0)
            {
                double half = bpr / Math.Max(0.05, photoInfo.DiskFraction);
                dc.PushOpacity(pw);
                dc.DrawImage(photo, new Rect(tp.X - half, tp.Y - half, half * 2, half * 2));
                dc.Pop();
            }
            DrawMoons(dc, body, target, tp, bpr, behind: false);
        }
        else
        {
            double mag = (double.IsNaN(_t.AbsMag) ? 0 : _t.AbsMag) + 5 * Math.Log10(td / LyPerPc) - 5;
            if (_t.ExoPlanets.Count > 0) DrawExoSystem(dc, target, tp, tpr, behind: true);
            DrawStarDisk(dc, tp, tpr, _t.Temperature, mag, _t.RadiusSolar, _t.Star?.Hip ?? 7);
            if (_t.ExoPlanets.Count > 0) DrawExoSystem(dc, target, tp, tpr, behind: false);
            else if (_u > 0.97) DrawSunScale(dc, tp, tpr, _t.RadiusSolar);
        }
    }

    /// <summary>
    /// En stjärna sedd på nära håll, med sin egen färg och yta: heta stjärnor blåvita, solen gul,
    /// röda jättar djupt orangeröda med några få jättelika konvektionsceller. Kanten är mörkare och rödare
    /// (randmörkning – där ser vi bara de yttre, svalare lagren).
    /// </summary>
    private void DrawStarDisk(DrawingContext dc, Point p, double pr, double temp, double mag, double rSolar = double.NaN, int seed = 1)
    {
        if (double.IsNaN(temp)) temp = 6000;
        var col = StarPhysics.ColorFromTemperature(temp, 0.08);       // ytans egen färg
        var light = StarPhysics.ColorFromTemperature(temp, 0.35);     // skenet runt omkring
        var cool = StarPhysics.ColorFromTemperature(temp * 0.8, 0.0); // kanten är svalare
        double point = Math.Clamp(0.55 + 0.5 * (6.8 - mag), 1.2, 9);
        double glow = Math.Max(point * 4, pr * 2.4) + Math.Clamp(-mag, 0, 30) * 5;
        var gb = new RadialGradientBrush();
        gb.GradientStops.Add(new GradientStop(A(light, 0.7), 0));
        gb.GradientStops.Add(new GradientStop(A(light, 0.22), 0.3));
        gb.GradientStops.Add(new GradientStop(A(light, 0), 1));
        gb.Freeze();
        dc.DrawEllipse(gb, null, p, glow, glow);
        if (pr <= 2)
        {
            dc.DrawEllipse(GetBrush(light), null, p, point, point);
            return;
        }

        bool hot = temp > 9000;
        // Riktig yta: solens granulering i stjärnans färg – större celler ju större stjärnan är.
        double cellScale = rSolar > 100 ? 0.18 : rSolar > 8 ? 0.4 : hot ? 1.6 : 1.0;
        bool sun = Math.Abs(temp - 5772) < 1 && Math.Abs(rSolar - 1) < 0.01;
        if (SphereTextures.DrawStar(dc, p, pr, col, cellScale, seed, sun)) return;
        var disk = new RadialGradientBrush();
        disk.GradientStops.Add(new GradientStop(Lerp(col, Colors.White, hot ? 0.55 : temp > 5000 ? 0.4 : 0.15), 0));
        disk.GradientStops.Add(new GradientStop(col, 0.55));
        disk.GradientStops.Add(new GradientStop(Lerp(cool, Colors.Black, hot ? 0.15 : 0.45), 1));
        disk.Freeze();
        dc.DrawEllipse(disk, null, p, pr, pr);

        // Ytan: konvektionsceller. Ju större och svalare stjärna, desto färre och större celler.
        if (pr > 25 && !hot)
        {
            int cells; double size, contrast;
            if (rSolar > 100) { cells = 14; size = 0.42; contrast = 0.32; }      // superjätte: några få jätteceller
            else if (rSolar > 8) { cells = 30; size = 0.25; contrast = 0.22; }   // jätte
            else { cells = (int)Math.Clamp(pr * 1.2, 60, 400); size = Math.Max(0.02, 3.5 / pr); contrast = 0.12; } // solen: fin granulering
            var rnd = new Random(seed);
            dc.PushClip(new EllipseGeometry(p, pr, pr));
            for (int i = 0; i < cells; i++)
            {
                double t = rnd.NextDouble() * 2 * Math.PI, rr = Math.Sqrt(rnd.NextDouble()) * 0.95;
                double cs = size * (0.6 + rnd.NextDouble() * 0.8) * pr;
                bool bright = rnd.NextDouble() < 0.5;
                var c = bright ? Lerp(col, Colors.White, 0.35) : Lerp(cool, Colors.Black, 0.35);
                var cb = new RadialGradientBrush(A(c, contrast * (1 - 0.5 * rr)), A(c, 0));
                cb.Freeze();
                dc.DrawEllipse(cb, null, new Point(p.X + rr * pr * Math.Cos(t), p.Y + rr * pr * Math.Sin(t)), cs, cs);
            }
            dc.Pop();
        }
    }

    /// <summary>
    /// Solen i samma skala bredvid målet, i en egen mörk ruta så att den syns mot stjärnans sken.
    /// Är solen mindre än några bildpunkter markeras den med en ring.
    /// </summary>
    private void DrawSunScale(DrawingContext dc, Point p, double pr, double rSolar)
    {
        if (double.IsNaN(rSolar) || rSolar <= 0 || Math.Abs(rSolar - 1) < 0.05 || pr < 20) return;
        double sr = pr / rSolar;
        if (sr > pr * 3) return; // jämförelsen ryms inte
        bool tiny = sr < 4;
        double dot = Math.Max(1.6, sr);
        var ft = new FormattedText(tiny ? "Solen i samma skala – pricken i ringen" : "Solen i samma skala",
            System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 13, GetBrush(Color.FromRgb(220, 228, 245)), VisualTreeHelper.GetDpi(this).PixelsPerDip);

        double boxW = Math.Max(ft.Width + 24, dot * 2 + 40), boxH = Math.Max(dot * 2, 20) + ft.Height + 34;
        // Rutan placeras till höger om stjärnan, eller till vänster om det inte finns plats.
        double x = p.X + pr * 1.25 + 30;
        if (x + boxW > ActualWidth - 20) x = p.X - pr * 1.25 - 30 - boxW;
        double y = Math.Clamp(p.Y - boxH / 2, 20, Math.Max(20, ActualHeight - boxH - 20));
        var box = new Rect(x, y, boxW, boxH);
        dc.DrawRoundedRectangle(GetBrush(Color.FromArgb(200, 8, 12, 26)), GetPen(Color.FromArgb(160, 90, 110, 160), 1), box, 10, 10);

        var at = new Point(box.X + boxW / 2, box.Y + 14 + Math.Max(dot, 10));
        var sun = StarPhysics.ColorFromTemperature(5772, 0.1);
        dc.DrawEllipse(GetBrush(sun), null, at, dot, dot);
        if (tiny) dc.DrawEllipse(null, GetPen(Color.FromArgb(200, 255, 255, 255), 1), at, 9, 9);
        dc.DrawText(ft, new Point(box.X + (boxW - ft.Width) / 2, box.Bottom - ft.Height - 10));
    }

    private System.Windows.Media.Imaging.WriteableBitmap? _mwBmp;
    private string _mwKey = "";

    private void DrawMilkyWay(DrawingContext dc, Rect bounds, Vec3 f, Vec3 r, Vec3 up, double focal, double cx, double cy, double fade)
    {
        // Bakgrunden är mjuk ändå: grövre rutnät gör att den hinner ritas om när man vrider kameran.
        double step = 3;
        int w = (int)Math.Ceiling(bounds.Width / step), h = (int)Math.Ceiling(bounds.Height / step);
        string key = $"{f.X:F4}{f.Y:F4}{f.Z:F4}|{r.X:F4}{r.Y:F4}|{w}|{h}|{fade:F2}";
        if (key != _mwKey || _mwBmp is null)
        {
            _mwBmp = MilkyWay.Render(w, h, (x, y) =>
            {
                double X = (x * step - cx) / focal, Y = -(y * step - cy) / focal;
                return ((f + r * X + up * Y).Normalized(), 1.0);
            }, 0.7 * fade, false, _mwBmp);
            _mwKey = key;
        }
        if (_mwBmp is not null) dc.DrawImage(_mwBmp, new Rect(0, 0, w * step, h * step));
    }

    // Kameran för den senaste ritningen (för planeternas egen projektion av poler, ringar och solriktning).
    private Vec3 _camPos, _camF, _camR, _camU;
    private double _focal, _cxs, _cys;

    private bool ProjectWorld(Vec3 w, out Point p, out double depth)
    {
        var v = w - _camPos;
        depth = v.Dot(_camF);
        if (depth <= 1e-18) { p = default; return false; }
        p = new Point(_cxs + _focal * v.Dot(_camR) / depth, _cys - _focal * v.Dot(_camU) / depth);
        return true;
    }

    /// <summary>
    /// Planetens största månar i sina banor runt planetens ekvator. Avstånd och storlek stämmer;
    /// var i banan varje måne befinner sig är ungefärligt (beräknat från omloppstiden).
    /// </summary>
    private void DrawMoons(DrawingContext dc, BodyState planet, Vec3 center, Point pc, double ppr, bool behind)
    {
        if (_u < 0.35) return;
        var sunPos = (planet.Geo - planet.Helio) * (Journey.KmPerAu / Journey.KmPerLy);
        PlanetRenderer.DrawMoons(dc, planet.Info, center, 1 / Journey.KmPerLy, PlanetRenderer.PoleEquatorial(planet.Info.Id), sunPos,
            ProjectWorld, _camPos, _camR, _camU, _focal, pc, ppr, behind, Math.Clamp((_u - 0.35) / 0.3, 0, 1), _u > 0.8,
            new Size(ActualWidth, ActualHeight), VisualTreeHelper.GetDpi(this).PixelsPerDip,
            SkyFrame.JulianDay(DateTime.UtcNow) + 69.2 / 86400, new Vec3(0, 0, 0));
    }

    /// <summary>
    /// Exoplaneterna i sina banor kring stjärnan, med den beboeliga zonen i grönt. Banplanet visas lutat 65° så att
    /// banorna syns som ellipser (från jorden ser vi transiterande system nästan från kanten). Planeterna rör sig:
    /// en sekund motsvarar ett dygn, så att de inre planeterna hinner gå runt medan man tittar.
    /// </summary>
    private void DrawExoSystem(DrawingContext dc, Vec3 star, Point sp, double spr, bool behind)
    {
        if (_t is null || _u < 0.5) return;
        double fade = Math.Clamp((_u - 0.5) / 0.3, 0, 1);
        var v = _t.Dir;
        var north = Math.Abs(v.Z) > 0.98 ? new Vec3(1, 0, 0) : new Vec3(0, 0, 1);
        var a1 = v.Cross(north).Normalized();
        var a2 = a1.Cross(v).Normalized();
        double tilt = 65 * AstroMath.Deg;
        var e1 = a1;
        var e2 = (a2 * Math.Cos(tilt) + v * Math.Sin(tilt)).Normalized();
        double auLy = Journey.KmPerAu / Journey.KmPerLy;
        if (!ProjectWorld(star, out _, out double starDepth)) return;
        double days = _animClock.Elapsed.TotalSeconds;
        var dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        StreamGeometry Ring(double rAu)
        {
            var g = new StreamGeometry();
            using var ctx = g.Open();
            bool begun = false;
            for (int i = 0; i <= 120; i++)
            {
                double t = 2 * Math.PI * i / 120;
                var w = star + (e1 * Math.Cos(t) + e2 * Math.Sin(t)) * (rAu * auLy);
                if (!ProjectWorld(w, out var p, out double d)) { begun = false; continue; }
                if ((d > starDepth) != behind) { begun = false; continue; }
                if (!begun) { ctx.BeginFigure(p, false, false); begun = true; } else ctx.LineTo(p, true, false);
            }
            g.Freeze();
            return g;
        }

        // Beboelig zon: där en jordlik planet kan ha flytande vatten
        var (hzIn, hzOut) = _t.ExoPlanets[0].HabitableZone;
        if (!double.IsNaN(hzIn))
        {
            // Fyllt band (yttre kant fram, inre kant tillbaka) för varje sammanhängande del på rätt sida om stjärnan,
            // så att bandet blir jämnt och möts utan glapp där det går från bakom till framför stjärnan.
            const int n = 180;
            var band = new StreamGeometry();
            using (var ctx = band.Open())
            {
                var outer = new List<Point>(); var inner = new List<Point>();
                void Flush()
                {
                    if (outer.Count >= 2)
                    {
                        ctx.BeginFigure(outer[0], true, true);
                        for (int k = 1; k < outer.Count; k++) ctx.LineTo(outer[k], false, false);
                        for (int k = inner.Count - 1; k >= 0; k--) ctx.LineTo(inner[k], false, false);
                    }
                    outer.Clear(); inner.Clear();
                }
                bool Side(int i)
                {
                    double t = 2 * Math.PI * i / n;
                    var dir = e1 * Math.Cos(t) + e2 * Math.Sin(t);
                    return ProjectWorld(star + dir * ((hzIn + hzOut) / 2 * auLy), out _, out double dm) && (dm > starDepth) == behind;
                }
                bool prev = Side(-1), cur = Side(0);
                for (int i = 0; i <= n; i++)
                {
                    bool next = Side(i + 1);
                    double t = 2 * Math.PI * i / n;
                    var dir = e1 * Math.Cos(t) + e2 * Math.Sin(t);
                    // Ta med ett steg utanför varje del så att framsidan och baksidan överlappar lite och inte lämnar en mörk skarv.
                    bool take = cur || prev || next;
                    bool okO = ProjectWorld(star + dir * (hzOut * auLy), out var po, out _);
                    bool okI = ProjectWorld(star + dir * (hzIn * auLy), out var pi, out _);
                    if (!take || !okO || !okI) Flush(); else { outer.Add(po); inner.Add(pi); }
                    prev = cur; cur = next;
                }
                Flush();
            }
            band.Freeze();
            dc.DrawGeometry(new SolidColorBrush(A(Color.FromRgb(52, 211, 153), 0.16 * fade)), null, band);
        }

        foreach (var p in _t.ExoPlanets)
        {
            dc.DrawGeometry(null, GetPen(A(Color.FromRgb(140, 160, 200), 0.45 * fade), 1), Ring(p.A));
            double period = double.IsNaN(p.PeriodDays) ? 365.25 * Math.Sqrt(Math.Pow(p.A, 3) / Math.Max(0.05, double.IsNaN(p.StarMass) ? 1 : p.StarMass)) : p.PeriodDays;
            double ang = 2 * Math.PI * days / period + (p.Name.GetHashCode(StringComparison.Ordinal) & 0xFFF) / 4096.0 * 2 * Math.PI;
            var pos = star + (e1 * Math.Cos(ang) + e2 * Math.Sin(ang)) * (p.A * auLy);
            if (!ProjectWorld(pos, out var pp, out double pd)) continue;
            if ((pd > starDepth) != behind) continue;
            if (behind && (pp - sp).Length < spr) continue;
            double rEarth = double.IsNaN(p.RadiusEarth) ? (double.IsNaN(p.MassEarth) ? 1 : Math.Clamp(Math.Pow(p.MassEarth, 0.55), 0.5, 14)) : p.RadiusEarth;
            // Planeterna förstoras kraftigt – i rätt skala vore de mindre än en bildpunkt.
            double r = Math.Clamp(2.2 + Math.Sqrt(rEarth) * 1.8, 2.5, 14);
            var col = ObjectInfoBuilder.PlanetColor(p);
            var toStar = (star - pos).Normalized();
            double sx = toStar.Dot(_camR), sy = -toStar.Dot(_camU), len = Math.Sqrt(sx * sx + sy * sy);
            var br = new RadialGradientBrush
            {
                GradientOrigin = len > 1e-6 ? new Point(0.5 + 0.35 * sx / len, 0.5 + 0.35 * sy / len) : new Point(0.5, 0.5), RadiusX = 0.8, RadiusY = 0.8,
            };
            br.GradientStops.Add(new GradientStop(A(Lerp(col, Colors.White, 0.25), fade), 0));
            br.GradientStops.Add(new GradientStop(A(col, fade), 0.5));
            br.GradientStops.Add(new GradientStop(A(Lerp(col, Colors.Black, 0.85), fade), 1));
            br.Freeze();
            dc.DrawEllipse(br, null, pp, r, r);
            if (_u > 0.85)
            {
                string label = p.Name.StartsWith(_t.Name, StringComparison.Ordinal) ? p.Name[_t.Name.Length..].Trim() : p.Name;
                if (label.Length == 0) label = p.Name;
                var ft = new FormattedText(label + (p.InHabitableZone ? " · beboelig zon" : ""), System.Globalization.CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, GetBrush(A(p.InHabitableZone ? Color.FromRgb(110, 231, 183) : Color.FromRgb(210, 220, 240), fade)), dip);
                dc.DrawText(ft, new Point(pp.X + r + 4, pp.Y - ft.Height / 2));
            }
        }
    }

    private readonly Stopwatch _animClock = Stopwatch.StartNew();

    /// <summary>En komet (kärna, koma och svans bort från solen) eller en dvärgplanet/asteroid (belyst klot).</summary>
    private void DrawSmallTarget(DrawingContext dc, SmallBody sb, Vec3 pos, Point tp, double tpr, Vec3 cam)
    {
        var sun = _bodies.FirstOrDefault(x => x.B.Info.Kind == BodyKind.Sun);
        var sunPos = sun.B is null ? new Vec3(0, 0, 0) : sun.P;
        var toSun = (sunPos - pos).Normalized();
        if (sb.Kind == SmallKind.Comet)
        {
            // Svansen: gas och damm som blåses bort från solen, miljontals km lång.
            double r = Math.Max(0.3, (pos - sunPos).Length * Journey.KmPerLy / Journey.KmPerAu);
            double tailAu = Math.Clamp(0.15 / r, 0.02, 0.3);
            var tailEnd = pos - toSun * (tailAu * Journey.KmPerAu / Journey.KmPerLy);
            if (ProjectWorld(tailEnd, out var te, out _))
            {
                var v = te - tp;
                if (v.Length > 4)
                {
                    var n = new Vector(-v.Y, v.X); n.Normalize();
                    // Mjuka svansar: många lager som blir bredare och svagare, så att kanterna tonar ut.
                    // Blå jonsvans rakt bort från solen, bredare gulvit dammsvans.
                    foreach (var (col, spread, alpha) in new[] { (Color.FromRgb(255, 240, 210), 0.22, 0.05), (Color.FromRgb(150, 200, 255), 0.07, 0.07) })
                        for (int layer = 1; layer <= 8; layer++)
                        {
                            double k = layer / 8.0;
                            var g = new StreamGeometry();
                            double w0 = Math.Max(2, tpr * 0.4 * k), w1 = Math.Max(w0 * 2, v.Length * spread * k);
                            using (var ctx = g.Open())
                            {
                                ctx.BeginFigure(tp + n * w0, true, true);
                                ctx.LineTo(te + n * w1, false, false);
                                ctx.LineTo(te - n * w1, false, false);
                                ctx.LineTo(tp - n * w0, false, false);
                            }
                            g.Freeze();
                            var br = new LinearGradientBrush(A(col, alpha), A(col, 0), 0) { MappingMode = BrushMappingMode.Absolute, StartPoint = tp, EndPoint = te };
                            br.Freeze();
                            dc.DrawGeometry(br, null, g);
                        }
                }
            }
            double coma = Math.Max(6, tpr);
            var cg = new RadialGradientBrush();
            cg.GradientStops.Add(new GradientStop(Color.FromArgb(230, 230, 255, 240), 0));
            cg.GradientStops.Add(new GradientStop(Color.FromArgb(120, 140, 235, 195), 0.25));
            cg.GradientStops.Add(new GradientStop(Color.FromArgb(0, 120, 220, 190), 1));
            cg.Freeze();
            dc.DrawEllipse(cg, null, tp, coma * 2.2, coma * 2.2);
            dc.DrawEllipse(GetBrush(Colors.White), null, tp, 1.8, 1.8);
            return;
        }
        string id = sb.Name switch { "Pluto" => "pluto", "Ceres" => "ceres", "Eris" or "Makemake" or "Haumea" => "icy", _ => "asteroid" };
        double rKm = _t!.RadiusLy * Journey.KmPerLy;
        var info = new BodyInfo(id, sb.Name, BodyKind.Planet, null, rKm, "", "", "", "", "", "", "", _t.Color);
        PlanetRenderer.Draw(dc, info, tp, Math.Max(tpr, 1.5), pos, _t.RadiusLy, new Vec3(0, 0, 1), toSun, (cam - pos).Normalized(),
            ProjectWorld, _camR, _camU);
    }

    /// <summary>En planet eller måne med yta, fas, atmosfär och ringar.</summary>
    private void DrawBodyDisk(DrawingContext dc, BodyState b, Point sp, double pr, Vec3 cam, Vec3 pos, Vec3 f, Vec3 r, Vec3 up)
    {
        var sunPos = (b.Geo - b.Helio) * (Journey.KmPerAu / Journey.KmPerLy); // Helio = kroppen − solen
        var toSun = (sunPos - pos).Normalized();
        var toCam = (cam - pos).Normalized();
        PlanetRenderer.Draw(dc, b.Info, sp, pr, pos, b.Info.RadiusKm / Journey.KmPerLy,
            PlanetRenderer.PoleEquatorial(b.Info.Id), toSun, toCam, ProjectWorld, _camR, _camU);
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
