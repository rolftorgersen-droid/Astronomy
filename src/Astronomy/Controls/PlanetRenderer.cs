using System.Windows;
using System.Windows.Media;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>
/// Ritar planeter och månen på nära håll: ytan (band, stormar, hav, kratrar, polarisar), rätt lutning efter
/// planetens nordpol, tillplattning, fas med skarp terminator, randmörkning, atmosfär och Saturnus ringar
/// med planetens skugga. Används av Flyg dit och Solsystemet 3D.
/// </summary>
public static class PlanetRenderer
{
    /// <summary>Projektion från världskoordinater till skärm: punkt och djup (avstånd framåt), eller null bakom kameran.</summary>
    public delegate bool Projector(Vec3 world, out Point p, out double depth);

    private static readonly Dictionary<string, Drawing> Art = [];

    /// <summary>Nordpolens riktning (IAU), ekvatoriell J2000: rektascension och deklination i grader.</summary>
    public static Vec3 PoleEquatorial(string id) => id switch
    {
        "mercury" => Vec3.FromSpherical(281.01, 61.45),
        "venus" => Vec3.FromSpherical(272.76, 67.16),
        "mars" => Vec3.FromSpherical(317.68, 52.89),
        "jupiter" => Vec3.FromSpherical(268.06, 64.50),
        "saturn" => Vec3.FromSpherical(40.59, 83.54),
        "uranus" => Vec3.FromSpherical(257.31, -15.18),
        "neptune" => Vec3.FromSpherical(299.36, 43.46),
        "moon" => Vec3.FromSpherical(270.0, 66.54),
        _ => new Vec3(0, 0, 1),
    };

    private static double Flattening(string id) => id switch
    {
        "jupiter" => 0.0649, "saturn" => 0.098, "uranus" => 0.0229, "neptune" => 0.0171, _ => 0,
    };

