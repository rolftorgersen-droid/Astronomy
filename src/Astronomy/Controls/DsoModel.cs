using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>
/// Messierobjekt i 3D för Flyg dit: galaxer med spiralarmar och stoftband, klotformiga hopar med tusentals stjärnor,
/// öppna hopar, glödande gasmoln och planetariska nebulosor – byggda av partiklar som ritas med ljus som läggs ihop.
/// Formen, lutningen och vridningen kommer från katalogen, så objektet ser ut som från jorden när man närmar sig.
/// </summary>
public sealed class DsoModel
{
    private struct P
    {
        public float X, Y, Z;      // i enheter av objektets radie
        public float R, G, B;      // ljus (eller stoft när Dust)
        public float Size;         // radie i enheter av objektets radie
        public bool Dust;
    }

    private readonly P[] _p;
    private readonly Vec3 _ax, _ay, _az;   // objektets egna axlar i världen
    public DeepSkyObject Dso { get; }

    private static readonly HashSet<int> Ellipticals = [32, 49, 59, 60, 84, 86, 87, 89, 105, 110];

    public DsoModel(DeepSkyObject d)
    {
        Dso = d;
        var rnd = new Random(d.M * 7349 + 11);
        double ratio = d.SizeArcmin > 0 && !double.IsNaN(d.Size2Arcmin) ? Math.Clamp(d.Size2Arcmin / d.SizeArcmin, 0.08, 1) : 1;
        double pa = (double.IsNaN(d.AngleDeg) ? (d.M * 47) % 180 : d.AngleDeg) * AstroMath.Deg;

        // Himlens riktningar vid objektet, sett från jorden: v (bort från oss), norr och öster.
        var v = d.Dir;
        var north = (new Vec3(0, 0, 1) - v * v.Z);
        north = north.Length < 1e-6 ? new Vec3(1, 0, 0) : north.Normalized();
        var east = new Vec3(0, 0, 1).Cross(v).Normalized();
        if (east.Length < 0.5) east = north.Cross(v).Normalized();
        var major = (north * Math.Cos(pa) + east * Math.Sin(pa)).Normalized();
        var minor = v.Cross(major).Normalized();

        var list = new List<P>();
        switch (d.Kind)
        {
            case DsoKind.Galaxy when Ellipticals.Contains(d.M):
                // Elliptisk galax: en mjuk ellipsoid av gamla, gulaktiga stjärnor.
                _ax = major; _ay = minor; _az = v;
                Elliptical(list, rnd, ratio);
                break;
            case DsoKind.Galaxy:
            {
                // Spiralgalax: skivans lutning ges av hur avlång den ser ut (cos i = lillaxel / storaxel).
                double inc = Math.Acos(Math.Clamp(ratio, 0.05, 1));
                var normal = (v * Math.Cos(inc) + minor * Math.Sin(inc)).Normalized();
                _ax = major; _ay = normal.Cross(major).Normalized(); _az = normal;
                Spiral(list, rnd, d.M);
                break;
            }
            case DsoKind.GlobularCluster:
                _ax = major; _ay = minor; _az = v;
                Globular(list, rnd);
                break;
            case DsoKind.OpenCluster or DsoKind.StarCloud or DsoKind.Asterism or DsoKind.DoubleStar:
                _ax = major; _ay = minor; _az = v;
                OpenCluster(list, rnd, d);
                break;
            case DsoKind.PlanetaryNebula:
                _ax = major; _ay = minor; _az = v;
                Planetary(list, rnd, ratio);
                break;
            case DsoKind.SupernovaRemnant:
                _ax = major; _ay = minor; _az = v;
                Remnant(list, rnd, ratio);
                break;
            default:
                _ax = major; _ay = minor; _az = v;
                Nebula(list, rnd, d);
                break;
        }
        _p = [.. list];
    }

    // ---------------------------------------------------------------- Former

    private static double Gauss(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());

    private static void Add(List<P> l, double x, double y, double z, Color c, double flux, double size, bool dust = false) =>
        l.Add(new P { X = (float)x, Y = (float)y, Z = (float)z, R = (float)(c.R / 255.0 * flux), G = (float)(c.G / 255.0 * flux), B = (float)(c.B / 255.0 * flux), Size = (float)size, Dust = dust });

