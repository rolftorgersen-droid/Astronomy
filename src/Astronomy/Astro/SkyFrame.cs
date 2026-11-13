namespace Astronomy.Astro;

/// <summary>
/// Allt som behövs för att gå från stjärnkatalogens koordinater (ekvatoriella, J2000) till
/// observatörens himmel (horisontella: höjd och azimut) vid en viss tid och plats.
///
/// Kedjan är: J2000 → (precession) → ekvatoriella koordinater för datumet → (lokal stjärntid) →
/// timvinkel → (latitud) → horisontella koordinater. Allt görs med rotationsmatriser.
/// </summary>
public sealed class SkyFrame
{
    public DateTime Utc { get; }
    public double LatitudeDeg { get; }
    public double LongitudeDeg { get; }

    /// <summary>Juliansk dag (UT).</summary>
    public double JdUt { get; }
    /// <summary>Juliansk dag i Terrestrial Time (≈ UT + 69 s).</summary>
    public double JdTt { get; }
    /// <summary>Julianska sekel sedan J2000.0 (TT).</summary>
    public double T { get; }
    /// <summary>Greenwich-stjärntid i grader.</summary>
    public double GmstDeg { get; }
    /// <summary>Lokal stjärntid i grader.</summary>
    public double LstDeg { get; }

    /// <summary>J2000 → ekvatoriellt för datumet.</summary>
    public Mat3 Precession { get; }
    /// <summary>J2000 → horisontellt (x = norr, y = öster, z = zenit).</summary>
    public Mat3 ToHorizonMatrix { get; }
    private readonly Mat3 _fromHorizon;

    /// <summary>ΔT = TT − UT, cirka 69 sekunder under 2020-talet.</summary>
    public const double DeltaTSeconds = 69.2;

    public SkyFrame(DateTime utc, double latitudeDeg, double longitudeDeg)
    {
        Utc = utc.Kind == DateTimeKind.Utc ? utc : utc.ToUniversalTime();
        LatitudeDeg = latitudeDeg;
        LongitudeDeg = longitudeDeg;

        JdUt = JulianDay(Utc);
        JdTt = JdUt + DeltaTSeconds / 86400.0;
        T = (JdTt - 2451545.0) / 36525.0;

        double d = JdUt - 2451545.0, tu = d / 36525.0;
        GmstDeg = AstroMath.Norm360(280.46061837 + 360.98564736629 * d + 0.000387933 * tu * tu - tu * tu * tu / 38710000.0);
        LstDeg = AstroMath.Norm360(GmstDeg + longitudeDeg);

        Precession = PrecessionMatrix(T);

        double phi = latitudeDeg * AstroMath.Deg;
        double sp = Math.Sin(phi), cp = Math.Cos(phi);
        var hor = new Mat3(-sp, 0, cp, 0, 1, 0, cp, 0, sp);
        ToHorizonMatrix = hor * Mat3.RotZ(-LstDeg * AstroMath.Deg) * Precession;
        _fromHorizon = ToHorizonMatrix.Transposed;
    }

    public static double JulianDay(DateTime utc) =>
        2440587.5 + (utc - DateTime.UnixEpoch).TotalMilliseconds / 86_400_000.0;

    /// <summary>Precession från J2000 till datumet (IAU 1976, Meeus kap. 21).</summary>
    public static Mat3 PrecessionMatrix(double t)
    {
        double asec = AstroMath.Deg / 3600.0;
        double zeta = (2306.2181 * t + 0.30188 * t * t + 0.017998 * t * t * t) * asec;
        double z = (2306.2181 * t + 1.09468 * t * t + 0.018203 * t * t * t) * asec;
        double theta = (2004.3109 * t - 0.42665 * t * t - 0.041833 * t * t * t) * asec;
        double ct = Math.Cos(theta), st = Math.Sin(theta);
        var ry = new Mat3(ct, 0, -st, 0, 1, 0, st, 0, ct);
        return Mat3.RotZ(z) * ry * Mat3.RotZ(zeta);
    }

    /// <summary>Riktning (J2000, ekvatoriell) → riktning i horisontsystemet.</summary>
    public Vec3 ToHorizon(Vec3 j2000) => ToHorizonMatrix.Apply(j2000);

    /// <summary>Riktning i horisontsystemet → J2000.</summary>
    public Vec3 FromHorizon(Vec3 h) => _fromHorizon.Apply(h);

    /// <summary>Rektascension och deklination för datumet (grader).</summary>
    public (double RaDeg, double DecDeg) EquatorialOfDate(Vec3 j2000) => Precession.Apply(j2000).ToSpherical();

    /// <summary>Höjd och azimut (grader, utan refraktion) för en horisontvektor.</summary>
    public static (double AltDeg, double AzDeg) AltAz(Vec3 h)
    {
        var n = h.Normalized();
        double alt = Math.Asin(Math.Clamp(n.Z, -1, 1)) * AstroMath.Rad;
        double az = AstroMath.Norm360(Math.Atan2(n.Y, n.X) * AstroMath.Rad);
        return (alt, az);
    }

    /// <summary>Horisontvektor från höjd och azimut (grader).</summary>
    public static Vec3 FromAltAz(double altDeg, double azDeg)
    {
        double a = altDeg * AstroMath.Deg, z = azDeg * AstroMath.Deg;
        return new Vec3(Math.Cos(a) * Math.Cos(z), Math.Cos(a) * Math.Sin(z), Math.Sin(a));
    }

    /// <summary>
    /// Atmosfärens refraktion lyfter föremål nära horisonten (Sæmundssons formel).
    /// Vid horisonten är effekten drygt en halv grad – ungefär en hel sol- eller måndiameter.
    /// </summary>
    public static double RefractionDeg(double trueAltDeg)
    {
        if (trueAltDeg < -2) return 0;
        double h = Math.Max(trueAltDeg, -1.9);
        return 1.02 / Math.Tan((h + 10.3 / (h + 5.11)) * AstroMath.Deg) / 60.0;
    }

    /// <summary>Lägger på refraktionen i en horisontvektor (riktningen lyfts mot zenit).</summary>
    public static Vec3 Refract(Vec3 h)
    {
        // Över ≈ 30° är refraktionen under 2 bågminuter – hoppa över beräkningen (sparar tid med många stjärnor).
        if (h.Z > 0.5) return h;
        var (alt, az) = AltAz(h);
        double r = RefractionDeg(alt);
        return r == 0 ? h.Normalized() : FromAltAz(alt + r, az);
    }

    /// <summary>Lokal tid i Windows tidszon.</summary>
    public DateTime Local => TimeZoneInfo.ConvertTimeFromUtc(Utc, TimeZoneInfo.Local);

    /// <summary>Stjärntid som "hh:mm:ss".</summary>
    public string LstText
    {
        get
        {
            double h = LstDeg / 15.0;
            var ts = TimeSpan.FromHours(h);
            return $"{(int)ts.TotalHours:00}:{ts.Minutes:00}:{ts.Seconds:00}";
        }
    }
}
