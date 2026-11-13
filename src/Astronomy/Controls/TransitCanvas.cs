using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Astronomy.Controls;

/// <summary>
/// Transitmetoden: en planet passerar framför sin stjärna, och ljuskurvan ritas samtidigt.
/// Stjärnan har randförmörkning (kanten är mörkare än mitten), så ljuskurvan får rundad botten som i verkligheten.
/// </summary>
public sealed class TransitCanvas : FrameworkElement
{
    // Kvadratisk randförmörkning, typisk för en solliknande stjärna i synligt ljus.
    private const double U1 = 0.42, U2 = 0.26;

    private double _rpEarth = 11.2, _rStar = 1, _tStar = 5772, _b = 0.2;
    private double[] _curve = [];
    private double _depth;
    private readonly DateTime _start = DateTime.UtcNow;
    private bool _animating;

    public TransitCanvas()
    {
        ClipToBounds = true;
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && !_animating) { CompositionTarget.Rendering += OnFrame; _animating = true; }
            else if (!IsVisible && _animating) { CompositionTarget.Rendering -= OnFrame; _animating = false; }
        };
        Recalc();
    }

    private void OnFrame(object? sender, EventArgs e) => InvalidateVisual();

    /// <summary>Ställer in planetens radie (jordradier), stjärnans radie (solradier) och temperatur samt passagens lutning (b, 0 = mitt över).</summary>
    public void Set(double rpEarth, double rStar, double tStar, double impact)
    {
        _rpEarth = rpEarth; _rStar = rStar; _tStar = tStar; _b = impact;
        Recalc();
        InvalidateVisual();
    }

    /// <summary>Största ljusminskningen (andel, 0–1).</summary>
    public double Depth => _depth;

    /// <summary>Planetens radie i stjärnradier.</summary>
    public double K => _rpEarth * 6371.0 / (_rStar * 696340.0);

    private static double Intensity(double r) // r = 0 i mitten, 1 vid kanten
    {
        if (r >= 1) return 0;
        double mu = Math.Sqrt(1 - r * r);
        return 1 - U1 * (1 - mu) - U2 * (1 - mu) * (1 - mu);
    }

    private const double XRange = 1.6;
    private const int Samples = 300;

    private void Recalc()
    {
        // Stjärnans totala ljus: ∫ I(r) 2πr dr
        double total = 0;
        const int n = 400;
        for (int i = 0; i < n; i++)
        {
            double r = (i + 0.5) / n;
            total += Intensity(r) * 2 * Math.PI * r / n;
        }

        double k = K;
        double range = XRange * (1 + k);
        _curve = new double[Samples];
        _depth = 0;
        for (int s = 0; s < Samples; s++)
        {
            double x = -range + 2 * range * s / (Samples - 1);
            // Integrera över planetskivan i ett polärt rutnät.
            double blocked = 0;
            const int nr = 24, nt = 48;
            for (int i = 0; i < nr; i++)
            {
                double rr = k * (i + 0.5) / nr;
                for (int j = 0; j < nt; j++)
                {
                    double th = 2 * Math.PI * j / nt;
                    double px = x + rr * Math.Cos(th), py = _b + rr * Math.Sin(th);
                    double d = Math.Sqrt(px * px + py * py);
                    blocked += Intensity(d) * rr * (k / nr) * (2 * Math.PI / nt);
                }
            }
            double flux = 1 - blocked / total;
            _curve[s] = flux;
            _depth = Math.Max(_depth, 1 - flux);
        }
    }

    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Clamp(a * 255, 0, 255), c.R, c.G, c.B);
    private static SolidColorBrush S(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    private static Pen Pn(Color c, double w) { var p = new Pen(S(c), w); p.Freeze(); return p; }
    private FormattedText T(string s, double size, Color c, bool bold = false) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
            size, S(c), VisualTreeHelper.GetDpi(this).PixelsPerDip);

    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(S(Color.FromRgb(4, 6, 14)), null, bounds);
        if (bounds.Width < 200 || bounds.Height < 200 || _curve.Length == 0) return;

        double phase = ((DateTime.UtcNow - _start).TotalSeconds % 8) / 8;
        int idx = Math.Clamp((int)(phase * (Samples - 1)), 0, Samples - 1);
        double k = K, range = XRange * (1 + k);
        double x = -range + 2 * range * idx / (Samples - 1);

        // --- Övre delen: stjärnan och planeten
        double topH = bounds.Height * 0.48;
        var c = new Point(bounds.Width / 2, topH / 2 + 8);
        double rs = Math.Min(topH * 0.42, bounds.Width * 0.18);
        var col = Astro.StarPhysics.ColorFromTemperature(_tStar);

        var limb = new RadialGradientBrush();
        for (int i = 0; i <= 10; i++)
        {
            double r = i / 10.0;
            double iv = Intensity(Math.Min(r, 0.999));
            limb.GradientStops.Add(new GradientStop(Color.FromRgb((byte)(col.R * iv), (byte)(col.G * iv), (byte)(col.B * iv)), r));
        }
        limb.Freeze();
        var glow = new RadialGradientBrush(A(col, 0.35), A(col, 0));
        glow.Freeze();
        dc.DrawEllipse(glow, null, c, rs * 1.5, rs * 1.5);
        dc.DrawEllipse(limb, null, c, rs, rs);

        var pp = new Point(c.X + x * rs, c.Y + _b * rs);
        dc.DrawEllipse(S(Color.FromRgb(8, 8, 12)), null, pp, Math.Max(1.2, k * rs), Math.Max(1.2, k * rs));
        if (k * rs < 3) dc.DrawEllipse(null, Pn(A(Color.FromRgb(34, 211, 238), 0.8), 1), pp, 7, 7);

        // --- Nedre delen: ljuskurvan
        var plot = new Rect(70, topH + 20, bounds.Width - 90, bounds.Height - topH - 56);
        double yMin = 1 - Math.Max(_depth * 1.35, 0.00005);
        double Y(double f) => plot.Top + (1 - f) / (1 - yMin) * plot.Height * 0.85 + plot.Height * 0.05;
        var axis = Color.FromRgb(142, 153, 184);
        dc.DrawRectangle(S(Color.FromRgb(7, 10, 22)), Pn(Color.FromRgb(38, 48, 79), 1), plot);
        foreach (double f in new[] { 1, 1 - _depth / 2, 1 - _depth })
        {
            double y = Y(f);
            dc.DrawLine(Pn(A(Color.FromRgb(60, 80, 130), 0.4), 1), new Point(plot.Left, y), new Point(plot.Right, y));
            var ft = T($"{(f * 100).ToString(_depth < 0.001 ? "0.0000" : "0.00", CultureInfo.GetCultureInfo("sv-SE"))} %", 10.5, axis);
            dc.DrawText(ft, new Point(plot.Left - ft.Width - 6, y - ft.Height / 2));
        }
        var curve = new StreamGeometry();
        using (var ctx = curve.Open())
        {
            for (int s = 0; s <= idx; s++)
            {
                var p = new Point(plot.Left + plot.Width * s / (Samples - 1), Y(_curve[s]));
                if (s == 0) ctx.BeginFigure(p, false, false); else ctx.LineTo(p, true, false);
            }
        }
        curve.Freeze();
        dc.DrawGeometry(null, Pn(Color.FromRgb(34, 211, 238), 2), curve);
        var cur = new Point(plot.Left + plot.Width * idx / (Samples - 1), Y(_curve[idx]));
        dc.DrawEllipse(S(Colors.White), null, cur, 4, 4);

        var lab = T("Stjärnans ljus som vi mäter (ljuskurva)", 11.5, axis, true);
        dc.DrawText(lab, new Point(plot.Left, plot.Bottom + 6));
        var depthText = T($"Djup {(_depth * 100).ToString(_depth < 0.001 ? "0.0000" : "0.000", CultureInfo.GetCultureInfo("sv-SE"))} % ({(_depth * 1e6).ToString("N0", CultureInfo.GetCultureInfo("sv-SE"))} ppm)",
            12.5, Colors.White, true);
        dc.DrawText(depthText, new Point(plot.Right - depthText.Width, plot.Bottom + 6));
    }
}
