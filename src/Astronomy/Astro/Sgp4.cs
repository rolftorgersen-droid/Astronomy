using System.Globalization;

namespace Astronomy.Astro;

/// <summary>Banelement för en satellit i formatet TLE (två rader), som NORAD/CelesTrak publicerar.</summary>
public sealed class Tle
{
    public required string Name { get; init; }
    public required string Line1 { get; init; }
    public required string Line2 { get; init; }
    public int Norad { get; init; }
    public DateTime EpochUtc { get; init; }
    public double BStar { get; init; }
    /// <summary>Banans lutning, uppstigande nod, excentricitet, perigeumargument och medelanomali (radianer).</summary>
    public double Incl { get; init; }
    public double Raan { get; init; }
    public double Ecc { get; init; }
    public double ArgP { get; init; }
    public double MeanAnomaly { get; init; }
    /// <summary>Medelrörelse i radianer per minut.</summary>
    public double MeanMotion { get; init; }
    /// <summary>Varv per dygn.</summary>
    public double RevsPerDay => MeanMotion * 1440 / (2 * Math.PI);
    public double PeriodMinutes => 1440 / RevsPerDay;

    private static double Field(string s) => double.Parse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);

    /// <summary>"12345-3" betyder 0,12345 · 10⁻³.</summary>
    private static double Exp(string s)
    {
        s = s.Trim();
        if (s.Length == 0) return 0;
        double sign = 1;
        if (s[0] == '-') { sign = -1; s = s[1..]; }
        else if (s[0] == '+') s = s[1..];
        int e = s.LastIndexOfAny(['-', '+']);
        if (e <= 0) return sign * Field("0." + s);
        return sign * Field("0." + s[..e]) * Math.Pow(10, Field(s[e..]));
    }

    public static Tle? Parse(string name, string l1, string l2)
    {
        try
        {
            if (l1.Length < 63 || l2.Length < 63 || l1[0] != '1' || l2[0] != '2') return null;
            int yy = int.Parse(l1.Substring(18, 2), CultureInfo.InvariantCulture);
            double day = Field(l1.Substring(20, 12));
            int year = yy < 57 ? 2000 + yy : 1900 + yy;
            var epoch = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(day - 1);
            return new Tle
            {
                Name = name.Trim(), Line1 = l1, Line2 = l2,
                Norad = int.Parse(l1.Substring(2, 5).Trim(), CultureInfo.InvariantCulture),
                EpochUtc = epoch,
                BStar = Exp(l1.Substring(53, 8)),
                Incl = Field(l2.Substring(8, 8)) * AstroMath.Deg,
                Raan = Field(l2.Substring(17, 8)) * AstroMath.Deg,
                Ecc = Field("0." + l2.Substring(26, 7).Trim()),
                ArgP = Field(l2.Substring(34, 8)) * AstroMath.Deg,
                MeanAnomaly = Field(l2.Substring(43, 8)) * AstroMath.Deg,
                MeanMotion = Field(l2.Substring(52, 11)) * 2 * Math.PI / 1440,
            };
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Läser en fil med tre rader per satellit (namn, rad 1, rad 2).</summary>
    public static List<Tle> ParseMany(string text)
    {
        var res = new List<Tle>();
        var lines = text.Replace("\r", "").Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToList();
        for (int i = 0; i + 2 < lines.Count; i++)
        {
            if (lines[i + 1].StartsWith("1 ") && lines[i + 2].StartsWith("2 ") && Parse(lines[i], lines[i + 1], lines[i + 2]) is { } t)
            {
                res.Add(t);
                i += 2;
            }
        }
        return res;
    }
}

/// <summary>
/// SGP4 – den standardmodell som NORAD-elementen är gjorda för (Hoots &amp; Roehrich, Spacetrack Report #3).
/// Räknar ut satellitens läge med hänsyn till jordens avplattning (J2–J4) och luftmotståndet (B*).
/// Här finns bara varianten för låga banor (omloppstid under 225 minuter), där ISS och de ljusa satelliterna finns.
/// Positionen ges i TEME-systemet (ekvator och medeldagjämning för datumet), i km.
/// </summary>
public sealed class Sgp4
{
    // WGS-72-konstanter, som TLE-elementen bygger på
    private const double Xke = 0.0743669161, Ck2 = 5.413080e-4, Ck4 = 0.62098875e-6, Xj3 = -0.253881e-5;
    private const double Qoms2t = 1.88027916e-9, S0 = 1.01222928, Ae = 1.0;
    public const double EarthRadiusKm = 6378.135;
    private const double A3ovk2 = -Xj3 / Ck2 * Ae * Ae * Ae;

    public Tle Tle { get; }
    public bool Supported { get; }

    private readonly double _n, _a, _s4, _eta, _c1, _c4, _c5, _d2, _d3, _d4, _t3cof, _t4cof, _t5cof;
    private readonly double _xmdot, _omgdot, _xnodot, _omgcof, _xmcof, _xnodcf, _t2cof, _xlcof, _aycof, _delmo, _sinmo;
    private readonly double _x3thm1, _x1mth2, _x7thm1, _cosio, _sinio;
    private readonly bool _simple;

    public Sgp4(Tle tle)
    {
        Tle = tle;
        Supported = tle.PeriodMinutes < 225;
        double n0 = tle.MeanMotion, e0 = tle.Ecc, i0 = tle.Incl, w0 = tle.ArgP, m0 = tle.MeanAnomaly, bs = tle.BStar;

        _cosio = Math.Cos(i0);
        _sinio = Math.Sin(i0);
        double th2 = _cosio * _cosio;
        _x3thm1 = 3 * th2 - 1;
        double b02 = 1 - e0 * e0, b0 = Math.Sqrt(b02);
        double a1 = Math.Pow(Xke / n0, 2.0 / 3);
        double d1 = 1.5 * Ck2 * _x3thm1 / (a1 * a1 * b0 * b02);
        double a0 = a1 * (1 - d1 / 3 - d1 * d1 - 134.0 / 81 * d1 * d1 * d1);
        double dd0 = 1.5 * Ck2 * _x3thm1 / (a0 * a0 * b0 * b02);
        _n = n0 / (1 + dd0);
        _a = a0 / (1 - dd0);

        // Lågt perigeum: justera atmosfärsparametrarna
        double perigee = (_a * (1 - e0) - Ae) * EarthRadiusKm;
        _s4 = S0;
        double q = Qoms2t;
        if (perigee < 156)
        {
            double s4 = perigee > 98 ? perigee - 78 : 20;
            q = Math.Pow((120 - s4) * Ae / EarthRadiusKm, 4);
            _s4 = s4 / EarthRadiusKm + Ae;
        }
        _simple = perigee < 220;

        double xi = 1 / (_a - _s4);
        _eta = _a * e0 * xi;
        double eta2 = _eta * _eta, eeta = e0 * _eta, psi = Math.Abs(1 - eta2);
        double coef = q * Math.Pow(xi, 4), coef1 = coef / Math.Pow(psi, 3.5);
        double c2 = coef1 * _n * (_a * (1 + 1.5 * eta2 + eeta * (4 + eta2)) + 0.75 * Ck2 * xi / psi * _x3thm1 * (8 + 3 * eta2 * (8 + eta2)));
        _c1 = bs * c2;
        double c3 = e0 > 1e-4 ? coef * xi * A3ovk2 * _n * Ae * _sinio / e0 : 0;
        _x1mth2 = 1 - th2;
        _c4 = 2 * _n * coef1 * _a * b02 * (_eta * (2 + 0.5 * eta2) + e0 * (0.5 + 2 * eta2)
              - 2 * Ck2 * xi / (_a * psi) * (-3 * _x3thm1 * (1 - 2 * eeta + eta2 * (1.5 - 0.5 * eeta))
              + 0.75 * _x1mth2 * (2 * eta2 - eeta * (1 + eta2)) * Math.Cos(2 * w0)));
        _c5 = 2 * coef1 * _a * b02 * (1 + 2.75 * (eta2 + eeta) + eeta * eta2);

        double th4 = th2 * th2;
        double pinvsq = 1 / (_a * _a * b02 * b02);
        double t1 = 3 * Ck2 * pinvsq * _n, t2 = t1 * Ck2 * pinvsq, t3 = 1.25 * Ck4 * pinvsq * pinvsq * _n;
        _xmdot = _n + 0.5 * t1 * b0 * _x3thm1 + 0.0625 * t2 * b0 * (13 - 78 * th2 + 137 * th4);
        _omgdot = -0.5 * t1 * (1 - 5 * th2) + 0.0625 * t2 * (7 - 114 * th2 + 395 * th4) + t3 * (3 - 36 * th2 + 49 * th4);
        double xhdot1 = -t1 * _cosio;
        _xnodot = xhdot1 + (0.5 * t2 * (4 - 19 * th2) + 2 * t3 * (3 - 7 * th2)) * _cosio;
        _omgcof = bs * c3 * Math.Cos(w0);
        _xmcof = e0 > 1e-4 ? -2.0 / 3 * coef * bs * Ae / eeta : 0;
        _xnodcf = 3.5 * b02 * xhdot1 * _c1;
        _t2cof = 1.5 * _c1;
        _xlcof = 0.125 * A3ovk2 * _sinio * (3 + 5 * _cosio) / (1 + _cosio);
        _aycof = 0.25 * A3ovk2 * _sinio;
        _delmo = Math.Pow(1 + _eta * Math.Cos(m0), 3);
        _sinmo = Math.Sin(m0);
        _x7thm1 = 7 * th2 - 1;
        if (!_simple)
        {
            double c1sq = _c1 * _c1;
            _d2 = 4 * _a * xi * c1sq;
            double temp = _d2 * xi * _c1 / 3;
            _d3 = (17 * _a + _s4) * temp;
            _d4 = 0.5 * temp * _a * xi * (221 * _a + 31 * _s4) * _c1;
            _t3cof = _d2 + 2 * c1sq;
            _t4cof = 0.25 * (3 * _d3 + _c1 * (12 * _d2 + 10 * c1sq));
            _t5cof = 0.2 * (3 * _d4 + 12 * _c1 * _d3 + 6 * _d2 * _d2 + 15 * c1sq * (2 * _d2 + c1sq));
        }
    }

    /// <summary>Position (km) och hastighet (km/s) i TEME vid tiden utc. Null om modellen inte klarar banan.</summary>
    public (Vec3 Pos, Vec3 Vel)? Propagate(DateTime utc)
    {
        if (!Supported) return null;
        var tle = Tle;
        double t = (utc - tle.EpochUtc).TotalMinutes;
        double e0 = tle.Ecc, bs = tle.BStar;

        double xmdf = tle.MeanAnomaly + _xmdot * t;
        double omgadf = tle.ArgP + _omgdot * t;
        double xnoddf = tle.Raan + _xnodot * t;
        double omega = omgadf, xmp = xmdf, tsq = t * t;
        double xnode = xnoddf + _xnodcf * tsq;
        double tempa = 1 - _c1 * t, tempe = bs * _c4 * t, templ = _t2cof * tsq;
        if (!_simple)
        {
            double delomg = _omgcof * t;
            double delm = _xmcof * (Math.Pow(1 + _eta * Math.Cos(xmdf), 3) - _delmo);
            double temp = delomg + delm;
            xmp = xmdf + temp;
            omega = omgadf - temp;
            double tcube = tsq * t, tfour = t * tcube;
            tempa = tempa - _d2 * tsq - _d3 * tcube - _d4 * tfour;
            tempe += bs * _c5 * (Math.Sin(xmp) - _sinmo);
            templ += _t3cof * tcube + tfour * (_t4cof + t * _t5cof);
        }
        double a = _a * tempa * tempa;
        double e = e0 - tempe;
        if (a < 0.95 || e >= 1 || e < -0.001) return null; // satelliten har fallit ned eller elementen är för gamla
        e = Math.Max(e, 1e-6);
        double xl = xmp + omega + xnode + _n * templ;
        double beta = Math.Sqrt(1 - e * e);
        double xn = Xke / Math.Pow(a, 1.5);

        // Långperiodiska termer
        double axn = e * Math.Cos(omega);
        double tmp = 1 / (a * beta * beta);
        double xll = tmp * _xlcof * axn, aynl = tmp * _aycof;
        double xlt = xl + xll, ayn = e * Math.Sin(omega) + aynl;

        // Keplers ekvation
        double capu = (xlt - xnode) % (2 * Math.PI);
        double epw = capu;
        for (int i = 0; i < 12; i++)
        {
            double se = Math.Sin(epw), ce = Math.Cos(epw);
            double d = (capu - ayn * ce + axn * se - epw) / (1 - ayn * se - axn * ce);
            epw += d;
            if (Math.Abs(d) < 1e-12) break;
        }
        double sinepw = Math.Sin(epw), cosepw = Math.Cos(epw);
        double ecose = axn * cosepw + ayn * sinepw, esine = axn * sinepw - ayn * cosepw;
        double elsq = axn * axn + ayn * ayn;
        double pl = a * (1 - elsq);
        double r = a * (1 - ecose);
        double rdot = Xke * Math.Sqrt(a) * esine / r;
        double rfdot = Xke * Math.Sqrt(pl) / r;
        double betal = Math.Sqrt(1 - elsq);
        double temp3 = 1 / (1 + betal);
        double cosu = a / r * (cosepw - axn + ayn * esine * temp3);
        double sinu = a / r * (sinepw - ayn - axn * esine * temp3);
        double u = Math.Atan2(sinu, cosu);
        double sin2u = 2 * sinu * cosu, cos2u = 2 * cosu * cosu - 1;

        // Kortperiodiska störningar
        double temp1 = Ck2 / pl, temp2 = temp1 / pl;
        double rk = r * (1 - 1.5 * temp2 * betal * _x3thm1) + 0.5 * temp1 * _x1mth2 * cos2u;
        double uk = u - 0.25 * temp2 * _x7thm1 * sin2u;
        double xnodek = xnode + 1.5 * temp2 * _cosio * sin2u;
        double xinck = tle.Incl + 1.5 * temp2 * _cosio * _sinio * cos2u;
        double rdotk = rdot - xn * temp1 * _x1mth2 * sin2u;
        double rfdotk = rfdot + xn * temp1 * (_x1mth2 * cos2u + 1.5 * _x3thm1);

        double sinuk = Math.Sin(uk), cosuk = Math.Cos(uk), sinik = Math.Sin(xinck), cosik = Math.Cos(xinck);
        double sinnok = Math.Sin(xnodek), cosnok = Math.Cos(xnodek);
        double xmx = -sinnok * cosik, xmy = cosnok * cosik;
        var uVec = new Vec3(xmx * sinuk + cosnok * cosuk, xmy * sinuk + sinnok * cosuk, sinik * sinuk);
        var vVec = new Vec3(xmx * cosuk - cosnok * sinuk, xmy * cosuk - sinnok * sinuk, sinik * cosuk);
        var pos = uVec * (rk * EarthRadiusKm);
        var vel = (uVec * rdotk + vVec * rfdotk) * (EarthRadiusKm / 60);
        return (pos, vel);
    }

    /// <summary>Observatörens position (km) i TEME vid lokal stjärntid lstDeg (WGS-72, havsnivå).</summary>
    public static Vec3 ObserverPosition(double latDeg, double lstDeg)
    {
        const double f = 1 / 298.26;
        double phi = latDeg * AstroMath.Deg, th = lstDeg * AstroMath.Deg;
        double c = 1 / Math.Sqrt(1 + f * (f - 2) * Math.Sin(phi) * Math.Sin(phi));
        double s = (1 - f) * (1 - f) * c;
        double rxy = EarthRadiusKm * c * Math.Cos(phi);
        return new Vec3(rxy * Math.Cos(th), rxy * Math.Sin(th), EarthRadiusKm * s * Math.Sin(phi));
    }
}
