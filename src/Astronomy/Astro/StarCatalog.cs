using System.Globalization;
using System.Reflection;

namespace Astronomy.Astro;

/// <summary>En stjärna ur HYG-katalogen.</summary>
public sealed class Star
{
    public int Hip { get; init; }
    public double RaDeg { get; init; }
    public double DecDeg { get; init; }
    public double Mag { get; init; }
    /// <summary>Färgindex B−V (NaN = okänt).</summary>
    public double BV { get; init; } = double.NaN;
    /// <summary>Avstånd i parsek (0 = okänt).</summary>
    public double DistPc { get; init; }
    public string Spect { get; init; } = "";
    public string Proper { get; init; } = "";
    public string Bayer { get; init; } = "";
    public string Flam { get; init; } = "";
    public string Con { get; init; } = "";
    /// <summary>Luminositet i solluminositeter (NaN = okänd).</summary>
    public double Lum { get; init; } = double.NaN;
    public double AbsMag { get; init; } = double.NaN;
    /// <summary>Riktning, ekvatoriell J2000.</summary>
    public Vec3 Dir { get; init; }

    public double DistLy => DistPc * AstroMath.LyPerPc;

    /// <summary>Bayer-beteckning med grekisk bokstav, t.ex. "α Lyr". Tom om sådan saknas.</summary>
    public string BayerName
    {
        get
        {
            if (Bayer.Length == 0 || Con.Length == 0) return "";
            var parts = Bayer.Split('-');
            var greek = StarNames.Greek(parts[0]);
            if (greek is null) return "";
            var sup = parts.Length > 1 ? StarNames.Superscript(parts[1]) : "";
            return $"{greek}{sup} {Con}";
        }
    }

    /// <summary>Namn att visa: egennamn, annars Bayer, Flamsteed eller HIP-nummer.</summary>
    public string DisplayName
    {
        get
        {
            if (Proper.Length > 0) return Proper;
            var b = BayerName;
            if (b.Length > 0) return b;
            if (Flam.Length > 0 && Con.Length > 0) return $"{Flam} {Con}";
            return Hip > 0 ? $"HIP {Hip}" : "Stjärna";
        }
    }
}

public static class StarNames
{
    private static readonly Dictionary<string, string> GreekMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Alp"] = "α", ["Bet"] = "β", ["Gam"] = "γ", ["Del"] = "δ", ["Eps"] = "ε", ["Zet"] = "ζ", ["Eta"] = "η",
        ["The"] = "θ", ["Iot"] = "ι", ["Kap"] = "κ", ["Lam"] = "λ", ["Mu"] = "μ", ["Nu"] = "ν", ["Xi"] = "ξ",
        ["Omi"] = "ο", ["Pi"] = "π", ["Rho"] = "ρ", ["Sig"] = "σ", ["Tau"] = "τ", ["Ups"] = "υ", ["Phi"] = "φ",
        ["Chi"] = "χ", ["Psi"] = "ψ", ["Ome"] = "ω",
    };

    private static readonly Dictionary<string, string> GreekNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Alp"] = "alfa", ["Bet"] = "beta", ["Gam"] = "gamma", ["Del"] = "delta", ["Eps"] = "epsilon", ["Zet"] = "zeta",
        ["Eta"] = "eta", ["The"] = "theta", ["Iot"] = "iota", ["Kap"] = "kappa", ["Lam"] = "lambda", ["Mu"] = "my",
        ["Nu"] = "ny", ["Xi"] = "xi", ["Omi"] = "omikron", ["Pi"] = "pi", ["Rho"] = "rho", ["Sig"] = "sigma",
        ["Tau"] = "tau", ["Ups"] = "ypsilon", ["Phi"] = "fi", ["Chi"] = "chi", ["Psi"] = "psi", ["Ome"] = "omega",
    };

    public static string? Greek(string abbr) => GreekMap.TryGetValue(abbr, out var g) ? g : null;
    public static string? GreekWord(string abbr) => GreekNames.TryGetValue(abbr, out var g) ? g : null;

    public static string Superscript(string digits)
    {
        const string sup = "⁰¹²³⁴⁵⁶⁷⁸⁹";
        var chars = digits.Where(char.IsDigit).Select(c => sup[c - '0']).ToArray();
        return new string(chars);
    }
}

/// <summary>Stjärnkatalogen: ≈ 41 000 stjärnor ned till magnitud 8 (blotta ögat når 6, en kikare 9–10). Sorterad efter ljusstyrka.</summary>
public sealed class StarCatalog
{
    public IReadOnlyList<Star> Stars { get; }
    private readonly Dictionary<int, int> _byHip = [];

    private StarCatalog(List<Star> stars)
    {
        Stars = stars;
        for (int i = 0; i < stars.Count; i++)
            if (stars[i].Hip > 0) _byHip.TryAdd(stars[i].Hip, i);
    }

    public int IndexOfHip(int hip) => _byHip.TryGetValue(hip, out var i) ? i : -1;

    private static StarCatalog? _instance;
    public static StarCatalog Instance => _instance ??= Load();

    private static StarCatalog Load()
    {
        var list = new List<Star>(42000);
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Astronomy.Data.stars.tsv")
                ?? throw new InvalidOperationException("Stjärndata saknas i programmet.");
            using var reader = new StreamReader(stream);
            var ci = CultureInfo.InvariantCulture;
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                var f = line.Split('\t');
                if (f.Length < 13) continue;
                double ra = double.Parse(f[1], ci) * 15.0, dec = double.Parse(f[2], ci);
                list.Add(new Star
                {
                    Hip = f[0].Length > 0 ? int.Parse(f[0], ci) : 0,
                    RaDeg = ra,
                    DecDeg = dec,
                    Mag = double.Parse(f[3], ci),
                    BV = Num(f[4]),
                    DistPc = f[5].Length > 0 ? double.Parse(f[5], ci) : 0,
                    Spect = f[6],
                    Proper = f[7],
                    Bayer = f[8],
                    Flam = f[9],
                    Con = f[10],
                    Lum = Num(f[11]),
                    AbsMag = Num(f[12]),
                    Dir = Vec3.FromSpherical(ra, dec),
                });
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Log.Error("Stjärnkatalogen kunde inte läsas", ex);
        }
        return new StarCatalog(list);

        static double Num(string s) =>
            s.Length > 0 && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.NaN;
    }
}
