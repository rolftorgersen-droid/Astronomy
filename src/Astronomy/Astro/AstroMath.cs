namespace Astronomy.Astro;

/// <summary>Konstanter och hjälpfunktioner.</summary>
public static class AstroMath
{
    public const double Deg = Math.PI / 180.0;
    public const double Rad = 180.0 / Math.PI;

    /// <summary>Astronomisk enhet i km.</summary>
    public const double AuKm = 149_597_870.7;
    /// <summary>Ljusets hastighet i km/s.</summary>
    public const double LightKmS = 299_792.458;
    /// <summary>Ljusår per parsek.</summary>
    public const double LyPerPc = 3.26156;
    /// <summary>Jordens ekvatorsradie i km.</summary>
    public const double EarthRadiusKm = 6378.137;
    /// <summary>Ekliptikans lutning mot ekvatorn vid J2000 (grader).</summary>
    public const double ObliquityJ2000 = 23.4392911;

    public static double Norm360(double d)
    {
        d %= 360.0;
        return d < 0 ? d + 360.0 : d;
    }

    /// <summary>Vinkel normerad till −180…180°.</summary>
    public static double Norm180(double d)
    {
        d = Norm360(d);
        return d > 180 ? d - 360 : d;
    }

    public static double SinD(double d) => Math.Sin(d * Deg);
    public static double CosD(double d) => Math.Cos(d * Deg);

    /// <summary>Ekliptiska J2000-koordinater → ekvatoriella J2000-koordinater.</summary>
    public static Vec3 EclipticToEquatorial(Vec3 e)
    {
        double c = CosD(ObliquityJ2000), s = SinD(ObliquityJ2000);
        return new Vec3(e.X, c * e.Y - s * e.Z, s * e.Y + c * e.Z);
    }

    /// <summary>Ekvatoriella J2000 → ekliptiska J2000.</summary>
    public static Vec3 EquatorialToEcliptic(Vec3 q)
    {
        double c = CosD(ObliquityJ2000), s = SinD(ObliquityJ2000);
        return new Vec3(q.X, c * q.Y + s * q.Z, -s * q.Y + c * q.Z);
    }

    /// <summary>Rektascension som "05h 34m 32s".</summary>
    public static string FormatRa(double raDeg)
    {
        double h = Norm360(raDeg) / 15.0;
        int hh = (int)h;
        double m = (h - hh) * 60;
        int mm = (int)m;
        int ss = (int)Math.Round((m - mm) * 60);
        if (ss == 60) { ss = 0; mm++; }
        if (mm == 60) { mm = 0; hh = (hh + 1) % 24; }
        return $"{hh:00}h {mm:00}m {ss:00}s";
    }

    /// <summary>Vinkel som "+22° 00′ 52″".</summary>
    public static string FormatDms(double deg, bool sign = true)
    {
        char s = deg < 0 ? '−' : '+';
        double a = Math.Abs(deg);
        int d = (int)a;
        double m = (a - d) * 60;
        int mm = (int)m;
        int ss = (int)Math.Round((m - mm) * 60);
        if (ss == 60) { ss = 0; mm++; }
        if (mm == 60) { mm = 0; d++; }
        return (sign ? s.ToString() : (deg < 0 ? "−" : "")) + $"{d}° {mm:00}′ {ss:00}″";
    }

    /// <summary>Kompassriktning på svenska för en azimut (0 = norr, 90 = öster).</summary>
    public static string CompassName(double azDeg)
    {
        string[] names = ["N", "NNO", "NO", "ONO", "O", "OSO", "SO", "SSO", "S", "SSV", "SV", "VSV", "V", "VNV", "NV", "NNV"];
        int i = (int)Math.Round(Norm360(azDeg) / 22.5) % 16;
        return names[i];
    }
}
