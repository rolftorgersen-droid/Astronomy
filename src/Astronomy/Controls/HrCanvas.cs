using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>
/// Hertzsprung–Russell-diagrammet: yttemperatur (fallande åt höger) mot utstrålning (logaritmisk).
/// Visar katalogens stjärnor, linjer med samma radie och den simulerade stjärnans väg genom livet.
/// Rulla för att zooma kring muspekaren, dra för att flytta, dubbelklicka för att visa hela diagrammet.
/// </summary>
public sealed class HrCanvas : FrameworkElement
{
    // Hela diagrammet (log10)
    private static readonly double FullTHi = Math.Log10(50000), FullTLo = Math.Log10(2000);
    private const double FullLLo = -5, FullLHi = 7;
    private const double Left = 64, Bottom = 44, Right = 18, Top = 16;

    // Det som syns just nu (log10). Temperaturaxeln går från hett (vänster) till svalt (höger).
    private double _tHi = FullTHi, _tLo = FullTLo, _lLo = FullLLo, _lHi = FullLHi;

    private List<Stage> _stages = [];
    private double _position;

    public HrCanvas()
    {
        ClipToBounds = true;
        Focusable = true;
        Cursor = Cursors.Cross;
    }

    public event Action<Star?>? StarPicked;

    /// <summary>Stjärnan som visas i diagrammet (vald i katalogen).</summary>
    public Star? PickedStar { get; private set; }

    /// <summary>Hur mycket inzoomat diagrammet är (1 = allt syns).</summary>
    public double Zoom => (FullTHi - FullTLo) / (_tHi - _tLo);

    public void SetTrack(List<Stage> stages, double position)
    {
        _stages = stages;
        _position = position;
        InvalidateVisual();
    }

    /// <summary>Visar hela diagrammet.</summary>
    public void ResetZoom()
    {
        _tHi = FullTHi; _tLo = FullTLo; _lLo = FullLLo; _lHi = FullLHi;
        InvalidateVisual();
    }

    /// <summary>Väljer en stjärna och zoomar in kring den.</summary>
    public void FocusStar(Star s)
    {
        double t = StarPhysics.TemperatureFromBV(s.BV);
        if (double.IsNaN(t) || double.IsNaN(s.Lum) || s.Lum <= 0) return;
        double lt = Math.Log10(Math.Clamp(t, 2000, 50000)), ll = Math.Log10(s.Lum);
        double wT = (FullTHi - FullTLo) / 5, wL = (FullLHi - FullLLo) / 5;
        _tHi = lt + wT / 2; _tLo = lt - wT / 2; _lLo = ll - wL / 2; _lHi = ll + wL / 2;
        ClampView();
        PickedStar = s;
        StarPicked?.Invoke(s);
        InvalidateVisual();
    }

    /// <summary>Håller vyn innanför hela diagrammet.</summary>
    private void ClampView()
    {
        double wT = Math.Min(_tHi - _tLo, FullTHi - FullTLo), wL = Math.Min(_lHi - _lLo, FullLHi - FullLLo);
        if (_tHi > FullTHi) { _tHi = FullTHi; _tLo = _tHi - wT; }
        if (_tLo < FullTLo) { _tLo = FullTLo; _tHi = _tLo + wT; }
        if (_lHi > FullLHi) { _lHi = FullLHi; _lLo = _lHi - wL; }
        if (_lLo < FullLLo) { _lLo = FullLLo; _lHi = _lLo + wL; }
    }

    // ------------------------------------------------------------ koordinater

    private double PlotW => Math.Max(1, ActualWidth - Left - Right);
    private double PlotH => Math.Max(1, ActualHeight - Top - Bottom);

    private double X(double t)
    {
        double lt = Math.Log10(Math.Clamp(t, 2000, 50000));
        return Left + (_tHi - lt) / (_tHi - _tLo) * PlotW;
    }

    private double Y(double l)
    {
        double ll = Math.Log10(Math.Clamp(l, 1e-5, 1e7));
        return Top + (_lHi - ll) / (_lHi - _lLo) * PlotH;
    }

