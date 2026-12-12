using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>
/// Messierobjekt för Flyg dit. Varje objekt räknas fram en gång som en detaljerad bild (i bakgrunden, när resan börjar)
/// och läggs sedan ut i rymden: en spiralgalax som en lutande skiva med en rund ljus kärna, övriga objekt som en bild som
/// alltid vänds mot kameran. Öppna stjärnhopar är riktiga stjärnor i 3D. Att rita en färdig bild per bildruta är snabbt,
/// så resan blir jämn även på datorer utan eget grafikkort.
/// Formen, lutningen och vridningen kommer från katalogen, så objektet ser ut som från jorden när man närmar sig.
/// </summary>
public sealed class DsoModel
{
    private const int Tex = 768;

    private readonly Vec3 _ax, _ay, _az;   // objektets egna axlar i världen
    public DeepSkyObject Dso { get; }

    // Bilderna (frysta, så att de kan skapas i bakgrunden). Ext = hur många objektradier bildens halva bredd motsvarar.
    private BitmapSource? _disk, _card;
    private double _diskExt = 1.15, _cardExt = 1.0;
    private volatile bool _ready;

    // Riktig bild (ESA/Hubble) som den ser ut från jorden: norr upp, öster åt vänster. Ligger fast i rymden vänd mot jorden.
    private BitmapSource? _photo;
    private double _photoExt = 1;          // bildens halva bredd i objektradier
    private readonly Vec3 _east, _north, _toward;

    // Öppna stjärnhopar: stjärnor i 3D (i enheter av objektets radie).
    private readonly List<(Vec3 Pos, Color C, double Flux)> _stars = [];

    private static readonly HashSet<int> Ellipticals = [32, 49, 59, 60, 84, 86, 87, 89, 105, 110];

    public DsoModel(DeepSkyObject d, Action? ready = null)
    {
        Dso = d;
        double ratio = d.SizeArcmin > 0 && !double.IsNaN(d.Size2Arcmin) ? Math.Clamp(d.Size2Arcmin / d.SizeArcmin, 0.08, 1) : 1;
        double pa = (double.IsNaN(d.AngleDeg) ? (d.M * 47) % 180 : d.AngleDeg) * AstroMath.Deg;

        // Himlens riktningar vid objektet, sett från jorden: v (bort från oss), norr och öster.
        var v = d.Dir;
        var north = (new Vec3(0, 0, 1) - v * v.Z);
        north = north.Length < 1e-6 ? new Vec3(1, 0, 0) : north.Normalized();
        var east = new Vec3(0, 0, 1).Cross(v);
        east = east.Length < 1e-6 ? north.Cross(v).Normalized() : east.Normalized();
        var major = (north * Math.Cos(pa) + east * Math.Sin(pa)).Normalized();
        var minor = v.Cross(major).Normalized();
        _east = east; _north = north; _toward = v;

        bool spiral = d.Kind == DsoKind.Galaxy && !Ellipticals.Contains(d.M);
        if (spiral)
        {
            // Skivans lutning ges av hur avlång den ser ut (cos i = lillaxel / storaxel).
            double inc = Math.Acos(Math.Clamp(ratio, 0.05, 1));
            var normal = (v * Math.Cos(inc) + minor * Math.Sin(inc)).Normalized();
            _ax = major; _ay = normal.Cross(major).Normalized(); _az = normal;
        }
        else
        {
            _ax = major; _ay = minor; _az = v;
        }

        if (d.Kind is DsoKind.OpenCluster or DsoKind.StarCloud or DsoKind.Asterism or DsoKind.DoubleStar)
            MakeClusterStars(d);

        int m = d.M;
        double sizeArcmin = double.IsNaN(d.SizeArcmin) || d.SizeArcmin <= 0 ? 5 : d.SizeArcmin;
        Task.Run(() =>
        {
            // Den riktiga bilden först – den är det man ser när man kommer fram.
            if (DsoPhotos.For(m) is { } info && DsoPhotos.Load(m) is { } photo)
            {
                _photoExt = info.WidthArcmin / sizeArcmin;
                _photo = photo;
                // Täcker bilden hela objektet behövs ingen framräknad bild alls.
                if (_photoExt >= 0.9)
                {
                    _ready = true;
                    ready?.Invoke();
                    return;
                }
            }
            try
            {
                switch (d.Kind)
                {
                    case DsoKind.Galaxy when spiral:
                        _disk = Freeze(RenderSpiral(m));
                        _diskExt = 1.15;
                        _card = Freeze(RenderBulge(m));
                        _cardExt = 0.6;
                        break;
                    case DsoKind.Galaxy:
                        _card = Freeze(RenderElliptical(m, ratio));
                        _cardExt = 1.15;
                        break;
                    case DsoKind.GlobularCluster:
                        _card = Freeze(RenderGlobular(m));
                        break;
                    case DsoKind.PlanetaryNebula:
                        _card = Freeze(RenderPlanetary(m, Math.Max(ratio, 0.6)));
                        break;
                    case DsoKind.SupernovaRemnant:
                        _card = Freeze(RenderRemnant(m, Math.Max(ratio, 0.55)));
                        break;
                    case DsoKind.OpenCluster or DsoKind.StarCloud or DsoKind.Asterism or DsoKind.DoubleStar:
                        if (m == 45) { _card = Freeze(RenderReflection(m)); _cardExt = 1.0; }
                        break;
                    default:
                        _card = Freeze(RenderNebula(m));
                        break;
                }
            }
            catch (Exception)
            {
                // Går bilden inte att göra visas den enklare teckningen i stället.
                _disk = null; _card = null;
                if (_stars.Count == 0 && _photo is null) return;
            }
            _ready = true;
            ready?.Invoke();
        });
    }