    private static void Spiral(List<P> l, Random r, int m)
    {
        var old = Color.FromRgb(255, 228, 185);
        var young = Color.FromRgb(170, 195, 255);
        var hii = Color.FromRgb(255, 110, 160);
        var dustC = Color.FromRgb(90, 60, 40);
        int arms = m is 51 or 81 or 101 or 74 or 83 ? 2 : 2;
        double pitch = 19 * AstroMath.Deg, k = 1 / Math.Tan(pitch);
        // Ljus central utbuktning av gamla stjärnor
        for (int i = 0; i < 3000; i++)
            Add(l, Gauss(r) * 0.1, Gauss(r) * 0.1, Gauss(r) * 0.07, old, 0.7, 0.025);
        // Skivan: exponentiellt avtagande, stjärnorna samlade i spiralarmar
        for (int i = 0; i < 16000; i++)
        {
            double rr = Math.Min(1.1, -Math.Log(1 - r.NextDouble() * 0.985) * 0.27 + 0.04);
            int arm = r.Next(arms);
            double theta = Math.Log(Math.Max(rr, 0.05) / 0.05) * k + arm * 2 * Math.PI / arms;
            bool inArm = r.NextDouble() < 0.5;
            double a = inArm ? theta + Gauss(r) * (0.16 + 0.12 * rr) : r.NextDouble() * 2 * Math.PI;
            var c = inArm ? (r.NextDouble() < 0.6 ? young : old) : old;
            Add(l, rr * Math.Cos(a), rr * Math.Sin(a), Gauss(r) * 0.018, c, inArm ? 1.2 : 0.8, 0.025);
        }
        // Stjärnbildningsområden längs armarna
        for (int i = 0; i < 260; i++)
        {
            double rr = 0.25 + r.NextDouble() * 0.7;
            double a = Math.Log(rr / 0.05) * k + r.Next(arms) * 2 * Math.PI / arms + (r.NextDouble() - 0.5) * 0.2;
            Add(l, rr * Math.Cos(a), rr * Math.Sin(a), Gauss(r) * 0.01, hii, 2.2, 0.012);
        }
        // Stoft på armarnas insida
        for (int i = 0; i < 2600; i++)
        {
            double rr = 0.15 + r.NextDouble() * 0.85;
            double a = Math.Log(rr / 0.05) * k + r.Next(arms) * 2 * Math.PI / arms - 0.22 + Gauss(r) * 0.05;
            Add(l, rr * Math.Cos(a), rr * Math.Sin(a), Gauss(r) * 0.008, dustC, 1.4, 0.035, dust: true);
        }
    }

    private static void Elliptical(List<P> l, Random r, double ratio)
    {
        var c = Color.FromRgb(255, 225, 190);
        for (int i = 0; i < 9000; i++)
        {
            // de Vaucouleurs-lik: tätt i mitten, långa svaga utkanter
            double s = Math.Pow(r.NextDouble(), 2.4) * 1.0;
            double x = Gauss(r), y = Gauss(r), z = Gauss(r), n = Math.Sqrt(x * x + y * y + z * z);
            Add(l, x / n * s, y / n * s * ratio, z / n * s * ratio, c, 1.0, 0.03);
        }
    }

    private static void Globular(List<P> l, Random r)
    {
        // Plummer-fördelning: hundratusentals gamla stjärnor, tätast i mitten.
        for (int i = 0; i < 9000; i++)
        {
            double u = r.NextDouble() * 0.995;
            double rad = 0.16 / Math.Sqrt(Math.Pow(u, -2.0 / 3) - 1);
            if (rad > 1.2) { i--; continue; }
            double x = Gauss(r), y = Gauss(r), z = Gauss(r), n = Math.Sqrt(x * x + y * y + z * z);
            double t = r.NextDouble();
            var c = t < 0.08 ? Color.FromRgb(255, 170, 110) : t < 0.11 ? Color.FromRgb(180, 205, 255) : Color.FromRgb(255, 236, 205);
            double flux = t < 0.11 ? 3.0 : 0.8 + r.NextDouble() * 0.6;
            Add(l, x / n * rad, y / n * rad, z / n * rad, c, flux, 0.004);
        }
    }

