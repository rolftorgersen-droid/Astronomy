using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>
/// Ritar stjärnan i sitt nuvarande skede: storlek (logaritmisk skala, jämfört med solen) och färg efter temperaturen.
/// Gasmoln, protostjärnor, nebulosor, supernovor, pulsarer och svarta hål får egna illustrationer.
/// </summary>
public sealed class StarVisual : FrameworkElement
{
    private Stage? _stage;
    private double _frac;
    private double _time; // sekunder, för animation

    public StarVisual() => ClipToBounds = true;

    public void Set(Stage stage, double frac, double animTime)
    {
        _stage = stage;
        _frac = frac;
        _time = animTime;
        InvalidateVisual();
    }

    /// <summary>Radie i pixlar för en radie i solradier (logaritmiskt).</summary>
    private static double Px(double rSun) => Math.Clamp(46 + 28 * Math.Log10(Math.Max(rSun, 1e-9)), 2.5, 125);

    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Clamp(a * 255, 0, 255), c.R, c.G, c.B);

    private static SolidColorBrush Solid(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    private static RadialGradientBrush Glow(Color c, double a)
    {
        var g = new RadialGradientBrush(A(c, a), A(c, 0));
        g.Freeze();
        return g;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(Solid(Color.FromRgb(4, 6, 14)), null, bounds);
        if (_stage is null || bounds.Width < 50) return;

        // Några stilla bakgrundsstjärnor
        var rnd = new Random(3);
        for (int i = 0; i < 60; i++)
            dc.DrawEllipse(Solid(A(Colors.White, 0.2 + rnd.NextDouble() * 0.5)), null,
                new Point(rnd.NextDouble() * bounds.Width, rnd.NextDouble() * bounds.Height), 0.7, 0.7);

        var c = new Point(bounds.Width / 2, bounds.Height / 2 - 6);
        var st = _stage;
        var (t, _) = StellarEvolution.PointAt(st, _frac);
        double r = StellarEvolution.RadiusAt(st, _frac);
        var col = StarPhysics.ColorFromTemperature(t);

        // Solens storlek som referens (streckad ring)
        double sunPx = Px(1);
        var refPen = new Pen(Solid(A(Color.FromRgb(255, 225, 120), 0.6)), 1) { DashStyle = new DashStyle([3, 3], 0) };
        refPen.Freeze();

        switch (st.Kind)
        {
            case StageKind.Cloud:
            {
                double shrink = 1 - 0.6 * _frac;
                var rr = new Random(11);
                for (int i = 0; i < 26; i++)
                {
                    double ang = rr.NextDouble() * Math.PI * 2, dist = rr.NextDouble() * 110 * shrink;
                    var p = new Point(c.X + Math.Cos(ang) * dist, c.Y + Math.Sin(ang) * dist * 0.7);
                    var cc = i % 3 == 0 ? Color.FromRgb(180, 90, 160) : i % 3 == 1 ? Color.FromRgb(90, 110, 200) : Color.FromRgb(140, 120, 190);
                    double size = (30 + rr.NextDouble() * 50) * (0.6 + 0.4 * shrink);
                    dc.DrawEllipse(Glow(cc, 0.28), null, p, size, size * 0.8);
                }
                if (_frac > 0.6) dc.DrawEllipse(Glow(Color.FromRgb(255, 180, 120), (_frac - 0.6) * 1.8), null, c, 26, 26);
                break;
            }
            case StageKind.Protostar:
            {
                double px = Px(r);
                var disk = new Pen(Solid(A(Color.FromRgb(200, 130, 80), 0.55)), 6);
                disk.Freeze();
                dc.DrawEllipse(Glow(col, 0.5), null, c, px * 2.4, px * 2.4);
                dc.DrawEllipse(null, disk, c, px * 2.6, px * 0.5);
                DrawStar(dc, c, px, col);
                break;
            }
            case StageKind.PlanetaryNebula:
            {
                double ring = 30 + 90 * _frac;
                var neb = new RadialGradientBrush();
                neb.GradientStops.Add(new GradientStop(A(Color.FromRgb(80, 200, 220), 0.0), 0.55));
                neb.GradientStops.Add(new GradientStop(A(Color.FromRgb(80, 200, 220), 0.45), 0.8));
                neb.GradientStops.Add(new GradientStop(A(Color.FromRgb(240, 90, 120), 0.5), 0.92));
                neb.GradientStops.Add(new GradientStop(A(Color.FromRgb(240, 90, 120), 0.0), 1));
                neb.Freeze();
                dc.DrawEllipse(neb, null, c, ring, ring * 0.85);
                DrawStar(dc, c, 4, Color.FromRgb(220, 230, 255));
                break;
            }
            case StageKind.Supernova:
            {
                double s = 30 + 120 * Math.Sqrt(_frac);
                dc.DrawEllipse(Glow(Colors.White, 0.95), null, c, s, s);
                dc.DrawEllipse(Glow(Color.FromRgb(255, 170, 90), 0.6), null, c, s * 1.5, s * 1.5);
                var spike = new Pen(Solid(A(Colors.White, 0.7)), 2);
                spike.Freeze();
                for (int i = 0; i < 4; i++)
                {
                    double a = i * Math.PI / 4;
                    dc.DrawLine(spike, new Point(c.X - Math.Cos(a) * s * 1.6, c.Y - Math.Sin(a) * s * 1.6),
                        new Point(c.X + Math.Cos(a) * s * 1.6, c.Y + Math.Sin(a) * s * 1.6));
                }
                break;
            }
            case StageKind.NeutronStar:
            {
                // Pulsar: två strålar som sveper runt
                double a = _time * 4;
                var beam = new LinearGradientBrush(A(Color.FromRgb(140, 200, 255), 0.7), A(Color.FromRgb(140, 200, 255), 0), 0);
                beam.Freeze();
                for (int k = 0; k < 2; k++)
                {
                    double ang = a + k * Math.PI;
                    var g = new StreamGeometry();
                    using (var ctx = g.Open())
                    {
                        ctx.BeginFigure(c, true, true);
                        ctx.LineTo(new Point(c.X + Math.Cos(ang - 0.12) * 140, c.Y + Math.Sin(ang - 0.12) * 140 * 0.6), false, false);
                        ctx.LineTo(new Point(c.X + Math.Cos(ang + 0.12) * 140, c.Y + Math.Sin(ang + 0.12) * 140 * 0.6), false, false);
                    }
                    g.Freeze();
                    dc.DrawGeometry(Solid(A(Color.FromRgb(140, 200, 255), 0.35)), null, g);
                }
                dc.DrawEllipse(Glow(Color.FromRgb(180, 210, 255), 0.9), null, c, 14, 14);
                dc.DrawEllipse(Solid(Colors.White), null, c, 3, 3);
                break;
            }
            case StageKind.BlackHole:
            {
                var diskPen = new Pen(new LinearGradientBrush(Color.FromRgb(255, 200, 120), Color.FromRgb(200, 80, 30), 0), 9);
                diskPen.Freeze();
                dc.DrawEllipse(Glow(Color.FromRgb(255, 150, 70), 0.35), null, c, 110, 60);
                dc.DrawEllipse(null, diskPen, c, 80, 20);
                dc.DrawEllipse(Solid(Colors.Black), new Pen(Solid(A(Color.FromRgb(255, 220, 160), 0.9)), 2), c, 26, 26);
                break;
            }
            default:
            {
                double px = Px(r);
                dc.DrawEllipse(Glow(col, 0.45), null, c, px * 1.9, px * 1.9);
                DrawStar(dc, c, px, col);
                break;
            }
        }

        if (st.Kind is not (StageKind.Cloud or StageKind.Supernova or StageKind.BlackHole))
        {
            dc.DrawEllipse(null, refPen, c, sunPx, sunPx);
            var ft = new FormattedText("solens storlek", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 10.5, Solid(A(Color.FromRgb(255, 225, 120), 0.8)), VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(ft, new Point(c.X + sunPx * 0.72 + 4, c.Y - sunPx * 0.72 - 12));
        }

        var note = new FormattedText("Storleken visas i logaritmisk skala", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 10.5, Solid(A(Color.FromRgb(200, 210, 235), 0.55)), VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(note, new Point(10, bounds.Height - note.Height - 6));
    }

    private static void DrawStar(DrawingContext dc, Point c, double px, Color col)
    {
        var body = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.4, 0.38),
            GradientStops =
            {
                new GradientStop(Color.FromRgb((byte)Math.Min(255, col.R + 40), (byte)Math.Min(255, col.G + 40), (byte)Math.Min(255, col.B + 40)), 0),
                new GradientStop(col, 0.7),
                new GradientStop(Color.FromRgb((byte)(col.R * 0.75), (byte)(col.G * 0.7), (byte)(col.B * 0.7)), 1),
            },
        };
        body.Freeze();
        dc.DrawEllipse(body, null, c, px, px);
    }
}
