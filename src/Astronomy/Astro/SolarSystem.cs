namespace Astronomy.Astro;

public enum BodyKind { Sun, Moon, Planet }

/// <summary>Fasta fakta om ett solsystemsobjekt (visas i informationspanelen).</summary>
public sealed record BodyInfo(
    string Id, string Name, BodyKind Kind, OrbitalElements? Orbit, double RadiusKm,
    string Type, string Diameter, string Mass, string Day, string Year, string Temperature, string Moons,
    System.Windows.Media.Color Color);

/// <summary>Ett solsystemsobjekts läge vid en viss tid, sett från jordens mitt.</summary>
public sealed class BodyState
{
    public required BodyInfo Info { get; init; }
    /// <summary>Geocentrisk vektor (AU), ekvatoriell J2000.</summary>
    public required Vec3 Geo { get; init; }
    /// <summary>Heliocentrisk vektor (AU), ekvatoriell J2000. Noll för solen.</summary>
    public required Vec3 Helio { get; init; }
    public double DistanceAu => Geo.Length;
    public double DistanceKm => Geo.Length * AstroMath.AuKm;
    public double SunDistanceAu => Helio.Length;
    /// <summary>Fasvinkel Sol–objekt–Jord (grader).</summary>
    public double PhaseAngleDeg { get; init; }
    /// <summary>Andel av skivan som är belyst (0–1).</summary>
    public double Illuminated { get; init; }
    /// <summary>Vinkelavstånd från solen sett från jorden (grader).</summary>
    public double ElongationDeg { get; init; }
    public double Magnitude { get; init; }
    public double AngularRadiusDeg { get; init; }
    /// <summary>Ljusets gångtid från objektet (sekunder).</summary>
    public double LightTimeSeconds => DistanceKm / AstroMath.LightKmS;
    /// <summary>Ekliptisk longitud (J2000) sett från jorden, grader.</summary>
    public double EclipticLongitude { get; init; }
    public double EclipticLatitude { get; init; }
}

/// <summary>Beräknar Solens, Månens och planeternas lägen.</summary>
public static class SolarSystem
{
    private static System.Windows.Media.Color C(byte r, byte g, byte b) => System.Windows.Media.Color.FromRgb(r, g, b);

    public static readonly BodyInfo Sun = new("sun", "Solen", BodyKind.Sun, null, 696_340,
        "Stjärna av spektraltyp G2V (gul dvärg) på huvudserien",
        "1 392 700 km (109 jorddiametrar)", "333 000 jordmassor (99,86 % av solsystemets massa)",
        "≈ 25 dygn vid ekvatorn, 35 vid polerna", "≈ 230 miljoner år ett varv runt Vintergatan",
        "5 772 K på ytan, ≈ 15 miljoner K i kärnan", "8 planeter", C(255, 228, 120));

    public static readonly BodyInfo Moon = new("moon", "Månen", BodyKind.Moon, null, 1737.4,
        "Jordens enda naturliga måne", "3 474 km (27 % av jordens)", "0,0123 jordmassor",
        "27,32 dygn – samma som omloppstiden (bunden rotation)", "Synodisk månad (nymåne till nymåne): 29,53 dygn",
        "−173 °C till +127 °C", "–", C(225, 225, 215));

    public static readonly BodyInfo Mercury = new("mercury", "Merkurius", BodyKind.Planet, Orbits.Mercury, 2439.7,
        "Stenplanet, den innersta och minsta", "4 879 km", "0,055 jordmassor", "58,6 dygn (ett soldygn är 176 dygn)",
        "88 dygn", "−180 °C till +430 °C", "0", C(190, 180, 170));

    public static readonly BodyInfo Venus = new("venus", "Venus", BodyKind.Planet, Orbits.Venus, 6051.8,
        "Stenplanet med tät koldioxidatmosfär", "12 104 km", "0,815 jordmassor", "243 dygn, baklänges (retrograd)",
        "224,7 dygn", "≈ 464 °C – varmast av alla planeter (växthuseffekt)", "0", C(255, 245, 210));

    public static readonly BodyInfo Mars = new("mars", "Mars", BodyKind.Planet, Orbits.Mars, 3389.5,
        "Stenplanet, röd av järnoxid", "6 779 km", "0,107 jordmassor", "24 h 37 min", "687 dygn",
        "−63 °C i medel", "2 (Phobos och Deimos)", C(255, 140, 90));

    public static readonly BodyInfo Jupiter = new("jupiter", "Jupiter", BodyKind.Planet, Orbits.Jupiter, 69911,
        "Gasjätte, den största planeten", "139 820 km (11 jorddiametrar)", "317,8 jordmassor", "9 h 56 min",
        "11,86 år", "≈ −110 °C vid molntopparna", "över 90 kända", C(240, 215, 175));