    private static void OpenCluster(List<P> l, Random r, DeepSkyObject d)
    {
        int n = d.Kind == DsoKind.StarCloud ? 3000 : d.Kind is DsoKind.DoubleStar ? 2 : d.Kind == DsoKind.Asterism ? 5 : 220;
        for (int i = 0; i < n; i++)
        {
            double rad = Math.Pow(r.NextDouble(), 0.7);
            double x = Gauss(r), y = Gauss(r), z = Gauss(r), m = Math.Sqrt(x * x + y * y + z * z);
            double t = r.NextDouble();
            var c = t < 0.7 ? Color.FromRgb(190, 210, 255) : t < 0.9 ? Color.FromRgb(255, 245, 230) : Color.FromRgb(255, 190, 130);
            double flux = Math.Pow(r.NextDouble(), 3) * 18 + 0.6;
            Add(l, x / m * rad, y / m * rad, z / m * rad, c, flux, 0.006);
        }
        // Plejaderna lyser upp ett blått stoftmoln (reflektionsnebulosa).
        if (d.M == 45)
            for (int i = 0; i < 2500; i++)
                Add(l, Gauss(r) * 0.35, Gauss(r) * 0.35, Gauss(r) * 0.2, Color.FromRgb(120, 160, 255), 0.25, 0.08);
    }

    private static void Planetary(List<P> l, Random r, double ratio)
    {
        // Ett skal av gas som en döende stjärna kastat av sig. Sett genom skalet blir kanten ljusast – därför ser det ut som en ring.
        for (int i = 0; i < 9000; i++)
        {
            double x = Gauss(r), y = Gauss(r), z = Gauss(r), n = Math.Sqrt(x * x + y * y + z * z);
            double rad = 0.72 + Gauss(r) * 0.07;
            bool outer = rad > 0.78;
            var c = outer ? Color.FromRgb(255, 90, 110) : Color.FromRgb(110, 230, 200);
            Add(l, x / n * rad, y / n * rad * Math.Max(ratio, 0.7), z / n * rad, c, 0.7, 0.05);
        }
        for (int i = 0; i < 1500; i++)
            Add(l, Gauss(r) * 0.3, Gauss(r) * 0.3, Gauss(r) * 0.3, Color.FromRgb(120, 200, 255), 0.35, 0.08);
        Add(l, 0, 0, 0, Colors.White, 40, 0.01); // den vita dvärgen i mitten
    }

    private static void Remnant(List<P> l, Random r, double ratio)
    {
        // Krabbnebulosan: rödorange trådar i ett skal och ett blåaktigt sken inuti (från pulsaren).
        for (int f = 0; f < 70; f++)
        {
            double x = Gauss(r), y = Gauss(r), z = Gauss(r), n = Math.Sqrt(x * x + y * y + z * z);
            var p = new Vec3(x / n, y / n, z / n) * (0.6 + r.NextDouble() * 0.35);
            var dir = new Vec3(Gauss(r), Gauss(r), Gauss(r)).Normalized();
            for (int i = 0; i < 70; i++)
            {
                p = p + dir * 0.012;
                dir = (dir + new Vec3(Gauss(r), Gauss(r), Gauss(r)) * 0.15).Normalized();
                Add(l, p.X, p.Y * ratio, p.Z, r.NextDouble() < 0.7 ? Color.FromRgb(255, 120, 70) : Color.FromRgb(255, 200, 120), 0.9, 0.018);
            }
        }
        for (int i = 0; i < 4000; i++)
            Add(l, Gauss(r) * 0.32, Gauss(r) * 0.32 * ratio, Gauss(r) * 0.3, Color.FromRgb(140, 170, 255), 0.4, 0.06);
        Add(l, 0, 0, 0, Colors.White, 15, 0.01);
    }

    /// <summary>Ett 3D-brus som ger molnen deras tovor och klumpar.</summary>
    private static double Noise(double x, double y, double z, int seed)
    {
        double s = 0, amp = 1, f = 1.6;
        for (int o = 0; o < 4; o++)
        {
            s += amp * Math.Sin(x * f * 1.7 + seed) * Math.Sin(y * f * 2.3 + seed * 0.7) * Math.Sin(z * f * 1.9 + seed * 1.3 + x * f);
            amp *= 0.55; f *= 2.1;
        }
        return s;
    }

