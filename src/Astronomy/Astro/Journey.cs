using System.Globalization;
using System.Windows.Media;

namespace Astronomy.Astro;

/// <summary>Målet för en resa: var det ligger, hur stort det är och hur det ska ritas.</summary>
public sealed class JourneyTarget
{
    public required string Name { get; init; }
    /// <summary>Riktning från jorden (ekvatoriell J2000, enhetsvektor).</summary>
    public required Vec3 Dir { get; init; }
    /// <summary>Avstånd från jorden i ljusår.</summary>
    public required double DistanceLy { get; init; }
    /// <summary>Radie i ljusår (stjärnans, planetens eller objektets halva utsträckning).</summary>
    public required double RadiusLy { get; init; }
    public Color Color { get; init; } = Colors.White;
    public Star? Star { get; init; }
    public DeepSkyObject? Dso { get; init; }
    public BodyState? Body { get; init; }
    public SmallBody? Small { get; init; }
    /// <summary>Exoplaneterna kring målstjärnan (när man flyger till ett exoplanetsystem).</summary>
    public List<Exoplanet> ExoPlanets { get; init; } = [];
    /// <summary>Stjärnans (eller solens) absoluta magnitud, för hur ljus den blir på vägen.</summary>
    public double AbsMag { get; init; } = double.NaN;
    public double Temperature { get; init; } = double.NaN;
    /// <summary>Stjärnans radie i solradier (NaN för annat än stjärnor).</summary>
    public double RadiusSolar { get; init; } = double.NaN;
    public string Description { get; init; } = "";
    public List<(string Label, string Value)> Facts { get; init; } = [];

    public double DistanceKm => DistanceLy * Journey.KmPerLy;
    public bool Interstellar => Body is null && Small is null;
}

/// <summary>Resor till stjärnor, nebulosor, galaxer och planeter – och hur lång tid de skulle ta på riktigt.</summary>
public static class Journey
{
    public const double KmPerLy = 9.4607304725808e12;
    public const double SecondsPerYear = 31_557_600; // julianskt år
    public const double KmPerAu = AstroMath.AuKm;
    private static readonly CultureInfo Sv = new("sv-SE");