    // ---------------------------------------------------------------- Ritning

    /// <summary>
    /// Ritar objektet sett från kameran. <paramref name="center"/> och <paramref name="radius"/> i världsmått.
    /// Falskt om bilden inte är klar än (då ritar anroparen en enklare teckning).
    /// </summary>
    public bool Draw(DrawingContext dc, Size view, Vec3 center, double radius, Vec3 cam, Vec3 f, Vec3 r, Vec3 u,
        double focal, double opacity)
    {
        if (!_ready) return false;
        double cx = view.Width / 2, cy = view.Height / 2;
        bool Proj(Vec3 w, out Point p)
        {
            var d = w - cam;
            double z = d.Dot(f);
            if (z <= radius * 0.02) { p = default; return false; }
            p = new Point(cx + focal * d.Dot(r) / z, cy - focal * d.Dot(u) / z);
            return true;
        }

        // Ses objektet ungefär från jordens håll visas den riktiga bilden; flyger man runt tar 3D-modellen över.
        var view0 = (center - cam).Normalized();
        // Kameran tittar alltid från jordens håll (objektet vrids inte), så bilden visas fullt.
        double pw = _photo is null ? 0 : Math.Clamp((view0.Dot(_toward) - 0.5) / 0.3, 0, 1);
        double cover = Math.Min(1, _photoExt);

        dc.PushOpacity(opacity * (1 - 0.92 * pw * cover));
        if (_card is { } card)
        {
            // Bilden vänds mot kameran men behåller objektets vridning.
            var vd = (center - cam).Normalized();
            var a1 = _ax - vd * _ax.Dot(vd);
            a1 = a1.Length < 1e-6 ? r : a1.Normalized();
            var a2 = vd.Cross(a1).Normalized();
            DrawQuad(dc, card, center, a1 * (radius * _cardExt), a2 * (radius * _cardExt), Proj);
        }
        if (_disk is { } disk)
            DrawQuad(dc, disk, center, _ax * (radius * _diskExt), _ay * (radius * _diskExt), Proj);
        if (_stars.Count > 0)
            DrawStars(dc, center, radius, cam, f, Proj);
        dc.Pop();

        if (_photo is { } photo && pw > 0.01)
        {
            dc.PushOpacity(opacity * pw);
            double half = radius * _photoExt;
            DrawQuad(dc, photo, center, _east * -half, _north * -half, Proj);   // bildens höger = väster, nedåt = söder
            dc.Pop();
        }
        return true;
    }

    private delegate bool ProjFn(Vec3 w, out Point p);

    /// <summary>Lägger bilden på en fyrkant i rymden (mitt <paramref name="c"/>, halvaxlar <paramref name="a"/> och <paramref name="b"/>).</summary>
    private static void DrawQuad(DrawingContext dc, BitmapSource img, Vec3 c, Vec3 a, Vec3 b, ProjFn proj)
    {
        if (!proj(c, out var p0)) return;
        // Halvaxlarna på skärmen, som medelvärde av båda sidorna så att perspektivet fördelas jämnt.
        Vector A, B;
        if (proj(c + a, out var pa1) && proj(c - a, out var pa2)) A = (pa1 - pa2) / 2;
        else if (proj(c + a, out pa1)) A = pa1 - p0;
        else return;
        if (proj(c + b, out var pb1) && proj(c - b, out var pb2)) B = (pb1 - pb2) / 2;
        else if (proj(c + b, out pb1)) B = pb1 - p0;
        else return;
        double size = Math.Max(A.Length, B.Length);
        if (size < 0.5 || size > 60_000) return;
        var m = new Matrix(A.X, A.Y, B.X, B.Y, p0.X, p0.Y);
        dc.PushTransform(new MatrixTransform(m));
        dc.DrawImage(img, new Rect(-1, -1, 2, 2));
        dc.Pop();
    }