    private static void Nebula(List<P> l, Random r, DeepSkyObject d)
    {
        // Emissionsnebulosa: vätgas som glöder rosaröd, blågrön nära de heta stjärnorna i mitten, och mörka stoftmoln.
        // Formen byggs av tovor och klumpar (brus i flera skalor) i en oregelbunden, tillplattad volym – aldrig ett klot.
        var ha = Color.FromRgb(255, 80, 115);
        var deep = Color.FromRgb(200, 60, 120);
        var oiii = Color.FromRgb(110, 225, 215);
        var dustC = Color.FromRgb(70, 40, 30);
        int seed = d.M * 3;
        // Några "huvudmoln" ger den övergripande formen.
        var lobes = new List<(Vec3 C, double R)>();
        for (int i = 0; i < 6; i++)
            lobes.Add((new Vec3(Gauss(r) * 0.35, Gauss(r) * 0.35, Gauss(r) * 0.15), 0.25 + r.NextDouble() * 0.35));
        int made = 0, tries = 0;
        while (made < 16000 && tries++ < 400000)
        {
            var lobe = lobes[r.Next(lobes.Count)];
            var q = lobe.C + new Vec3(Gauss(r), Gauss(r), Gauss(r) * 0.5) * lobe.R;
            double rr = q.Length;
            if (rr > 1.1) continue;
            double n = Noise(q.X * 1.8, q.Y * 1.8, q.Z * 1.8, seed);
            double dens = Math.Pow(Math.Clamp(0.5 + 0.7 * n, 0, 1), 2.2);   // skarpare tovor
            if (r.NextDouble() > dens) continue;
            made++;
            double core = Math.Exp(-rr * rr / 0.06);
            var c = r.NextDouble() < core * 0.8 ? oiii : r.NextDouble() < 0.3 ? deep : ha;
            Add(l, q.X, q.Y, q.Z, c, 0.45 + core * 1.2, 0.03 + 0.03 * r.NextDouble());
        }
        for (int i = 0, t = 0; i < 3000 && t < 200000; t++)
        {
            var q = new Vec3((r.NextDouble() - 0.5) * 2, (r.NextDouble() - 0.5) * 2, (r.NextDouble() - 0.5) * 0.8);
            if (q.Length > 1 || Noise(q.X * 2.4, q.Y * 2.4, q.Z * 2.4, seed + 9) < 0.45) continue;
            Add(l, q.X, q.Y, q.Z - 0.15, dustC, 1.3, 0.04, dust: true);
            i++;
        }
        // De unga, heta stjärnorna som får gasen att lysa (i Orionnebulosan: Trapezet)
        for (int i = 0; i < 4; i++)
            Add(l, Gauss(r) * 0.02, Gauss(r) * 0.02, Gauss(r) * 0.02, Color.FromRgb(215, 230, 255), 25, 0.004);
        for (int i = 0; i < 60; i++)
            Add(l, Gauss(r) * 0.3, Gauss(r) * 0.3, Gauss(r) * 0.2, Color.FromRgb(220, 225, 255), 1 + r.NextDouble() * 5, 0.004);
    }

    // ---------------------------------------------------------------- Ritning

    private float[] _acc = [], _dust = [];
    private WriteableBitmap? _bmp;

