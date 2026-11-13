using System.Globalization;

namespace Astronomy.Astro;

public enum EventCategory { Moon, Sun, Planets, Eclipse, Meteors }

/// <summary>En astronomisk händelse: tidpunkt, beskrivning och när/var den syns från vald ort.</summary>
public sealed record AstroEvent(
    DateTime Utc, EventCategory Category, string Title, string Text, string Visibility,
    SkySelection? Target, DateTime ViewUtc, string DeepKey)
{
    public DateTime Local => TimeZoneInfo.ConvertTimeFromUtc(Utc, TimeZoneInfo.Local);
}

/// <summary>
/// Räknar fram kommande händelser: månfaser, förmörkelser, dagjämningar och solstånd, perihelium,
/// planeternas oppositioner och största elongationer, konjunktioner och meteorskurar.
/// Allt räknas i programmet med samma modeller som himlen – inga tabeller hämtas.
/// </summary>
public static class AstroEvents
{
    private static readonly CultureInfo Sv = new("sv-SE");

    private static double T(DateTime utc) => (SkyFrame.JulianDay(utc) + SkyFrame.DeltaTSeconds / 86400.0 - 2451545.0) / 36525.0;

    private static string Clock(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.Local).ToString("HH:mm", Sv);
    private static string N(double v, int d = 0) => v.ToString("N" + d, Sv);

    /// <summary>Hittar tider där f går från negativt till positivt (f ska vara en vinkelskillnad i −180…180).</summary>
    private static List<DateTime> Crossings(Func<DateTime, double> f, DateTime from, DateTime to, TimeSpan step)
    {
        var res = new List<DateTime>();
        var a = from;
        double fa = f(a);
        for (var b = from + step; b <= to; b += step)
        {
            double fb = f(b);
            if (fa < 0 && fb >= 0 && fb - fa < 90)
            {
                DateTime lo = a, hi = b;
                for (int i = 0; i < 28; i++)
                {
                    var mid = lo + (hi - lo) / 2;
                    if (f(mid) < 0) lo = mid; else hi = mid;
                }
                res.Add(hi);
            }
            a = b; fa = fb;
        }
        return res;
    }

    /// <summary>Lokala minima (eller maxima med sign = −1) av g, förfinade med finare steg.</summary>
    private static List<(DateTime Utc, double Value)> Extrema(Func<DateTime, double> g, DateTime from, DateTime to, TimeSpan step, int sign, TimeSpan fine)
    {
        var res = new List<(DateTime, double)>();
        var times = new List<DateTime>();
        for (var t = from; t <= to; t += step) times.Add(t);
        var v = times.Select(t => sign * g(t)).ToArray();
        for (int i = 1; i + 1 < v.Length; i++)
        {
            if (!(v[i] <= v[i - 1] && v[i] < v[i + 1])) continue;
            DateTime best = times[i];
            double bestV = v[i];
            for (var t = times[i - 1]; t <= times[i + 1]; t += fine)
            {
                double x = sign * g(t);
                if (x < bestV) { bestV = x; best = t; }
            }
            res.Add((best, sign * bestV));
        }
        return res;
    }

    private static double SunLonJ2000(DateTime utc) =>
        AstroMath.EquatorialToEcliptic(-SolarSystem.EarthHelio(T(utc))).ToSpherical().LonDeg;

    private static double Separation(Vec3 a, Vec3 b) =>
        Math.Acos(Math.Clamp(a.Normalized().Dot(b.Normalized()), -1, 1)) * AstroMath.Rad;

    private static BodyState Body(BodyInfo b, DateTime utc) => SolarSystem.ComputeBody(b, T(utc));

    /// <summary>Solens nedgång och uppgång (lokalt) för ett datum, för att föreslå bästa tid att titta.</summary>
    private static RiseSetResult SunRiseSet(DateTime localDate, City city) =>
        RiseSet.Compute(localDate, city.Lat, city.Lon, fr =>
            SkyFrame.AltAz(fr.ToHorizon(SolarSystem.ComputeBody(SolarSystem.Sun, fr.T).Geo.Normalized())).AltDeg, -0.833);

