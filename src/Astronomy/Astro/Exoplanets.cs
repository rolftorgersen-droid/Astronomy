using System.Globalization;
using System.Reflection;

namespace Astronomy.Astro;

/// <summary>En bekräftad exoplanet ur Open Exoplanet Catalogue.</summary>
public sealed class Exoplanet
{
    public required string Name { get; init; }
    public required string Star { get; init; }
    public double RaDeg { get; init; } = double.NaN;
    public double DecDeg { get; init; } = double.NaN;
    public double DistPc { get; init; } = double.NaN;
    public double StarMass { get; init; } = double.NaN;
    public double StarRadius { get; init; } = double.NaN;
    public double StarTeff { get; init; } = double.NaN;
    public string StarSpect { get; init; } = "";
    /// <summary>Massa i Jupitermassor (för RV-planeter ofta minimimassa, M·sin i).</summary>
    public double MassJ { get; init; } = double.NaN;
    /// <summary>Radie i Jupiterradier.</summary>
    public double RadiusJ { get; init; } = double.NaN;
    public double PeriodDays { get; init; } = double.NaN;
    public double A { get; set; } = double.NaN;
    public double Ecc { get; init; } = double.NaN;
    public double Incl { get; init; } = double.NaN;
    public double TeqCatalog { get; init; } = double.NaN;
    public string Method { get; init; } = "";
    public int Year { get; init; }
    public bool Circumbinary { get; init; }

    public const double EarthMassesPerJupiter = 317.83;
    public const double EarthRadiiPerJupiter = 11.209;

    public double MassEarth => MassJ * EarthMassesPerJupiter;
    public double RadiusEarth => RadiusJ * EarthRadiiPerJupiter;
    public double DistLy => DistPc * AstroMath.LyPerPc;

    /// <summary>Stjärnans utstrålning (L☉) ur radie och temperatur: L = R²·(T/T☉)⁴.</summary>
    public double StarLum => double.IsNaN(StarRadius) || double.IsNaN(StarTeff) ? double.NaN
        : StarRadius * StarRadius * Math.Pow(StarTeff / StarPhysics.SunTemperature, 4);

    /// <summary>Beboelig zon (AU): där en jordlik planet kan ha flytande vatten. Enkel uppskattning efter Kasting m.fl.</summary>
    public (double Inner, double Outer) HabitableZone
    {
        get
        {
            double l = StarLum;
            return double.IsNaN(l) ? (double.NaN, double.NaN) : (Math.Sqrt(l / 1.1), Math.Sqrt(l / 0.53));
        }
    }

    /// <summary>Jämviktstemperatur (K) med albedo 0,3 – som jorden (255 K utan växthuseffekt).</summary>
    public double Teq
    {
        get
        {
            if (!double.IsNaN(TeqCatalog)) return TeqCatalog;
            if (double.IsNaN(StarTeff) || double.IsNaN(StarRadius) || double.IsNaN(A)) return double.NaN;
            double rStarAu = StarRadius * 696340 / AstroMath.AuKm;
            return StarTeff * Math.Sqrt(rStarAu / (2 * A)) * Math.Pow(0.7, 0.25);
        }
    }

    public bool InHabitableZone
    {
        get
        {
            var (i, o) = HabitableZone;
            return !double.IsNaN(i) && !double.IsNaN(A) && A >= i && A <= o;
        }
    }

    /// <summary>Grov klassning av planettyp efter radie eller massa.</summary>
    public string Kind
    {
        get
        {
            double r = RadiusEarth, m = MassEarth;
            if (!double.IsNaN(r))
                return r < 1.25 ? "Jordlik stenplanet" : r < 2 ? "Superjord" : r < 4 ? "Mini-Neptunus" : r < 8 ? "Neptunuslik" : "Gasjätte";
            if (!double.IsNaN(m))
                return m < 2 ? "Jordlik stenplanet" : m < 10 ? "Superjord" : m < 50 ? "Neptunuslik" : m < 4000 ? "Gasjätte" : "Mycket tung gasjätte / brun dvärg";
            return "Okänd typ";
        }
    }

    public string MethodSwedish => MethodName(Method);

    /// <summary>Kort rad för listor: avstånd, typ, metod och år.</summary>
    public string Summary
    {
        get
        {
            var sv = CultureInfo.GetCultureInfo("sv-SE");
            var parts = new List<string>();
            if (!double.IsNaN(DistPc)) parts.Add($"{DistLy.ToString(DistLy < 100 ? "0.0" : "N0", sv)} ljusår");
            parts.Add(Kind);
            parts.Add(Year > 0 ? $"{MethodSwedish} {Year}" : MethodSwedish);
            return string.Join(" · ", parts);
        }
    }

    public System.Windows.Media.Brush KindBrush
    {
        get
        {
            var b = new System.Windows.Media.SolidColorBrush(ObjectInfoBuilder.PlanetColor(this));
            b.Freeze();
            return b;
        }
    }

    public static string MethodName(string m) => m switch
    {
        "transit" => "Transitmetoden",
        "RV" => "Radialhastighet",
        "imaging" => "Direkt avbildning",
        "microlensing" => "Gravitationell mikrolinsning",
        "timing" => "Tidsmätning (pulsar/förmörkelser)",
        "astrometry" => "Astrometri",
        "disk kinematics" => "Rörelser i stoftskiva",
        _ => "Okänd metod",
    };
}

public static class ExoplanetCatalog
{
    private static List<Exoplanet>? _all;
    public static IReadOnlyList<Exoplanet> All => _all ??= Load();

    private static List<Exoplanet> Load()
    {
        var list = new List<Exoplanet>(5400);
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Astronomy.Data.exoplanets.tsv")
                ?? throw new InvalidOperationException("Exoplanetdata saknas i programmet.");
            using var reader = new StreamReader(stream);
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                var f = line.Split('\t');
                if (f.Length < 20) continue;
                var p = new Exoplanet
                {
                    Name = f[0], Star = f[1], RaDeg = Num(f[2]), DecDeg = Num(f[3]), DistPc = Num(f[4]),
                    StarMass = Num(f[5]), StarRadius = Num(f[6]), StarTeff = Num(f[7]), StarSpect = f[9],
                    MassJ = Num(f[10]), RadiusJ = Num(f[11]), PeriodDays = Num(f[12]), A = Num(f[13]), Ecc = Num(f[14]),
                    Incl = Num(f[15]), TeqCatalog = Num(f[16]), Method = f[17],
                    Year = int.TryParse(f[18], NumberStyles.Integer, CultureInfo.InvariantCulture, out var y) ? y : 0,
                    Circumbinary = f[19] == "1",
                };
                // Saknas banans storlek räknas den ut med Keplers tredje lag: a³ = M·P² (AU, solmassor, år).
                if (double.IsNaN(p.A) && !double.IsNaN(p.PeriodDays) && !double.IsNaN(p.StarMass))
                    p.A = Math.Cbrt(p.StarMass * Math.Pow(p.PeriodDays / 365.25, 2));
                list.Add(p);
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Log.Error("Exoplanetkatalogen kunde inte läsas", ex);
        }
        return list;
    }

    private static double Num(string s) =>
        s.Length > 0 && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.NaN;

    /// <summary>Alla planeter runt samma stjärna.</summary>
    public static IEnumerable<Exoplanet> SystemOf(Exoplanet p) => All.Where(x => x.Star == p.Star);
}