    /// <summary>Skapar ett resmål av ett valt objekt, eller null om avståndet är okänt (t.ex. en stjärnbild).</summary>
    public static JourneyTarget? Create(SkySelection sel, IReadOnlyList<BodyState> bodies, ObjectInfo? info)
    {
        string desc = info?.Description ?? "";
        var facts = info?.Facts ?? [];
        if (sel.Star is { } s)
        {
            if (s.DistPc <= 0 || s.DistPc >= 90_000) return null; // 100 000 pc betyder okänt i HYG
            double temp = StarPhysics.TemperatureFromBV(s.BV);
            if (double.IsNaN(temp)) temp = 6000;
            double absMag = !double.IsNaN(s.AbsMag) ? s.AbsMag : s.Mag - 5 * Math.Log10(s.DistPc / 10);
            double lum = StarPhysics.BolometricLuminosity(s, temp); // även den infraröda strålningen
            if (double.IsNaN(lum) || lum <= 0) lum = Math.Pow(10, (4.83 - absMag) / 2.5);
            double rSolar = StarPhysics.RadiusSolar(lum, temp);
            if (double.IsNaN(rSolar) || rSolar <= 0) rSolar = 1;
            return new JourneyTarget
            {
                Name = s.DisplayName, Dir = s.Dir, DistanceLy = s.DistLy, RadiusLy = rSolar * 695_700 / KmPerLy,
                Color = StarPhysics.ColorFromTemperature(temp), Star = s, AbsMag = absMag, Temperature = temp, RadiusSolar = rSolar,
                Description = desc, Facts = facts,
            };
        }
        if (sel.Dso is { } d)
        {
            if (d.DistLy <= 0) return null;
            double sizeArcmin = double.IsNaN(d.SizeArcmin) ? 5 : d.SizeArcmin;
            double radiusLy = d.DistLy * Math.Tan(sizeArcmin / 60 * AstroMath.Deg) / 2;
            return new JourneyTarget
            {
                Name = d.DisplayName, Dir = d.Dir, DistanceLy = d.DistLy, RadiusLy = Math.Max(radiusLy, 0.05),
                Dso = d, Description = desc, Facts = facts,
            };
        }
        if (sel.Small is { } sb)
        {
            var st = sb.State(new SkyFrame(DateTime.UtcNow, 59.33, 18.07));
            // Storlek: känd diameter, annars uppskattad från ljusstyrkan (albedo 0,1). För kometer: komans storlek.
            double rKm = sb.Kind == SmallKind.Comet ? 40_000
                : !double.IsNaN(sb.DiameterKm) ? sb.DiameterKm / 2
                : double.IsNaN(sb.H) ? 1 : 1329 / Math.Sqrt(0.1) * Math.Pow(10, -sb.H / 5) / 2;
            return new JourneyTarget
            {
                Name = sb.Name, Dir = st.Dir, DistanceLy = st.EarthDistance * KmPerAu / KmPerLy, RadiusLy = rKm / KmPerLy,
                Color = sb.Kind == SmallKind.Comet ? Color.FromRgb(160, 240, 200) : Color.FromRgb(160, 150, 140),
                Small = sb, Description = desc, Facts = facts,
            };
        }
        if (sel.Body is { } bi && bodies.FirstOrDefault(x => ReferenceEquals(x.Info, bi)) is { } b && b.Geo.Length > 0)
        {
            bool sun = bi.Kind == BodyKind.Sun;
            return new JourneyTarget
            {
                Name = bi.Name, Dir = b.Geo.Normalized(), DistanceLy = b.DistanceKm / KmPerLy, RadiusLy = bi.RadiusKm / KmPerLy,
                Color = bi.Color, Body = b, AbsMag = sun ? 4.83 : double.NaN, Temperature = sun ? 5772 : double.NaN,
                RadiusSolar = sun ? 1 : double.NaN,
                Description = desc, Facts = facts,
            };
        }
        return null;
    }

    /// <summary>Resa till en stjärna med exoplaneter. Null om läget eller avståndet saknas i katalogen.</summary>
    public static JourneyTarget? ForExoSystem(Exoplanet p)
    {
        if (double.IsNaN(p.RaDeg) || double.IsNaN(p.DecDeg) || double.IsNaN(p.DistPc) || p.DistPc <= 0) return null;
        var planets = ExoplanetCatalog.SystemOf(p).Where(x => !double.IsNaN(x.A) && x.A > 0).OrderBy(x => x.A).ToList();
        double teff = double.IsNaN(p.StarTeff) ? 5500 : p.StarTeff;
        double rSun = double.IsNaN(p.StarRadius) ? 1 : p.StarRadius;
        double lum = double.IsNaN(p.StarLum) ? 1 : p.StarLum;
        return new JourneyTarget
        {
            Name = p.Star, Dir = Vec3.FromSpherical(p.RaDeg, p.DecDeg), DistanceLy = p.DistLy, RadiusLy = rSun * 695_700 / KmPerLy,
            Color = StarPhysics.ColorFromTemperature(teff), AbsMag = 4.74 - 2.5 * Math.Log10(Math.Max(1e-6, lum)), Temperature = teff,
            RadiusSolar = rSun, ExoPlanets = planets,
            Description = planets.Count == 1 ? $"{p.Star} har en känd planet, {p.Name}." : $"{p.Star} har {planets.Count} kända planeter.",
        };
    }

    /// <summary>Farkoster och hastigheter att jämföra med (km/s).</summary>
    public static readonly (string Name, string About, double KmS)[] Crafts =
    [
        ("Ljuset", "300 000 km/s – det snabbaste som finns", 299_792.458),
        ("Ljussegel (Breakthrough Starshot)", "planerat: 20 % av ljusets hastighet", 0.2 * 299_792.458),
        ("Parker Solar Probe", "192 km/s – snabbaste farkosten hittills, nära solen", 191.7),
        ("Voyager 1", "17 km/s – den farkost som kommit längst bort", 16.9),
        ("Apollo-raket", "11 km/s – som resan till månen", 11.0),
        ("Jetplan", "900 km/h", 900 / 3600.0),
        ("Bil", "110 km/h", 110 / 3600.0),
        ("Till fots", "5 km/h", 5 / 3600.0),
    ];

