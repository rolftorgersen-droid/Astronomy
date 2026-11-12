using System.Reflection;

namespace Astronomy.Astro;

/// <summary>En av de 88 stjärnbilderna som IAU fastställde 1922.</summary>
public sealed class Constellation
{
    public required string Abbr { get; init; }
    public required string Latin { get; init; }
    public required string Swedish { get; init; }
    /// <summary>Linjerna som index i stjärnkatalogen.</summary>
    public required List<int[]> Lines { get; init; }
    /// <summary>Ungefärlig mittpunkt (J2000), för namnetiketten.</summary>
    public Vec3 Center { get; init; }
    /// <summary>Om stjärnbilden ligger i djurkretsen (solen passerar den under året).</summary>
    public bool Zodiac { get; init; }
}

public static class Constellations
{
    // Förkortning → (latinskt namn, svenskt namn)
    private static readonly Dictionary<string, (string Latin, string Swedish)> Names = new()
    {
        ["And"] = ("Andromeda", "Andromeda"), ["Ant"] = ("Antlia", "Luftpumpen"), ["Aps"] = ("Apus", "Paradisfågeln"),
        ["Aqr"] = ("Aquarius", "Vattumannen"), ["Aql"] = ("Aquila", "Örnen"), ["Ara"] = ("Ara", "Altaret"),
        ["Ari"] = ("Aries", "Väduren"), ["Aur"] = ("Auriga", "Kusken"), ["Boo"] = ("Boötes", "Björnvaktaren"),
        ["Cae"] = ("Caelum", "Gravstickeln"), ["Cam"] = ("Camelopardalis", "Giraffen"), ["Cnc"] = ("Cancer", "Kräftan"),
        ["CVn"] = ("Canes Venatici", "Jakthundarna"), ["CMa"] = ("Canis Major", "Stora hunden"), ["CMi"] = ("Canis Minor", "Lilla hunden"),
        ["Cap"] = ("Capricornus", "Stenbocken"), ["Car"] = ("Carina", "Kölen"), ["Cas"] = ("Cassiopeia", "Cassiopeja"),
        ["Cen"] = ("Centaurus", "Kentauren"), ["Cep"] = ("Cepheus", "Kefeus"), ["Cet"] = ("Cetus", "Valfisken"),
        ["Cha"] = ("Chamaeleon", "Kameleonten"), ["Cir"] = ("Circinus", "Cirkelpassaren"), ["Col"] = ("Columba", "Duvan"),
        ["Com"] = ("Coma Berenices", "Berenikes hår"), ["CrA"] = ("Corona Australis", "Södra kronan"), ["CrB"] = ("Corona Borealis", "Norra kronan"),
        ["Crv"] = ("Corvus", "Korpen"), ["Crt"] = ("Crater", "Bägaren"), ["Cru"] = ("Crux", "Södra korset"),
        ["Cyg"] = ("Cygnus", "Svanen"), ["Del"] = ("Delphinus", "Delfinen"), ["Dor"] = ("Dorado", "Svärdfisken"),
        ["Dra"] = ("Draco", "Draken"), ["Equ"] = ("Equuleus", "Lilla hästen"), ["Eri"] = ("Eridanus", "Floden Eridanus"),
        ["For"] = ("Fornax", "Ugnen"), ["Gem"] = ("Gemini", "Tvillingarna"), ["Gru"] = ("Grus", "Tranan"),
        ["Her"] = ("Hercules", "Herkules"), ["Hor"] = ("Horologium", "Pendeluret"), ["Hya"] = ("Hydra", "Vattenormen"),
        ["Hyi"] = ("Hydrus", "Lilla vattenormen"), ["Ind"] = ("Indus", "Indianen"), ["Lac"] = ("Lacerta", "Ödlan"),
        ["Leo"] = ("Leo", "Lejonet"), ["LMi"] = ("Leo Minor", "Lilla lejonet"), ["Lep"] = ("Lepus", "Haren"),
        ["Lib"] = ("Libra", "Vågen"), ["Lup"] = ("Lupus", "Vargen"), ["Lyn"] = ("Lynx", "Lodjuret"),
        ["Lyr"] = ("Lyra", "Lyran"), ["Men"] = ("Mensa", "Taffelberget"), ["Mic"] = ("Microscopium", "Mikroskopet"),
        ["Mon"] = ("Monoceros", "Enhörningen"), ["Mus"] = ("Musca", "Flugan"), ["Nor"] = ("Norma", "Vinkelhaken"),
        ["Oct"] = ("Octans", "Oktanten"), ["Oph"] = ("Ophiuchus", "Ormbäraren"), ["Ori"] = ("Orion", "Orion"),
        ["Pav"] = ("Pavo", "Påfågeln"), ["Peg"] = ("Pegasus", "Pegasus"), ["Per"] = ("Perseus", "Perseus"),
        ["Phe"] = ("Phoenix", "Fenix"), ["Pic"] = ("Pictor", "Målaren"), ["Psc"] = ("Pisces", "Fiskarna"),
        ["PsA"] = ("Piscis Austrinus", "Södra fisken"), ["Pup"] = ("Puppis", "Akterskeppet"), ["Pyx"] = ("Pyxis", "Kompassen"),
        ["Ret"] = ("Reticulum", "Rombiska nätet"), ["Sge"] = ("Sagitta", "Pilen"), ["Sgr"] = ("Sagittarius", "Skytten"),
        ["Sco"] = ("Scorpius", "Skorpionen"), ["Scl"] = ("Sculptor", "Bildhuggaren"), ["Sct"] = ("Scutum", "Skölden"),
        ["Ser"] = ("Serpens", "Ormen"), ["Sex"] = ("Sextans", "Sextanten"), ["Tau"] = ("Taurus", "Oxen"),
        ["Tel"] = ("Telescopium", "Kikaren"), ["Tri"] = ("Triangulum", "Triangeln"), ["TrA"] = ("Triangulum Australe", "Södra triangeln"),
        ["Tuc"] = ("Tucana", "Tukanen"), ["UMa"] = ("Ursa Major", "Stora björnen"), ["UMi"] = ("Ursa Minor", "Lilla björnen"),
        ["Vel"] = ("Vela", "Seglet"), ["Vir"] = ("Virgo", "Jungfrun"), ["Vol"] = ("Volans", "Flygfisken"),
        ["Vul"] = ("Vulpecula", "Räven"),
    };