    public static readonly BodyInfo Saturn = new("saturn", "Saturnus", BodyKind.Planet, Orbits.Saturn, 58232,
        "Gasjätte med det tydligaste ringsystemet", "116 460 km", "95,2 jordmassor", "10 h 33 min", "29,4 år",
        "≈ −140 °C vid molntopparna", "över 270 kända", C(235, 210, 150));

    public static readonly BodyInfo Uranus = new("uranus", "Uranus", BodyKind.Planet, Orbits.Uranus, 25362,
        "Isjätte som ligger på sidan (axellutning 98°)", "50 724 km", "14,5 jordmassor", "17 h 14 min, baklänges",
        "84 år", "≈ −195 °C", "28–29 kända", C(170, 225, 230));

    public static readonly BodyInfo Neptune = new("neptune", "Neptunus", BodyKind.Planet, Orbits.Neptune, 24622,
        "Isjätte, den yttersta planeten", "49 244 km", "17,1 jordmassor", "16 h 6 min", "164,8 år",
        "≈ −200 °C", "16 kända", C(110, 150, 255));

    /// <summary>Jorden (används i 3D-vyn).</summary>
    public static readonly BodyInfo Earth = new("earth", "Jorden", BodyKind.Planet, Orbits.EarthMoon, 6371.0,
        "Stenplanet – den enda platsen vi vet har liv", "12 742 km", "1 jordmassa (5,97 · 10²⁴ kg)", "23 h 56 min (stjärndygn)",
        "365,26 dygn", "15 °C i medel", "1 (Månen)", C(90, 150, 255));

    public static IReadOnlyList<BodyInfo> All { get; } = [Sun, Moon, Mercury, Venus, Mars, Jupiter, Saturn, Uranus, Neptune];

    /// <summary>De åtta planeterna i ordning från solen.</summary>
    public static IReadOnlyList<BodyInfo> Planets { get; } = [Mercury, Venus, Earth, Mars, Jupiter, Saturn, Uranus, Neptune];

    /// <summary>Solens gravitationsparameter GM☉ i km³/s².</summary>
    public const double GmSunKm3S2 = 1.32712440018e11;

    /// <summary>Ljusets gångtid för 1 AU i dygn.</summary>
    private const double LightDaysPerAu = 0.0057755183;

    /// <summary>Jordens heliocentriska läge (AU, ekvatoriell J2000).</summary>
    public static Vec3 EarthHelio(double t) => AstroMath.EclipticToEquatorial(Orbits.EarthMoon.HeliocentricEcliptic(t));

    /// <summary>Beräknar alla objekt för tiden t (julianska sekel, TT).</summary>
    public static List<BodyState> Compute(double t)
    {
        var earth = EarthHelio(t);
        var sunGeo = -earth;
        var list = new List<BodyState>(All.Count);
        foreach (var info in All)
            list.Add(ComputeBody(info, t, earth, sunGeo));
        return list;
    }

    public static BodyState ComputeBody(BodyInfo info, double t) =>
        ComputeBody(info, t, EarthHelio(t), -EarthHelio(t));

    private static BodyState ComputeBody(BodyInfo info, double t, Vec3 earth, Vec3 sunGeo)
    {
        Vec3 geo, helio;
        switch (info.Kind)
        {
            case BodyKind.Sun:
                // Ljuset från solen är drygt 8 minuter gammalt: solen syns där den var då (aberration ≈ 20″, försummas).
                geo = sunGeo;
                helio = new Vec3(0, 0, 0);
                break;
            case BodyKind.Moon:
                geo = MoonGeocentric(t) * (1.0 / AstroMath.AuKm);
                helio = geo + earth;
                break;
            default:
                var orbit = info.Orbit!;
                helio = AstroMath.EclipticToEquatorial(orbit.HeliocentricEcliptic(t));
                geo = helio - earth;
                // Ljustidskorrektion: vi ser planeten där den var när ljuset lämnade den.
                double lt = geo.Length * LightDaysPerAu / 36525.0;
                helio = AstroMath.EclipticToEquatorial(orbit.HeliocentricEcliptic(t - lt));
                geo = helio - earth;
                break;
        }

        double phase = 0, illum = 1, elong = 0;
        if (info.Kind != BodyKind.Sun)
        {
            var toEarth = -geo;
            var toSun = sunGeo - geo;
            phase = Angle(toEarth, toSun);
            illum = (1 + Math.Cos(phase * AstroMath.Deg)) / 2;
            elong = Angle(geo, sunGeo);
        }

        double dAu = geo.Length;
        double r = helio.Length;
        double mag = info.Kind switch
        {
            BodyKind.Sun => -26.74 + 5 * Math.Log10(dAu),
            BodyKind.Moon => -12.73 + 0.026 * phase + 4e-9 * Math.Pow(phase, 4),
            _ => PlanetMagnitude(info.Id, r, dAu, phase),
        };
        double angR = Math.Asin(Math.Min(1, info.RadiusKm / (dAu * AstroMath.AuKm))) * AstroMath.Rad;

        var ecl = AstroMath.EquatorialToEcliptic(geo).ToSpherical();
        return new BodyState
        {
            Info = info, Geo = geo, Helio = helio, PhaseAngleDeg = phase, Illuminated = illum, ElongationDeg = elong,
            Magnitude = mag, AngularRadiusDeg = angR, EclipticLongitude = ecl.LonDeg, EclipticLatitude = ecl.LatDeg,
        };
    }