    /// <summary>
    /// Ritar objektet sett från kameran. <paramref name="center"/> och <paramref name="radius"/> i världsmått.
    /// </summary>
    public void Draw(DrawingContext dc, Size view, Vec3 center, double radius, Vec3 cam, Vec3 f, Vec3 r, Vec3 u,
        double focal, double opacity)
    {
        // Halva skärmupplösningen räcker för de mjuka molnen; räknas i riktiga skärmpunkter.
        double step = Math.Max(0.75, 2 / Display.Scale);
        int w = (int)Math.Ceiling(view.Width / step), h = (int)Math.Ceiling(view.Height / step);
        if (w < 2 || h < 2) return;
        if (_acc.Length != w * h * 3) { _acc = new float[w * h * 3]; _dust = new float[w * h]; }
        else { Array.Clear(_acc); Array.Clear(_dust); }
        double cx = view.Width / 2, cy = view.Height / 2;
        var rel = center - cam;
        // Varje partikels läge: center + (x·ax + y·ay + z·az)·radie
        foreach (ref readonly var p in _p.AsSpan())
        {
            var wv = rel + (_ax * p.X + _ay * p.Y + _az * p.Z) * radius;
            double depth = wv.Dot(f);
            if (depth <= radius * 0.002) continue;
            double sx = (cx + focal * wv.Dot(r) / depth) / step, sy = (cy - focal * wv.Dot(u) / depth) / step;
            double s = focal * p.Size * radius / depth / step;
            double sc = Math.Clamp(s, 0.85, 10);
            // Ljuset sprids över en större fläck när partikeln är nära, men den totala mängden bevaras.
            double k = (s > 10 ? (10 / s) * (10 / s) : 1);
            int x0 = (int)Math.Floor(sx - 2.5 * sc), x1 = (int)Math.Ceiling(sx + 2.5 * sc), y0 = (int)Math.Floor(sy - 2.5 * sc), y1 = (int)Math.Ceiling(sy + 2.5 * sc);
            if (x1 < 0 || y1 < 0 || x0 >= w || y0 >= h) continue;
            x0 = Math.Max(0, x0); y0 = Math.Max(0, y0); x1 = Math.Min(w - 1, x1); y1 = Math.Min(h - 1, y1);
            double inv = 1 / (2 * sc * sc), norm = k / (sc * sc);
            for (int y = y0; y <= y1; y++)
            {
                double dy = y + 0.5 - sy;
                for (int x = x0; x <= x1; x++)
                {
                    double dx = x + 0.5 - sx;
                    double g = Math.Exp(-(dx * dx + dy * dy) * inv) * norm;
                    if (g < 1e-4) continue;
                    int o = y * w + x;
                    if (p.Dust) _dust[o] += (float)(g * p.R);
                    else { _acc[o * 3] += (float)(g * p.R); _acc[o * 3 + 1] += (float)(g * p.G); _acc[o * 3 + 2] += (float)(g * p.B); }
                }
            }
        }

        // Automatisk exponering: de ljusaste partierna blir nästan vita, resten följer med.
        var lum = new List<float>(w * h / 8);
        for (int i = 0; i < w * h; i += 7) { float v = _acc[i * 3] + _acc[i * 3 + 1] + _acc[i * 3 + 2]; if (v > 1e-6f) lum.Add(v); }
        if (lum.Count == 0) return;
        lum.Sort();
        double ref99 = lum[Math.Min(lum.Count - 1, (int)(lum.Count * 0.995))];
        // asinh-skala (som astronomer använder för galaxbilder): de svaga utkanterna syns utan att kärnan blir en vit fläck.
        double refv = Math.Max(1e-9, ref99 / 3);
        const double soft = 10;
        double asNorm = 1 / Math.Log(soft + Math.Sqrt(soft * soft + 1));
        double Map(double x) { double y = x / refv * soft; return Math.Clamp(Math.Log(y + Math.Sqrt(y * y + 1)) * asNorm, 0, 1); }
        double expo = 1 / refv;

        _bmp = _bmp is not null && _bmp.PixelWidth == w && _bmp.PixelHeight == h ? _bmp : new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null);
        var buf = new byte[w * h * 4];
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                int o = y * w + x;
                double t = Math.Exp(-_dust[o] * expo * 0.35);   // stoftet skymmer ljuset bakom
                double R = Map(_acc[o * 3] * t), G = Map(_acc[o * 3 + 1] * t), B = Map(_acc[o * 3 + 2] * t);
                double a = Math.Max(R, Math.Max(G, B));
                // Stoftet syns också som mörka band mot det som finns bakom objektet.
                double dark = 1 - t;
                double alpha = Math.Clamp(Math.Max(a, dark * 0.75), 0, 1) * opacity;
                int k2 = o * 4;
                buf[k2] = (byte)Math.Clamp(B * 255 * opacity, 0, 255);
                buf[k2 + 1] = (byte)Math.Clamp(G * 255 * opacity, 0, 255);
                buf[k2 + 2] = (byte)Math.Clamp(R * 255 * opacity, 0, 255);
                buf[k2 + 3] = (byte)Math.Clamp(alpha * 255, Math.Max(buf[k2], Math.Max(buf[k2 + 1], buf[k2 + 2])), 255);
            }
        });
        _bmp.WritePixels(new Int32Rect(0, 0, w, h), buf, w * 4, 0);
        dc.DrawImage(_bmp, new Rect(0, 0, w * step, h * step));
    }
}