    private static readonly Dictionary<Color, Brush> Glows = new();

    private static Brush Glow(Color c)
    {
        if (Glows.TryGetValue(c, out var b)) return b;
        var g = new RadialGradientBrush();
        g.GradientStops.Add(new GradientStop(Color.FromArgb(255, 255, 255, 255), 0));
        g.GradientStops.Add(new GradientStop(Color.FromArgb(230, c.R, c.G, c.B), 0.18));
        g.GradientStops.Add(new GradientStop(Color.FromArgb(70, c.R, c.G, c.B), 0.45));
        g.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1));
        g.Freeze();
        Glows[c] = g;
        return g;
    }

    private void DrawStars(DrawingContext dc, Vec3 center, double radius, Vec3 cam, Vec3 f, ProjFn proj)
    {
        foreach (var (pos, col, flux) in _stars)
        {
            var w = center + pos * radius;
            if (!proj(w, out var p)) continue;
            double dist = (w - cam).Length / radius;           // i objektradier
            // Ljusare och större när man kommer nära, men aldrig stora klotar.
            double s = Math.Clamp(1.2 + Math.Sqrt(flux) * 1.6 / Math.Max(0.35, dist), 1.0, 9);
            dc.DrawEllipse(Glow(col), null, p, s * 2.2, s * 2.2);
        }
    }

    // ---------------------------------------------------------------- Brus

    private static double Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 1442695041u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (double)0xFFFFFF;
        }
    }

    /// <summary>Mjukt brus (värdebrus) mellan 0 och 1.</summary>
    private static double VNoise(double x, double y, int seed)
    {
        double fx0 = Math.Floor(x), fy0 = Math.Floor(y);
        int ix = (int)fx0, iy = (int)fy0;
        double fx = x - fx0, fy = y - fy0;
        double ux = fx * fx * (3 - 2 * fx), uy = fy * fy * (3 - 2 * fy);
        double a = Hash(ix, iy, seed), b = Hash(ix + 1, iy, seed), c = Hash(ix, iy + 1, seed), d = Hash(ix + 1, iy + 1, seed);
        double top = a + (b - a) * ux, bot = c + (d - c) * ux;
        return top + (bot - top) * uy;
    }

    /// <summary>Brus i flera skalor (fBm), 0–1.</summary>
    private static double Fbm(double x, double y, int seed, int oct = 5)
    {
        double s = 0, amp = 0.5, fr = 1, norm = 0;
        for (int o = 0; o < oct; o++)
        {
            s += amp * VNoise(x * fr + 17.3, y * fr - 9.1, seed + o * 17);
            norm += amp; amp *= 0.5; fr *= 2.03;
        }
        return s / norm;
    }

    /// <summary>Brus som vrids av sig självt – ger tovor och slingor som i riktiga gasmoln.</summary>
    private static double WarpFbm(double x, double y, int seed, double s)
    {
        double qx = Fbm(x * s, y * s, seed) - 0.5, qy = Fbm(x * s + 5.2, y * s + 1.3, seed + 1) - 0.5;
        return Fbm(x * s + qx * 3.0, y * s + qy * 3.0, seed + 2, 6);
    }

    private static double Gauss(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());

    // ---------------------------------------------------------------- Bildbuffert

    /// <summary>Ljusbuffert (linjärt ljus i RGB) för en bild som täcker [-ext, ext] i båda led.</summary>
    private sealed class Buf(int n, double ext)
    {
        public readonly int N = n;
        public readonly double Ext = ext;
        public readonly float[] L = new float[n * n * 3];
        public readonly float[] Dark = new float[n * n];   // stoft som skymmer det som finns bakom (0–1)
        public double X(int i) => ((i + 0.5) / N * 2 - 1) * Ext;

        public void Add(int i, double r, double g, double b)
        {
            L[i * 3] += (float)r; L[i * 3 + 1] += (float)g; L[i * 3 + 2] += (float)b;
        }

        /// <summary>En liten rund ljusfläck (stjärna eller knut) med mittpunkt (px, py) och bredd s, i bildens mått.</summary>
        public void Splat(double px, double py, double s, double r, double g, double b)
        {
            double pix = N / (2 * Ext);
            double sx = (px / Ext + 1) / 2 * N - 0.5, sy = (py / Ext + 1) / 2 * N - 0.5;
            double sp = Math.Max(0.6, s * pix);
            int rad = (int)Math.Ceiling(sp * 3);
            int x0 = Math.Max(0, (int)sx - rad), x1 = Math.Min(N - 1, (int)sx + rad);
            int y0 = Math.Max(0, (int)sy - rad), y1 = Math.Min(N - 1, (int)sy + rad);
            double inv = 1 / (2 * sp * sp), norm = 1 / (2 * Math.PI * sp * sp);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    double dx = x - sx, dy = y - sy;
                    double gg = Math.Exp(-(dx * dx + dy * dy) * inv) * norm;
                    if (gg < 1e-5) continue;
                    Add(y * N + x, r * gg, g * gg, b * gg);
                }
        }
    }

    /// <summary>
    /// Gör om ljuset till en bild med asinh-skala (som astronomer använder för galaxbilder): de svaga utkanterna syns
    /// utan att kärnan blir en vit fläck. Genomskinligheten följer ljuset, och stoft blir mörkt och täckande.
    /// </summary>
    private static BitmapSource ToBitmap(Buf b, double soft, double gain = 1)
    {
        int n = b.N;
        var lum = new List<float>(n * n / 9);
        for (int i = 0; i < n * n; i += 9)
        {
            float v = b.L[i * 3] + b.L[i * 3 + 1] + b.L[i * 3 + 2];
            if (v > 1e-7f) lum.Add(v);
        }
        lum.Sort();
        double refv = lum.Count == 0 ? 1 : Math.Max(1e-9, lum[Math.Min(lum.Count - 1, (int)(lum.Count * 0.996))] / 3 / gain);
        double asNorm = 1 / Math.Log(soft + Math.Sqrt(soft * soft + 1));
        double Map(double x) { double y = x / refv * soft; return Math.Clamp(Math.Log(y + Math.Sqrt(y * y + 1)) * asNorm, 0, 1); }

        var px = new byte[n * n * 4];
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                int o = y * n + x;
                double R = Map(b.L[o * 3]), G = Map(b.L[o * 3 + 1]), B = Map(b.L[o * 3 + 2]);
                // Mjuk kant så att bildens fyrkant aldrig syns.
                double ex = Math.Abs((x + 0.5) / n * 2 - 1), ey = Math.Abs((y + 0.5) / n * 2 - 1);
                double edge = Math.Clamp((1 - Math.Max(ex, ey)) / 0.08, 0, 1);
                R *= edge; G *= edge; B *= edge;
                double a = Math.Max(R, Math.Max(G, B));
                a = Math.Max(a, b.Dark[o] * 0.85 * edge);
                int k = o * 4;
                px[k] = (byte)Math.Clamp(B * 255, 0, 255);
                px[k + 1] = (byte)Math.Clamp(G * 255, 0, 255);
                px[k + 2] = (byte)Math.Clamp(R * 255, 0, 255);
                px[k + 3] = (byte)Math.Clamp(a * 255, Math.Max(px[k], Math.Max(px[k + 1], px[k + 2])), 255);
            }
        });
        return BitmapSource.Create(n, n, 96, 96, PixelFormats.Pbgra32, null, px, n * 4);
    }

    private static BitmapSource Freeze(BitmapSource b)
    {
        b.Freeze();
        return b;
    }

    // ---------------------------------------------------------------- Spiralgalax

    private static BitmapSource RenderSpiral(int m)
    {
        const double ext = 1.15;
        var b = new Buf(Tex, ext);
        int arms = 2;
        double pitch = (m is 33 or 101 or 74 ? 22 : m is 31 or 81 ? 13 : 16) * AstroMath.Deg, k = 1 / Math.Tan(pitch);
        int n = b.N;
        var armMap = new float[n * n];
        var clumpMap = new float[n * n];
        var diskMap = new float[n * n];
        Parallel.For(0, n, iy =>
        {
            double y = b.X(iy);
            for (int ix = 0; ix < n; ix++)
            {
                double x = b.X(ix);
                double r = Math.Sqrt(x * x + y * y) + 1e-6, th = Math.Atan2(y, x);
                double w1 = Fbm(x * 2.5, y * 2.5, m) - 0.5, w2 = Fbm(x * 6, y * 6, m + 3) - 0.5;
                double phase = arms * (th - k * Math.Log(r / 0.05)) + w1 * 2.6 + w2 * 1.2;
                double arm = Math.Pow(0.5 + 0.5 * Math.Cos(phase), 4);
                double edge = Math.Clamp((1.1 - r) / 0.35, 0, 1);
                double disk = Math.Exp(-r / 0.24) * edge;
                double old = disk * 0.5;
                double clump = Fbm(x * 14, y * 14, m + 5), grain = Fbm(x * 40, y * 40, m + 6, 3);
                double young = disk * arm * (0.3 + 1.6 * Math.Pow(clump, 2.5)) * (0.6 + 0.8 * grain) * (1 - Math.Exp(-(r / 0.22) * (r / 0.22))) * 2.0;
                double dust = Math.Pow(0.5 + 0.5 * Math.Cos(phase + 0.85), 6) * (0.5 + Fbm(x * 16, y * 16, m + 9, 4))
                              * Math.Clamp((r - 0.14) / 0.12, 0, 1) * Math.Clamp((1.0 - r) / 0.3, 0, 1);
                double t = Math.Exp(-dust * 1.3);
                int o = iy * n + ix;
                b.Add(o, (old + young * 0.60) * t, (old * 0.85 + young * 0.74) * t, (old * 0.62 + young * 1.0) * t);
                b.Dark[o] = (float)Math.Clamp((1 - t) * Math.Min(1, disk * 8), 0, 1);
                armMap[o] = (float)arm; clumpMap[o] = (float)clump; diskMap[o] = (float)disk;
            }
        });
        // Rosa stjärnbildningsområden (glödande vätgas) där armarna är som tätast.
        var rnd = new Random(m * 7349 + 11);
        for (int made = 0, tries = 0; made < 260 && tries < 30000; tries++)
        {
            double px = (rnd.NextDouble() * 2 - 1) * 1.05, py = (rnd.NextDouble() * 2 - 1) * 1.05;
            double rr = Math.Sqrt(px * px + py * py);
            int ix = Math.Clamp((int)((px / ext + 1) / 2 * n), 0, n - 1), iy = Math.Clamp((int)((py / ext + 1) / 2 * n), 0, n - 1);
            int o = iy * n + ix;
            if (rr < 0.15 || rr > 1.0 || armMap[o] < 0.55 || rnd.NextDouble() > clumpMap[o] * 1.3) continue;
            made++;
            double s = 0.003 + rnd.NextDouble() * 0.005;
            double fl = diskMap[o] * 2.0 * 2 * Math.PI * s * s * Math.Pow(n / (2 * ext), 2);
            b.Splat(px, py, s, fl, fl * 0.42, fl * 0.6);
        }
        // Enstaka ljusa, blåvita stjärnhopar längs armarna.
        for (int made = 0, tries = 0; made < 500 && tries < 40000; tries++)
        {
            double px = (rnd.NextDouble() * 2 - 1) * 1.05, py = (rnd.NextDouble() * 2 - 1) * 1.05;
            int ix = Math.Clamp((int)((px / ext + 1) / 2 * n), 0, n - 1), iy = Math.Clamp((int)((py / ext + 1) / 2 * n), 0, n - 1);
            int o = iy * n + ix;
            if (armMap[o] < 0.4 || rnd.NextDouble() > armMap[o]) continue;
            made++;
            double s = 0.0022;
            double fl = diskMap[o] * (0.6 + rnd.NextDouble() * 1.5) * 2 * Math.PI * s * s * Math.Pow(n / (2 * ext), 2);
            b.Splat(px, py, s, fl * 0.8, fl * 0.9, fl * 1.1);
        }
        return ToBitmap(b, 10);
    }

    /// <summary>Galaxens ljusa kärna av gamla, gulaktiga stjärnor (de Vaucouleurs profil) – rund från alla håll.</summary>
    private static BitmapSource RenderBulge(int m)
    {
        var b = new Buf(384, 0.6);
        double re = m is 104 or 31 ? 0.11 : 0.085;
        int n = b.N;
        Parallel.For(0, n, iy =>
        {
            double y = b.X(iy);
            for (int ix = 0; ix < n; ix++)
            {
                double x = b.X(ix);
                double r = Math.Sqrt(x * x + y * y) + 1e-6;
                double v = Math.Exp(-7.67 * (Math.Pow(r / re, 0.25) - 1));
                b.Add(iy * n + ix, v, v * 0.86, v * 0.66);
            }
        });
        return ToBitmap(b, 10, 1.4);
    }

    // ---------------------------------------------------------------- Elliptisk galax

    private static BitmapSource RenderElliptical(int m, double ratio)
    {
        var b = new Buf(Tex, 1.15);
        int n = b.N;
        double q = Math.Max(ratio, 0.3);
        Parallel.For(0, n, iy =>
        {
            double y = b.X(iy);
            for (int ix = 0; ix < n; ix++)
            {
                double x = b.X(ix);
                double r = Math.Sqrt(x * x + (y / q) * (y / q)) + 1e-6;
                double v = Math.Exp(-7.67 * (Math.Pow(r / 0.22, 0.25) - 1)) * Math.Clamp((1.12 - r) / 0.3, 0, 1);
                // Lite gulare i mitten, blekare ut mot kanten.
                double warm = Math.Clamp(1 - r, 0, 1);
                b.Add(iy * n + ix, v, v * (0.84 + 0.04 * (1 - warm)), v * (0.64 + 0.1 * (1 - warm)));
            }
        });
        // Klotformiga hopar som svärmar kring galaxen.
        var rnd = new Random(m * 31 + 5);
        for (int i = 0; i < 160; i++)
        {
            double rad = 0.25 + Math.Pow(rnd.NextDouble(), 1.5) * 0.8, a = rnd.NextDouble() * 2 * Math.PI;
            double fl = 0.5 * (0.5 + rnd.NextDouble());
            b.Splat(rad * Math.Cos(a), rad * Math.Sin(a) * q, 0.002, fl, fl * 0.92, fl * 0.8);
        }
        return ToBitmap(b, 40);
    }

    // ---------------------------------------------------------------- Klotformig stjärnhop

    private static BitmapSource RenderGlobular(int m)
    {
        var b = new Buf(1024, 1.0);
        int n = b.N;
        const double a = 0.16;
        // Det ljus från stjärnor som är för många och för svaga för att skiljas åt (Plummer-profil).
        Parallel.For(0, n, iy =>
        {
            double y = b.X(iy);
            for (int ix = 0; ix < n; ix++)
            {
                double x = b.X(ix);
                double r2 = (x * x + y * y) / (a * a);
                double v = 0.4 / ((1 + r2) * (1 + r2)) * Math.Clamp((1.0 - Math.Sqrt(x * x + y * y)) / 0.15, 0, 1);
                b.Add(iy * n + ix, v, v * 0.92, v * 0.8);
            }
        });
        var rnd = new Random(m * 13 + 1);
        for (int made = 0, tries = 0; made < 14000 && tries < 60000; tries++)
        {
            double u = rnd.NextDouble() * 0.995;
            double rad = a / Math.Sqrt(Math.Pow(u, -2.0 / 3) - 1);
            if (rad > 1.2) continue;
            double x = Gauss(rnd), y = Gauss(rnd), z = Gauss(rnd), len = Math.Sqrt(x * x + y * y + z * z);
            double px = x / len * rad, py = y / len * rad;
            if (Math.Abs(px) >= 0.97 || Math.Abs(py) >= 0.97) continue;
            made++;
            double t = rnd.NextDouble();
            double fl = (t < 0.11 ? 3 : 0.5 + Math.Pow(rnd.NextDouble(), 3) * 2) * 1.2;
            if (t < 0.08) b.Splat(px, py, 0.0016, fl, fl * 0.66, fl * 0.42);            // röda jättar
            else if (t < 0.11) b.Splat(px, py, 0.0016, fl * 0.7, fl * 0.8, fl);         // blå eftersläntrare
            else b.Splat(px, py, 0.0014, fl, fl * 0.93, fl * 0.82);
        }
        return ToBitmap(b, 7);
    }

    // ---------------------------------------------------------------- Gasnebulosa

    private static BitmapSource RenderNebula(int m)
    {
        var b = new Buf(Tex, 1.0);
        int n = b.N;
        int seed = m * 3 + 1;
        var rnd = new Random(seed);
        // Några huvudmoln ger den övergripande formen – aldrig ett klot.
        var lobes = new (double X, double Y, double S, double Q, double A, double W)[6];
        for (int i = 0; i < lobes.Length; i++)
            lobes[i] = (Gauss(rnd) * 0.25, Gauss(rnd) * 0.25, 0.2 + rnd.NextDouble() * 0.25, 0.5 + rnd.NextDouble() * 0.5,
                        rnd.NextDouble() * Math.PI, 0.5 + rnd.NextDouble());
        Parallel.For(0, n, iy =>
        {
            double y = b.X(iy);
            for (int ix = 0; ix < n; ix++)
            {
                double x = b.X(ix);
                double r = Math.Sqrt(x * x + y * y);
                double env = 0;
                foreach (var (lx, ly, s, q, ang, w) in lobes)
                {
                    double ca = Math.Cos(ang), sa = Math.Sin(ang);
                    double uu = (x - lx) * ca + (y - ly) * sa, vv = (-(x - lx) * sa + (y - ly) * ca) / q;
                    env += Math.Exp(-(uu * uu + vv * vv) / (2 * s * s)) * w;
                }
                env *= Math.Clamp((1.0 - r) / 0.25, 0, 1);
                if (env < 1e-4) continue;
                double nn = WarpFbm(x, y, seed, 2.2);
                double fil = Math.Pow(Math.Clamp((nn - 0.35) / 0.4, 0, 1), 1.6);
                double ridge = Math.Pow(1 - Math.Abs(Fbm(x * 5, y * 5, seed + 7) * 2 - 1), 6);
                double ha = env * (fil * 1.2 + ridge * 0.5);
                double core = Math.Exp(-(x * x + y * y) / (2 * 0.12 * 0.12));
                double o3 = env * core * (0.6 + fil) * 1.3;
                double dust = Math.Clamp((Fbm(x * 3.2 + 1, y * 3.2, seed + 11, 6) - 0.52) / 0.12, 0, 1) * (1 - 0.6 * core);
                double t = Math.Exp(-dust * 2.2);
                int o = iy * n + ix;
                // Vätgas lyser rosaröd, syre blågrönt nära de heta stjärnorna i mitten.
                b.Add(o, (ha + o3 * 0.35) * t, (ha * 0.28 + o3 * 0.9) * t, (ha * 0.42 + o3 * 0.85) * t);
                b.Dark[o] = (float)Math.Clamp((1 - t) * Math.Min(1, env * 2), 0, 1);
            }
        });
        double unit = 2 * Math.PI * Math.Pow(n / 2.0, 2) * 0.0025 * 0.0025;
        // De unga, heta stjärnorna som får gasen att lysa (i Orionnebulosan: Trapezet) och fler stjärnor i molnet.
        for (int i = 0; i < 160; i++)
        {
            double px = Gauss(rnd) * 0.35, py = Gauss(rnd) * 0.35, fl = Math.Pow(rnd.NextDouble(), 4) * 3 + 0.05;
            if (i < 4) { px = Gauss(rnd) * 0.02; py = Gauss(rnd) * 0.02; fl = 6; }
            if (Math.Abs(px) > 0.95 || Math.Abs(py) > 0.95) continue;
            fl *= unit;
            b.Splat(px, py, 0.0025, fl * 0.9, fl * 0.95, fl);
        }
        return ToBitmap(b, 8);
    }

    // ---------------------------------------------------------------- Planetarisk nebulosa

    private static BitmapSource RenderPlanetary(int m, double ratio)
    {
        var b = new Buf(Tex, 1.0);
        int n = b.N;
        Parallel.For(0, n, iy =>
        {
            double y = b.X(iy);
            for (int ix = 0; ix < n; ix++)
            {
                double x = b.X(ix);
                double y2 = y / ratio, rho = Math.Sqrt(x * x + y2 * y2);
                // Ljuset från ett skal av gas: längden av siktlinjen genom skalet. Därför är kanten ljusast – en ring.
                double Shell(double ri, double ro) =>
                    2 * (Math.Sqrt(Math.Max(0, ro * ro - rho * rho)) - Math.Sqrt(Math.Max(0, ri * ri - rho * rho)));
                double clump = 0.6 + 0.8 * Fbm(x * 8, y * 8, m + 3);
                double rays = 0.7 + 0.6 * Fbm(Math.Atan2(y2, x) * 6, rho * 2, m + 5);
                double red = Shell(0.64, 0.8) * clump * rays * Math.Pow(Math.Clamp(rho / 0.8, 0, 1), 3) * 1.6;
                double teal = Shell(0.4, 0.64) * clump * 0.45 + Shell(0, 0.4) * 0.08;
                double halo = Math.Exp(-rho * rho / (2 * 0.55 * 0.55)) * 0.05;
                b.Add(iy * n + ix, red + teal * 0.25 + halo, red * 0.25 + teal * 0.9 + halo * 0.5, red * 0.35 + teal * 0.85 + halo * 0.8);
            }
        });
        // Den vita dvärgen i mitten – resten av stjärnan som kastade av sig gasen.
        double fl = 8 * 2 * Math.PI * Math.Pow(0.006 * n / 2, 2);
        b.Splat(0, 0, 0.006, fl, fl, fl);
        return ToBitmap(b, 4);
    }

    // ---------------------------------------------------------------- Supernovarest (Krabbnebulosan)

    private static BitmapSource RenderRemnant(int m, double ratio)
    {
        var b = new Buf(Tex, 1.0);
        int n = b.N;
        Parallel.For(0, n, iy =>
        {
            double y = b.X(iy);
            for (int ix = 0; ix < n; ix++)
            {
                double x = b.X(ix);
                double y2 = y / ratio, rho = Math.Sqrt(x * x + y2 * y2);
                double env = Math.Clamp((0.95 - rho) / 0.2, 0, 1);
                if (env <= 0) continue;
                // Rödorange trådar av gas som slungades ut 1054, och ett blåvitt sken inuti från pulsaren.
                double ridge = Math.Pow(1 - Math.Abs(WarpFbm(x, y, m + 21, 2.6) * 2 - 1), 9);
                double ridge2 = Math.Pow(1 - Math.Abs(Fbm(x * 9, y * 9, m + 23) * 2 - 1), 12);
                double fil = (ridge * 1.3 + ridge2 * 0.6) * env * (0.4 + 0.6 * Math.Clamp(rho / 0.6, 0, 1));
                double syn = Math.Exp(-rho * rho / (2 * 0.32 * 0.32)) * 0.35;
                b.Add(iy * n + ix, fil * 1.0 + syn * 0.6, fil * 0.45 + syn * 0.7, fil * 0.25 + syn * 1.0);
            }
        });
        double fl = 4 * 2 * Math.PI * Math.Pow(0.004 * n / 2, 2);
        b.Splat(0.02, -0.01, 0.004, fl, fl, fl);
        return ToBitmap(b, 6);
    }

    // ---------------------------------------------------------------- Öppen stjärnhop

    private void MakeClusterStars(DeepSkyObject d)
    {
        var r = new Random(d.M * 7349 + 11);
        int n = d.Kind == DsoKind.StarCloud ? 1500 : d.Kind is DsoKind.DoubleStar ? 2 : d.Kind == DsoKind.Asterism ? 5 : 220;
        var blue = Color.FromRgb(170, 200, 255);
        var white = Color.FromRgb(255, 245, 230);
        var orange = Color.FromRgb(255, 190, 130);
        for (int i = 0; i < n; i++)
        {
            double rad = Math.Pow(r.NextDouble(), 0.7);
            double x = Gauss(r), y = Gauss(r), z = Gauss(r), m = Math.Sqrt(x * x + y * y + z * z);
            double t = r.NextDouble();
            var c = t < 0.7 ? blue : t < 0.9 ? white : orange;
            double flux = Math.Pow(r.NextDouble(), 3) * 6 + 0.15;
            var local = new Vec3(x / m * rad, y / m * rad, z / m * rad);
            _stars.Add((_ax * local.X + _ay * local.Y + _az * local.Z, c, flux));
        }
    }

    /// <summary>Plejaderna lyser upp ett blått stoftmoln de passerar (reflektionsnebulosa) – tunna, strimmiga slöjor.</summary>
    private static BitmapSource RenderReflection(int m)
    {
        var b = new Buf(512, 1.0);
        int n = b.N;
        Parallel.For(0, n, iy =>
        {
            double y = b.X(iy);
            for (int ix = 0; ix < n; ix++)
            {
                double x = b.X(ix);
                double r = Math.Sqrt(x * x + y * y);
                double env = Math.Exp(-r * r / (2 * 0.35 * 0.35));
                // Strimmor: bruset dras ut åt ett håll.
                double s = Math.Pow(WarpFbm(x * 0.6 + y * 0.8, (y * 0.6 - x * 0.8) * 3, m, 2.0), 2.2);
                double v = env * s;
                b.Add(iy * n + ix, v * 0.45, v * 0.62, v * 1.0);
            }
        });
        return ToBitmap(b, 5, 0.6);
    }
}