    private static readonly HashSet<string> ZodiacSet = ["Ari", "Tau", "Gem", "Cnc", "Leo", "Vir", "Lib", "Sco", "Oph", "Sgr", "Cap", "Aqr", "Psc"];

    public static string SwedishName(string abbr) => Names.TryGetValue(abbr, out var n) ? n.Swedish : abbr;
    public static string LatinName(string abbr) => Names.TryGetValue(abbr, out var n) ? n.Latin : abbr;

    private static List<Constellation>? _all;
    public static IReadOnlyList<Constellation> All => _all ??= Load();

    private static List<Constellation> Load()
    {
        var result = new List<Constellation>(88);
        try
        {
            var catalog = StarCatalog.Instance;
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Astronomy.Data.constellations.txt")
                ?? throw new InvalidOperationException("Stjärnbildsdata saknas i programmet.");
            using var reader = new StreamReader(stream);
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                var tab = line.IndexOf('\t');
                if (tab < 0) continue;
                var abbr = line[..tab];
                var lines = new List<int[]>();
                var sum = new Vec3(0, 0, 0);
                var used = new HashSet<int>();
                foreach (var poly in line[(tab + 1)..].Split('|'))
                {
                    var idx = poly.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                        .Select(h => catalog.IndexOfHip(int.Parse(h)))
                        .Where(i => i >= 0).ToArray();
                    if (idx.Length < 2) continue;
                    lines.Add(idx);
                    foreach (var i in idx)
                        if (used.Add(i)) sum += catalog.Stars[i].Dir;
                }
                var (latin, swedish) = Names.TryGetValue(abbr, out var n) ? n : (abbr, abbr);
                result.Add(new Constellation
                {
                    Abbr = abbr, Latin = latin, Swedish = swedish, Lines = lines,
                    Center = sum.Length > 0 ? sum.Normalized() : new Vec3(1, 0, 0),
                    Zodiac = ZodiacSet.Contains(abbr),
                });
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Log.Error("Stjärnbilderna kunde inte läsas", ex);
        }
        return result;
    }
}
