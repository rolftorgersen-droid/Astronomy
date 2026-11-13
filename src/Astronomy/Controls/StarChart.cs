using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>Inställningar för en utskrivbar stjärnkarta.</summary>
public sealed record ChartOptions(DateTime Utc, City City, bool Dark, bool Lines, bool ConstellationNames, bool StarNames, bool Messier, bool Planets, double MagLimit);

/// <summary>
/// Ritar en stjärnkarta över hela himlen för en tid och plats, för utskrift (A4 stående).
/// Kartan hålls över huvudet: norr uppåt och öster till vänster, som när man ligger på rygg med huvudet mot norr.
/// Zenit är i mitten och horisonten är kanten (stereografisk projektion, samma som en vridbar stjärnkarta).
/// </summary>
public static class ChartRenderer
{
    /// <summary>A4 i WPF-enheter (1/96 tum).</summary>
    public static readonly Size A4 = new(793.7, 1122.5);

    private static readonly CultureInfo Sv = new("sv-SE");

    public static DrawingVisual CreatePage(ChartOptions o, Size page)
    {
        var v = new DrawingVisual();
        using (var dc = v.RenderOpen()) Render(dc, page, o);
        return v;
    }

    public static void Render(DrawingContext dc, Size page, ChartOptions o)
    {
        var ink = o.Dark ? Color.FromRgb(232, 236, 248) : Color.FromRgb(10, 12, 20);
        var paper = o.Dark ? Color.FromRgb(8, 12, 26) : Colors.White;
        var faint = o.Dark ? Color.FromRgb(90, 110, 160) : Color.FromRgb(150, 155, 170);
        var accent = o.Dark ? Color.FromRgb(34, 211, 238) : Color.FromRgb(0, 90, 160);
        double dpi = 1.0;

        dc.DrawRectangle(S(paper), null, new Rect(page));

        var frame = new SkyFrame(o.Utc, o.City.Lat, o.City.Lon);
        var local = frame.Local;
        double margin = page.Width * 0.07;

        // Rubrik
        var title = Text($"Stjärnhimlen över {o.City.Name}", 26, ink, true, dpi);
        dc.DrawText(title, new Point(margin, margin * 0.8));
        string when = local.ToString("dddd d MMMM yyyy 'kl.' HH:mm", Sv);
        var sub = Text(char.ToUpper(when[0], Sv) + when[1..] + $"  ·  {Math.Abs(o.City.Lat).ToString("0.0", Sv)}° N, {Math.Abs(o.City.Lon).ToString("0.0", Sv)}° O", 13, faint, false, dpi);
        dc.DrawText(sub, new Point(margin, margin * 0.8 + title.Height + 2));

        // Kartans cirkel
        double top = margin * 0.8 + title.Height + sub.Height + 36;
        double radius = Math.Min(page.Width - 2 * margin - 40, page.Height - top - 210) / 2;
        var c = new Point(page.Width / 2, top + radius + 20);
        dc.DrawEllipse(S(o.Dark ? Color.FromRgb(4, 6, 16) : Colors.White), Pn(ink, 1.6), c, radius, radius);

        // Projektion: horisontvektor (x = norr, y = öster, z = upp) → kartan
        bool Proj(Vec3 h, out Point p)
        {
            if (h.Z < -0.001) { p = default; return false; }
            double zen = Math.Acos(Math.Clamp(h.Z, -1, 1)); // vinkel från zenit
            double r = radius * Math.Tan(zen / 2) / Math.Tan(Math.PI / 4);
            double az = Math.Atan2(h.Y, h.X);
            p = new Point(c.X - r * Math.Sin(az), c.Y - r * Math.Cos(az)); // norr upp, öster vänster
            return true;
        }

        dc.PushClip(new EllipseGeometry(c, radius, radius));

        // Höjdcirklar 30° och 60°
        foreach (double alt in new[] { 30.0, 60.0 })
        {
            double r = radius * Math.Tan((90 - alt) * AstroMath.Deg / 2);
            dc.DrawEllipse(null, Pn(A(faint, 0.5), 0.6, dash: true), c, r, r);
        }

        // Ekliptikan
        var ecl = new StreamGeometry();
        using (var ctx = ecl.Open())
        {
            bool open = false;
            for (int k = 0; k <= 360; k += 2)
            {
                var h = SkyFrame.Refract(frame.ToHorizon(AstroMath.EclipticToEquatorial(Vec3.FromSpherical(k, 0))));
                if (!Proj(h, out var p)) { open = false; continue; }
                if (!open) { ctx.BeginFigure(p, false, false); open = true; } else ctx.LineTo(p, true, false);
            }
        }
        ecl.Freeze();
        dc.DrawGeometry(null, Pn(A(Color.FromRgb(220, 160, 40), 0.8), 0.9, dash: true), ecl);

        // Stjärnbildslinjer
        var stars = StarCatalog.Instance.Stars;
        var starH = new Vec3[stars.Count];
        for (int i = 0; i < stars.Count && stars[i].Mag <= Math.Max(o.MagLimit, 6.5); i++)
            starH[i] = SkyFrame.Refract(frame.ToHorizon(stars[i].Dir));
        if (o.Lines)
        {
            var lp = Pn(A(faint, 0.9), 0.8);
            foreach (var con in Constellations.All)
                foreach (var poly in con.Lines)
                    for (int i = 0; i + 1 < poly.Length; i++)
                    {
                        var h1 = stars[poly[i]].Mag <= 6.5 ? starH[poly[i]] : SkyFrame.Refract(frame.ToHorizon(stars[poly[i]].Dir));
                        var h2 = stars[poly[i + 1]].Mag <= 6.5 ? starH[poly[i + 1]] : SkyFrame.Refract(frame.ToHorizon(stars[poly[i + 1]].Dir));
                        if (Proj(h1, out var p1) && Proj(h2, out var p2)) dc.DrawLine(lp, p1, p2);
                    }
        }

        // Messierobjekt (de ljusare)
        if (o.Messier)
        {
            var mp = Pn(A(accent, 0.8), 0.8);
            foreach (var d in DeepSky.All)
            {
                if (double.IsNaN(d.Mag) || d.Mag > 7.5) continue;
                if (!Proj(SkyFrame.Refract(frame.ToHorizon(d.Dir)), out var p)) continue;
                double r = 3.2;
                switch (d.Kind)
                {
                    case DsoKind.Galaxy: dc.DrawEllipse(null, mp, p, r * 1.4, r * 0.7); break;
                    case DsoKind.GlobularCluster:
                        dc.DrawEllipse(null, mp, p, r, r);
                        dc.DrawLine(mp, new Point(p.X - r, p.Y), new Point(p.X + r, p.Y));
                        dc.DrawLine(mp, new Point(p.X, p.Y - r), new Point(p.X, p.Y + r));
                        break;
                    case DsoKind.OpenCluster or DsoKind.Asterism or DsoKind.StarCloud or DsoKind.DoubleStar:
                        dc.DrawEllipse(null, Pn(A(accent, 0.8), 0.8, dash: true), p, r + 1, r + 1); break;
                    default: dc.DrawRectangle(null, mp, new Rect(p.X - r, p.Y - r, 2 * r, 2 * r)); break;
                }
                var ft = Text(d.Code, 7.5, A(accent, 0.9), false, dpi);
                dc.DrawText(ft, new Point(p.X + 5, p.Y - 2));
            }
        }

        // Stjärnor (ljusast sist, med ring i papperets färg så att de syns över linjerna)
        for (int i = stars.Count - 1; i >= 0; i--)
        {
            var st = stars[i];
            if (st.Mag > o.MagLimit) continue;
            if (!Proj(starH[i], out var p)) continue;
            double r = Math.Max(0.45, 0.35 * (o.MagLimit + 1.2 - st.Mag));
            dc.DrawEllipse(S(ink), Pn(paper, 0.6), p, r, r);
        }

        // Stjärnbildernas namn
        if (o.ConstellationNames)
            foreach (var con in Constellations.All)
            {
                if (!Proj(SkyFrame.Refract(frame.ToHorizon(con.Center)), out var p)) continue;
                var ft = Text(con.Swedish.ToUpper(Sv), 7.5, A(faint, 1), false, dpi);
                dc.DrawText(ft, new Point(p.X - ft.Width / 2, p.Y - ft.Height / 2));
            }

        // Ljusa stjärnors namn
        if (o.StarNames)
            for (int i = 0; i < stars.Count && stars[i].Mag <= 1.6; i++)
            {
                var st = stars[i];
                if (st.Proper.Length == 0 || !Proj(starH[i], out var p)) continue;
                dc.DrawText(Text(st.Proper, 8.5, ink, true, dpi), new Point(p.X + 5, p.Y - 6));
            }

        // Planeterna och månen
        var listed = new List<string>();
        if (o.Planets)
        {
            foreach (var b in SolarSystem.Compute(frame.T))
            {
                if (b.Info.Kind == BodyKind.Sun) continue;
                var h = SkyFrame.Refract(Topocentric.Horizon(b, frame));
                if (!Proj(h, out var p)) continue;
                listed.Add(b.Info.Name);
                if (b.Info.Kind == BodyKind.Moon)
                {
                    dc.DrawEllipse(S(o.Dark ? Color.FromRgb(230, 230, 215) : Color.FromRgb(200, 200, 190)), Pn(ink, 1), p, 7, 7);
                    dc.DrawText(Text($"Månen ({(b.Illuminated * 100).ToString("0", Sv)} %)", 9, ink, true, dpi), new Point(p.X + 9, p.Y - 7));
                }
                else
                {
                    double r = Math.Max(2.5, 0.4 * (5 - b.Magnitude));
                    dc.DrawEllipse(S(paper), Pn(accent, 1.6), p, r + 1.5, r + 1.5);
                    dc.DrawEllipse(S(accent), null, p, r * 0.6, r * 0.6);
                    dc.DrawText(Text(b.Info.Name, 9, accent, true, dpi), new Point(p.X + r + 4, p.Y - 7));
                }
            }
        }
        dc.Pop();

        // Väderstreck runt kanten
        (string L, double Az)[] dirs = [("N", 0), ("NO", 45), ("O", 90), ("SO", 135), ("S", 180), ("SV", 225), ("V", 270), ("NV", 315)];
        foreach (var (l, az) in dirs)
        {
            double a = az * AstroMath.Deg;
            var p = new Point(c.X - (radius + 14) * Math.Sin(a), c.Y - (radius + 14) * Math.Cos(a));
            var ft = Text(l, l.Length == 1 ? 16 : 11, ink, l.Length == 1, dpi);
            dc.DrawText(ft, new Point(p.X - ft.Width / 2, p.Y - ft.Height / 2));
        }

        // Teckenförklaring och instruktion
        double y = c.Y + radius + 38;
        var how = Text("Så använder du kartan: håll den över huvudet med väderstrecket du tittar mot nedåt. Mitten är rakt upp (zenit), kanten är horisonten. " +
                       "Kartan gäller den angivna tiden – en timme senare har himlen vridit sig 15° moturs runt Polstjärnan.", 10, faint, false, dpi);
        how.MaxTextWidth = page.Width - 2 * margin;
        dc.DrawText(how, new Point(margin, y));
        y += how.Height + 12;

        double x = margin;
        dc.DrawText(Text("Ljusstyrka:", 10, ink, true, dpi), new Point(x, y));
        x += 70;
        for (int m = -1; m <= (int)o.MagLimit; m++)
        {
            double r = Math.Max(0.45, 0.35 * (o.MagLimit + 1.2 - m));
            dc.DrawEllipse(S(ink), null, new Point(x + 6, y + 7), r, r);
            dc.DrawText(Text(m.ToString(Sv), 8.5, faint, false, dpi), new Point(x + 1, y + 14));
            x += 28;
        }
        x += 14;
        if (o.Messier)
        {
            dc.DrawRectangle(null, Pn(accent, 0.8), new Rect(x, y + 3, 7, 7));
            dc.DrawText(Text("nebulosa", 9, faint, false, dpi), new Point(x + 10, y + 1));
            dc.DrawEllipse(null, Pn(accent, 0.8), new Point(x + 74, y + 7), 5, 2.5);
            dc.DrawText(Text("galax", 9, faint, false, dpi), new Point(x + 82, y + 1));
            dc.DrawEllipse(null, Pn(accent, 0.8, dash: true), new Point(x + 124, y + 7), 4, 4);
            dc.DrawText(Text("stjärnhop", 9, faint, false, dpi), new Point(x + 131, y + 1));
        }
        y += 34;
        if (o.Planets && listed.Count > 0)
        {
            dc.DrawText(Text("Ovanför horisonten: " + string.Join(", ", listed), 10, ink, false, dpi), new Point(margin, y));
            y += 18;
        }
        var foot = Text($"Gjord med Astronomy {AppInfo.DisplayVersion} · stjärnor ur HYG-databasen, stjärnbilder från Stellarium · github.com/rolftorgersen-droid/Astronomy",
            8.5, faint, false, dpi);
        dc.DrawText(foot, new Point(margin, page.Height - margin * 0.6 - foot.Height));
    }

    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Clamp(a * 255, 0, 255), c.R, c.G, c.B);
    private static SolidColorBrush S(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    private static Pen Pn(Color c, double w, bool dash = false)
    {
        var p = new Pen(S(c), w);
        if (dash) p.DashStyle = new DashStyle([4, 3], 0);
        p.Freeze();
        return p;
    }
    private static FormattedText Text(string s, double size, Color c, bool bold, double pixelsPerDip) =>
        new(s, Sv, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
            size, S(c), pixelsPerDip);
}

/// <summary>Förhandsvisning av stjärnkartan, skalad för att passa.</summary>
public sealed class StarChartPreview : FrameworkElement
{
    private ChartOptions? _options;
    public ChartOptions? Options { get => _options; set { _options = value; InvalidateVisual(); } }

    protected override void OnRender(DrawingContext dc)
    {
        if (_options is null || ActualWidth < 50) return;
        var page = ChartRenderer.A4;
        double k = Math.Min(ActualWidth / page.Width, ActualHeight / page.Height);
        double ox = (ActualWidth - page.Width * k) / 2, oy = (ActualHeight - page.Height * k) / 2;
        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(80, 0, 0, 0)), null, new Rect(ox + 6, oy + 6, page.Width * k, page.Height * k));
        dc.PushTransform(new TranslateTransform(ox, oy));
        dc.PushTransform(new ScaleTransform(k, k));
        ChartRenderer.Render(dc, page, _options);
        dc.Pop();
        dc.Pop();
    }
}
