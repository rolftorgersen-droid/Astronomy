using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using Astronomy.Astro;
using Astronomy.Services;

namespace Astronomy.Controls;

/// <summary>
/// Världskarta (rektangulär projektion) med dag och natt, rymdstationernas läge, markspår och synlighetsområde.
/// </summary>
public sealed class WorldMapCanvas : FrameworkElement
{
    private static List<Point[]>? _land;

    public DateTime Utc { get; set; } = DateTime.UtcNow;
    public City? City { get; set; }
    public IReadOnlyList<Sgp4> Stations { get; set; } = [];

    public WorldMapCanvas() => ClipToBounds = true;

    private static List<Point[]> Land => _land ??= LoadLand();

    private static List<Point[]> LoadLand()
    {
        var list = new List<Point[]>();
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Astronomy.Data.land.txt");
            if (stream is null) return list;
            using var reader = new StreamReader(stream);
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                list.Add(line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p =>
                {
                    var xy = p.Split(',');
                    return new Point(double.Parse(xy[0], CultureInfo.InvariantCulture), double.Parse(xy[1], CultureInfo.InvariantCulture));
                }).ToArray());
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Log.Error("Världskartan kunde inte läsas", ex);
        }
        return list;
    }

    private Rect _map;
    private Point P(double lon, double lat) => new(_map.Left + (lon + 180) / 360 * _map.Width, _map.Top + (90 - lat) / 180 * _map.Height);

    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Clamp(a * 255, 0, 255), c.R, c.G, c.B);
    private static SolidColorBrush S(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    private static Pen Pn(Color c, double w, bool dash = false)
    {
        var p = new Pen(S(c), w);
        if (dash) p.DashStyle = new DashStyle([4, 3], 0);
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
        if (bounds.Width < 100) return;
        double w = Math.Min(bounds.Width - 20, (bounds.Height - 20) * 2);
        _map = new Rect((bounds.Width - w) / 2, (bounds.Height - w / 2) / 2, w, w / 2);
        dc.DrawRectangle(S(Color.FromRgb(12, 28, 52)), null, _map);
        dc.PushClip(new RectangleGeometry(_map));

        // Land
        var landBrush = S(Color.FromRgb(38, 70, 60));
        foreach (var ring in Land)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(P(ring[0].X, ring[0].Y), true, true);
                for (int i = 1; i < ring.Length; i++) ctx.LineTo(P(ring[i].X, ring[i].Y), true, false);
            }
            g.Freeze();
            dc.DrawGeometry(landBrush, Pn(Color.FromRgb(70, 110, 95), 0.6), g);
        }

        // Gradnät
        var grid = Pn(A(Color.FromRgb(120, 150, 200), 0.18), 1);
        for (int lon = -150; lon <= 150; lon += 30) dc.DrawLine(grid, P(lon, 90), P(lon, -90));
        for (int lat = -60; lat <= 60; lat += 30) dc.DrawLine(grid, P(-180, lat), P(180, lat));

        // Natt: området där solen är under horisonten
        var frame = new SkyFrame(Utc, 0, 0);
        var sunDir = SatelliteService.SunDir(frame);
        var (sunRa, sunDec) = sunDir.ToSpherical();
        double subLon = AstroMath.Norm180(sunRa - frame.GmstDeg);
        double dec = Math.Abs(sunDec) < 0.05 ? 0.05 : sunDec;
        var night = new StreamGeometry();
        using (var ctx = night.Open())
        {
            double edge = dec > 0 ? -90 : 90; // polen där det är natt
            ctx.BeginFigure(P(-180, edge), true, true);
            for (int lon = -180; lon <= 180; lon += 2)
            {
                double lat = Math.Atan(-Math.Cos((lon - subLon) * AstroMath.Deg) / Math.Tan(dec * AstroMath.Deg)) * AstroMath.Rad;
                ctx.LineTo(P(lon, lat), false, false);
            }
            ctx.LineTo(P(180, edge), false, false);
        }
        night.Freeze();
        dc.DrawGeometry(S(A(Color.FromRgb(0, 0, 8), 0.5)), null, night);
        var sunP = P(subLon, sunDec);
        var sg = new RadialGradientBrush(A(Color.FromRgb(255, 225, 120), 0.9), A(Color.FromRgb(255, 200, 80), 0));
        sg.Freeze();
        dc.DrawEllipse(sg, null, sunP, 12, 12);

        // Ort
        if (City is { } city)
        {
            var cp = P(city.Lon, city.Lat);
            dc.DrawEllipse(S(Color.FromRgb(250, 204, 21)), Pn(Colors.Black, 1), cp, 4, 4);
            dc.DrawText(T(city.Name, 11.5, Color.FromRgb(250, 230, 150), true), new Point(cp.X + 6, cp.Y - 8));
        }

        // Rymdstationerna: markspår ±1,5 varv, synlighetsområde och läge
        foreach (var sat in Stations)
        {
            bool iss = sat.Tle.Norad == 25544;
            var col = iss ? Color.FromRgb(34, 211, 238) : Color.FromRgb(248, 113, 113);
            double period = sat.Tle.PeriodMinutes;
            var track = new StreamGeometry();
            using (var ctx = track.Open())
            {
                Point? last = null;
                for (double m = -period * 0.5; m <= period * 1.5; m += 0.5)
                {
                    var l = SatelliteService.Look(sat, Utc.AddMinutes(m), 0, 0);
                    if (l is null) { last = null; continue; }
                    var p = P(l.SubLonDeg, l.SubLatDeg);
                    if (last is not { } lp || Math.Abs(p.X - lp.X) > _map.Width / 2) ctx.BeginFigure(p, false, false);
                    else ctx.LineTo(p, true, false);
                    last = p;
                }
            }
            track.Freeze();
            dc.DrawGeometry(null, Pn(A(col, 0.6), 1.3, dash: true), track);

            var now = SatelliteService.Look(sat, Utc, 0, 0);
            if (now is null) continue;
            // Synlighetsområde: där satelliten står över horisonten, vinkelradie ρ = arccos(R / (R + h)).
            double rho = Math.Acos(Sgp4.EarthRadiusKm / (Sgp4.EarthRadiusKm + now.HeightKm)) * AstroMath.Rad;
            var foot = new StreamGeometry();
            using (var ctx = foot.Open())
            {
                bool first = true;
                Point? last = null;
                for (int k = 0; k <= 72; k++)
                {
                    double b = k * 5 * AstroMath.Deg, la1 = now.SubLatDeg * AstroMath.Deg, d = rho * AstroMath.Deg;
                    double la2 = Math.Asin(Math.Sin(la1) * Math.Cos(d) + Math.Cos(la1) * Math.Sin(d) * Math.Cos(b));
                    double lo2 = now.SubLonDeg + Math.Atan2(Math.Sin(b) * Math.Sin(d) * Math.Cos(la1), Math.Cos(d) - Math.Sin(la1) * Math.Sin(la2)) * AstroMath.Rad;
                    var p = P(AstroMath.Norm180(lo2), la2 * AstroMath.Rad);
                    if (first || (last is { } lp && Math.Abs(p.X - lp.X) > _map.Width / 2)) { ctx.BeginFigure(p, false, false); first = false; }
                    else ctx.LineTo(p, true, false);
                    last = p;
                }
            }
            foot.Freeze();
            dc.DrawGeometry(null, Pn(A(col, 0.5), 1), foot);

            var pos = P(now.SubLonDeg, now.SubLatDeg);
            var glow = new RadialGradientBrush(A(col, 0.7), A(col, 0));
            glow.Freeze();
            dc.DrawEllipse(glow, null, pos, 14, 14);
            dc.DrawEllipse(S(Colors.White), Pn(col, 2), pos, 5, 5);
            dc.DrawText(T(iss ? "ISS" : "Tiangong", 13, Colors.White, true), new Point(pos.X + 9, pos.Y - 9));
        }
        dc.Pop();
        dc.DrawRectangle(null, Pn(Color.FromRgb(38, 48, 79), 1), _map);

        var legend = T("Streckad linje: markspår (ett halvt varv bakåt, ett och ett halvt framåt) · ring: där stationen syns över horisonten · mörkt: natt",
            11, A(Color.FromRgb(200, 210, 235), 0.7));
        dc.DrawText(legend, new Point(_map.Left, Math.Min(bounds.Height - legend.Height - 2, _map.Bottom + 4)));
    }
}