    private Point P(double t, double l) => new(X(t), Y(l));

    /// <summary>Skärmpunkt → (log T, log L).</summary>
    private (double LogT, double LogL) Inverse(Point p) =>
        (_tHi - (p.X - Left) / PlotW * (_tHi - _tLo), _lHi - (p.Y - Top) / PlotH * (_lHi - _lLo));

    // ------------------------------------------------------------ ritning

    private static readonly Typeface Face = new(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface FaceB = new(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly CultureInfo Sv = new("sv-SE");

    private FormattedText Text(string s, double size, Color c, bool bold = false) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, bold ? FaceB : Face, size, B(c), VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private readonly Dictionary<uint, SolidColorBrush> _brushes = [];
    private SolidColorBrush B(Color c)
    {
        uint key = (uint)(c.A << 24 | c.R << 16 | c.G << 8 | c.B);
        if (!_brushes.TryGetValue(key, out var b)) { b = new SolidColorBrush(c); b.Freeze(); _brushes[key] = b; }
        return b;
    }
    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Clamp(a * 255, 0, 255), c.R, c.G, c.B);
    private Pen MkPen(Color c, double w, bool dash = false)
    {
        var p = new System.Windows.Media.Pen(B(c), w);
        if (dash) p.DashStyle = new DashStyle([4, 4], 0);
        p.Freeze();
        return p;
    }

    private readonly List<(Point P, Star S)> _hits = [];

    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        if (bounds.Width < 200 || bounds.Height < 150) return;
        dc.DrawRectangle(B(Color.FromRgb(7, 10, 22)), null, bounds);
        var plot = new Rect(Left, Top, PlotW, PlotH);
        double zoom = Zoom;

        // Bakgrund: svag färggradient efter temperatur
        var grad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        for (int i = 0; i <= 6; i++)
        {
            double f = i / 6.0;
            double t = Math.Pow(10, _tHi - f * (_tHi - _tLo));
            grad.GradientStops.Add(new GradientStop(A(StarPhysics.ColorFromTemperature(t), 0.06), f));
        }
        grad.Freeze();
        dc.DrawRectangle(grad, null, plot);

        // --- Rutnät och axlar (tätare när man zoomar in)
        var gridPen = MkPen(A(Color.FromRgb(60, 80, 130), 0.35), 1);
        var axisCol = Color.FromRgb(142, 153, 184);
        double lastY = double.MaxValue;
        foreach (double l in LumTicks())
        {
            double y = Y(l);
            if (y < plot.Top - 1 || y > plot.Bottom + 1 || Math.Abs(y - lastY) < 18) continue;
            lastY = y;
            dc.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
            var ft = Text(FormatL(l), 11, axisCol);
            dc.DrawText(ft, new Point(Left - ft.Width - 8, y - ft.Height / 2));
        }
        double lastX = double.MinValue;
        foreach (double t in new[] { 50000.0, 40000, 30000, 25000, 20000, 15000, 12000, 10000, 9000, 8000, 7000, 6500, 6000, 5500, 5000, 4500, 4000, 3700, 3500, 3200, 3000, 2700, 2500, 2200, 2000 })
        {
            double x = X(t);
            if (x < plot.Left - 1 || x > plot.Right + 1 || x - lastX < 56) continue;
            lastX = x;
            dc.DrawLine(gridPen, new Point(x, plot.Top), new Point(x, plot.Bottom));
            var ft = Text($"{t.ToString("N0", Sv)} K", 11, axisCol);
            dc.DrawText(ft, new Point(x - ft.Width / 2, plot.Bottom + 6));
        }
        var xl = Text("Yttemperatur – hetast till vänster", 11.5, axisCol, true);
        dc.DrawText(xl, new Point(plot.Left + plot.Width / 2 - xl.Width / 2, plot.Bottom + 24));
        var yl = Text("Utstrålning (solen = 1)", 11.5, axisCol, true);
        dc.PushTransform(new RotateTransform(-90, 14, plot.Top + plot.Height / 2));
        dc.DrawText(yl, new Point(14 - yl.Width / 2, plot.Top + plot.Height / 2 - yl.Height / 2));
        dc.Pop();

        dc.PushClip(new RectangleGeometry(plot));

        // --- Linjer med samma radie: L = R² · (T/T☉)⁴
        var rPen = MkPen(A(Color.FromRgb(140, 150, 190), 0.35), 1, dash: true);
        foreach (double r in new[] { 0.001, 0.01, 0.1, 1, 10, 100, 1000 })
        {
            var a = P(50000, r * r * Math.Pow(50000 / 5772.0, 4));
            var b = P(2000, r * r * Math.Pow(2000 / 5772.0, 4));
            dc.DrawLine(rPen, a, b);
            // Etikett nära högerkanten av det som syns
            double tLab = Math.Pow(10, _tLo + (_tHi - _tLo) * 0.08);
            var lp = P(tLab, r * r * Math.Pow(tLab / 5772, 4));
            if (lp.Y > plot.Top + 10 && lp.Y < plot.Bottom - 10)
                dc.DrawText(Text(RadiusLabel(r), 10.5, A(Color.FromRgb(170, 180, 215), 0.8)), new Point(lp.X - 4, lp.Y - 16));
        }

        // --- Områden
        void Region(string s, double t, double l, Color c) =>
            dc.DrawText(Text(s, 13, A(c, zoom > 2 ? 0.4 : 0.75), true), P(t, l));
        Region("HUVUDSERIEN", 14000, 0.5, Color.FromRgb(140, 190, 255));
        Region("JÄTTAR", 4700, 300, Color.FromRgb(255, 190, 120));
        Region("SUPERJÄTTAR", 9000, 3e5, Color.FromRgb(255, 220, 160));
        Region("VITA DVÄRGAR", 30000, 3e-3, Color.FromRgb(210, 220, 255));
        Region("RÖDA DVÄRGAR", 3300, 2e-3, Color.FromRgb(255, 140, 110));

        // --- Katalogens stjärnor (större prickar när man zoomar in)
        _hits.Clear();
        double dotScale = Math.Clamp(Math.Pow(zoom, 0.35), 1, 2.2);
        foreach (var s in StarCatalog.Instance.Stars)
        {
            if (s.Mag > 6.5) break; // katalogen är sorterad efter ljusstyrka – blotta ögats stjärnor räcker här
            if (double.IsNaN(s.Lum) || s.DistPc <= 0 || double.IsNaN(s.BV) || s.Lum <= 0) continue;
            double t = StarPhysics.TemperatureFromBV(s.BV);
            var p = P(t, s.Lum);
            if (!plot.Contains(p)) continue;
            double rr = Math.Clamp(2.6 - 0.28 * s.Mag, 1.0, 3.4) * dotScale;
            dc.DrawEllipse(B(A(StarPhysics.ColorFromTemperature(t), 0.8)), null, p, rr, rr);
            _hits.Add((p, s));
        }

        // --- Namn på stjärnor när man har zoomat in (ljusast först, inga överlapp)
        if (zoom > 1.6)
        {
            var used = new List<Rect>();
            double magLimit = zoom > 6 ? 6.5 : zoom > 3.5 ? 4.5 : 3;
            foreach (var (p, s) in _hits.OrderBy(h => h.S.Mag))
            {
                if (s.Mag > magLimit) break;
                string name = s.Proper.Length > 0 ? s.Proper : zoom > 3.5 ? s.BayerName : "";
                if (name.Length == 0) continue;
                var ft = Text(name, 11, A(Color.FromRgb(200, 212, 240), 0.9));
                var rect = new Rect(p.X + 6, p.Y - ft.Height / 2, ft.Width, ft.Height);
                if (used.Any(u => u.IntersectsWith(rect))) continue;
                used.Add(rect);
                dc.DrawText(ft, rect.TopLeft);
            }
        }

        // --- Solen
        var sun = P(5772, 1);
        dc.DrawEllipse(null, MkPen(Color.FromRgb(255, 225, 120), 1.6), sun, 6, 6);
        dc.DrawEllipse(B(Color.FromRgb(255, 225, 120)), null, sun, 2, 2);
        dc.DrawText(Text("Solen", 12, Color.FromRgb(255, 225, 120), true), new Point(sun.X + 9, sun.Y - 8));

        // --- Vald katalogstjärna
        if (PickedStar is { } ps && !double.IsNaN(ps.Lum))
        {
            var pp = P(StarPhysics.TemperatureFromBV(ps.BV), ps.Lum);
            dc.DrawEllipse(null, MkPen(Color.FromRgb(34, 211, 238), 1.8), pp, 9, 9);
            dc.DrawText(Text(ps.DisplayName, 12.5, Color.FromRgb(34, 211, 238), true), new Point(pp.X + 12, pp.Y - 9));
        }

        // --- Den simulerade stjärnans väg
        if (_stages.Count > 0)
        {
            int cur = Math.Min((int)_position, _stages.Count - 1);
            double frac = _position - cur;
            var dim = MkPen(A(Color.FromRgb(200, 210, 240), 0.35), 1.5, dash: true);
            var bright = MkPen(Color.FromRgb(34, 211, 238), 2.4);
            for (int i = 0; i < _stages.Count; i++)
            {
                var st = _stages[i];
                if (st.OffDiagram) continue;
                Point? last = null;
                for (int k = 0; k <= 24; k++)
                {
                    double f = k / 24.0;
                    var (t, l) = StellarEvolution.PointAt(st, f);
                    var p = P(t, l);
                    bool done = i < cur || (i == cur && f <= frac);
                    if (last is { } lp2) dc.DrawLine(done ? bright : dim, lp2, p);
                    last = p;
                }
            }

            var now = _stages[cur];
            if (!now.OffDiagram)
            {
                var (t, l) = StellarEvolution.PointAt(now, frac);
                var p = P(t, l);
                var col = StarPhysics.ColorFromTemperature(t);
                var glow = new RadialGradientBrush(A(col, 0.8), A(col, 0));
                glow.Freeze();
                dc.DrawEllipse(glow, null, p, 22, 22);
                dc.DrawEllipse(B(col), MkPen(Colors.White, 1.5), p, 7, 7);
                if (t > 50000 || l > 1e7 || l < 1e-5)
                    dc.DrawText(Text("(utanför diagrammet)", 11, Colors.White), new Point(p.X + 10, p.Y + 6));
            }
        }

        // --- Namn vid muspekaren
        if (_hover is { } hv && _hoverPoint is { } hp)
        {
            double ht = StarPhysics.TemperatureFromBV(hv.BV);
            var ft = Text($"{hv.DisplayName} · {(Math.Round(ht / 50) * 50).ToString("N0", Sv)} K · {FormatL(hv.Lum)} L☉", 12, Color.FromRgb(232, 236, 248), true);
            var rect = new Rect(hp.X + 14, hp.Y + 10, ft.Width + 14, ft.Height + 6);
            if (rect.Right > plot.Right) rect.X = hp.X - rect.Width - 10;
            dc.DrawRoundedRectangle(B(A(Color.FromRgb(20, 27, 49), 0.94)), MkPen(Color.FromRgb(38, 48, 79), 1), rect, 6, 6);
            dc.DrawText(ft, new Point(rect.X + 7, rect.Y + 3));
        }
        dc.Pop();

        dc.DrawRectangle(null, MkPen(Color.FromRgb(38, 48, 79), 1), plot);

        if (zoom > 1.05)
        {
            var zt = Text($"Zoom {zoom.ToString("0.0", Sv)}× · dubbelklicka för att visa allt", 11, A(Color.FromRgb(200, 210, 235), 0.7));
            dc.DrawText(zt, new Point(plot.Left + 8, plot.Bottom - zt.Height - 6));
        }
    }

