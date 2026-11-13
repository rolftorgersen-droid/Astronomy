using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>
/// Plancks strålningslag: hur mycket en svart kropp strålar vid varje våglängd. Toppen flyttas mot
/// kortare våglängder när temperaturen stiger (Wiens lag), och ytan under kurvan växer som T⁴ (Stefan–Boltzmann).
/// </summary>
public sealed class BlackbodyCanvas : FrameworkElement
{
    private const double H = 6.62607015e-34, C = 2.99792458e8, Kb = 1.380649e-23;

    private double _t = 5772;
    public double Temperature { get => _t; set { _t = value; InvalidateVisual(); } }

    private bool _compare = true;
    /// <summary>Visa solen, en röd dvärg och en het blå stjärna som jämförelse.</summary>
    public bool Compare { get => _compare; set { _compare = value; InvalidateVisual(); } }

    public BlackbodyCanvas() => ClipToBounds = true;

    /// <summary>Spektral utstrålning B_λ (W per m² per steradian per meter).</summary>
    public static double Planck(double lambdaM, double t)
    {
        double x = H * C / (lambdaM * Kb * t);
        if (x > 700) return 0;
        return 2 * H * C * C / Math.Pow(lambdaM, 5) / (Math.Exp(x) - 1);
    }

    public static double WienPeakNm(double t) => 2.897771955e6 / t;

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

    /// <summary>Färg för en våglängd i synligt ljus.</summary>
    public static Color Wavelength(double nm)
    {
        double r = 0, g = 0, b = 0;
        if (nm < 440) { r = -(nm - 440) / 60; b = 1; }
        else if (nm < 490) { g = (nm - 440) / 50; b = 1; }
        else if (nm < 510) { g = 1; b = -(nm - 510) / 20; }
        else if (nm < 580) { r = (nm - 510) / 70; g = 1; }
        else if (nm < 645) { r = 1; g = -(nm - 645) / 65; }
        else { r = 1; }
        double f = nm < 420 ? 0.3 + 0.7 * (nm - 380) / 40 : nm > 700 ? 0.3 + 0.7 * (750 - nm) / 50 : 1;
        f = Math.Clamp(f, 0, 1);
        return Color.FromRgb((byte)(255 * Math.Clamp(r * f, 0, 1)), (byte)(255 * Math.Clamp(g * f, 0, 1)), (byte)(255 * Math.Clamp(b * f, 0, 1)));
    }

    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(S(Color.FromRgb(4, 6, 14)), null, bounds);
        if (bounds.Width < 200 || bounds.Height < 160) return;
        var sv = CultureInfo.GetCultureInfo("sv-SE");
        var axis = Color.FromRgb(142, 153, 184);
        var plot = new Rect(70, 20, bounds.Width - 90, bounds.Height - 90);

        // x-axeln anpassas så att toppen syns: minst 0–2 000 nm
        double peak = WienPeakNm(_t);
        double xMax = Math.Clamp(Math.Ceiling(peak * 4 / 500) * 500, 2000, 50000);
        double X(double nm) => plot.Left + nm / xMax * plot.Width;

        var refs = new List<(string Name, double T, Color Col)>();
        if (_compare)
        {
            refs.Add(("Röd dvärg 3 000 K", 3000, Color.FromRgb(255, 140, 100)));
            refs.Add(("Solen 5 772 K", 5772, Color.FromRgb(255, 225, 120)));
            refs.Add(("Rigel 12 100 K", 12100, Color.FromRgb(150, 180, 255)));
        }

        // y-skalan följer den valda kurvan. Hetare jämförelsekurvor går upp över kanten – de strålar mycket mer.
        double yMax = Planck(peak * 1e-9, _t);
        double Y(double b) => Math.Max(plot.Top - 3000, plot.Bottom - b / yMax * plot.Height * 0.85);

        // Synligt ljus som regnbåge bakom kurvorna
        var vis = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        for (int i = 0; i <= 12; i++)
        {
            double nm = 380 + 370.0 * i / 12;
            vis.GradientStops.Add(new GradientStop(A(Wavelength(nm), 0.22), i / 12.0));
        }
        vis.Freeze();
        var visRect = new Rect(X(380), plot.Top, Math.Max(1, X(750) - X(380)), plot.Height);
        dc.DrawRectangle(vis, null, visRect);
        var vt = T("synligt", 10.5, A(Colors.White, 0.7));
        if (visRect.Width > vt.Width + 4) dc.DrawText(vt, new Point(visRect.Left + visRect.Width / 2 - vt.Width / 2, plot.Top + 4));
        var uv = T("UV", 10.5, A(Colors.White, 0.5));
        if (X(380) - plot.Left > uv.Width + 8) dc.DrawText(uv, new Point(plot.Left + (X(380) - plot.Left) / 2 - uv.Width / 2, plot.Top + 4));
        var ir = T("infrarött →", 10.5, A(Colors.White, 0.5));
        dc.DrawText(ir, new Point(X(750) + 8, plot.Top + 4));

