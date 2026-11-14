using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>
/// Vintergatan som bakgrund: ESO:s panorama över hela himlen (ESO/S. Brunier, CC BY 4.0) i galaktiska koordinater.
/// För varje bildpunkt på skärmen räknas riktningen ut, vrids till galaktiska koordinater och hämtas ur panoramat.
/// </summary>
public static class MilkyWay
{
    private static byte[]? _px;
    private static int _w, _h;
    private static bool _tried;

    /// <summary>Ekvatoriellt J2000 → galaktiskt (IAU 1958, i J2000).</summary>
    private static readonly Mat3 ToGalactic = new(
        -0.0548755604, -0.8734370902, -0.4838350155,
         0.4941094279, -0.4448296300, 0.7469822445,
        -0.8676661490, -0.1980763734, 0.4559837762);

    private static bool Load()
    {
        if (_tried) return _px is not null;
        _tried = true;
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Astronomy.Sky.milkyway.jpg");
            if (s is null) return false;
            var dec = BitmapDecoder.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            var src = new FormatConvertedBitmap(dec.Frames[0], PixelFormats.Bgra32, null, 0);
            _w = src.PixelWidth; _h = src.PixelHeight;
            _px = new byte[_w * _h * 4];
            src.CopyPixels(_px, _w * 4, 0);
            return true;
        }
        catch (Exception) { _px = null; return false; }
    }

    /// <summary>
    /// Fyller en bild med Vintergatan sedd längs strålar från kameran. <paramref name="ray"/> ger riktningen
    /// (ekvatoriell J2000, enhetsvektor) för en bildpunkt, eller null där inget ska ritas, samt en ljusfaktor 0–1.
    /// </summary>
    public static WriteableBitmap? Render(int width, int height, Func<double, double, (Vec3 Dir, double Light)?> ray,
        double brightness, bool night, WriteableBitmap? reuse = null)
    {
        if (!Load() || width < 2 || height < 2) return null;
        var bmp = reuse is not null && reuse.PixelWidth == width && reuse.PixelHeight == height
            ? reuse : new WriteableBitmap(width, height, 96, 96, PixelFormats.Pbgra32, null);
        var buf = new byte[width * height * 4];
        var px = _px!;
        int w = _w, h = _h;
        Parallel.For(0, height, j =>
        {
            for (int i = 0; i < width; i++)
            {
                var r = ray(i + 0.5, j + 0.5);
                if (r is not { } rr || rr.Light <= 0) continue;
                var g = ToGalactic.Apply(rr.Dir);
                double l = Math.Atan2(g.Y, g.X);                 // galaktisk longitud
                double b = Math.Asin(Math.Clamp(g.Z, -1, 1));    // galaktisk latitud
                double u = 0.5 - l / (2 * Math.PI);              // longituden ökar åt vänster i panoramat
                double v = 0.5 - b / Math.PI;
                u -= Math.Floor(u);
                // Bilinjär hämtning
                double fx = u * w - 0.5, fy = Math.Clamp(v * (h - 1), 0, h - 1);
                int x0 = (int)Math.Floor(fx), y0 = (int)fy;
                double tx = fx - x0, ty = fy - y0;
                int x1 = (x0 + 1) % w; x0 = (x0 % w + w) % w;
                int y1 = Math.Min(h - 1, y0 + 1);
                int a00 = (y0 * w + x0) * 4, a10 = (y0 * w + x1) * 4, a01 = (y1 * w + x0) * 4, a11 = (y1 * w + x1) * 4;
                double S(int k) => (px[a00 + k] * (1 - tx) + px[a10 + k] * tx) * (1 - ty) + (px[a01 + k] * (1 - tx) + px[a11 + k] * tx) * ty;
                double k2 = brightness * rr.Light;
                double B = S(0) * k2, G = S(1) * k2, R = S(2) * k2;
                if (night) { double lum = 0.3 * R + 0.59 * G + 0.11 * B; R = lum * 1.1; G = lum * 0.1; B = lum * 0.06; }
                int o = (j * width + i) * 4;
                // Additivt sken: alfa = det ljusaste färgvärdet, så att bilden lägger ljus på himlen utan att mörka den.
                double a = Math.Clamp(Math.Max(R, Math.Max(G, B)), 0, 255);
                buf[o] = (byte)Math.Clamp(B, 0, 255);
                buf[o + 1] = (byte)Math.Clamp(G, 0, 255);
                buf[o + 2] = (byte)Math.Clamp(R, 0, 255);
                buf[o + 3] = (byte)a;
            }
        });
        bmp.WritePixels(new Int32Rect(0, 0, width, height), buf, width * 4, 0);
        return bmp;
    }
}