    public static List<(string Label, string Value)> TravelTimes(JourneyTarget t)
    {
        var rows = new List<(string, string)>();
        foreach (var (name, about, v) in Crafts)
        {
            // Apollo-jämförelsen passar inom solsystemet, ljusseglet utanför.
            if (t.Interstellar && name.StartsWith("Apollo", StringComparison.Ordinal)) continue;
            if (!t.Interstellar && name.StartsWith("Ljussegel", StringComparison.Ordinal)) continue;
            rows.Add(($"{name}\n{about}", Duration(t.DistanceKm / v)));
        }
        return rows;
    }

    /// <summary>Tid i sekunder → läsbar svensk text.</summary>
    public static string Duration(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds)) return "–";
        double years = seconds / SecondsPerYear;
        if (seconds < 1) return $"{seconds.ToString("0.00", Sv)} sekunder";
        if (seconds < 120) return $"{seconds.ToString("0", Sv)} sekunder";
        if (seconds < 7200) return $"{(seconds / 60).ToString("0", Sv)} minuter";
        if (seconds < 3 * 86400) return $"{(seconds / 3600).ToString("0.#", Sv)} timmar";
        if (seconds < 90 * 86400) return $"{(seconds / 86400).ToString("0", Sv)} dygn";
        if (years < 2) return $"{(years * 12).ToString("0", Sv)} månader";
        return Years(years);
    }

    public static string Years(double years) => years switch
    {
        < 100 => $"{years.ToString("0.#", Sv)} år",
        < 1e6 => $"{Round(years).ToString("N0", Sv)} år",
        < 1e9 => $"{(years / 1e6).ToString("0.#", Sv)} miljoner år",
        < 1e12 => $"{(years / 1e9).ToString("0.#", Sv)} miljarder år",
        _ => $"{(years / 1e12).ToString("0.#", Sv)} biljoner år",
    };

    private static double Round(double v)
    {
        // Tre värdesiffror räcker – en exaktare siffra skulle låtsas veta mer än vi gör.
        double mag = Math.Pow(10, Math.Floor(Math.Log10(v)) - 2);
        return Math.Round(v / mag) * mag;
    }

    /// <summary>Avstånd i ljusår → text i lämplig enhet.</summary>
    public static string Distance(double ly)
    {
        double km = ly * KmPerLy;
        if (km < 2e6) return $"{Round(Math.Max(km, 1)).ToString("N0", Sv)} km";
        double au = km / KmPerAu;
        if (au < 2000) return $"{au.ToString(au < 10 ? "0.00" : "0.0", Sv)} AE ({(km / 1e6).ToString("N0", Sv)} miljoner km)";
        if (ly < 1e6) return $"{ly.ToString(ly < 100 ? "0.0" : "N0", Sv)} ljusår";
        return $"{(ly / 1e6).ToString("0.##", Sv)} miljoner ljusår";
    }

    /// <summary>Tidsdilatation: resan med 99 % av ljusets hastighet, sett från jorden och ombord.</summary>
    public static string Relativity(JourneyTarget t)
    {
        const double beta = 0.99;
        double gamma = 1 / Math.Sqrt(1 - beta * beta);
        double earthYears = t.DistanceLy / beta;
        double shipYears = earthYears / gamma;
        return $"Om ett rymdskepp kunde färdas i 99 % av ljusets hastighet skulle resan ta {Years(earthYears)} räknat på jorden – " +
               $"men bara {Years(shipYears)} för besättningen ombord. Det är Einsteins tidsdilatation: klockor som rör sig snabbt går långsammare.\n" +
               $"    γ = 1 / √(1 − v²/c²) = 1 / √(1 − 0,99²) ≈ {gamma.ToString("0.0", Sv)}\n" +
               $"    tid ombord = tid på jorden / γ = {Years(earthYears)} / {gamma.ToString("0.0", Sv)} ≈ {Years(shipYears)}";
    }

    /// <summary>Vilken sorts stjärna det är, efter yttemperatur och storlek.</summary>
    public static string StarType(double tempK, double rSolar)
    {
        if (double.IsNaN(rSolar) || double.IsNaN(tempK)) return "stjärna";
        if (rSolar < 0.05) return "vit dvärg";
        if (rSolar > 100 && tempK < 4500) return "röd superjätte";
        if (rSolar > 30 && tempK > 9000) return "blå superjätte";
        if (rSolar > 30) return "superjätte";
        if (rSolar > 8 && tempK < 5500) return tempK < 4000 ? "röd jätte" : "orange jätte";
        if (rSolar > 4) return tempK > 9000 ? "blåvit jättestjärna" : "jättestjärna";
        return tempK switch
        {
            > 10000 => "het blåvit stjärna",
            > 7500 => "vit stjärna",
            > 6000 => "gulvit stjärna",
            > 5200 => "gul dvärg – som solen",
            > 3900 => "orange dvärg",
            _ => "röd dvärg",
        };
    }

    /// <summary>Hur stor stjärnan är jämfört med solen och planetbanorna.</summary>
    public static string SizeComparison(JourneyTarget t)
    {
        double r = t.RadiusSolar;
        if (double.IsNaN(r)) return "";
        string name = t.Name;
        string kind = StarType(t.Temperature, r);
        string head = $"{name} är en {kind} med yttemperaturen {(Math.Round(t.Temperature / 100) * 100).ToString("N0", Sv)} K (solen: 5 800 K). ";
        if (Math.Abs(r - 1) < 0.05) return head + "Radien är densamma som solens, 696 000 km.";
        double au = r * 695_700 / KmPerAu;
        string size = r >= 1.5
            ? $"Radien är ungefär {Fmt(r)} gånger solens – {Fmt(r * r * r)} solar skulle få plats inuti."
            : $"Radien är {Fmt(r)} gånger solens.";
        (string Planet, double Au)[] orbits = [("Merkurius", 0.39), ("Venus", 0.72), ("jordens", 1.0), ("Mars", 1.52), ("asteroidbältet", 2.7), ("Jupiters", 5.2), ("Saturnus", 9.5)];
        var passed = orbits.LastOrDefault(o => au > o.Au);
        string orbit = passed.Planet is null ? ""
            : passed.Planet == "asteroidbältet"
                ? " Om den låg där solen är skulle ytan nå ut i asteroidbältet."
                : $" Om den låg där solen är skulle ytan nå ut förbi {passed.Planet}{(passed.Planet.EndsWith('s') ? "" : "s")} bana.";
        return head + size + orbit;
    }

    private static string Fmt(double v) => v switch
    {
        < 10 => v.ToString("0.#", Sv),
        < 1e6 => Round(v).ToString("N0", Sv),
        < 1e9 => $"{(v / 1e6).ToString("0.#", Sv)} miljoner",
        _ => $"{(v / 1e9).ToString("0.#", Sv)} miljarder",
    };

    /// <summary>Ljuset vi ser i kväll – när lämnade det objektet?</summary>
    public static string LightFact(JourneyTarget t)
    {
        double seconds = t.DistanceKm / 299_792.458;
        if (!t.Interstellar)
            return $"Ljuset från {t.Name} behöver {Duration(seconds)} för att nå oss – så ser vi {t.Name} som den var för {Duration(seconds)} sedan.";
        double years = t.DistanceLy;
        int year = DateTime.Now.Year - (int)Math.Round(years);
        return years < 3000
            ? $"Ljuset du ser från {t.Name} i kväll lämnade den år {Math.Abs(year).ToString(CultureInfo.InvariantCulture)}{(year <= 0 ? " f.Kr." : "")}."
            : $"Ljuset du ser från {t.Name} i kväll lämnade den för {Years(years)} sedan.";
    }
}
