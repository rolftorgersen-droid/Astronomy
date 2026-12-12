using System.IO;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Astronomy.Controls;

/// <summary>
/// Riktiga bilder av Messierobjekt (ESA/Hubble, ESO och NOIRLab, alla CC BY 4.0) som visas i Flyg dit när man ser objektet ungefär från jordens håll.
/// Bilderna ligger i <c>Assets/Dso</c>: norr uppåt, öster åt vänster (som på himlen), svart himmel och mjuk kant.
/// <c>credits.tsv</c> anger för varje objekt bildens bredd i bågminuter och vem som tagit den.
/// </summary>
public static class DsoPhotos
{
    public sealed record Info(int M, string Id, double WidthArcmin, string Credit, string Url, string Source);

    private static Dictionary<int, Info>? _index;
    private static readonly Dictionary<int, BitmapSource?> Cache = new();
    private static readonly object Lock = new();

    private static Dictionary<int, Info> Index
    {
        get
        {
            lock (Lock)
            {
                if (_index is not null) return _index;
                var d = new Dictionary<int, Info>();
                try
                {
                    using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Astronomy.Dso.credits.tsv");
                    if (s is not null)
                    {
                        using var r = new StreamReader(s);
                        while (r.ReadLine() is { } line)
                        {
                            if (line.StartsWith('#') || line.Length == 0) continue;
                            var f = line.Split('\t');
                            if (f.Length < 5 || !int.TryParse(f[0], out int m)) continue;
                            if (!double.TryParse(f[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double w)) continue;
                            d[m] = new Info(m, f[1], w, f[3], f[4], f.Length > 5 && f[5].Length > 0 ? f[5] : "ESA/Hubble");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Infrastructure.Log.Error("Bildlistan för Messierobjekten kunde inte läsas", ex);
                }
                _index = d;
                return d;
            }
        }
    }

    /// <summary>Uppgifter om bilden för Messierobjektet, eller null om det saknas en bild.</summary>
    public static Info? For(int m) => Index.TryGetValue(m, out var i) ? i : null;

    /// <summary>
    /// Bilden som genomskinlig ljusbild (svart blir genomskinligt), fryst så att den kan användas från alla trådar.
    /// Null om bilden saknas eller inte går att läsa.
    /// </summary>
    public static BitmapSource? Load(int m)
    {
        lock (Lock)
        {
            if (Cache.TryGetValue(m, out var cached)) return cached;
        }
        BitmapSource? result = null;
        try
        {
            if (For(m) is not null)
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Astronomy.Dso.m{m}.jpg");
                if (s is not null)
                {
                    var dec = new JpegBitmapDecoder(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    var src = new FormatConvertedBitmap(dec.Frames[0], PixelFormats.Bgra32, null, 0);
                    int w = src.PixelWidth, h = src.PixelHeight;
                    var px = new byte[w * h * 4];
                    src.CopyPixels(px, w * 4, 0);
                    // Ljuset blir genomskinlighet: svart rymd syns inte, och bilden läggs ovanpå det som finns bakom.
                    for (int i = 0; i < px.Length; i += 4)
                        px[i + 3] = Math.Max(px[i], Math.Max(px[i + 1], px[i + 2]));
                    var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4);
                    bmp.Freeze();
                    result = bmp;
                }
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Log.Error($"Bilden av M{m} kunde inte läsas", ex);
            result = null;
        }
        lock (Lock) Cache[m] = result;
        return result;
    }
}
