using System.Globalization;
using System.Reflection;

namespace Astronomy.Astro;

public enum DsoKind { Galaxy, GlobularCluster, OpenCluster, PlanetaryNebula, Nebula, ClusterNebula, SupernovaRemnant, StarCloud, Asterism, DoubleStar }

/// <summary>Ett objekt i Messiers katalog (1774–1781): nebulosor, stjärnhopar och galaxer.</summary>
public sealed class DeepSkyObject
{
    public int M { get; init; }
    public string Other { get; init; } = "";
    public double RaDeg { get; init; }
    public double DecDeg { get; init; }
    public DsoKind Kind { get; init; }
    public string Con { get; init; } = "";
    public double Mag { get; init; } = double.NaN;
    /// <summary>Största utsträckning i bågminuter.</summary>
    public double SizeArcmin { get; init; } = double.NaN;
    public double Size2Arcmin { get; init; } = double.NaN;
    /// <summary>Positionsvinkel för storaxeln, grader från norr mot öster (NaN = okänd).</summary>
    public double AngleDeg { get; init; } = double.NaN;
    public string Swedish { get; init; } = "";
    /// <summary>Avstånd i ljusår (0 = okänt i programmet).</summary>
    public double DistLy { get; init; }
    public string Note { get; init; } = "";
    public Vec3 Dir { get; init; }

    public string Code => $"M{M}";
    public string DisplayName => Swedish.Length > 0 ? $"{Code} {Swedish}" : Other.Length > 0 ? $"{Code} ({Other})" : Code;

    public string KindName => Kind switch
    {
        DsoKind.Galaxy => "Galax",
        DsoKind.GlobularCluster => "Klotformig stjärnhop",
        DsoKind.OpenCluster => "Öppen stjärnhop",
        DsoKind.PlanetaryNebula => "Planetarisk nebulosa",
        DsoKind.Nebula => "Emissionsnebulosa",
        DsoKind.ClusterNebula => "Stjärnhop med nebulosa",
        DsoKind.SupernovaRemnant => "Supernovarest",
        DsoKind.StarCloud => "Stjärnmoln i Vintergatan",
        DsoKind.Asterism => "Asterism (liten stjärngrupp)",
        DsoKind.DoubleStar => "Dubbelstjärna",
        _ => "",
    };
}

public static class DeepSky
{
    // Svenska namn, avstånd (ljusår) och en kort kommentar för de mest kända objekten.
    private static readonly Dictionary<int, (string Name, double Ly, string Note)> Known = new()
    {
        [1] = ("Krabbnebulosan", 6500, "Resterna av en supernova som kinesiska astronomer såg år 1054. I mitten snurrar en pulsar 30 varv per sekund."),
        [2] = ("", 37500, ""), [3] = ("", 33900, ""), [4] = ("", 7200, "En av de närmaste klotformiga stjärnhoparna."),
        [5] = ("", 24500, ""), [6] = ("Fjärilshopen", 1600, ""), [7] = ("Ptolemaios hop", 980, "Beskrevs redan av Ptolemaios år 130 e.Kr."),
        [8] = ("Lagunnebulosan", 4100, "Ett stjärnbildningsområde som syns med blotta ögat i en mörk sommarnatt."),
        [11] = ("Vildandshopen", 6200, ""), [13] = ("Herkuleshopen", 22200, "Det norra halvklotets finaste klotformiga hop, med flera hundratusen stjärnor. Hit skickades Arecibo-meddelandet 1974."),
        [15] = ("", 33600, ""), [16] = ("Örnnebulosan", 7000, "Här finns Skapelsens pelare, som Hubble fotograferade 1995."),
        [17] = ("Omeganebulosan", 5500, ""), [20] = ("Trifidnebulosan", 4100, ""), [22] = ("", 10600, ""),
        [24] = ("Skyttens stjärnmoln", 10000, ""), [27] = ("Hantelnebulosan", 1360, "Den första planetariska nebulosan som upptäcktes (1764)."),
        [31] = ("Andromedagalaxen", 2_500_000, "Den närmaste stora galaxen och det mest avlägsna man lätt ser med blotta ögat. Den närmar sig oss och kolliderar med Vintergatan om ≈ 4,5 miljarder år."),
        [32] = ("", 2_500_000, "Satellitgalax till Andromedagalaxen."), [33] = ("Triangelgalaxen", 2_730_000, ""),
        [35] = ("", 2800, ""), [36] = ("", 4100, ""), [37] = ("", 4500, ""), [38] = ("", 4200, ""),
        [42] = ("Orionnebulosan", 1344, "Det närmaste stora stjärnbildningsområdet. Här föds stjärnor just nu – och protoplanetära skivor har fotograferats runt flera av dem."),
        [43] = ("de Mairans nebulosa", 1600, ""), [44] = ("Krubban", 577, "Syns som en dimfläck med blotta ögat. Galileo såg 1609 att den består av stjärnor."),
        [45] = ("Plejaderna", 444, "Sjustjärnan – en ung stjärnhop (≈ 100 miljoner år) med blåvita stjärnor. De flesta ser 6–7 stjärnor med blotta ögat."),
        [46] = ("", 5400, ""), [47] = ("", 1600, ""), [51] = ("Strömvirvelgalaxen", 23_000_000, "En spiralgalax som drar i en mindre granngalax."),
        [57] = ("Ringnebulosan", 2570, "En planetarisk nebulosa – så kommer solen att se ut om ≈ 6 miljarder år."),
        [63] = ("Solrosgalaxen", 29_000_000, ""), [64] = ("Svarta ögat-galaxen", 17_000_000, ""),
        [65] = ("", 35_000_000, ""), [66] = ("", 36_000_000, ""), [67] = ("", 2700, "En av de äldsta öppna stjärnhoparna, ≈ 4 miljarder år."),
        [76] = ("Lilla hantelnebulosan", 2500, ""), [77] = ("", 47_000_000, ""),
        [78] = ("", 1600, "En reflexionsnebulosa – stoft som speglar ljuset från närliggande stjärnor."),
        [81] = ("Bodes galax", 11_800_000, ""), [82] = ("Cigarrgalaxen", 12_000_000, "En galax med explosiv stjärnbildning, utlöst av närkontakt med M81."),
        [83] = ("Södra snurrhjulsgalaxen", 15_000_000, ""),
        [87] = ("Virgo A", 53_500_000, "En jättelik elliptisk galax. Event Horizon Telescope fotograferade 2019 skuggan av dess svarta hål på 6,5 miljarder solmassor."),
        [92] = ("", 26_700, ""), [97] = ("Ugglenebulosan", 2030, ""),
        [101] = ("Snurrhjulsgalaxen", 21_000_000, ""), [104] = ("Sombrerogalaxen", 31_000_000, ""),
        [106] = ("", 23_700_000, ""), [110] = ("", 2_690_000, "Satellitgalax till Andromedagalaxen."),
    };

