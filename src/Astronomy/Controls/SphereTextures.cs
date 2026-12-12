using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>
/// Riktiga ytkartor (Solar System Scope, CC BY 4.0, byggda på NASA:s bilder) som läggs på klot bildpunkt för bildpunkt:
/// belysning från solen, randmörkning, Saturnus ringskugga, och för stjärnor solens granulering i stjärnans egen färg.
/// </summary>
public static class SphereTextures
{
    private sealed class Map
    {
        public required int W, H;
        public required byte[] Px; // BGRA
    }

    private static readonly Dictionary<string, Map?> Maps = [];
    private static readonly Dictionary<string, (WriteableBitmap Bmp, double Key)> Cache = [];

    /// <summary>Var på kartan (0–1 i x) mitten av den sida som vänds mot oss ska ligga – så att det mest kända syns.</summary>
    private static double FacingU(string id) => id switch
    {
        "jupiter" => 0.37,  // Stora röda fläcken
        "mars" => 0.70,     // Syrtis Major och de mörka områdena
        "moon" => 0.5,      // framsidan
        "earth" => 0.53,    // Europa och Afrika
        _ => 0.5,
    };

    public static bool Has(string id) => Get(id) is not null;

    private static Map? Get(string id)
    {
        if (Maps.TryGetValue(id, out var m)) return m;
        m = null;
        try
        {
            string ext = id == "saturn_ring" ? "png" : "jpg";
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Astronomy.Planets.{id}.{ext}");
            if (s is not null)
            {
                var dec = BitmapDecoder.Create(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                var src = new FormatConvertedBitmap(dec.Frames[0], PixelFormats.Bgra32, null, 0);
                var px = new byte[src.PixelWidth * src.PixelHeight * 4];
                src.CopyPixels(px, src.PixelWidth * 4, 0);
                m = new Map { W = src.PixelWidth, H = src.PixelHeight, Px = px };
            }
        }
        catch (Exception) { m = null; }
        Maps[id] = m;
        return m;
    }

    /// <summary>Saturnus ringar: täthet (0–1) längs radien, från ringarnas insida (0) till utsida (1).</summary>
    public static double RingAlpha(double f)
    {
        var m = Get("saturn_ring");
        if (m is null || f < 0 || f > 1) return 0;
        int x = (int)(f * (m.W - 1)), y = m.H / 2;
        return m.Px[(y * m.W + x) * 4 + 3] / 255.0;
    }

    private static (double B, double G, double R) Sample(Map m, double u, double v)
    {
        u -= Math.Floor(u);
        double fx = u * m.W - 0.5, fy = Math.Clamp(v, 0, 1) * (m.H - 1);
        int x0 = (int)Math.Floor(fx), y0 = (int)fy;
        double tx = fx - x0, ty = fy - y0;
        int x1 = (x0 + 1) % m.W; x0 = (x0 % m.W + m.W) % m.W;
        int y1 = Math.Min(m.H - 1, y0 + 1);
        int i00 = (y0 * m.W + x0) * 4, i10 = (y0 * m.W + x1) * 4, i01 = (y1 * m.W + x0) * 4, i11 = (y1 * m.W + x1) * 4;
        var p = m.Px;
        double L(int k) => (p[i00 + k] * (1 - tx) + p[i10 + k] * tx) * (1 - ty) + (p[i01 + k] * (1 - tx) + p[i11 + k] * tx) * ty;
        return (L(0), L(1), L(2));
    }

    /// <summary>
    /// Ritar en planet eller månen som ett klot med sin riktiga karta. Falskt om ingen karta finns.
    /// <paramref name="camRight"/>/<paramref name="camUp"/> är skärmens höger- och uppåtriktning i världen.
    /// </summary>
    public static bool DrawPlanet(DrawingContext dc, string id, Point p, double pr, Vec3 camRight, Vec3 camUp, Vec3 toCam,
        Vec3 pole, Vec3 toSun, bool ringShadow)
    {
        var map = Get(id);
        if (map is null) return false;
        int size = (int)Math.Clamp(Math.Ceiling(pr * 2 * Display.Scale), 8, 1100);
        double key = Hash(size, camRight, camUp, toCam, pole, toSun);
        string ck = id + ":" + size;
        if (!Cache.TryGetValue(ck, out var c) || Math.Abs(c.Key - key) > 1e-9)
        {
            var bmp = c.Bmp is { } old && old.PixelWidth == size ? old : new WriteableBitmap(size, size, 96, 96, PixelFormats.Pbgra32, null);
            RenderPlanet(bmp, map, id, camRight, camUp, toCam, pole, toSun, ringShadow);
            c = (bmp, key);
            Cache[ck] = c;
        }
        dc.DrawImage(c.Bmp, new Rect(p.X - pr, p.Y - pr, pr * 2, pr * 2));
        return true;
    }

    private static void RenderPlanet(WriteableBitmap bmp, Map map, string id, Vec3 R, Vec3 U, Vec3 V, Vec3 pole, Vec3 sun, bool ringShadow)
    {
        int n = bmp.PixelWidth;
        var buf = new byte[n * n * 4];
        // Kartans nollmeridian läggs så att den kända sidan vänds mot betraktaren.
        var e1 = (V - pole * V.Dot(pole));
        e1 = e1.Length < 1e-6 ? pole.Cross(new Vec3(0.3, 0.5, 0.8)).Normalized() : e1.Normalized();
        var e2 = pole.Cross(e1);
        double u0 = FacingU(id);
        bool rough = id is "moon" or "mercury";       // luftlösa kroppar: ingen randmörkning (Lommel–Seeliger)
        bool gas = id is "jupiter" or "saturn" or "uranus" or "neptune" or "venus";
        double half = n / 2.0;
        for (int j = 0; j < n; j++)
        {
            double y = (half - (j + 0.5)) / half;
            for (int i = 0; i < n; i++)
            {
                double x = (i + 0.5 - half) / half;
                double r2 = x * x + y * y;
                if (r2 > 1.0) continue;
                double z = Math.Sqrt(1 - r2);
                var N = R * x + U * y + V * z;
                double lat = Math.Asin(Math.Clamp(N.Dot(pole), -1, 1));
                double lon = Math.Atan2(N.Dot(e2), N.Dot(e1));
                var (b, g, rr) = Sample(map, u0 + lon / (2 * Math.PI), 0.5 - lat / Math.PI);

                // Belysning
                double mu0 = N.Dot(sun);   // infallsvinkel
                double light;
                if (rough) light = mu0 <= 0 ? 0 : 2 * mu0 / (mu0 + z);                  // Lommel–Seeliger: jämnt ljus ända ut till kanten
                else light = Math.Clamp(mu0 * 1.05 + 0.03, 0, 1) * (gas ? 0.55 + 0.45 * Math.Sqrt(z) : 0.8 + 0.2 * z);
                if (light > 0 && ringShadow)
                {
                    // Ringarnas skugga på planeten
                    double den = sun.Dot(pole);
                    if (Math.Abs(den) > 1e-4)
                    {
                        double t = -N.Dot(pole) / den;
                        if (t > 0)
                        {
                            double q = (N + sun * t).Length;
                            if (q > 1.24 && q < 2.27) light *= 1 - 0.85 * RingAlpha((q - 1.24) / 1.03);
                        }
                    }
                }
                light = Math.Clamp(light, 0, 1.25);
                if (id == "earth")
                {
                    // Atmosfären: haven och kontinenterna blir blåare och ljusare ut mot kanten, där vi ser genom mer luft.
                    double haze = Math.Pow(1 - z, 2.2) * 0.75;
                    double day = Math.Clamp(mu0 * 1.4 + 0.15, 0, 1);
                    b = b * (1 - haze) + 255 * haze * day;
                    g = g * (1 - haze) + 185 * haze * day;
                    rr = rr * (1 - haze) + 110 * haze * day;
                }
                // Kantutjämning
                double a = Math.Clamp((1 - Math.Sqrt(r2)) * half, 0, 1);
                int k = (j * n + i) * 4;
                buf[k] = (byte)Math.Clamp(b * light * a, 0, 255);
                buf[k + 1] = (byte)Math.Clamp(g * light * a, 0, 255);
                buf[k + 2] = (byte)Math.Clamp(rr * light * a, 0, 255);
                buf[k + 3] = (byte)(a * 255);
            }
        }
        bmp.WritePixels(new Int32Rect(0, 0, n, n), buf, n * 4, 0);
    }

    /// <summary>
    /// En stjärnyta: solens granulering i stjärnans egen färg, med större celler ju större stjärnan är
    /// (<paramref name="cellScale"/> &lt; 1 ger större celler), och randmörkning.
    /// </summary>
    public static bool DrawStar(DrawingContext dc, Point p, double pr, Color color, double cellScale, int seed, bool sunColors = false)
    {
        var map = Get("sun");
        if (map is null || pr < 3) return false;
        int size = (int)Math.Clamp(Math.Ceiling(pr * 2 * Display.Scale), 8, 1100);
        double key = size * 1e-3 + color.R * 7 + color.G * 13 + color.B * 17 + cellScale * 101 + seed + (sunColors ? 0.5 : 0);
        string ck = "star:" + size;
        if (!Cache.TryGetValue(ck, out var c) || Math.Abs(c.Key - key) > 1e-9)
        {
            var bmp = c.Bmp is { } old && old.PixelWidth == size ? old : new WriteableBitmap(size, size, 96, 96, PixelFormats.Pbgra32, null);
            RenderStar(bmp, map, color, cellScale, seed, sunColors);
            c = (bmp, key);
            Cache[ck] = c;
        }
        dc.DrawImage(c.Bmp, new Rect(p.X - pr, p.Y - pr, pr * 2, pr * 2));
        return true;
    }

    private static void RenderStar(WriteableBitmap bmp, Map map, Color col, double cellScale, int seed, bool sunColors)
    {
        int n = bmp.PixelWidth;
        var buf = new byte[n * n * 4];
        double half = n / 2.0;
        double uOff = (seed % 997) / 997.0;
        // Kartans medelljus, så att granuleringen blir en variation kring stjärnans färg.
        double mean = 0; int cnt = 0;
        for (int k = 0; k < map.Px.Length; k += 4 * 97) { mean += (map.Px[k] + map.Px[k + 1] + map.Px[k + 2]) / 3.0; cnt++; }
        mean = Math.Max(1, mean / cnt);
        for (int j = 0; j < n; j++)
        {
            double y = (half - (j + 0.5)) / half;
            for (int i = 0; i < n; i++)
            {
                double x = (i + 0.5 - half) / half;
                double r2 = x * x + y * y;
                if (r2 > 1.0) continue;
                double z = Math.Sqrt(1 - r2);
                double lat = Math.Asin(y), lon = Math.Atan2(x, z);
                var (b, g, r) = Sample(map, uOff + lon / (2 * Math.PI) * cellScale, 0.5 - lat / Math.PI * cellScale);
                double v = ((b + g + r) / 3) / mean;               // ljusare och mörkare celler
                double contrast = cellScale < 1 ? 1.6 : 1.0;           // jättestjärnornas celler är tydligare
                double s = Math.Clamp(1 + (v - 1) * contrast, 0.3, 1.6);
                double limb = 0.35 + 0.65 * Math.Pow(z, 0.55);         // randmörkning
                double a = Math.Clamp((1 - Math.Sqrt(r2)) * half, 0, 1);
                double w = 0.25 * Math.Max(0, s - 1);                  // de ljusaste cellerna går mot vitt
                int k = (j * n + i) * 4;
                if (sunColors)
                {
                    // Solen med kartans egna färger (gulorange som på fotografier genom filter).
                    double lf = (0.55 + 0.45 * Math.Pow(z, 0.5)) * a;
                    buf[k] = (byte)Math.Clamp(b * lf, 0, 255);
                    buf[k + 1] = (byte)Math.Clamp(g * lf, 0, 255);
                    buf[k + 2] = (byte)Math.Clamp(r * lf, 0, 255);
                    buf[k + 3] = (byte)(a * 255);
                    continue;
                }
                buf[k] = (byte)Math.Clamp((col.B * (1 - w) + 255 * w) * s * limb * a, 0, 255);
                buf[k + 1] = (byte)Math.Clamp((col.G * (1 - w) + 255 * w) * s * limb * a, 0, 255);
                buf[k + 2] = (byte)Math.Clamp((col.R * (1 - w) + 255 * w) * s * limb * a, 0, 255);
                buf[k + 3] = (byte)(a * 255);
            }
        }
        bmp.WritePixels(new Int32Rect(0, 0, n, n), buf, n * 4, 0);
    }

    private static double Hash(int size, params Vec3[] v)
    {
        double h = size;
        foreach (var x in v) h = h * 1.000003 + x.X * 3.1 + x.Y * 5.7 + x.Z * 7.3;
        return Math.Round(h, 6);
    }
}