    private static double Angle(Vec3 a, Vec3 b)
    {
        double c = a.Dot(b) / (a.Length * b.Length);
        return Math.Acos(Math.Clamp(c, -1, 1)) * AstroMath.Rad;
    }

    /// <summary>Planeternas skenbara magnitud (formler från Meeus, Astronomical Algorithms kap. 41).</summary>
    private static double PlanetMagnitude(string id, double r, double d, double i)
    {
        double l = 5 * Math.Log10(r * d);
        return id switch
        {
            "mercury" => -0.42 + l + 0.0380 * i - 0.000273 * i * i + 0.000002 * i * i * i,
            "venus" => -4.40 + l + 0.0009 * i + 0.000239 * i * i - 0.00000065 * i * i * i,
            "mars" => -1.52 + l + 0.016 * i,
            "jupiter" => -9.40 + l + 0.005 * i,
            "saturn" => -8.88 + l + 0.044 * i, // ringarnas lutning (±0,5 mag) räknas inte med
            "uranus" => -7.19 + l,
            "neptune" => -6.87 + l,
            _ => 99,
        };
    }

    // Månteorin: de största termerna ur ELP-2000/82 enligt Meeus, Astronomical Algorithms kap. 47.
    // (D, M, M′, F, longitud i 10⁻⁶ grader, avstånd i meter)
    private static readonly (int D, int M, int Mp, int F, double L, double R)[] MoonLR =
    [
        (0, 0, 1, 0, 6288774, -20905355), (2, 0, -1, 0, 1274027, -3699111), (2, 0, 0, 0, 658314, -2955968),
        (0, 0, 2, 0, 213618, -569925), (0, 1, 0, 0, -185116, 48888), (0, 0, 0, 2, -114332, -3149),
        (2, 0, -2, 0, 58793, 246158), (2, -1, -1, 0, 57066, -152138), (2, 0, 1, 0, 53322, -170733),
        (2, -1, 0, 0, 45758, -204586), (0, 1, -1, 0, -40923, -129620), (1, 0, 0, 0, -34720, 108743),
        (0, 1, 1, 0, -30383, 104755), (2, 0, 0, -2, 15327, 10321), (0, 0, 1, 2, -12528, 0),
        (0, 0, 1, -2, 10980, 79661), (4, 0, -1, 0, 10675, -34782), (0, 0, 3, 0, 10034, -23210),
        (4, 0, -2, 0, 8548, -21636), (2, 1, -1, 0, -7888, 24208), (2, 1, 0, 0, -6766, 30824),
        (1, 0, -1, 0, -5163, -8379), (1, 1, 0, 0, 4987, -16675), (2, -1, 1, 0, 4036, -12831),
        (2, 0, 2, 0, 3994, -10445), (4, 0, 0, 0, 3861, -11650), (2, 0, -3, 0, 3665, 14403),
        (0, 1, -2, 0, -2689, -7003), (2, 0, -1, 2, -2602, 0), (2, -1, -2, 0, 2390, 10056),
        (1, 0, 1, 0, -2348, 6322), (2, -2, 0, 0, 2236, -9884), (0, 1, 2, 0, -2120, 5751), (0, 2, 0, 0, -2069, 0),
    ];

    // (D, M, M′, F, latitud i 10⁻⁶ grader)
    private static readonly (int D, int M, int Mp, int F, double B)[] MoonB =
    [
        (0, 0, 0, 1, 5128122), (0, 0, 1, 1, 280602), (0, 0, 1, -1, 277693), (2, 0, 0, -1, 173237),
        (2, 0, -1, 1, 55413), (2, 0, -1, -1, 46271), (2, 0, 0, 1, 32573), (0, 0, 2, 1, 17198),
        (2, 0, 1, -1, 9266), (0, 0, 2, -1, 8822), (2, -1, 0, -1, 8216), (2, 0, -2, -1, 4324),
        (2, 0, 1, 1, 4200), (2, 1, 0, -1, -3359), (2, -1, -1, 1, 2463), (2, -1, 0, 1, 2211),
        (2, -1, -1, -1, 2065), (0, 1, -1, -1, -1870), (4, 0, -1, -1, 1828), (0, 1, 0, 1, -1794),
    ];

