namespace Astronomy.Astro;

public enum SmallKind { Dwarf, Asteroid, Comet }

/// <summary>
/// En småkropp – dvärgplanet, asteroid eller komet – med oskulerande banelement (heliocentriska, ekliptika J2000).
/// Banan anges med perihelieavstånd q, excentricitet e, lutning i, uppstigande nod Ω, perihelieargument ω och
/// tiden för periheliepassagen Tp, så att samma räkning fungerar för ellipser, paraboler och hyperbler.
/// </summary>
public sealed class SmallBody
{
    public required string Name { get; init; }
    public required SmallKind Kind { get; init; }
    public double Q { get; init; }          // perihelieavstånd (AU)
    public double E { get; init; }          // excentricitet
    public double I { get; init; }          // grader
    public double Node { get; init; }       // Ω, grader
    public double Peri { get; init; }       // ω, grader
    public double Tp { get; init; }         // periheliepassage (JD, TT)
    /// <summary>Absolut magnitud (H för asteroider, H/M1 för kometer).</summary>
    public double H { get; init; } = double.NaN;
    /// <summary>Lutningsparameter G för asteroider; för kometer K/2,5 (m = H + 5·log Δ + 2,5·G·log r).</summary>
    public double G { get; init; } = 0.15;
    public double DiameterKm { get; init; } = double.NaN;
    public string About { get; init; } = "";

    public double A => E < 1 ? Q / (1 - E) : double.NaN;                 // halva storaxeln
    public double PeriodYears => E < 1 ? Math.Pow(A, 1.5) : double.NaN;   // Keplers tredje lag
    public double Aphelion => E < 1 ? A * (1 + E) : double.PositiveInfinity;

    private const double K = 0.01720209895;  // Gauss gravitationskonstant (rad/dygn)

    /// <summary>Heliocentriskt läge (AU), ekliptika J2000, vid tiden jd (TT).</summary>
    public Vec3 HelioEcliptic(double jd)
    {
        double dt = jd - Tp;
        double x, y;
        if (E < 0.999)
        {
            // Ellips: medelanomali → excentrisk anomali (Keplers ekvation)
            double a = Q / (1 - E);
            double n = K / Math.Pow(a, 1.5);
            double m = n * dt;
            m = Math.IEEERemainder(m, 2 * Math.PI);
            double ea = E < 0.8 ? m : Math.PI * Math.Sign(m == 0 ? 1 : m);
            for (int k = 0; k < 50; k++)
            {
                double d = (ea - E * Math.Sin(ea) - m) / (1 - E * Math.Cos(ea));
                ea -= d;
                if (Math.Abs(d) < 1e-12) break;
            }
            x = a * (Math.Cos(ea) - E);
            y = a * Math.Sqrt(1 - E * E) * Math.Sin(ea);
        }
        else if (E <= 1.001)
        {
            // Parabel: Barkers ekvation
            double w = 3 * K / Math.Sqrt(2 * Q * Q * Q) * dt;
            double b = Math.Cbrt(w / 2 + Math.Sqrt(w * w / 4 + 1));
            double s = b - 1 / b;
            x = Q * (1 - s * s);
            y = 2 * Q * s;
        }
        else
        {
            // Hyperbel
            double a = Q / (E - 1);
            double n = K / Math.Pow(a, 1.5);
            double m = n * dt;
            double h = Math.Asinh(m / E);
            for (int k = 0; k < 60; k++)
            {
                double d = (E * Math.Sinh(h) - h - m) / (E * Math.Cosh(h) - 1);
                h -= d;
                if (Math.Abs(d) < 1e-12) break;
            }
            x = a * (E - Math.Cosh(h));
            y = a * Math.Sqrt(E * E - 1) * Math.Sinh(h);
        }
        // Från banplanet till ekliptikan: vrid med ω, i och Ω.
        double cw = Math.Cos(Peri * AstroMath.Deg), sw = Math.Sin(Peri * AstroMath.Deg);
        double cn = Math.Cos(Node * AstroMath.Deg), sn = Math.Sin(Node * AstroMath.Deg);
        double ci = Math.Cos(I * AstroMath.Deg), si = Math.Sin(I * AstroMath.Deg);
        double xp = x * cw - y * sw, yp = x * sw + y * cw;
        return new Vec3(xp * cn - yp * ci * sn, xp * sn + yp * ci * cn, yp * si);
    }

    /// <summary>Läget sett från jorden vid en tid: heliocentrisk och geocentrisk vektor (ekvatoriell J2000, AU) och ljusstyrka.</summary>
    public SmallState State(SkyFrame f)
    {
        var earth = SolarSystem.EarthHelio(f.T);
        var helio = AstroMath.EclipticToEquatorial(HelioEcliptic(f.JdTt));
        var geo = helio - earth;
        // Ljusets gångtid: vi ser kroppen där den var för Δ/c sedan.
        double lt = geo.Length * 0.0057755183; // dygn per AU
        helio = AstroMath.EclipticToEquatorial(HelioEcliptic(f.JdTt - lt));
        geo = helio - earth;
        double r = helio.Length, d = geo.Length;
        double phase = Math.Acos(Math.Clamp(helio.Dot(geo) / (r * d), -1, 1));
        return new SmallState(this, helio, geo, Magnitude(r, d, phase), phase * AstroMath.Rad);
    }

    /// <summary>
    /// Skenbar magnitud. Asteroider: H-G-systemet (IAU 1985). Kometer: m = H + 5·log₁₀ Δ + 2,5·G·log₁₀ r –
    /// kometer ljusnar mycket snabbare än 1/r² när isen förångas nära solen.
    /// </summary>
    public double Magnitude(double r, double d, double phase)
    {
        if (double.IsNaN(H)) return double.NaN;
        if (Kind == SmallKind.Comet) return H + 5 * Math.Log10(d) + 2.5 * G * Math.Log10(r);
        double t = Math.Tan(phase / 2);
        double p1 = Math.Exp(-3.33 * Math.Pow(t, 0.63)), p2 = Math.Exp(-1.87 * Math.Pow(t, 1.22));
        return H + 5 * Math.Log10(r * d) - 2.5 * Math.Log10(Math.Max(1e-9, (1 - G) * p1 + G * p2));
    }
}

/// <summary>En småkropps läge just nu.</summary>
public sealed record SmallState(SmallBody Body, Vec3 Helio, Vec3 Geo, double Magnitude, double PhaseDeg)
{
    public double SunDistance => Helio.Length;
    public double EarthDistance => Geo.Length;
    public Vec3 Dir => Geo.Normalized();
}
