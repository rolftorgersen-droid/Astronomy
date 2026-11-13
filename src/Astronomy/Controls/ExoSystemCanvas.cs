using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>
/// Ett planetsystem sett ovanifrån: stjärnan, planeternas banor (animerade), den beboeliga zonen
/// och solsystemets banor som jämförelse.
/// </summary>
public sealed class ExoSystemCanvas : FrameworkElement
{
    private List<Exoplanet> _planets = [];
    private Exoplanet? _selected;
    private DateTime _start = DateTime.UtcNow;
    private bool _animating;

    public ExoSystemCanvas()
    {
        ClipToBounds = true;
        IsVisibleChanged += (_, _) => UpdateAnimation();
    }

    public void Show(Exoplanet selected)
    {
        _selected = selected;
        _planets = ExoplanetCatalog.SystemOf(selected).ToList();
        _start = DateTime.UtcNow;
        UpdateAnimation();
        InvalidateVisual();
    }

    private void UpdateAnimation()
    {
        bool want = IsVisible && _planets.Any(p => !double.IsNaN(p.PeriodDays) && !double.IsNaN(p.A));
        if (want && !_animating) { CompositionTarget.Rendering += OnFrame; _animating = true; }
        else if (!want && _animating) { CompositionTarget.Rendering -= OnFrame; _animating = false; }
    }