    private static List<DeepSkyObject>? _all;
    public static IReadOnlyList<DeepSkyObject> All => _all ??= Load();

    private static List<DeepSkyObject> Load()
    {
        var list = new List<DeepSkyObject>(110);
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Astronomy.Data.messier.tsv")
                ?? throw new InvalidOperationException("Messierdata saknas i programmet.");
            using var reader = new StreamReader(stream);
            var ci = CultureInfo.InvariantCulture;
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                var f = line.Split('\t');
                if (f.Length < 10) continue;
                int m = int.Parse(f[0], ci);
                double ra = double.Parse(f[2], ci), dec = double.Parse(f[3], ci);
                Known.TryGetValue(m, out var k);
                var kind = f[4] switch
                {
                    "Gxy" => DsoKind.Galaxy, "GC" => DsoKind.GlobularCluster, "OC" => DsoKind.OpenCluster,
                    "PN" => DsoKind.PlanetaryNebula, "Neb" => m == 1 ? DsoKind.SupernovaRemnant : DsoKind.Nebula,
                    "OC+Neb" => DsoKind.ClusterNebula, "GxyCld" => DsoKind.StarCloud, "Ast" => DsoKind.Asterism, "**" => DsoKind.DoubleStar,
                    _ => DsoKind.Nebula,
                };
                list.Add(new DeepSkyObject
                {
                    M = m, Other = f[1], RaDeg = ra, DecDeg = dec, Kind = kind, Con = f[5],
                    Mag = Num(f[6]), SizeArcmin = Num(f[7]), Size2Arcmin = Num(f[8]), AngleDeg = Num(f[9]),
                    Swedish = k.Name ?? "", DistLy = k.Ly, Note = k.Note ?? "",
                    Dir = Vec3.FromSpherical(ra, dec),
                });
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Log.Error("Messierkatalogen kunde inte läsas", ex);
        }
        return list;

        static double Num(string s) =>
            s.Length > 0 && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.NaN;
    }

    /// <summary>Hittar ett objekt från "M42", "m 42", "42" eller det svenska namnet.</summary>
    public static DeepSkyObject? Find(string q)
    {
        q = q.Trim();
        var s = q.Replace(" ", "");
        if (s.Length > 1 && (s[0] == 'M' || s[0] == 'm') && int.TryParse(s[1..], out var n))
            return All.FirstOrDefault(d => d.M == n);
        return All.FirstOrDefault(d => d.Swedish.Length > 0 && d.Swedish.Equals(q, StringComparison.OrdinalIgnoreCase))
            ?? All.FirstOrDefault(d => d.Other.Replace(" ", "").Equals(s, StringComparison.OrdinalIgnoreCase))
            ?? All.FirstOrDefault(d => d.Swedish.Length > 0 && d.Swedish.StartsWith(q, StringComparison.OrdinalIgnoreCase));
    }
}