    /// <summary>Värden för luminositetsaxeln: tiopotenser, och 2 och 5 emellan när man har zoomat in.</summary>
    private IEnumerable<double> LumTicks()
    {
        bool fine = _lHi - _lLo < 4.5;
        for (int e = (int)Math.Floor(_lLo); e <= (int)Math.Ceiling(_lHi); e++)
        {
            yield return Math.Pow(10, e);
            if (fine)
            {
                yield return 2 * Math.Pow(10, e);
                yield return 5 * Math.Pow(10, e);
            }
        }
    }

    private static string FormatL(double l) => l switch
    {
        >= 1 => Math.Round(l).ToString("N0", Sv),
        >= 0.01 => l.ToString("0.##", Sv),
        >= 0.0001 => l.ToString("0.####", Sv),
        _ => l.ToString("0.0E+0", Sv),
    };

    private static string RadiusLabel(double r) => r switch
    {
        >= 1000 => "1 000 R☉",
        >= 100 => "100 R☉",
        >= 10 => "10 R☉",
        >= 1 => "1 R☉",
        >= 0.1 => "0,1 R☉",
        >= 0.01 => "0,01 R☉",
        _ => "0,001 R☉",
    };

    // ------------------------------------------------------------ mus

    private Point _down;
    private double _dTHi, _dTLo, _dLHi, _dLLo;
    private bool _mouseDown, _dragging;
    private Star? _hover;
    private Point? _hoverPoint;

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        var pos = e.GetPosition(this);
        var (lt, ll) = Inverse(pos);
        double k = e.Delta > 0 ? 0.8 : 1 / 0.8;
        // Högst 25 gånger inzoomat, aldrig mer än hela diagrammet.
        double wT = Math.Clamp((_tHi - _tLo) * k, (FullTHi - FullTLo) / 25, FullTHi - FullTLo);
        double wL = Math.Clamp((_lHi - _lLo) * k, (FullLHi - FullLLo) / 25, FullLHi - FullLLo);
        // Punkten under muspekaren står kvar.
        double fx = (pos.X - Left) / PlotW, fy = (pos.Y - Top) / PlotH;
        _tHi = lt + fx * wT; _tLo = _tHi - wT;
        _lHi = ll + fy * wL; _lLo = _lHi - wL;
        ClampView();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (e.ClickCount == 2) { ResetZoom(); e.Handled = true; return; }
        _down = e.GetPosition(this);
        _dTHi = _tHi; _dTLo = _tLo; _dLHi = _lHi; _dLLo = _lLo;
        _mouseDown = true;
        _dragging = false;
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var pos = e.GetPosition(this);
        if (_mouseDown)
        {
            var d = pos - _down;
            if (!_dragging && d.Length > 4) { _dragging = true; Cursor = Cursors.SizeAll; }
            if (_dragging)
            {
                double dT = d.X / PlotW * (_dTHi - _dTLo), dL = d.Y / PlotH * (_dLHi - _dLLo);
                _tHi = _dTHi + dT; _tLo = _dTLo + dT;
                _lHi = _dLHi + dL; _lLo = _dLLo + dL;
                ClampView();
                _hover = null;
                InvalidateVisual();
                return;
            }
        }
        var h = Nearest(pos);
        bool changed = !ReferenceEquals(h, _hover);
        _hover = h;
        _hoverPoint = pos;
        Cursor = h is null ? Cursors.Cross : Cursors.Hand;
        if (changed || h is not null) InvalidateVisual();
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
        Cursor = Cursors.Cross;
        if (!_dragging)
        {
            var best = Nearest(e.GetPosition(this));
            PickedStar = best;
            StarPicked?.Invoke(best);
            InvalidateVisual();
        }
        _dragging = false;
    }

    private Star? Nearest(Point pos)
    {
        Star? best = null;
        double bestD = 9;
        foreach (var (p, s) in _hits)
        {
            double d = (p - pos).Length;
            if (d < bestD) { bestD = d; best = s; }
        }
        return best;
    }
}