    private void OnFrame(object? sender, EventArgs e) => InvalidateVisual();

    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Clamp(a * 255, 0, 255), c.R, c.G, c.B);
    private static SolidColorBrush S(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    private static Pen P(Color c, double w, bool dash = false)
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
        if (_selected is null || bounds.Width < 80) return;

        var c = new Point(bounds.Width / 2, bounds.Height / 2 + 6);
        var withOrbit = _planets.Where(p => !double.IsNaN(p.A)).ToList();
        var (hzIn, hzOut) = _selected.HabitableZone;

        if (withOrbit.Count == 0)
        {
            var ft = T("Banans storlek är okänd för den här planeten.", 13, Color.FromRgb(160, 170, 200));
            dc.DrawText(ft, new Point(c.X - ft.Width / 2, c.Y - ft.Height / 2));
            return;
        }

        // Skala: linjär om banorna är jämförbara, annars kvadratrot (så att de inre syns).
        double maxA = withOrbit.Max(p => p.A * (1 + (double.IsNaN(p.Ecc) ? 0 : p.Ecc)));
        if (!double.IsNaN(hzOut) && hzOut < maxA * 3) maxA = Math.Max(maxA, hzOut);
        double minA = withOrbit.Min(p => p.A);
        bool sqrt = maxA / minA > 25;
        double radius = Math.Min(bounds.Width, bounds.Height) / 2 - 26;
        double R(double au) => sqrt ? radius * Math.Sqrt(au / maxA) : radius * au / maxA;

        // Beboelig zon
        if (!double.IsNaN(hzIn))
        {
            var ring = new CombinedGeometry(GeometryCombineMode.Exclude,
                new EllipseGeometry(c, R(hzOut), R(hzOut)), new EllipseGeometry(c, R(hzIn), R(hzIn)));
            ring.Freeze();
            dc.DrawGeometry(S(A(Color.FromRgb(60, 200, 120), 0.16)), null, ring);
            var hzText = T("Beboelig zon", 11, A(Color.FromRgb(110, 220, 150), 0.9), true);
            dc.DrawText(hzText, new Point(c.X - hzText.Width / 2, c.Y - R((hzIn + hzOut) / 2) - hzText.Height / 2));
        }

        // Solsystemets banor som jämförelse
        foreach (var (name, au) in new[] { ("Merkurius", 0.387), ("Jorden", 1.0), ("Jupiter", 5.2), ("Neptunus", 30.1) })
        {
            if (au > maxA * 1.15 || R(au) < 8) continue;
            dc.DrawEllipse(null, P(A(Color.FromRgb(255, 225, 120), 0.35), 1, dash: true), c, R(au), R(au));
            var ft = T($"{name}s bana", 10.5, A(Color.FromRgb(255, 225, 120), 0.7));
            dc.DrawText(ft, new Point(c.X + R(au) * 0.707 + 3, c.Y + R(au) * 0.707));
        }

        // Stjärnan
        var starCol = StarPhysics.ColorFromTemperature(double.IsNaN(_selected.StarTeff) ? 5772 : _selected.StarTeff);
        var glow = new RadialGradientBrush(A(starCol, 0.8), A(starCol, 0));
        glow.Freeze();
        dc.DrawEllipse(glow, null, c, 22, 22);
        dc.DrawEllipse(S(starCol), null, c, 7, 7);

        // Planeterna: innersta varvet tar ≈ 6 sekunder, de andra i rätt proportion
        double minP = withOrbit.Where(p => !double.IsNaN(p.PeriodDays)).Select(p => p.PeriodDays).DefaultIfEmpty(1).Min();
        double secs = (DateTime.UtcNow - _start).TotalSeconds;
        foreach (var p in withOrbit.OrderBy(x => x.A))
        {
            bool sel = p == _selected;
            var col = ObjectInfoBuilder.PlanetColor(p);
            double e = double.IsNaN(p.Ecc) ? 0 : Math.Min(p.Ecc, 0.95);
            // Banan ritas punkt för punkt ur ellipsens ekvation r = a(1 − e²) / (1 + e·cos θ), med stjärnan i en brännpunkt.
            var orbit = new StreamGeometry();
            using (var ctx = orbit.Open())
            {
                for (int k = 0; k <= 120; k++)
                {
                    double th = 2 * Math.PI * k / 120;
                    double rr = R(p.A * (1 - e * e) / (1 + e * Math.Cos(th)));
                    var pt = new Point(c.X + rr * Math.Cos(th), c.Y - rr * Math.Sin(th));
                    if (k == 0) ctx.BeginFigure(pt, false, true); else ctx.LineTo(pt, true, false);
                }
            }
            orbit.Freeze();
            dc.DrawGeometry(null, P(A(col, sel ? 0.9 : 0.45), sel ? 1.8 : 1.1), orbit);

            double angle = 0;
            if (!double.IsNaN(p.PeriodDays))
            {
                double m = 2 * Math.PI * secs / 6 * (minP / p.PeriodDays);
                double ea = OrbitalElements.SolveKepler(m % (2 * Math.PI), e);
                angle = 2 * Math.Atan2(Math.Sqrt(1 + e) * Math.Sin(ea / 2), Math.Sqrt(1 - e) * Math.Cos(ea / 2));
            }
            double dist = p.A * (1 - e * e) / (1 + e * Math.Cos(angle));
            var pos = new Point(c.X + R(dist) * Math.Cos(angle), c.Y - R(dist) * Math.Sin(angle));
            double pr = double.IsNaN(p.RadiusEarth) ? 4 : Math.Clamp(2.5 + 2.2 * Math.Log(1 + p.RadiusEarth), 3, 10);
            if (sel)
            {
                var pg = new RadialGradientBrush(A(col, 0.6), A(col, 0));
                pg.Freeze();
                dc.DrawEllipse(pg, null, pos, pr * 3, pr * 3);
            }
            dc.DrawEllipse(S(col), sel ? P(Colors.White, 1.4) : null, pos, pr, pr);
            string letter = p.Name.StartsWith(p.Star, StringComparison.Ordinal) ? p.Name[p.Star.Length..].Trim() : p.Name;
            dc.DrawText(T(letter, sel ? 13 : 11, sel ? Colors.White : A(col, 0.9), sel), new Point(pos.X + pr + 3, pos.Y - 8));
        }

        var note = T(sqrt ? "Avstånden visas i kvadratrotsskala så att de inre banorna syns" : "Avstånden är skalenliga – storleken på planeterna är det inte",
            10.5, A(Color.FromRgb(200, 210, 235), 0.55));
        dc.DrawText(note, new Point(10, bounds.Height - note.Height - 6));
        var title = T($"Systemet {_selected.Star} – {_planets.Count} {(_planets.Count == 1 ? "känd planet" : "kända planeter")}", 13, Color.FromRgb(232, 236, 248), true);
        dc.DrawText(title, new Point(12, 10));
    }
}