    private static double AltOf(BodyInfo b, DateTime utc, City city)
    {
        var f = new SkyFrame(utc, city.Lat, city.Lon);
        return SkyFrame.AltAz(Topocentric.Horizon(SolarSystem.ComputeBody(b, f.T), f)).AltDeg;
    }

    private static DateTime LocalToUtc(DateTime local)
    {
        try { return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), TimeZoneInfo.Local); }
        catch (ArgumentException) { return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local.AddHours(1), DateTimeKind.Unspecified), TimeZoneInfo.Local); }
    }

    // =====================================================================

    public static List<AstroEvent> Compute(DateTime fromUtc, DateTime toUtc, City city, IProgress<string>? progress = null)
    {
        var list = new List<AstroEvent>();
        void Step(string s) => progress?.Report(s);

        Step("Månfaser och förmörkelser …");
        MoonPhases(list, fromUtc, toUtc, city);
        Step("Solen …");
        Seasons(list, fromUtc, toUtc, city);
        Perihelion(list, fromUtc, toUtc);
        Step("Planeterna …");
        Oppositions(list, fromUtc, toUtc, city);
        Elongations(list, fromUtc, toUtc, city);
        PlanetConjunctions(list, fromUtc, toUtc, city);
        Step("Månen möter planeter och stjärnor …");
        MoonConjunctions(list, fromUtc, toUtc, city);
        Step("Meteorskurar …");
        Meteors(list, fromUtc, toUtc, city);
        return list.OrderBy(e => e.Utc).ToList();
    }

    // ------------------------------------------------------------ Månen och förmörkelser

    private static void MoonPhases(List<AstroEvent> list, DateTime from, DateTime to, City city)
    {
        var moonSel = new SkySelection(Body: SolarSystem.Moon);
        (double Target, string Name)[] phases = [(0, "Nymåne"), (90, "Första kvarteret"), (180, "Fullmåne"), (270, "Sista kvarteret")];
        foreach (var (target, name) in phases)
        {
            foreach (var t in Crossings(u => AstroMath.Norm180(SolarSystem.MoonPhaseAngle(T(u)) - target), from, to, TimeSpan.FromHours(6)))
            {
                var (_, lat, dist) = SolarSystem.MoonEclipticOfDate(T(t));
                string text = target switch
                {
                    0 => "Månen står mellan jorden och solen och syns inte. Bra tid för att se svaga objekt som galaxer och nebulosor.",
                    90 => "Halvmåne på kvällshimlen. Längs gränsen mellan ljus och skugga syns kratrarna allra bäst i kikare.",
                    180 => "Månen står mitt emot solen och lyser hela natten.",
                    _ => "Halvmåne på morgonhimlen.",
                };
                string title = name;
                string deep = "moon";
                if (target == 180 && dist < 360_000)
                {
                    title = "Fullmåne – supermåne";
                    text = $"Fullmånen inträffar nära perigeum: bara {N(dist)} km bort. Den ser ≈ 7 % större och 15 % ljusare ut än en vanlig fullmåne.";
                    deep = "supermoon";
                }
                var rs = RiseSet.Compute(TimeZoneInfo.ConvertTimeFromUtc(t, TimeZoneInfo.Local), city.Lat, city.Lon,
                    fr => SkyFrame.AltAz(fr.ToHorizon(SolarSystem.ComputeBody(SolarSystem.Moon, fr.T).Geo.Normalized())).AltDeg, 0.125);
                string vis = target == 0 ? "Syns inte." : $"Månen går upp {rs.Rise?.ToString("HH:mm", Sv) ?? "–"} och ned {rs.Set?.ToString("HH:mm", Sv) ?? "–"} i {city.Name}.";
                var view = target == 0 ? t : rs.Transit is { } tr ? LocalToUtc(tr) : t;
                list.Add(new AstroEvent(t, EventCategory.Moon, title, text, vis, moonSel, view, deep));

                if (target == 0 && Math.Abs(lat) < 1.55) list.Add(SolarEclipse(t, lat, city));
                if (target == 180 && Math.Abs(lat) < 1.6) list.Add(LunarEclipse(t, lat, city));
            }
        }
    }

    private static AstroEvent LunarEclipse(DateTime t, double lat, City city)
    {
        double b = Math.Abs(lat);
        string kind = b < 0.6 ? "Månförmörkelse (total eller delvis)" : b < 1.0 ? "Delvis månförmörkelse" : "Halvskuggeförmörkelse av månen";
        string text = b < 1.0
            ? "Månen går in i jordens skugga. Vid en total förmörkelse blir den kopparröd – den lyses upp av solljus som har brutits genom jordens atmosfär, alla världens solnedgångar på en gång."
            : "Månen passerar bara jordens halvskugga och mörknar svagt – svårt att se med blotta ögat.";
        double alt = AltOf(SolarSystem.Moon, t, city);
        string vis = alt > 0
            ? $"Syns från {city.Name}: månen står {N(alt)}° över horisonten vid förmörkelsens mitt (kl. {Clock(t)})."
            : $"Syns inte från {city.Name} vid mitten – månen är under horisonten. Kan synas från andra delar av jorden.";
        return new AstroEvent(t, EventCategory.Eclipse, kind, text + " Typen är uppskattad ur månens latitud.", vis,
            new SkySelection(Body: SolarSystem.Moon), t, "lunar");
    }

    private static AstroEvent SolarEclipse(DateTime t, double lat, City city)
    {
        double b = Math.Abs(lat);
        string kind = b < 1.05 ? "Solförmörkelse (total eller ringformig)" : "Delvis solförmörkelse";
        string text = b < 1.05
            ? "Månen passerar rakt framför solen sett från ett smalt band på jorden. Är månen nära nog blir förmörkelsen total, annars ringformig – en ring av sol runt månen."
            : "Månen täcker en del av solen sett från delar av jorden.";

        // Lokal förmörkelse: minsta avstånd mellan solens och månens skivor sett från orten.
        double bestMag = 0;
        DateTime bestT = t;
        double bestAlt = -90;
        for (int min = -240; min <= 240; min += 2)
        {
            var u = t.AddMinutes(min);
            var f = new SkyFrame(u, city.Lat, city.Lon);
            var sun = SolarSystem.ComputeBody(SolarSystem.Sun, f.T);
            var moon = SolarSystem.ComputeBody(SolarSystem.Moon, f.T);
            var hs = Topocentric.Horizon(sun, f);
            var hm = Topocentric.Horizon(moon, f);
            double sAlt = SkyFrame.AltAz(hs).AltDeg;
            if (sAlt < -0.8) continue;
            double rs = sun.AngularRadiusDeg;
            // Sett från orten är månen närmare än från jordens mitt (ungefär R⊕·sin h), så den ser lite större ut.
            double dTopo = moon.DistanceKm - AstroMath.EarthRadiusKm * Math.Sin(SkyFrame.AltAz(hm).AltDeg * AstroMath.Deg);
            double rm = Math.Asin(1737.4 / dTopo) * AstroMath.Rad;
            double sep = Separation(hs, hm);
            double mag = (rs + rm - sep) / (2 * rs);
            if (mag > bestMag) { bestMag = mag; bestT = u; bestAlt = sAlt; }
        }
        string vis = bestMag > 0.005
            ? $"Syns från {city.Name}! Störst kl. {Clock(bestT)}: månen täcker {N(Math.Min(bestMag, 1) * 100)} % av solens diameter (solen {N(bestAlt)}° över horisonten). Titta aldrig direkt på solen – använd godkända solförmörkelseglasögon."
            : $"Syns inte från {city.Name}.";
        return new AstroEvent(bestMag > 0.005 ? bestT : t, EventCategory.Eclipse, kind, text, vis,
            new SkySelection(Body: SolarSystem.Sun), bestMag > 0.005 ? bestT : t, "solar");
    }

    // ------------------------------------------------------------ Solen

    private static void Seasons(List<AstroEvent> list, DateTime from, DateTime to, City city)
    {
        (double Lon, string Name, string Text)[] s =
        [
            (0, "Vårdagjämning", "Solen passerar himmelsekvatorn norrut. Dag och natt är ungefär lika långa överallt på jorden."),
            (90, "Sommarsolstånd", "Solen står som högst på norra halvklotets himmel – årets längsta dag."),
            (180, "Höstdagjämning", "Solen passerar himmelsekvatorn söderut."),
            (270, "Vintersolstånd", "Solen står som lägst – årets kortaste dag. Från och med nu blir dagarna längre."),
        ];
        foreach (var (lon, name, text) in s)
        {
            // Solens longitud mot dagens vårdagjämningspunkt = J2000-longitud + precession.
            foreach (var t in Crossings(u => AstroMath.Norm180(SunLonJ2000(u) + 1.3969713 * T(u) - lon), from, to, TimeSpan.FromDays(1)))
            {
                var local = TimeZoneInfo.ConvertTimeFromUtc(t, TimeZoneInfo.Local);
                var rs = SunRiseSet(local, city);
                string vis = rs.AlwaysUp ? $"Midnattssol i {city.Name}." : rs.NeverUp ? $"Polarnatt i {city.Name}."
                    : rs.Rise is { } r && rs.Set is { } st ? $"I {city.Name}: solen upp {r:HH:mm}, ned {st:HH:mm} – dagen är {(int)(st - r).TotalHours} h {(st - r).Minutes} min."
                    : "";
                list.Add(new AstroEvent(t, EventCategory.Sun, name, text, vis, new SkySelection(Body: SolarSystem.Sun),
                    rs.Transit is { } tr ? LocalToUtc(tr) : t, "season"));
            }
        }
    }

    private static void Perihelion(List<AstroEvent> list, DateTime from, DateTime to)
    {
        double Dist(DateTime u) => SolarSystem.EarthHelio(T(u)).Length;
        foreach (var (t, v) in Extrema(Dist, from, to, TimeSpan.FromDays(1), 1, TimeSpan.FromHours(2)))
            list.Add(new AstroEvent(t, EventCategory.Sun, "Jorden närmast solen (perihelium)",
                $"Avståndet är {N(v, 4)} AU ({N(v * AstroMath.AuKm / 1e6, 1)} miljoner km). Solen ser 3 % större ut än i juli.",
                "Märks inte med blotta ögat – och det är mitt i vintern här. Årstiderna beror på jordaxelns lutning, inte avståndet.",
                new SkySelection(Body: SolarSystem.Sun), t, "perihelion"));
        foreach (var (t, v) in Extrema(Dist, from, to, TimeSpan.FromDays(1), -1, TimeSpan.FromHours(2)))
            list.Add(new AstroEvent(t, EventCategory.Sun, "Jorden längst från solen (aphelium)",
                $"Avståndet är {N(v, 4)} AU ({N(v * AstroMath.AuKm / 1e6, 1)} miljoner km).", "Mitt i sommaren – avståndet spelar ingen roll för årstiderna.",
                new SkySelection(Body: SolarSystem.Sun), t, "perihelion"));
    }

    // ------------------------------------------------------------ Planeterna

    private static void Oppositions(List<AstroEvent> list, DateTime from, DateTime to, City city)
    {
        foreach (var p in new[] { SolarSystem.Mars, SolarSystem.Jupiter, SolarSystem.Saturn, SolarSystem.Uranus, SolarSystem.Neptune })
        {
            double F(DateTime u)
            {
                var b = Body(p, u);
                return AstroMath.Norm180(b.EclipticLongitude - SunLonJ2000(u) - 180);
            }
            foreach (var t in Crossings(F, from, to, TimeSpan.FromDays(1)))
            {
                var b = Body(p, t);
                var local = TimeZoneInfo.ConvertTimeFromUtc(t, TimeZoneInfo.Local).Date.AddDays(1); // midnatt efter oppositionen
                double maxAlt = 90 - city.Lat + SkyFrame.AltAz(new SkyFrame(t, 90, 0).ToHorizon(b.Geo.Normalized())).AltDeg; // deklinationen
                list.Add(new AstroEvent(t, EventCategory.Planets, $"{p.Name} i opposition",
                    $"{p.Name} står mitt emot solen: närmast jorden ({N(b.DistanceAu, 2)} AU), ljusast (magnitud {N(b.Magnitude, 1)}) och syns hela natten.",
                    $"Högst på himlen runt midnatt, ≈ {N(Math.Max(0, Math.Min(90, maxAlt)))}° över horisonten i {city.Name}.",
                    new SkySelection(Body: p), LocalToUtc(local), "opposition"));
            }
        }
    }

    private static void Elongations(List<AstroEvent> list, DateTime from, DateTime to, City city)
    {
        foreach (var p in new[] { SolarSystem.Mercury, SolarSystem.Venus })
        {
            foreach (var (t, e) in Extrema(u => Body(p, u).ElongationDeg, from, to, TimeSpan.FromDays(1), -1, TimeSpan.FromHours(3)))
            {
                if (e < 10) continue;
                var b = Body(p, t);
                bool evening = AstroMath.Norm180(b.EclipticLongitude - SunLonJ2000(t)) > 0;
                var local = TimeZoneInfo.ConvertTimeFromUtc(t, TimeZoneInfo.Local);
                var rs = SunRiseSet(local, city);
                DateTime view = evening ? rs.Set is { } s1 ? LocalToUtc(s1.AddMinutes(40)) : t : rs.Rise is { } r1 ? LocalToUtc(r1.AddMinutes(-40)) : t;
                double alt = AltOf(p, view, city);
                list.Add(new AstroEvent(t, EventCategory.Planets, $"{p.Name} längst från solen ({(evening ? "kvällshimlen" : "morgonhimlen")})",
                    $"{p.Name} står {N(e)}° {(evening ? "öster" : "väster")} om solen – största elongation – och lyser med magnitud {N(b.Magnitude, 1)}.",
                    alt > 0 ? $"Titta lågt i {(evening ? "väster efter solnedgången" : "öster före soluppgången")}: {N(alt)}° över horisonten kl. {Clock(view)} i {city.Name}."
                            : $"Står tyvärr under horisonten i skymningen från {city.Name} den här gången.",
                    new SkySelection(Body: p), view, "elongation"));
            }
        }
    }

    private static void PlanetConjunctions(List<AstroEvent> list, DateTime from, DateTime to, City city)
    {
        BodyInfo[] ps = [SolarSystem.Mercury, SolarSystem.Venus, SolarSystem.Mars, SolarSystem.Jupiter, SolarSystem.Saturn];
        for (int i = 0; i < ps.Length; i++)
            for (int j = i + 1; j < ps.Length; j++)
            {
                var a = ps[i]; var bb = ps[j];
                foreach (var (t, sep) in Extrema(u => Separation(Body(a, u).Geo, Body(bb, u).Geo), from, to, TimeSpan.FromDays(1), 1, TimeSpan.FromHours(1)))
                {
                    if (sep > 3) continue;
                    var ba = Body(a, t); var b2 = Body(bb, t);
                    if (Math.Min(ba.ElongationDeg, b2.ElongationDeg) < 12) continue; // för nära solen för att synas
                    bool evening = AstroMath.Norm180(ba.EclipticLongitude - SunLonJ2000(t)) > 0;
                    var rs = SunRiseSet(TimeZoneInfo.ConvertTimeFromUtc(t, TimeZoneInfo.Local), city);
                    DateTime view = evening ? rs.Set is { } s1 ? LocalToUtc(s1.AddMinutes(45)) : t : rs.Rise is { } r1 ? LocalToUtc(r1.AddMinutes(-45)) : t;
                    list.Add(new AstroEvent(t, EventCategory.Planets, $"{a.Name} och {bb.Name} nära varandra",
                        $"Planeterna står bara {N(sep, 1)}° från varandra på himlen ({N(sep * 2, 0)} måndiametrar) – en konjunktion. I verkligheten är de " +
                        $"{N((ba.Geo - b2.Geo).Length, 1)} AU från varandra; de råkar bara ligga i samma riktning.",
                        $"Syns {(evening ? "på kvällshimlen efter solnedgången" : "på morgonhimlen före soluppgången")}.",
                        new SkySelection(Body: a), view, "conjunction"));
                }
            }
    }

    private static void MoonConjunctions(List<AstroEvent> list, DateTime from, DateTime to, City city)
    {
        var targets = new List<(string Name, Func<DateTime, Vec3> Dir, SkySelection Sel, double Limit)>();
        foreach (var p in new[] { SolarSystem.Venus, SolarSystem.Mars, SolarSystem.Jupiter, SolarSystem.Saturn })
            targets.Add((p.Name, u => Body(p, u).Geo, new SkySelection(Body: p), 2.5));
        foreach (var name in new[] { "Aldebaran", "Regulus", "Spica", "Antares" })
        {
            var star = StarCatalog.Instance.Stars.FirstOrDefault(s => s.Proper == name);
            if (star is null) continue;
            targets.Add((name, _ => star.Dir, new SkySelection(Star: star), 1.2));
        }

        foreach (var (name, dir, sel, limit) in targets)
        {
            double Sep(DateTime u) => Separation(SolarSystem.MoonGeocentric(T(u)), dir(u));
            foreach (var (t, sep) in Extrema(Sep, from, to, TimeSpan.FromHours(3), 1, TimeSpan.FromMinutes(10)))
            {
                if (sep > limit) continue;
                double phase = SolarSystem.MoonPhaseAngle(T(t));
                double elong = Math.Min(phase, 360 - phase);
                if (elong < 20) continue; // månen för nära solen
                double alt = AltOf(SolarSystem.Moon, t, city);
                double illum = (1 - Math.Cos(phase * AstroMath.Deg)) / 2;
                string title = sep < 0.6 ? $"Månen kan täcka {name}" : $"Månen nära {name}";
                string text = sep < 0.6
                    ? $"Månen passerar {name} på bara {N(sep, 1)}° (sett från jordens mitt). Från vissa platser på jorden täcks {name} helt – en ockultation."
                    : $"Månen ({N(illum * 100)} % belyst) passerar {N(sep, 1)}° från {name}.";
                string vis = alt > 0 ? $"Månen står {N(alt)}° över horisonten kl. {Clock(t)} i {city.Name}."
                    : $"Månen är under horisonten kl. {Clock(t)} – titta när månen har gått upp, de står fortfarande nära varandra.";
                list.Add(new AstroEvent(t, EventCategory.Moon, title, text, vis, sel, t, "moonconj"));
            }
        }
    }

    // ------------------------------------------------------------ Meteorskurar

    private sealed record Shower(string Name, double SunLon, int Zhr, double RaDeg, double DecDeg, string Con, string Parent);

    private static readonly Shower[] Showers =
    [
        new("Kvadrantiderna", 283.15, 110, 230, 49, "Boo", "asteroiden 2003 EH1 (troligen en utslocknad komet)"),
        new("Lyriderna", 32.32, 18, 271, 34, "Lyr", "kometen C/1861 G1 Thatcher"),
        new("Eta Akvariderna", 45.5, 50, 338, -1, "Aqr", "Halleys komet"),
        new("Perseiderna", 140.0, 100, 48, 58, "Per", "kometen 109P/Swift–Tuttle"),
        new("Orioniderna", 208.0, 20, 95, 16, "Ori", "Halleys komet"),
        new("Leoniderna", 235.27, 15, 152, 22, "Leo", "kometen 55P/Tempel–Tuttle"),
        new("Geminiderna", 262.2, 150, 112, 33, "Gem", "asteroiden 3200 Phaethon"),
        new("Ursiderna", 270.7, 10, 217, 76, "UMi", "kometen 8P/Tuttle"),
    ];

    private static void Meteors(List<AstroEvent> list, DateTime from, DateTime to, City city)
    {
        foreach (var sh in Showers)
        {
            foreach (var t in Crossings(u => AstroMath.Norm180(SunLonJ2000(u) - sh.SunLon), from, to, TimeSpan.FromDays(1)))
            {
                var local = TimeZoneInfo.ConvertTimeFromUtc(t, TimeZoneInfo.Local);
                // Bästa tid: kl. 04 natten efter toppen (då vetter vi framåt i jordens bana), eller sent på kvällen för Geminiderna.
                var night = local.Hour < 12 ? local.Date : local.Date.AddDays(1);
                var viewLocal = sh.Name == "Geminiderna" ? night.AddHours(-1) : night.AddHours(4);
                var viewUtc = LocalToUtc(viewLocal);
                var f = new SkyFrame(viewUtc, city.Lat, city.Lon);
                double radAlt = SkyFrame.AltAz(f.ToHorizon(Vec3.FromSpherical(sh.RaDeg, sh.DecDeg))).AltDeg;
                double phase = SolarSystem.MoonPhaseAngle(T(viewUtc));
                double illum = (1 - Math.Cos(phase * AstroMath.Deg)) / 2;
                double moonAlt = AltOf(SolarSystem.Moon, viewUtc, city);
                double sunAlt = AltOf(SolarSystem.Sun, viewUtc, city);
                // Antal per timme du kan se: ZHR · sin(radiantens höjd), färre med månsken.
                double perHour = sh.Zhr * Math.Max(0, Math.Sin(radAlt * AstroMath.Deg)) * (moonAlt > 0 ? 1 - 0.6 * illum : 1);
                string moonText = moonAlt > 0 && illum > 0.3 ? $"Månen ({N(illum * 100)} % belyst) är uppe och stör." : "Månen stör inte.";
                string vis = sunAlt > -12
                    ? $"Himlen är för ljus kl. {viewLocal:HH:mm} i {city.Name} – sommarnätterna är för ljusa. Pröva ändå runt midnatt."
                    : $"Natten mot {night.ToString("d MMMM", Sv)} kl. {viewLocal:HH:mm}: radianten står {N(radAlt)}° upp. {moonText} Räkna med upp till ≈ {N(perHour)} meteorer per timme under mörk himmel.";
                var con = Constellations.All.FirstOrDefault(c => c.Abbr == sh.Con);
                list.Add(new AstroEvent(t, EventCategory.Meteors, $"{sh.Name} har sitt maximum",
                    $"Upp till {sh.Zhr} meteorer per timme under perfekta förhållanden (ZHR). Stjärnfallen tycks komma från {Constellations.SwedishName(sh.Con)}. " +
                    $"Ursprung: {sh.Parent}.",
                    vis, con is null ? null : new SkySelection(Constellation: con), viewUtc, "meteor"));
            }
        }
    }

    // ------------------------------------------------------------ Fördjupning per typ

    public static (string Heading, string Text) Deep(string key) => key switch
    {
        "moon" => ("Månens faser",
            "Månen går ett varv runt jorden på 27,3 dygn, men från nymåne till nymåne tar det 29,5 dygn eftersom jorden samtidigt har flyttat sig runt solen. " +
            "Den belysta andelen är (1 + cos i) / 2, där i är vinkeln sol–måne–jord. Månen går upp ≈ 50 minuter senare för varje dag."),
        "supermoon" => ("Supermåne",
            "Månens bana är en ellips: avståndet varierar mellan ≈ 356 500 km (perigeum) och 406 700 km (apogeum). " +
            "Skenbar storlek ∝ 1/avstånd och ljusstyrka ∝ 1/avstånd², så en fullmåne i perigeum är ≈ 14 % större och 30 % ljusare än en i apogeum."),
        "lunar" or "solar" => ("Varför blir det inte förmörkelse varje månad?",
            "Månens bana lutar 5,1° mot jordens bana. Oftast passerar nymånen och fullmånen ovanför eller under solen och jordskuggan. " +
            "Bara när fullmånen eller nymånen inträffar nära en av skärningspunkterna (noderna) blir det förmörkelse – det händer under två \"förmörkelsesäsonger\" per år.\n\n" +
            "Förmörkelser upprepas med sarosperioden 18 år 11 dygn 8 timmar. Babylonierna kände till den för över 2 500 år sedan.\n\n" +
            "Solen är 400 gånger större än månen men också nästan precis 400 gånger längre bort – därför kan månen täcka solen precis. " +
            "Det är en tillfällighet: månen glider bort 3,8 cm per år, så om några hundra miljoner år blir alla solförmörkelser ringformiga."),
        "season" => ("Årstiderna",
            "Jordaxeln lutar 23,44° mot banplanet. Vid sommarsolståndet lutar norra halvklotet mot solen: solen står högt och dagarna är långa. " +
            "Solens högsta höjd är 90° − latitud + deklination, där deklinationen går mellan −23,44° och +23,44° under året."),
        "perihelion" => ("Avståndet till solen",
            "Jordens bana har excentriciteten 0,0167, så avståndet varierar ±1,7 %. Strålningen varierar då ±3,4 % – mycket mindre än effekten av axellutningen. " +
            "Att vi är närmast solen i januari gör norra halvklotets vintrar något mildare och södra halvklotets somrar varmare."),
        "opposition" => ("Opposition",
            "När jorden kör om en yttre planet på innerbanan står planeten mitt emot solen sett från oss. Då är den närmast och ljusast och syns hela natten. " +
            "Runt oppositionen ser planeten ut att gå baklänges bland stjärnorna (retrograd rörelse). Mars har opposition ungefär vartannat år (var 780:e dygn – den synodiska perioden):\n\n" +
            "    1/S = 1/P_jorden − 1/P_planeten"),
        "elongation" => ("Största elongation",
            "Merkurius och Venus går innanför jordens bana, så de syns aldrig långt från solen. Största vinkeln (elongationen) bestäms av banans storlek: " +
            "sin(e) = a_planet / a_jorden. För Venus blir det ≈ 46°, för Merkurius bara 18–28° eftersom banan är elliptisk."),
        "conjunction" => ("Konjunktion",
            "När två planeter står nära varandra på himlen kallas det konjunktion. De är inte nära varandra i rymden – de ligger bara nästan i samma riktning sett från jorden. " +
            "Eftersom alla planeter rör sig nära ekliptikan möts de ofta på himlen."),
        "moonconj" => ("Månen möter",
            "Månen rör sig ≈ 13° per dygn – ungefär sin egen diameter per timme – längs ekliptikan, och passerar därför alla planeter och de ljusa stjärnorna nära ekliptikan varje månad. " +
            "När månen täcker en stjärna (ockultation) försvinner stjärnan på ett ögonblick, eftersom månen saknar atmosfär. Sådana mätningar har använts för att mäta stjärnors diameter."),
        "meteor" => ("Meteorskurar",
            "En komet lämnar ett spår av stoft efter sig i sin bana. När jorden passerar spåret samma datum varje år brinner kornen upp i atmosfären, 80–120 km upp, i 30–70 km/s. " +
            "De flesta är mindre än ett sandkorn. Eftersom kornen rör sig parallellt tycks de stråla ut från en punkt – radianten (ett perspektivfenomen, som järnvägsräls som möts i fjärran).\n\n" +
            "ZHR är antalet meteorer per timme med radianten i zenit och perfekt mörk himmel. Efter midnatt vetter du framåt i jordens färdriktning, därför syns fler mot morgonen."),
        _ => ("", ""),
    };
}