    /// <summary>
    /// Ritar kroppen. <paramref name="center"/> och <paramref name="radius"/> i världsmått, <paramref name="pole"/>,
    /// <paramref name="toSun"/> och <paramref name="toCam"/> som enhetsvektorer i samma system.
    /// </summary>
    public static void Draw(DrawingContext dc, BodyInfo b, Point p, double pr, Vec3 center, double radius,
        Vec3 pole, Vec3 toSun, Vec3 toCam, Projector project, Vec3 camRight, Vec3 camUp)
    {
        if (pr < 2.5)
        {
            dc.DrawEllipse(Frozen(b.Color), null, p, Math.Max(0.8, pr), Math.Max(0.8, pr));
            return;
        }

        // --- Polens riktning på skärmen och hur mycket vi ser planeten från sidan
        double poleAngle = -90;
        if (project(center + pole * radius, out var pp, out _) && (pp - p).Length > 1e-3)
            poleAngle = Math.Atan2(pp.Y - p.Y, pp.X - p.X) * AstroMath.Rad;
        double side = Math.Clamp(pole.Cross(toCam).Length, 0, 1);            // 1 = ekvatorn mot oss, 0 = polen mot oss
        double polar = 1 - Flattening(b.Id) * side;                          // tillplattning längs polaxeln
        double rotate = poleAngle + 90;                                        // bildens norr (−y) mot polen

        // --- Ringarna bakom planeten
        bool ringed = b.Id is "saturn" or "uranus";
        if (ringed) DrawRings(dc, b.Id, center, radius, pole, toSun, project, back: true, p);

        // --- Riktig ytkarta på ett klot, när den finns och planeten är tillräckligt stor
        if (pr >= 4 && SphereTextures.DrawPlanet(dc, b.Id, p, pr, camRight, camUp, toCam, pole, toSun, ringShadow: b.Id == "saturn"))
        {
            if (b.Id == "earth" && pr > 6) EarthGlow(dc, p, pr);
            if (ringed) DrawRings(dc, b.Id, center, radius, pole, toSun, project, back: false, p);
            return;
        }

        // --- Skivan: yta, randmörkning, natt
        var disk = new EllipseGeometry(new Point(0, 0), pr, pr * polar);
        var place = new TransformGroup();
        place.Children.Add(new RotateTransform(rotate));
        place.Children.Add(new TranslateTransform(p.X, p.Y));
        disk.Transform = place;
        disk.Freeze();

        dc.PushClip(disk);
        var m = Matrix.Identity;
        m.Scale(pr, pr * polar * Math.Max(0.35, side));                       // banden trycks ihop när polen lutar mot oss
        m.Rotate(rotate);
        m.Translate(p.X, p.Y);
        dc.PushTransform(new MatrixTransform(m));
        dc.DrawDrawing(GetArt(b));
        dc.Pop();

        // Randmörkning: kanten är mörkare (för gasjättar med atmosfär tydligt, för månen svagt).
        var limb = new RadialGradientBrush();
        limb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.55));
        limb.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(b.Id is "moon" or "mercury" ? 40 : 110), 0, 0, 0), 1));
        limb.Freeze();
        dc.DrawGeometry(limb, null, disk);

        // Natten: fasvinkeln Sol–planet–betraktare avgör terminatorns form.
        double phase = Math.Acos(Math.Clamp(toSun.Dot(toCam), -1, 1)) * AstroMath.Rad;
        double sunAngle = 0;
        if (project(center + toSun * radius * 3, out var sp, out _) && (sp - p).Length > 1e-3)
            sunAngle = Math.Atan2(sp.Y - p.Y, sp.X - p.X) * AstroMath.Rad;
        var lit = LitGeometry(pr, phase, sunAngle, p);
        var night = Geometry.Combine(disk, lit, GeometryCombineMode.Exclude, null);
        night.Freeze();
        dc.DrawGeometry(Frozen(Color.FromArgb(238, 2, 2, 6)), null, night);
        // Mjuk övergång vid terminatorn: en smal skuggzon på dagsidan.
        if (phase > 3 && phase < 177)
        {
            var soft = new Pen(Frozen(Color.FromArgb(70, 0, 0, 0)), Math.Max(1, pr * 0.08));
            soft.Freeze();
            dc.DrawGeometry(null, soft, night);
        }
        dc.Pop();

        // --- Atmosfär som ett tunt sken runt kanten
        var atm = b.Id switch
        {
            "venus" => Color.FromRgb(255, 240, 200), "mars" => Color.FromRgb(255, 170, 130),
            "uranus" => Color.FromRgb(170, 235, 245), "neptune" => Color.FromRgb(110, 150, 255),
            "jupiter" or "saturn" => Color.FromRgb(255, 235, 200), _ => Colors.Transparent,
        };
        if (atm.A > 0 && pr > 6)
        {
            var halo = new RadialGradientBrush { RadiusX = 0.5, RadiusY = 0.5 };
            halo.GradientStops.Add(new GradientStop(Color.FromArgb(0, atm.R, atm.G, atm.B), 0.9));
            halo.GradientStops.Add(new GradientStop(Color.FromArgb(70, atm.R, atm.G, atm.B), 0.93));
            halo.GradientStops.Add(new GradientStop(Color.FromArgb(0, atm.R, atm.G, atm.B), 1));
            halo.Freeze();
            var hg = new EllipseGeometry(new Point(0, 0), pr * 1.08, pr * polar * 1.08) { Transform = place };
            hg.Freeze();
            dc.DrawGeometry(halo, null, hg);
        }

        // --- Ringarna framför planeten
        if (ringed) DrawRings(dc, b.Id, center, radius, pole, toSun, project, back: false, p);
    }

    /// <summary>Jordens tunna blå atmosfär som ett sken precis utanför kanten.</summary>
    public static void EarthGlow(DrawingContext dc, Point p, double pr)
    {
        var halo = new RadialGradientBrush { RadiusX = 0.5, RadiusY = 0.5 };
        halo.GradientStops.Add(new GradientStop(Color.FromArgb(0, 120, 180, 255), 0.90));
        halo.GradientStops.Add(new GradientStop(Color.FromArgb(110, 120, 180, 255), 0.925));
        halo.GradientStops.Add(new GradientStop(Color.FromArgb(0, 120, 180, 255), 1));
        halo.Freeze();
        dc.DrawEllipse(halo, null, p, pr * 1.08, pr * 1.08);
    }

    /// <summary>
    /// Planetens största månar i sina banor runt planetens ekvator, med namn. Avstånd och storlek stämmer i förhållande
    /// till planeten (<paramref name="worldPerKm"/>); var i banan varje måne befinner sig är ungefärligt.
    /// </summary>
    public static void DrawMoons(DrawingContext dc, BodyInfo planet, Vec3 center, double worldPerKm, Vec3 pole, Vec3 sunPos,
        Projector project, Vec3 camPos, Vec3 camRight, Vec3 camUp, double focal, Point pc, double ppr, bool behind,
        double opacity, bool labels, Size view, double pixelsPerDip, double jdTt, Vec3 earthPos)
    {
        var list = Moons.Of(planet.Id);
        // Jupiters fyra stora månar på sina verkliga platser; övriga månar ungefärligt utifrån omloppstiden.
        var galilean = planet.Id == "jupiter" ? Moons.Galilean(jdTt, earthPos - center, pole) : null;
        if (list.Count == 0 || opacity <= 0) return;
        var e1 = pole.Cross(Math.Abs(pole.Z) < 0.9 ? new Vec3(0, 0, 1) : new Vec3(1, 0, 0)).Normalized();
        var e2 = pole.Cross(e1);
        double days = (DateTime.UtcNow - new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc)).TotalDays;
        if (!project(center, out _, out double centerDepth)) return;
        foreach (var m in list)
        {
            double offset = (m.Name.GetHashCode(StringComparison.Ordinal) & 0xFFFF) / 65536.0 * 2 * Math.PI;
            double th = 2 * Math.PI * days / m.PeriodDays + offset;
            var pos = center + (e1 * Math.Cos(th) + e2 * Math.Sin(th)) * (m.DistanceKm * worldPerKm);
            int gi = galilean is null ? -1 : Array.IndexOf(Moons.GalileanNames, m.Name);
            if (gi >= 0) pos = center + galilean![gi] * worldPerKm;
            if (!project(pos, out var sp, out double depth)) continue;
            if ((depth > centerDepth) != behind) continue;
            if (sp.X < -40 || sp.Y < -40 || sp.X > view.Width + 40 || sp.Y > view.Height + 40) continue;
            if (behind && (sp - pc).Length < ppr) continue; // skymd av planeten
            double d = Math.Max(1e-30, (pos - camPos).Length);
            double mr = Math.Max(1.8, focal * m.RadiusKm * worldPerKm / d);
            var toSun = (sunPos - pos).Normalized();
            double sx = toSun.Dot(camRight), sy = -toSun.Dot(camUp), len = Math.Sqrt(sx * sx + sy * sy);
            var lit = new RadialGradientBrush
            {
                GradientOrigin = len > 1e-6 ? new Point(0.5 + 0.35 * sx / len, 0.5 + 0.35 * sy / len) : new Point(0.5, 0.5),
                RadiusX = 0.8, RadiusY = 0.8,
            };
            byte a = (byte)Math.Clamp(opacity * 255, 0, 255);
            Color Mix(Color x, Color y, double t) => Color.FromArgb(a, (byte)(x.R + (y.R - x.R) * t), (byte)(x.G + (y.G - x.G) * t), (byte)(x.B + (y.B - x.B) * t));
            lit.GradientStops.Add(new GradientStop(Mix(m.Color, Colors.White, 0.2), 0));
            lit.GradientStops.Add(new GradientStop(Mix(m.Color, m.Color, 0), 0.5));
            lit.GradientStops.Add(new GradientStop(Mix(m.Color, Colors.Black, 0.85), 1));
            lit.Freeze();
            dc.DrawEllipse(lit, null, sp, mr, mr);
            if (labels && (sp - pc).Length > ppr + 4)
            {
                var ft = new FormattedText(m.Name, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"), 12, Frozen(Color.FromArgb(a, 210, 220, 240)), pixelsPerDip);
                dc.DrawText(ft, new Point(sp.X + mr + 4, sp.Y - ft.Height / 2));
            }
        }
    }

    /// <summary>Den belysta delen av en cirkelskiva: halvcirkeln mot solen plus eller minus en halv ellips.</summary>
    private static Geometry LitGeometry(double r, double phase, double sunAngle, Point p)
    {
        double rx = r * Math.Abs(Math.Cos(phase * AstroMath.Deg));
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(new Point(0, -r * 1.2), true, true);
            ctx.ArcTo(new Point(0, r * 1.2), new Size(r * 1.2, r * 1.2), 0, false, SweepDirection.Clockwise, false, false);
            ctx.ArcTo(new Point(0, -r * 1.2), new Size(Math.Max(0.01, rx * 1.2), r * 1.2), 0, false,
                phase < 90 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, false, false);
        }
        var tg = new TransformGroup();
        tg.Children.Add(new RotateTransform(sunAngle));
        tg.Children.Add(new TranslateTransform(p.X, p.Y));
        g.Transform = tg;
        g.Freeze();
        return g;
    }

    // ---------------------------------------------------------------- Ringar

    private static readonly (double Inner, double Outer, Color C, double A)[] SaturnRings =
    [
        (1.24, 1.53, Color.FromRgb(170, 155, 130), 0.28),  // C-ringen, svag
        (1.53, 1.95, Color.FromRgb(232, 214, 172), 0.85),  // B-ringen, ljusast
        (1.95, 2.03, Color.FromRgb(120, 110, 95), 0.10),   // Cassinis delning
        (2.03, 2.27, Color.FromRgb(215, 200, 165), 0.62),  // A-ringen
    ];

    private static (double Inner, double Outer, Color C, double A)[]? _saturnFromMap;

    /// <summary>Saturnus ringar uppdelade i smala band med tätheten från ringkartan (faller tillbaka på fyra band).</summary>
    private static (double Inner, double Outer, Color C, double A)[] SaturnRingBands()
    {
        if (_saturnFromMap is not null) return _saturnFromMap;
        if (!SphereTextures.Has("saturn_ring")) return SaturnRings;
        const int n = 48;
        var list = new List<(double, double, Color, double)>();
        for (int i = 0; i < n; i++)
        {
            double f0 = (double)i / n, f1 = (double)(i + 1) / n;
            double a = SphereTextures.RingAlpha((f0 + f1) / 2);
            if (a < 0.03) continue;
            var c = Color.FromRgb((byte)(200 + 32 * a), (byte)(180 + 34 * a), (byte)(140 + 32 * a));
            list.Add((1.24 + 1.03 * f0, 1.24 + 1.03 * f1, c, Math.Min(0.92, a * 0.95)));
        }
        return _saturnFromMap = [.. list];
    }

    private static readonly (double Inner, double Outer, Color C, double A)[] UranusRings =
    [
        (1.64, 1.66, Color.FromRgb(200, 205, 210), 0.25),
        (1.95, 2.0, Color.FromRgb(210, 215, 220), 0.35),   // ε-ringen
    ];

    private static void DrawRings(DrawingContext dc, string id, Vec3 c, double radius, Vec3 pole, Vec3 toSun,
        Projector project, bool back, Point p)
    {
        var a = pole.Cross(Math.Abs(pole.Z) < 0.9 ? new Vec3(0, 0, 1) : new Vec3(1, 0, 0)).Normalized();
        var bb = pole.Cross(a).Normalized();
        if (!project(c, out _, out double centerDepth)) return;
        var rings = id == "saturn" ? SaturnRingBands() : UranusRings;
        const int n = 360;
        var area = new GeometryGroup { FillRule = FillRule.Nonzero };
        foreach (var (inner, outer, col, alpha) in rings)
        {
            var g = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (var ctx = g.Open())
            {
                for (int i = 0; i < n; i++)
                {
                    double t0 = 2 * Math.PI * i / n, t1 = 2 * Math.PI * (i + 1) / n;
                    var d0 = a * Math.Cos(t0) + bb * Math.Sin(t0);
                    var d1 = a * Math.Cos(t1) + bb * Math.Sin(t1);
                    var mid = c + (d0 + d1).Normalized() * (radius * (inner + outer) / 2);
                    if (!project(mid, out _, out double depth)) continue;
                    if ((depth > centerDepth) != back) continue;
                    if (!project(c + d0 * radius * inner, out var p0, out _) || !project(c + d0 * radius * outer, out var p1, out _) ||
                        !project(c + d1 * radius * outer, out var p2, out _) || !project(c + d1 * radius * inner, out var p3, out _)) continue;
                    ctx.BeginFigure(p0, true, true);
                    ctx.LineTo(p1, false, false);
                    ctx.LineTo(p2, false, false);
                    ctx.LineTo(p3, false, false);
                }
            }
            g.Freeze();
            area.Children.Add(g);
            dc.DrawGeometry(Frozen(Color.FromArgb((byte)(alpha * 255), col.R, col.G, col.B)), null, g);
        }

        // Planetens skugga på ringarna: där solljuset skulle ha gått genom planeten. Skuggcylindern skär ringplanet
        // i en ellips; halvan bort från solen är skuggan. Den ritas som en exakt form, klippt till ringarna.
        double den = toSun.Dot(pole);
        if (Math.Abs(den) < 1e-5) return;
        var e1 = toSun.Cross(pole);
        e1 = e1.Length < 1e-9 ? a : e1.Normalized();
        var e2 = toSun.Cross(e1).Normalized();
        const int m = 120;
        var qs = new (Vec3 Q, double T)[m];
        for (int i = 0; i < m; i++)
        {
            double phi = 2 * Math.PI * i / m;
            var p0 = c + (e1 * Math.Cos(phi) + e2 * Math.Sin(phi)) * radius;
            double t = (p0 - c).Dot(pole) / den;
            qs[i] = (p0 - toSun * t, t);
        }
        int start = Array.FindIndex(qs, x => x.T >= 0);
        if (start < 0) return;
        while (qs[(start - 1 + m) % m].T >= 0 && start != (start - 1 + m) % m) { start = (start - 1 + m) % m; if (start == 0) break; }
        var shadow = new StreamGeometry();
        using (var sc = shadow.Open())
        {
            bool begun = false;
            for (int k = 0; k < m; k++)
            {
                var (q, t) = qs[(start + k) % m];
                if (t < 0) break;
                if (!project(q, out var sp, out _)) continue;
                if (!begun) { sc.BeginFigure(sp, true, true); begun = true; } else sc.LineTo(sp, false, false);
            }
        }
        shadow.Freeze();
        area.Freeze();
        dc.PushClip(area);
        dc.DrawGeometry(Frozen(Color.FromArgb(225, 4, 4, 6)), null, shadow);
        dc.Pop();
    }

    // ---------------------------------------------------------------- Ytorna (enhetsskiva, norr uppåt)

    private static Drawing GetArt(BodyInfo b)
    {
        if (Art.TryGetValue(b.Id, out var d)) return d;
        d = BuildArt(b);
        Art[b.Id] = d;
        return d;
    }

    private static Drawing BuildArt(BodyInfo b)
    {
        var g = new DrawingGroup();
        var rnd = new Random(b.Id.GetHashCode(StringComparison.Ordinal) & 0x7fffffff);
        void Fill(Color c, double y0, double y1, double alpha = 1)
            => g.Children.Add(new GeometryDrawing(Frozen(Color.FromArgb((byte)(alpha * 255), c.R, c.G, c.B)), null, new RectangleGeometry(new Rect(-1.2, y0, 2.4, y1 - y0))));
        void Band(Color c, double y, double h, double alpha)
        {
            // Mjuka kanter: bandet tonar ut uppåt och nedåt.
            var br = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            br.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 0));
            br.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(alpha * 255), c.R, c.G, c.B), 0.3));
            br.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(alpha * 255), c.R, c.G, c.B), 0.7));
            br.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1));
            br.Freeze();
            g.Children.Add(new GeometryDrawing(br, null, new RectangleGeometry(new Rect(-1.2, y - h / 2, 2.4, h))));
        }
        void Blob(Color c, double x, double y, double rx, double ry, double alpha)
        {
            var br = new RadialGradientBrush(Color.FromArgb((byte)(alpha * 255), c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B));
            br.Freeze();
            g.Children.Add(new GeometryDrawing(br, null, new EllipseGeometry(new Point(x, y), rx, ry)));
        }
        void Solid(Color c, double x, double y, double rx, double ry, double alpha, Pen? pen = null) =>
            g.Children.Add(new GeometryDrawing(Frozen(Color.FromArgb((byte)(alpha * 255), c.R, c.G, c.B)), pen, new EllipseGeometry(new Point(x, y), rx, ry)));
        void Craters(int n, double maxR, Color dark, Color rim)
        {
            var pen = new Pen(Frozen(Color.FromArgb(70, rim.R, rim.G, rim.B)), 0.008);
            pen.Freeze();
            for (int i = 0; i < n; i++)
            {
                double t = rnd.NextDouble() * 2 * Math.PI, rr = Math.Sqrt(rnd.NextDouble());
                double r = maxR * Math.Pow(rnd.NextDouble(), 2.2) + 0.008;
                Solid(dark, rr * Math.Cos(t), rr * Math.Sin(t), r, r, 0.22, pen);
            }
        }

        switch (b.Id)
        {
            case "jupiter":
            {
                Fill(Color.FromRgb(226, 210, 182), -1.2, 1.2);                     // ljusa zoner
                Band(Color.FromRgb(150, 140, 135), -0.92, 0.35, 0.8);              // polområden
                Band(Color.FromRgb(150, 140, 135), 0.92, 0.35, 0.8);
                Band(Color.FromRgb(176, 132, 98), -0.56, 0.1, 0.55);               // norra tempererade bältet
                Band(Color.FromRgb(160, 105, 72), -0.22, 0.2, 0.9);                // norra ekvatorialbältet
                Band(Color.FromRgb(244, 234, 214), 0, 0.18, 0.7);                  // ekvatorialzonen
                Band(Color.FromRgb(165, 115, 80), 0.23, 0.2, 0.85);                // södra ekvatorialbältet
                Band(Color.FromRgb(180, 140, 105), 0.52, 0.08, 0.5);               // södra tempererade bältet
                Band(Color.FromRgb(195, 165, 135), 0.7, 0.08, 0.4);
                // Virvlar och "festonger" längs bältenas kanter
                for (int i = 0; i < 26; i++)
                {
                    double x = -1 + rnd.NextDouble() * 2, y = (rnd.NextDouble() < 0.5 ? -0.13 : 0.14) + (rnd.NextDouble() - 0.5) * 0.06;
                    Blob(Color.FromRgb(120, 95, 80), x, y, 0.06 + rnd.NextDouble() * 0.05, 0.015, 0.5);
                }
                for (int i = 0; i < 10; i++)
                    Blob(Colors.White, -1 + rnd.NextDouble() * 2, 0.6 + (rnd.NextDouble() - 0.5) * 0.12, 0.05, 0.03, 0.55);
                // Stora röda fläcken – en storm större än jorden som rasat i minst 350 år
                Solid(Color.FromRgb(236, 220, 200), 0.28, 0.37, 0.2, 0.1, 0.9);
                Blob(Color.FromRgb(196, 100, 70), 0.28, 0.37, 0.17, 0.085, 1);
                break;
            }
            case "saturn":
                Fill(Color.FromRgb(224, 200, 148), -1.2, 1.2);
                Band(Color.FromRgb(150, 160, 160), -0.9, 0.4, 0.75);               // blågrå nordpol (hexagonen)
                Band(Color.FromRgb(196, 168, 115), -0.42, 0.16, 0.6);
                Band(Color.FromRgb(200, 172, 118), -0.15, 0.12, 0.5);
                Band(Color.FromRgb(240, 222, 178), 0.02, 0.18, 0.6);
                Band(Color.FromRgb(196, 168, 115), 0.22, 0.12, 0.5);
                Band(Color.FromRgb(185, 160, 115), 0.5, 0.2, 0.55);
                Band(Color.FromRgb(160, 150, 125), 0.88, 0.35, 0.6);
                break;
            case "uranus":
                Fill(Color.FromRgb(168, 222, 230), -1.2, 1.2);
                Band(Color.FromRgb(200, 240, 245), -0.75, 0.6, 0.55);               // ljusare polområde
                Band(Color.FromRgb(150, 205, 218), 0.25, 0.3, 0.3);
                break;
            case "neptune":
                Fill(Color.FromRgb(70, 108, 214), -1.2, 1.2);
                Band(Color.FromRgb(52, 84, 186), -0.35, 0.25, 0.6);
                Band(Color.FromRgb(52, 84, 186), 0.45, 0.25, 0.6);
                Band(Color.FromRgb(110, 145, 235), 0.0, 0.2, 0.4);
                Blob(Color.FromRgb(25, 40, 110), 0.18, 0.32, 0.17, 0.09, 0.85);    // stora mörka fläcken
                for (int i = 0; i < 7; i++)                                         // höga, vita metanmoln
                    Blob(Color.FromRgb(235, 242, 255), -0.8 + rnd.NextDouble() * 1.6, -0.5 + rnd.NextDouble() * 1.1, 0.12, 0.02, 0.7);
                break;
            case "venus":
                Fill(Color.FromRgb(232, 216, 170), -1.2, 1.2);
                // Molntäcket i ultraviolett ljus har Y-formade band – i synligt ljus syns de bara svagt.
                Blob(Color.FromRgb(200, 175, 120), -0.1, -0.3, 0.9, 0.18, 0.35);
                Blob(Color.FromRgb(200, 175, 120), -0.1, 0.3, 0.9, 0.18, 0.35);
                Blob(Color.FromRgb(195, 168, 110), 0.3, 0, 0.6, 0.12, 0.3);
                Blob(Color.FromRgb(250, 240, 210), -0.4, 0, 0.5, 0.25, 0.4);
                break;
            case "mars":
            {
                Fill(Color.FromRgb(188, 92, 56), -1.2, 1.2);
                for (int i = 0; i < 14; i++)
                    Blob(Color.FromRgb(214, 128, 82), -1 + rnd.NextDouble() * 2, -0.8 + rnd.NextDouble() * 1.6, 0.25, 0.18, 0.5);
                var dark = Color.FromRgb(105, 52, 38);
                Blob(dark, 0.25, -0.05, 0.22, 0.32, 0.8);                           // Syrtis Major
                Blob(dark, -0.35, -0.45, 0.35, 0.16, 0.6);                          // Acidalia Planitia
                Blob(dark, -0.1, 0.38, 0.8, 0.14, 0.65);                            // Mare Erythraeum m.fl.
                Blob(dark, 0.55, 0.3, 0.3, 0.12, 0.5);
                var canyon = new Pen(Frozen(Color.FromArgb(150, 90, 40, 30)), 0.025);
                canyon.Freeze();
                g.Children.Add(new GeometryDrawing(null, canyon, new LineGeometry(new Point(-0.75, 0.08), new Point(-0.2, 0.15)))); // Valles Marineris
                Solid(Color.FromRgb(240, 232, 225), 0, -0.93, 0.42, 0.16, 0.95);   // norra polarisen
                Solid(Color.FromRgb(240, 232, 225), 0.05, 0.96, 0.22, 0.07, 0.9);  // södra polarisen
                break;
            }
            case "mercury":
                Fill(Color.FromRgb(150, 144, 138), -1.2, 1.2);
                Blob(Color.FromRgb(120, 116, 112), -0.3, 0.1, 0.5, 0.4, 0.5);
                Craters(140, 0.12, Color.FromRgb(95, 92, 90), Colors.White);
                Blob(Color.FromRgb(225, 220, 210), 0.35, -0.2, 0.06, 0.06, 0.8);    // ljus ung krater
                break;
            case "moon":
            {
                Fill(Color.FromRgb(172, 170, 165), -1.2, 1.2);
                var mare = Color.FromRgb(88, 88, 94);
                // Haven på framsidan, så som vi ser dem från jorden (norr uppåt, öst till höger på skärmen)
                Blob(mare, -0.55, -0.05, 0.36, 0.55, 0.85);                         // Oceanus Procellarum
                Blob(mare, -0.22, -0.45, 0.3, 0.24, 0.9);                           // Mare Imbrium
                Blob(mare, 0.2, -0.38, 0.17, 0.16, 0.9);                            // Mare Serenitatis
                Blob(mare, 0.35, -0.05, 0.22, 0.2, 0.85);                           // Mare Tranquillitatis
                Blob(mare, 0.72, -0.28, 0.12, 0.11, 0.9);                           // Mare Crisium
                Blob(mare, 0.62, 0.15, 0.14, 0.17, 0.8);                            // Mare Fecunditatis
                Blob(mare, 0.38, 0.3, 0.1, 0.1, 0.8);                               // Mare Nectaris
                Blob(mare, -0.15, 0.32, 0.18, 0.15, 0.8);                           // Mare Nubium
                Blob(mare, -0.05, -0.75, 0.5, 0.07, 0.7);                           // Mare Frigoris
                Craters(120, 0.08, Color.FromRgb(120, 118, 115), Colors.White);
                // Tycho: en ung krater med ljusa strålar av utkastat material
                var ray = new Pen(Frozen(Color.FromArgb(55, 240, 240, 235)), 0.012);
                ray.Freeze();
                for (int i = 0; i < 14; i++)
                {
                    double t = rnd.NextDouble() * 2 * Math.PI, len = 0.3 + rnd.NextDouble() * 0.6;
                    g.Children.Add(new GeometryDrawing(null, ray, new LineGeometry(new Point(-0.12, 0.7), new Point(-0.12 + len * Math.Cos(t), 0.7 + len * Math.Sin(t)))));
                }
                Solid(Color.FromRgb(240, 240, 235), -0.12, 0.7, 0.035, 0.035, 0.95);
                Solid(Color.FromRgb(235, 235, 230), -0.38, -0.25, 0.025, 0.025, 0.85); // Copernicus
                break;
            }
            case "pluto":
                // New Horizons bild: beige yta, det ljusa "hjärtat" av kväveis (Tombaugh Regio) och mörkt rödbrunt längs ekvatorn.
                Fill(Color.FromRgb(200, 175, 150), -1.2, 1.2);
                Blob(Color.FromRgb(95, 50, 40), -0.45, 0.25, 0.55, 0.22, 0.85);
                Blob(Color.FromRgb(245, 238, 225), 0.25, 0.05, 0.32, 0.36, 0.95);
                Blob(Color.FromRgb(245, 238, 225), 0.45, 0.2, 0.22, 0.25, 0.9);
                Craters(30, 0.06, Color.FromRgb(150, 125, 105), Colors.White);
                break;
            case "ceres":
                Fill(Color.FromRgb(120, 116, 112), -1.2, 1.2);
                Craters(110, 0.1, Color.FromRgb(85, 82, 80), Colors.White);
                Solid(Color.FromRgb(245, 245, 240), 0.1, -0.1, 0.03, 0.03, 0.95);   // saltfläckarna i Occator
                Solid(Color.FromRgb(235, 235, 230), 0.15, -0.08, 0.015, 0.015, 0.9);
                break;
            case "icy":
                Fill(Color.FromRgb(225, 222, 218), -1.2, 1.2);
                Blob(Color.FromRgb(200, 170, 150), -0.2, 0.3, 0.6, 0.3, 0.5);
                Craters(40, 0.08, Color.FromRgb(190, 185, 180), Colors.White);
                break;
            case "asteroid":
                Fill(Color.FromRgb(135, 128, 120), -1.2, 1.2);
                Craters(90, 0.14, Color.FromRgb(95, 90, 85), Colors.White);
                break;
            default:
                Fill(b.Color, -1.2, 1.2);
                break;
        }
        g.Freeze();
        return g;
    }

    private static SolidColorBrush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