        // Axlar
        dc.DrawRectangle(null, Pn(Color.FromRgb(38, 48, 79), 1), plot);
        double step = xMax <= 2000 ? 250 : xMax <= 5000 ? 500 : xMax <= 10000 ? 1000 : xMax <= 25000 ? 5000 : 10000;
        for (double nm = 0; nm <= xMax + 1; nm += step)
        {
            double x = X(nm);
            dc.DrawLine(Pn(A(Color.FromRgb(60, 80, 130), 0.35), 1), new Point(x, plot.Top), new Point(x, plot.Bottom));
            var ft = T(nm >= 1000 && step >= 1000 ? $"{(nm / 1000).ToString("0.#", sv)} µm" : $"{nm:0} nm", 10.5, axis);
            dc.DrawText(ft, new Point(x - ft.Width / 2, plot.Bottom + 6));
        }
        var xl = T("Våglängd", 11.5, axis, true);
        dc.DrawText(xl, new Point(plot.Left + plot.Width / 2 - xl.Width / 2, plot.Bottom + 24));
        var yl = T("Utstrålning per våglängd", 11.5, axis, true);
        dc.PushTransform(new RotateTransform(-90, 16, plot.Top + plot.Height / 2));
        dc.DrawText(yl, new Point(16 - yl.Width / 2, plot.Top + plot.Height / 2 - yl.Height / 2));
        dc.Pop();

        dc.PushClip(new RectangleGeometry(plot));
        foreach (var (name, t, col) in refs)
        {
            if (Math.Abs(t - _t) < 1) continue;
            DrawCurve(dc, t, xMax, X, Y, Pn(A(col, 0.55), 1.4, dash: true), null);
            double lp = WienPeakNm(t);
            if (lp < xMax)
            {
                var p = new Point(X(lp), Y(Planck(lp * 1e-9, t)));
                bool above = p.Y < plot.Top + 4;
                dc.DrawText(T(above ? name + " ↑ (utanför, mycket starkare)" : name, 10.5, A(col, 0.85)),
                    new Point(p.X + 6, Math.Max(plot.Top + 18, p.Y - 16)));
            }
        }
        var mainCol = StarPhysics.ColorFromTemperature(_t);
        var fill = new LinearGradientBrush(A(mainCol, 0.35), A(mainCol, 0.05), 90);
        fill.Freeze();
        DrawCurve(dc, _t, xMax, X, Y, Pn(mainCol, 2.6), fill);

        // Wiens topp
        var pk = new Point(X(peak), Y(Planck(peak * 1e-9, _t)));
        dc.DrawLine(Pn(A(Colors.White, 0.6), 1, dash: true), pk, new Point(pk.X, plot.Bottom));
        dc.DrawEllipse(S(Colors.White), null, pk, 4, 4);
        var pt = T($"λmax = {peak.ToString("N0", sv)} nm", 12, Colors.White, true);
        dc.DrawText(pt, new Point(Math.Min(pk.X + 8, plot.Right - pt.Width - 4), pk.Y - 22));
        dc.Pop();

        // Färgruta: så här ser en sådan kropp ut
        var sw = new Rect(plot.Right - 70, plot.Top + 26, 56, 56);
        var swB = new RadialGradientBrush(Color.FromRgb((byte)Math.Min(255, mainCol.R + 30), (byte)Math.Min(255, mainCol.G + 30), (byte)Math.Min(255, mainCol.B + 30)), mainCol);
        swB.Freeze();
        if (_t >= 900)
        {
            dc.DrawEllipse(swB, Pn(A(Colors.White, 0.4), 1), new Point(sw.X + 28, sw.Y + 28), 26, 26);
            var cl = T("färgen", 10.5, A(Colors.White, 0.7));
            dc.DrawText(cl, new Point(sw.X + 28 - cl.Width / 2, sw.Bottom + 4));
        }
    }

    private static void DrawCurve(DrawingContext dc, double t, double xMax, Func<double, double> x, Func<double, double> y, Pen pen, Brush? fill)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(new Point(x(1), y(0)), fill is not null, fill is not null);
            const int n = 400;
            for (int i = 1; i <= n; i++)
            {
                double nm = xMax * i / n;
                ctx.LineTo(new Point(x(nm), y(Planck(nm * 1e-9, t))), true, false);
            }
            if (fill is not null) ctx.LineTo(new Point(x(xMax), y(0)), false, false);
        }
        g.Freeze();
        if (fill is not null) dc.DrawGeometry(fill, null, g);
        // Linjen ritas separat (utan bottenkanten)
        var line = new StreamGeometry();
        using (var ctx = line.Open())
        {
            ctx.BeginFigure(new Point(x(1), y(Planck(1e-9, t))), false, false);
            const int n = 400;
            for (int i = 1; i <= n; i++)
            {
                double nm = xMax * i / n;
                ctx.LineTo(new Point(x(nm), y(Planck(nm * 1e-9, t))), true, false);
            }
        }
        line.Freeze();
        dc.DrawGeometry(null, pen, line);
    }
}