    /// <summary>
    /// Månens geocentriska läge (km, ekvatoriell J2000) med de största termerna i Meeus kap. 47.
    /// Noggrannhet ≈ 10–20 bågsekunder – tillräckligt för att förutsäga förmörkelser.
    /// </summary>
    public static Vec3 MoonGeocentric(double t)
    {
        var (lon, lat, dist) = MoonEclipticOfDate(t);
        // Longituden gäller dagens vårdagjämningspunkt – räkna bort precessionen till J2000.
        lon -= 1.3969713 * t;
        return AstroMath.EclipticToEquatorial(Vec3.FromSpherical(lon, lat)) * dist;
    }

    /// <summary>Månens ekliptiska longitud och latitud (grader, datumets ekvinoktium) och avstånd (km).</summary>
    public static (double Lon, double Lat, double DistKm) MoonEclipticOfDate(double t)
    {
        double t2 = t * t;
        double lp = 218.3164477 + 481267.88123421 * t - 0.0015786 * t2;
        double d = 297.8501921 + 445267.1114034 * t - 0.0018819 * t2;
        double m = 357.5291092 + 35999.0502909 * t - 0.0001536 * t2;
        double mp = 134.9633964 + 477198.8675055 * t + 0.0087414 * t2;
        double f = 93.2720950 + 483202.0175233 * t - 0.0036539 * t2;
        double a1 = 119.75 + 131.849 * t, a2 = 53.09 + 479264.290 * t, a3 = 313.45 + 481266.484 * t;
        double e = 1 - 0.002516 * t - 0.0000074 * t2;

        double sl = 0, sr = 0, sb = 0;
        foreach (var (td, tm, tmp, tf, l, r) in MoonLR)
        {
            double k = Math.Pow(e, Math.Abs(tm));
            double arg = td * d + tm * m + tmp * mp + tf * f;
            sl += l * k * AstroMath.SinD(arg);
            sr += r * k * AstroMath.CosD(arg);
        }
        foreach (var (td, tm, tmp, tf, b) in MoonB)
            sb += b * Math.Pow(e, Math.Abs(tm)) * AstroMath.SinD(td * d + tm * m + tmp * mp + tf * f);
        sl += 3958 * AstroMath.SinD(a1) + 1962 * AstroMath.SinD(lp - f) + 318 * AstroMath.SinD(a2);
        sb += -2235 * AstroMath.SinD(lp) + 382 * AstroMath.SinD(a3) + 175 * AstroMath.SinD(a1 - f)
              + 175 * AstroMath.SinD(a1 + f) + 127 * AstroMath.SinD(lp - mp) - 115 * AstroMath.SinD(lp + mp);
        return (AstroMath.Norm360(lp + sl / 1e6), sb / 1e6, 385000.56 + sr / 1000);
    }

    /// <summary>Månens elongation i ekliptisk longitud öster om solen (0–360°). 0 = nymåne, 180 = fullmåne.</summary>
    public static double MoonPhaseAngle(double t)
    {
        var moon = AstroMath.EquatorialToEcliptic(MoonGeocentric(t)).ToSpherical().LonDeg;
        var sun = AstroMath.EquatorialToEcliptic(-EarthHelio(t)).ToSpherical().LonDeg;
        return AstroMath.Norm360(moon - sun);
    }

    /// <summary>Månfasens namn på svenska utifrån elongationen öster om solen.</summary>
    public static string MoonPhaseName(double e)
    {
        e = AstroMath.Norm360(e);
        return e switch
        {
            < 10 or >= 350 => "Nymåne",
            < 80 => "Tilltagande skära",
            < 100 => "Första kvarteret",
            < 170 => "Tilltagande måne (mer än halv)",
            < 190 => "Fullmåne",
            < 260 => "Avtagande måne (mer än halv)",
            < 280 => "Sista kvarteret",
            _ => "Avtagande skära",
        };
    }

    /// <summary>Nästa tidpunkt (UTC) då månens elongation passerar target (0 = nymåne, 180 = fullmåne).</summary>
    public static DateTime NextMoonPhase(DateTime utc, double target)
    {
        double Diff(DateTime u)
        {
            double t = new SkyFrame(u, 0, 0).T;
            return AstroMath.Norm180(MoonPhaseAngle(t) - target);
        }
        var a = utc;
        double fa = Diff(a);
        for (int h = 1; h <= 24 * 32; h += 6)
        {
            var b = utc.AddHours(h);
            double fb = Diff(b);
            if (fa < 0 && fb >= 0 && fb - fa < 90)
            {
                // Halvera intervallet ned till någon minut.
                for (int k = 0; k < 20; k++)
                {
                    var m = a + (b - a) / 2;
                    if (Diff(m) < 0) a = m; else b = m;
                }
                return b;
            }
            a = b; fa = fb;
        }
        return utc;
    }
}
