namespace Astronomy.Astro;

/// <summary>Något att titta på i kväll: när det står bäst, hur högt och åt vilket håll.</summary>
public sealed record TonightItem(string Name, string Kind, double Magnitude, DateTime BestUtc, double BestAlt, double BestAz,
    DateTime? RiseUtc, DateTime? SetUtc, string See, SkySelection Target, string Note = "");

/// <summary>Kvällens mörker, månen och vad som syns.</summary>
public sealed record TonightPlan(DateTime DarkStartUtc, DateTime DarkEndUtc, string DarkKind, double MoonIllum, DateTime? MoonUpUtc,
    DateTime? MoonDownUtc, double MoonMaxAltInDark, double MoonUpFraction, List<TonightItem> Planets, List<TonightItem> DeepSky, List<TonightItem> Comets,
    List<TonightItem> Stars);

/// <summary>Räknar ut kvällens observationsplan för en ort: mörker, månen, planeter, djuprymdsobjekt och kometer.</summary>
public static class TonightPlanner
{
    /// <summary>Solens höjd (grader).</summary>
    private static double SunAlt(SkyFrame f) => SkyFrame.AltAz(Topocentric.Horizon(SolarSystem.ComputeBody(SolarSystem.Sun, f.T), f)).AltDeg;

    public static TonightPlan Compute(City city, DateTime nowUtc, IEnumerable<SmallState>? comets = null)
    {
        // Leta efter kvällens mörker: från i dag kl. 12 lokal tid till i morgon kl. 12.
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, TimeZoneInfo.Local);
        var noon = localNow.Hour < 12 ? localNow.Date.AddDays(-1).AddHours(12) : localNow.Date.AddHours(12);
        var start = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(noon, DateTimeKind.Unspecified), TimeZoneInfo.Local);
        const int stepMin = 10;
        int n = 24 * 60 / stepMin;
        var times = new DateTime[n + 1];
        var sun = new double[n + 1];
        for (int i = 0; i <= n; i++)
        {
            times[i] = start.AddMinutes(i * stepMin);
            sun[i] = SunAlt(new SkyFrame(times[i], city.Lat, city.Lon));
        }
        // Astronomiskt mörker (−18°), annars nautiskt (−12°), annars borgerligt (−6°) – ljusa sommarnätter.
        (int a, int b, string kind) Window(double lim, string k)
        {
            int s = Array.FindIndex(sun, x => x < lim);
            if (s < 0) return (-1, -1, k);
            int e = Array.FindIndex(sun, s, x => x >= lim);
            return (s, e < 0 ? n : e, k);
        }
        var w = Window(-18, "astronomiskt mörker");
        if (w.a < 0) w = Window(-12, "nautisk skymning – inte helt mörkt");
        if (w.a < 0) w = Window(-6, "ljus sommarnatt – bara de ljusaste objekten syns");
        if (w.a < 0)
        {
            int min = Array.IndexOf(sun, sun.Min());
            w = (Math.Max(0, min - 6), Math.Min(n, min + 6), "midnattssol – solen går inte ned");
        }
        var darkStart = times[w.a];
        var darkEnd = times[w.b];

        // Tidpunkter under mörkret, var 15:e minut
        var dark = new List<SkyFrame>();
        for (var t = darkStart; t <= darkEnd; t = t.AddMinutes(15)) dark.Add(new SkyFrame(t, city.Lat, city.Lon));
        if (dark.Count == 0) dark.Add(new SkyFrame(darkStart, city.Lat, city.Lon));

        // Månen
        double moonMax = -90; DateTime? moonUp = null, moonDown = null;
        bool prevUp = false;
        double illum = 0;
        int upCount = 0;
        for (int i = 0; i < dark.Count; i++)
        {
            var mb = SolarSystem.ComputeBody(SolarSystem.Moon, dark[i].T);
            illum = mb.Illuminated;
            double alt = SkyFrame.AltAz(Topocentric.Horizon(mb, dark[i])).AltDeg;
            moonMax = Math.Max(moonMax, alt);
            bool up = alt > 0;
            if (up) upCount++;
            if (i > 0 && up && !prevUp) moonUp ??= dark[i].Utc;
            if (i > 0 && !up && prevUp) moonDown ??= dark[i].Utc;
            prevUp = up;
        }

        // Bästa läge under mörkret för en riktning
        (DateTime t, double alt, double az, DateTime? rise, DateTime? set) Best(Func<SkyFrame, Vec3> horizon)
        {
            double bestAlt = -90, bestAz = 0; DateTime bestT = dark[0].Utc; DateTime? rise = null, set = null;
            bool was = false;
            for (int i = 0; i < dark.Count; i++)
            {
                var (alt, az) = SkyFrame.AltAz(horizon(dark[i]));
                if (alt > bestAlt) { bestAlt = alt; bestAz = az; bestT = dark[i].Utc; }
                bool up = alt > 0;
                if (i > 0 && up && !was) rise ??= dark[i].Utc;
                if (i > 0 && !up && was) set ??= dark[i].Utc;
                was = up;
            }
            return (bestT, bestAlt, bestAz, rise, set);
        }

        static string SeeWith(double mag) => mag switch
        {
            < 4.5 => "blotta ögat",
            < 7.5 => "kikare",
            < 11 => "litet teleskop",
            _ => "större teleskop",
        };

        // Planeterna
        var planets = new List<TonightItem>();
        foreach (var info in SolarSystem.All.Where(b => b.Kind == BodyKind.Planet))
        {
            var (t, alt, az, rise, set) = Best(fr => Topocentric.Horizon(SolarSystem.ComputeBody(info, fr.T), fr));
            if (alt < 5) continue;
            var st = SolarSystem.ComputeBody(info, new SkyFrame(t, city.Lat, city.Lon).T);
            planets.Add(new TonightItem(info.Name, "Planet", st.Magnitude, t, alt, az, rise, set, SeeWith(st.Magnitude), new SkySelection(Body: info)));
        }

        // Djuprymd: ljusa Messierobjekt som står högt under mörkret
        var dsos = new List<TonightItem>();
        foreach (var d in DeepSky.All.Where(d => !double.IsNaN(d.Mag) && d.Mag <= 8.5))
        {
            var (t, alt, az, rise, set) = Best(fr => fr.ToHorizon(d.Dir));
            if (alt < 30) continue;
            dsos.Add(new TonightItem(d.DisplayName, d.KindName, d.Mag, t, alt, az, rise, set, SeeWith(d.Mag + 1.5), new SkySelection(Dso: d)));
        }
        dsos = dsos.OrderBy(x => x.Magnitude - x.BestAlt / 30).Take(12).ToList();

        // Kometer ljusare än magnitud 11
        var cm = new List<TonightItem>();
        foreach (var s in comets ?? [])
        {
            if (double.IsNaN(s.Magnitude) || s.Magnitude > 11) continue;
            var body = s.Body;
            var dir = s.Dir;
            var (t, alt, az, rise, set) = Best(fr => fr.ToHorizon(dir));
            if (alt < 10) continue;
            cm.Add(new TonightItem(body.Name, body.Kind == SmallKind.Comet ? "Komet" : body.Kind == SmallKind.Dwarf ? "Dvärgplanet" : "Asteroid",
                s.Magnitude, t, alt, az, rise, set, SeeWith(s.Magnitude), new SkySelection(Small: body)));
        }

        // De ljusaste stjärnorna som står högt
        var stars = new List<TonightItem>();
        foreach (var st in StarCatalog.Instance.Stars.Where(x => x.Mag < 1.3 && x.Proper.Length > 0))
        {
            var (t, alt, az, rise, set) = Best(fr => fr.ToHorizon(st.Dir));
            if (alt < 20) continue;
            stars.Add(new TonightItem(st.Proper, Constellations.SwedishName(st.Con), st.Mag, t, alt, az, rise, set, "blotta ögat", new SkySelection(Star: st)));
        }

        return new TonightPlan(darkStart, darkEnd, w.kind, illum, moonUp, moonDown, moonMax, (double)upCount / dark.Count, planets, dsos, cm,
            stars.OrderBy(s => s.Magnitude).Take(8).ToList());
    }

    public static string Direction(double az)
    {
        string[] d = ["norr", "nordost", "öster", "sydost", "söder", "sydväst", "väster", "nordväst"];
        return d[(int)Math.Round(((az % 360) + 360) % 360 / 45) % 8];
    }
}
