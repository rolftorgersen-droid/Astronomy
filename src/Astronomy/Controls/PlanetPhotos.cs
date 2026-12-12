using System.IO;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Astronomy.Controls;

/// <summary>
/// Riktiga foton av planeterna och månen från rymdsonder och Hubble (NASA, fria att använda), som visas i Flyg dit
/// när man kommer fram. Bilderna ligger i <c>Assets/PlanetPhotos</c>; <c>credits.tsv</c> anger hur stor del av bildens
/// halva bredd som skivan upptar (så att fotot får planetens riktiga storlek) och vem som tagit bilden.
/// </summary>
public static class PlanetPhotos
{
    public sealed record Info(string Id, string NasaId, double DiskFraction, string Credit, string Url);

    private static Dictionary<string, Info>? _index;
    private static readonly Dictionary<string, BitmapSource?> Cache = new();
    private static readonly object Lock = new();

    private static Dictionary<string, Info> Index
    {
        get
        {
            lock (Lock)
            {
                if (_index is not null) return _index;
                var d = new Dictionary<string, Info>();
                try
                {
                    using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Astronomy.PlanetPhotos.credits.tsv");
                    if (s is not null)
                    {
                        using var r = new StreamReader(s);
                        while (r.ReadLine() is { } line)
                        {
                            if (line.Length == 0 || line.StartsWith('#')) continue;
                            var f = line.Split('\t');
                            if (f.Length < 5) continue;
                            if (!double.TryParse(f[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double frac)) continue;
                            d[f[0]] = new Info(f[0], f[1], frac, f[3], f[4]);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Infrastructure.Log.Error("Bildlistan för planeterna kunde inte läsas", ex);
                }
                _index = d;
                return d;
            }
        }
    }

    /// <summary>Uppgifter om fotot av planeten (t.ex. "jupiter"), eller null om det saknas.</summary>
    public static Info? For(string id) => Index.TryGetValue(id, out var i) ? i : null;

    /// <summary>
    /// Fotot som bild där planetskivan är ogenomskinlig och den svarta rymden runt omkring genomskinlig.
    /// Null om fotot saknas eller inte går att läsa.
    /// </summary>
    public static BitmapSource? Load(string id)
    {
        lock (Lock)
        {
            if (Cache.TryGetValue(id, out var cached)) return cached;
        }
        BitmapSource? result = null;
        try
        {
            if (For(id) is { } info)
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Astronomy.PlanetPhotos.{id}.jpg");
                if (s is not null)
                {
                    var dec = new JpegBitmapDecoder(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    var src = new FormatConvertedBitmap(dec.Frames[0], PixelFormats.Bgra32, null, 0);
                    int w = src.PixelWidth, h = src.PixelHeight;
                    var px = new byte[w * h * 4];
                    src.CopyPixels(px, w * 4, 0);
                    double cx = (w - 1) / 2.0, cy = (h - 1) / 2.0, rDisk = info.DiskFraction * w / 2;
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            int i = (y * w + x) * 4;
                            // Inne på skivan täcker planeten stjärnorna bakom (även nattsidan); utanför följer genomskinligheten ljuset (ringar).
                            double dist = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                            double inside = Math.Clamp((rDisk - dist) / 3 + 0.5, 0, 1);
                            byte lum = Math.Max(px[i], Math.Max(px[i + 1], px[i + 2]));
                            byte a = (byte)Math.Max(lum, inside * 255);
                            px[i + 3] = a;
                            // Förmultiplicerade färger får inte vara större än genomskinligheten.
                            px[i] = Math.Min(px[i], a); px[i + 1] = Math.Min(px[i + 1], a); px[i + 2] = Math.Min(px[i + 2], a);
                        }
                    var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4);
                    bmp.Freeze();
                    result = bmp;
                }
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Log.Error($"Fotot av {id} kunde inte läsas", ex);
            result = null;
        }
        lock (Lock) Cache[id] = result;
        return result;
    }
}
