using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>
/// Hertzsprung–Russell-diagrammet: yttemperatur (fallande åt höger) mot utstrålning (logaritmisk).
/// Visar katalogens stjärnor, linjer med samma radie och den simulerade stjärnans väg genom livet.
/// </summary>
public sealed class HrCanvas : FrameworkElement
{
    private const double TMax = 50000, TMin = 2000, LMin = 1e-5, LMax = 1e7;
    private const double Left = 64, Bottom = 44, Right = 18, Top = 16;

    private List<Stage> _stages = [];
    private double _position;

    public HrCanvas()
    {
        ClipToBounds = true;
        Cursor = Cursors.Cross;
    }

    public event Action<Star?>? StarPicked;

    /// <summary>Stjärnan som visas i diagrammet (vald i katalogen).</summary>
    public Star? PickedStar { get; private set; }

    public void SetTrack(List<Stage> stages, double position)
    {
        _stages = stages;
        _position = position;
        InvalidateVisual();
    }

    // ------------------------------------------------------------ koordinater

    private double X(double t)
    {
        double w = ActualWidth - Left - Right;
        double f = (Math.Log10(TMax) - Math.Log10(Math.Clamp(t, TMin, TMax))) / (Math.Log10(TMax) - Math.Log10(TMin));
        return Left + f * w;
    }

    private double Y(double l)
    {
        double h = ActualHeight - Top - Bottom;
        double f = (Math.Log10(Math.Clamp(l, LMin, LMax)) - Math.Log10(LMin)) / (Math.Log10(LMax) - Math.Log10(LMin));
        return Top + (1 - f) * h;
    }

    private Point P(double t, double l) => new(X(t), Y(l));

    // ------------------------------------------------------------ ritning

    private static readonly Typeface Face = new(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface FaceB = new(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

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
        var plot = new Rect(Left, Top, ActualWidth - Left - Right, ActualHeight - Top - Bottom);

        // Bakgrund: svag färggradient efter temperatur
        var grad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        for (int i = 0; i <= 6; i++)
        {
            double f = i / 6.0;
            double t = Math.Pow(10, Math.Log10(TMax) - f * (Math.Log10(TMax) - Math.Log10(TMin)));
            grad.GradientStops.Add(new GradientStop(A(StarPhysics.ColorFromTemperature(t), 0.06), f));
        }
        grad.Freeze();
        dc.DrawRectangle(grad, null, plot);

        // --- Rutnät och axlar
        var gridPen = MkPen(A(Color.FromRgb(60, 80, 130), 0.35), 1);
        var axisCol = Color.FromRgb(142, 153, 184);
        foreach (double l in new[] { 1e-4, 1e-2, 1, 1e2, 1e4, 1e6 })
        {
            double y = Y(l);
            dc.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
            var ft = Text(LumLabel(l), 11, axisCol);
            dc.DrawText(ft, new Point(Left - ft.Width - 8, y - ft.Height / 2));
        }
        foreach (double t in new[] { 40000.0, 20000, 10000, 6000, 4000, 3000 })
        {
            double x = X(t);
            dc.DrawLine(gridPen, new Point(x, plot.Top), new Point(x, plot.Bottom));
            var ft = Text($"{t:N0} K".Replace(',', ' '), 11, axisCol);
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
            var a = P(TMax, r * r * Math.Pow(TMax / 5772, 4));
            var b = P(TMin, r * r * Math.Pow(TMin / 5772, 4));
            dc.DrawLine(rPen, a, b);
            // Etikett där linjen går in i bilden
            double tLab = 3300;
            var lp = P(tLab, r * r * Math.Pow(tLab / 5772, 4));
            if (lp.Y > plot.Top + 10 && lp.Y < plot.Bottom - 10)
                dc.DrawText(Text(RadiusLabel(r), 10.5, A(Color.FromRgb(170, 180, 215), 0.8)), new Point(lp.X - 4, lp.Y - 16));
        }

        // --- Områden
        void Region(string s, double t, double l, Color c) =>
            dc.DrawText(Text(s, 13, A(c, 0.75), true), P(t, l));
        Region("HUVUDSERIEN", 14000, 0.5, Color.FromRgb(140, 190, 255));
        Region("JÄTTAR", 4700, 300, Color.FromRgb(255, 190, 120));
        Region("SUPERJÄTTAR", 9000, 3e5, Color.FromRgb(255, 220, 160));
        Region("VITA DVÄRGAR", 30000, 3e-3, Color.FromRgb(210, 220, 255));
        Region("RÖDA DVÄRGAR", 3300, 2e-3, Color.FromRgb(255, 140, 110));

        // --- Katalogens stjärnor
        _hits.Clear();
        foreach (var s in StarCatalog.Instance.Stars)
        {
            if (double.IsNaN(s.Lum) || s.DistPc <= 0 || double.IsNaN(s.BV) || s.Lum <= 0) continue;
            double t = StarPhysics.TemperatureFromBV(s.BV);
            var p = P(t, s.Lum);
            double rr = Math.Clamp(2.6 - 0.28 * s.Mag, 1.0, 3.4);
            dc.DrawEllipse(B(A(StarPhysics.ColorFromTemperature(t), 0.75)), null, p, rr, rr);
            _hits.Add((p, s));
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
            dc.DrawEllipse(null, MkPen(Color.FromRgb(34, 211, 238), 1.6), pp, 8, 8);
            dc.DrawText(Text(ps.DisplayName, 12, Color.FromRgb(34, 211, 238), true), new Point(pp.X + 11, pp.Y - 8));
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

            // Nuvarande punkt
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
                if (t > TMax || l > LMax || l < LMin)
                    dc.DrawText(Text("(utanför diagrammet)", 11, Colors.White), new Point(p.X + 10, p.Y + 6));
            }
        }
        dc.Pop();

        dc.DrawRectangle(null, MkPen(Color.FromRgb(38, 48, 79), 1), plot);
    }

    private static string LumLabel(double l) => l switch
    {
        >= 1e6 => "1 000 000",
        >= 1e4 => "10 000",
        >= 1e2 => "100",
        >= 1 => "1",
        >= 1e-2 => "0,01",
        _ => "0,0001",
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

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        var pos = e.GetPosition(this);
        Star? best = null;
        double bestD = 9;
        foreach (var (p, s) in _hits)
        {
            double d = (p - pos).Length;
            if (d < bestD) { bestD = d; best = s; }
        }
        PickedStar = best;
        StarPicked?.Invoke(best);
        InvalidateVisual();
    }
}
