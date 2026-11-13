using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Astronomy.Controls;

/// <summary>
/// Radialhastighetsmetoden: planeten och stjärnan kretsar kring den gemensamma tyngdpunkten.
/// När stjärnan rör sig mot oss blåförskjuts spektrallinjerna, när den rör sig bort rödförskjuts de.
/// </summary>
public sealed class RvCanvas : FrameworkElement
{
    private double _k = 12.5;           // m/s
    private readonly DateTime _start = DateTime.UtcNow;
    private bool _animating;

    public RvCanvas()
    {
        ClipToBounds = true;
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && !_animating) { CompositionTarget.Rendering += OnFrame; _animating = true; }
            else if (!IsVisible && _animating) { CompositionTarget.Rendering -= OnFrame; _animating = false; }
        };
    }

    private void OnFrame(object? sender, EventArgs e) => InvalidateVisual();

    /// <summary>Stjärnans hastighetsamplitud K i m/s.</summary>
    public double K { get => _k; set { _k = value; InvalidateVisual(); } }

    // Absorptionslinjer i synligt ljus (nm): H-beta, Mg b, Na D, H-alfa.
    private static readonly (double Nm, string Name)[] Lines = [(486.1, "Hβ"), (517.3, "Mg"), (589.3, "Na"), (656.3, "Hα")];

    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Clamp(a * 255, 0, 255), c.R, c.G, c.B);
    private static SolidColorBrush S(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    private static Pen Pn(Color c, double w) { var p = new Pen(S(c), w); p.Freeze(); return p; }
    private FormattedText T(string s, double size, Color c, bool bold = false) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
            size, S(c), VisualTreeHelper.GetDpi(this).PixelsPerDip);

    /// <summary>Ungefärlig färg för en våglängd i synligt ljus.</summary>
    private static Color Wavelength(double nm)
    {
        double r = 0, g = 0, b = 0;
        if (nm < 440) { r = -(nm - 440) / 60; b = 1; }
        else if (nm < 490) { g = (nm - 440) / 50; b = 1; }
        else if (nm < 510) { g = 1; b = -(nm - 510) / 20; }
        else if (nm < 580) { r = (nm - 510) / 70; g = 1; }
        else if (nm < 645) { r = 1; g = -(nm - 645) / 65; }
        else { r = 1; }
        double f = nm < 420 ? 0.3 + 0.7 * (nm - 380) / 40 : nm > 680 ? 0.3 + 0.7 * (700 - nm) / 20 : 1;
        return Color.FromRgb((byte)(255 * Math.Clamp(r * f, 0, 1)), (byte)(255 * Math.Clamp(g * f, 0, 1)), (byte)(255 * Math.Clamp(b * f, 0, 1)));
    }

    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(S(Color.FromRgb(4, 6, 14)), null, bounds);
        if (bounds.Width < 200 || bounds.Height < 260) return;
        var sv = CultureInfo.GetCultureInfo("sv-SE");
        var axis = Color.FromRgb(142, 153, 184);

        double phase = 2 * Math.PI * ((DateTime.UtcNow - _start).TotalSeconds % 7) / 7;
        double rv = _k * Math.Sin(phase); // positiv = bort från oss

        // --- Banorna ovanifrån; vi tittar från nederkanten
        double topH = bounds.Height * 0.42;
        var bc = new Point(bounds.Width / 2, topH / 2 + 4);
        double ro = Math.Min(topH * 0.38, bounds.Width * 0.22);
        double rsOrbit = 14;
        dc.DrawEllipse(null, Pn(A(Color.FromRgb(120, 150, 210), 0.4), 1), bc, ro, ro);
        dc.DrawEllipse(null, Pn(A(Color.FromRgb(255, 225, 120), 0.4), 1), bc, rsOrbit, rsOrbit);
        var planet = new Point(bc.X + ro * Math.Sin(phase), bc.Y - ro * Math.Cos(phase));
        var star = new Point(bc.X - rsOrbit * Math.Sin(phase), bc.Y + rsOrbit * Math.Cos(phase));
        var glow = new RadialGradientBrush(A(Color.FromRgb(255, 230, 160), 0.7), A(Color.FromRgb(255, 200, 100), 0));
        glow.Freeze();
        dc.DrawEllipse(glow, null, star, 34, 34);
        dc.DrawEllipse(S(Color.FromRgb(255, 236, 170)), null, star, 12, 12);
        dc.DrawEllipse(S(Color.FromRgb(110, 160, 255)), null, planet, 6, 6);
        dc.DrawLine(Pn(Colors.White, 1), new Point(bc.X - 4, bc.Y), new Point(bc.X + 4, bc.Y));
        dc.DrawLine(Pn(Colors.White, 1), new Point(bc.X, bc.Y - 4), new Point(bc.X, bc.Y + 4));
        var tp = T("tyngdpunkt", 10, A(Colors.White, 0.6));
        dc.DrawText(tp, new Point(bc.X + 6, bc.Y + 2));

        // Pil som visar stjärnans rörelse mot eller från oss
        bool toward = rv < 0;
        var arrowCol = toward ? Color.FromRgb(90, 150, 255) : Color.FromRgb(255, 100, 90);
        double len = 26 * Math.Abs(Math.Sin(phase));
        if (len > 3)
        {
            var a0 = new Point(star.X + 22, star.Y);
            var a1 = new Point(star.X + 22, star.Y + (toward ? len : -len));
            dc.DrawLine(Pn(arrowCol, 2.5), a0, a1);
            dc.DrawLine(Pn(arrowCol, 2.5), a1, new Point(a1.X - 5, a1.Y + (toward ? -6 : 6)));
            dc.DrawLine(Pn(arrowCol, 2.5), a1, new Point(a1.X + 5, a1.Y + (toward ? -6 : 6)));
        }
        var status = T(Math.Abs(rv) < _k * 0.15 ? "Stjärnan rör sig tvärs synlinjen – ingen förskjutning"
            : toward ? "Stjärnan närmar sig oss → blåförskjutning" : "Stjärnan rör sig bort → rödförskjutning", 12.5, arrowCol, true);
        dc.DrawText(status, new Point(bounds.Width / 2 - status.Width / 2, topH - 10));
        var eye = T("▼  Hit, mot jorden", 11, axis);
        dc.DrawText(eye, new Point(bounds.Width - eye.Width - 12, topH - 10));

        // --- Spektrum med absorptionslinjer
        var spec = new Rect(40, topH + 22, bounds.Width - 80, 46);
        var rainbow = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        for (int i = 0; i <= 16; i++)
        {
            double nm = 450 + 230.0 * i / 16;
            rainbow.GradientStops.Add(new GradientStop(Wavelength(nm), i / 16.0));
        }
        rainbow.Freeze();
        dc.DrawRectangle(rainbow, null, spec);
        // Förskjutningen förstoras så att den syns: K motsvarar 3 nm i bilden.
        double shiftNm = 3.0 * rv / Math.Max(_k, 1e-9);
        foreach (var (nm, name) in Lines)
        {
            double x = spec.Left + (nm + shiftNm - 450) / 230 * spec.Width;
            double x0 = spec.Left + (nm - 450) / 230 * spec.Width;
            dc.DrawLine(Pn(A(Colors.White, 0.4), 1), new Point(x0, spec.Bottom), new Point(x0, spec.Bottom + 6));
            dc.DrawRectangle(S(Color.FromRgb(10, 10, 14)), null, new Rect(x - 1.5, spec.Top, 3, spec.Height));
            var ft = T(name, 10.5, axis);
            dc.DrawText(ft, new Point(x0 - ft.Width / 2, spec.Bottom + 7));
        }
        double realPm = 656.3e3 * (_k / 299_792_458.0); // Hα, i pikometer
        var note = T($"Förskjutningen är kraftigt förstorad. Verklig förskjutning av Hα: Δλ = λ·v/c = {realPm.ToString(realPm < 0.1 ? "0.0000" : "0.000", sv)} pm (pikometer)",
            11, A(Color.FromRgb(200, 210, 235), 0.75));
        dc.DrawText(note, new Point(spec.Left, spec.Bottom + 24));

        // --- Hastighetskurvan
        var plot = new Rect(70, spec.Bottom + 50, bounds.Width - 90, bounds.Height - spec.Bottom - 80);
        dc.DrawRectangle(S(Color.FromRgb(7, 10, 22)), Pn(Color.FromRgb(38, 48, 79), 1), plot);
        double Y(double v) => plot.Top + plot.Height / 2 - v / (_k * 1.2) * plot.Height / 2;
        foreach (double v in new[] { _k, 0, -_k })
        {
            double y = Y(v);
            dc.DrawLine(Pn(A(Color.FromRgb(60, 80, 130), 0.4), 1), new Point(plot.Left, y), new Point(plot.Right, y));
            var ft = T($"{(v > 0 ? "+" : v < 0 ? "−" : "")}{Fmt(Math.Abs(v), sv)} m/s", 10.5, axis);
            dc.DrawText(ft, new Point(plot.Left - ft.Width - 6, y - ft.Height / 2));
        }
        var curve = new StreamGeometry();
        double frac = phase / (2 * Math.PI);
        using (var ctx = curve.Open())
        {
            for (int i = 0; i <= 200; i++)
            {
                double f = i / 200.0;
                var p = new Point(plot.Left + f * plot.Width, Y(_k * Math.Sin(2 * Math.PI * f)));
                if (i == 0) ctx.BeginFigure(p, false, false); else ctx.LineTo(p, true, false);
            }
        }
        curve.Freeze();
        dc.DrawGeometry(null, Pn(A(Color.FromRgb(34, 211, 238), 0.9), 2), curve);
        dc.DrawEllipse(S(Colors.White), null, new Point(plot.Left + frac * plot.Width, Y(rv)), 4.5, 4.5);
        var lab = T("Stjärnans hastighet längs synlinjen under ett varv (positivt = bort från oss)", 11.5, axis, true);
        dc.DrawText(lab, new Point(plot.Left, plot.Bottom + 6));
    }

    private static string Fmt(double v, CultureInfo sv) => v switch
    {
        >= 100 => v.ToString("N0", sv),
        >= 1 => v.ToString("0.0", sv),
        >= 0.01 => v.ToString("0.00", sv),
        _ => v.ToString("0.0000", sv),
    };
}
