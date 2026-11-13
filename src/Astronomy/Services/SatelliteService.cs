using Astronomy.Astro;
using Astronomy.Infrastructure;

namespace Astronomy.Services;

/// <summary>En satellits läge sett från en plats.</summary>
public sealed record SatLook(Sgp4 Sat, Vec3 Horizon, double AltDeg, double AzDeg, double RangeKm, double HeightKm, double SpeedKmS,
    bool Sunlit, double Magnitude, double SubLatDeg, double SubLonDeg)
{
    public string Name => Sat.Tle.Name;
}

/// <summary>En överflygning: när satelliten går upp, står högst och går ned.</summary>
public sealed record SatPass(Sgp4 Sat, DateTime StartUtc, DateTime MaxUtc, DateTime EndUtc, double MaxAlt, double StartAz, double EndAz,
    bool Visible, double BestMagnitude, DateTime? VisibleFromUtc, DateTime? VisibleToUtc);

/// <summary>
/// Hämtar satelliternas banelement (TLE) från CelesTrak, sparar dem lokalt och räknar ut lägen och överflygningar.
/// Elementen uppdateras högst två gånger per dygn; utan internet används de senast sparade.
/// </summary>
public sealed class SatelliteService
{
    public static SatelliteService Instance { get; } = new();

    private static readonly (string Group, string File)[] Groups = [("stations", "tle-stations.txt"), ("visual", "tle-visual.txt")];
    private const string Url = "https://celestrak.org/NORAD/elements/gp.php?GROUP={0}&FORMAT=tle";

    public IReadOnlyList<Sgp4> All { get; private set; } = [];
    public Sgp4? Iss { get; private set; }
    public Sgp4? Tiangong { get; private set; }
    public DateTime? DataTimeUtc { get; private set; }
    public string Status { get; private set; } = "Satellitdata har inte lästs in ännu.";
    public bool Loading { get; private set; }

    public event Action? Updated;

    private Task? _loadTask;

    /// <summary>Läser in (och vid behov hämtar) satellitdata. Anropas när himlen eller satellitsidan visas.</summary>
    public Task EnsureLoadedAsync(bool forceDownload = false)
    {
        if (forceDownload || _loadTask is null || _loadTask.IsCompleted && All.Count == 0)
            _loadTask = LoadAsync(forceDownload);
        return _loadTask;
    }

    private async Task LoadAsync(bool force)
    {
        Loading = true;
        Status = "Hämtar satellitdata från CelesTrak …";
        Updated?.Invoke();
        var texts = new List<string>();
        DateTime? oldest = null;
        bool downloaded = false, failed = false;
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"Astronomy/{AppInfo.Version} (+{AppInfo.Repository})");
        foreach (var (group, file) in Groups)
        {
            var path = Path.Combine(AppInfo.DataFolder, file);
            bool fresh = File.Exists(path) && DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < TimeSpan.FromHours(12);
            if (force || !fresh)
            {
                try
                {
                    var text = await http.GetStringAsync(string.Format(Url, group)).ConfigureAwait(false);
                    if (text.Contains("1 ") && text.Contains("2 ") && Tle.ParseMany(text).Count > 0)
                    {
                        await File.WriteAllTextAsync(path, text).ConfigureAwait(false);
                        downloaded = true;
                    }
                }
                catch (Exception ex)
                {
                    failed = true;
                    Log.Error($"Satellitdata ({group}) kunde inte hämtas", ex);
                }
            }
            if (File.Exists(path))
            {
                try
                {
                    texts.Add(await File.ReadAllTextAsync(path).ConfigureAwait(false));
                    var t = File.GetLastWriteTimeUtc(path);
                    if (oldest is null || t < oldest) oldest = t;
                }
                catch (Exception ex) { Log.Error("Sparad satellitdata kunde inte läsas", ex); }
            }
        }

        var byId = new Dictionary<int, Sgp4>();
        foreach (var text in texts)
            foreach (var tle in Tle.ParseMany(text))
                if (!byId.ContainsKey(tle.Norad)) byId[tle.Norad] = new Sgp4(tle);
        All = byId.Values.Where(s => s.Supported).ToList();
        Iss = byId.GetValueOrDefault(25544);
        Tiangong = byId.GetValueOrDefault(48274);
        DataTimeUtc = oldest;
        Status = All.Count == 0
            ? (failed ? "Satellitdata kunde inte hämtas – kontrollera internetanslutningen. ISS och satelliter visas när data finns." : "Ingen satellitdata.")
            : $"{All.Count} satelliter · banelement från {oldest?.ToLocalTime():d MMM HH:mm}" + (failed && !downloaded ? " (kunde inte uppdateras – äldre data används)" : "");
        Loading = false;
        Updated?.Invoke();
    }

    // ------------------------------------------------------------ beräkningar

    /// <summary>Satellitens läge sett från orten. Null om modellen inte kan räkna (t.ex. för gamla element).</summary>
    public static SatLook? Look(Sgp4 sat, DateTime utc, double latDeg, double lonDeg, Vec3? sunDirOfDate = null)
    {
        var pv = sat.Propagate(utc);
        if (pv is null) return null;
        var (pos, vel) = pv.Value;
        var frame = new SkyFrame(utc, latDeg, lonDeg);
        var obs = Sgp4.ObserverPosition(latDeg, frame.LstDeg);
        var topo = pos - obs;
        double range = topo.Length;

        // TEME → horisont: vrid med lokal stjärntid och latitud (som i SkyFrame).
        double lst = frame.LstDeg * AstroMath.Deg;
        double cl = Math.Cos(-lst), sl = Math.Sin(-lst);
        var e = new Vec3(cl * topo.X - sl * topo.Y, sl * topo.X + cl * topo.Y, topo.Z);
        double phi = latDeg * AstroMath.Deg, sp = Math.Sin(phi), cp = Math.Cos(phi);
        var h = new Vec3(-sp * e.X + cp * e.Z, e.Y, cp * e.X + sp * e.Z).Normalized();
        var (alt, az) = SkyFrame.AltAz(h);

        // Solbelyst? Jordens skugga som en cylinder bakom jorden.
        var sun = sunDirOfDate ?? SunDir(frame);
        double along = pos.Dot(sun);
        bool sunlit = along > 0 || (pos - sun * along).Length > Sgp4.EarthRadiusKm;

        // Ljusstyrka: standardmagnitud på 1 000 km avstånd vid halv fas, plus fasfunktion för en diffus sfär.
        double std = sat.Tle.Norad == 25544 ? -1.8 : sat.Tle.Norad == 48274 ? -0.8 : 4.0;
        var toObs = (-topo).Normalized();
        double phase = Math.Acos(Math.Clamp(sun.Dot(toObs), -1, 1)); // vinkeln sol–satellit–observatör
        double fph = Math.Sin(phase) + (Math.PI - phase) * Math.Cos(phase);
        double mag = std + 5 * Math.Log10(range / 1000) - 2.5 * Math.Log10(Math.Max(fph, 0.01));

        double gmst = frame.GmstDeg;
        double subLon = AstroMath.Norm180(Math.Atan2(pos.Y, pos.X) * AstroMath.Rad - gmst);
        double subLat = Math.Asin(pos.Z / pos.Length) * AstroMath.Rad;
        return new SatLook(sat, h, alt, az, range, pos.Length - Sgp4.EarthRadiusKm, vel.Length, sunlit, mag, subLat, subLon);
    }

    /// <summary>Riktning mot solen i datumets ekvatoriella system (≈ TEME).</summary>
    public static Vec3 SunDir(SkyFrame frame) =>
        frame.Precession.Apply(SolarSystem.ComputeBody(SolarSystem.Sun, frame.T).Geo.Normalized());

    /// <summary>Söker överflygningar (satelliten över horisonten) de närmaste dygnen.</summary>
    public static List<SatPass> Passes(Sgp4 sat, DateTime fromUtc, double days, City city)
    {
        var res = new List<SatPass>();
        var end = fromUtc.AddDays(days);
        double Alt(DateTime u) => Look(sat, u, city.Lat, city.Lon)?.AltDeg ?? -90;
        var t = fromUtc;
        double prev = Alt(t);
        while (t < end)
        {
            var t2 = t.AddSeconds(60);
            double cur = Alt(t2);
            if (prev < 0 && cur >= 0)
            {
                // Hitta uppgången på sekunden när
                DateTime lo = t, hi = t2;
                for (int i = 0; i < 8; i++) { var m = lo + (hi - lo) / 2; if (Alt(m) < 0) lo = m; else hi = m; }
                var start = hi;
                var u = start;
                double maxAlt = -90; DateTime maxT = start;
                bool visible = false; double bestMag = 99; DateTime? vFrom = null, vTo = null;
                while (true)
                {
                    var look = Look(sat, u, city.Lat, city.Lon);
                    if (look is null || look.AltDeg < 0) break;
                    if (look.AltDeg > maxAlt) { maxAlt = look.AltDeg; maxT = u; }
                    var f = new SkyFrame(u, city.Lat, city.Lon);
                    double sunAlt = SkyFrame.AltAz(f.ToHorizon(SolarSystem.ComputeBody(SolarSystem.Sun, f.T).Geo.Normalized())).AltDeg;
                    if (look.Sunlit && sunAlt < -6 && look.AltDeg >= 10)
                    {
                        visible = true;
                        vFrom ??= u;
                        vTo = u;
                        bestMag = Math.Min(bestMag, look.Magnitude);
                    }
                    u = u.AddSeconds(10);
                    if ((u - start).TotalMinutes > 30) break;
                }
                var sLook = Look(sat, start, city.Lat, city.Lon);
                var eLook = Look(sat, u, city.Lat, city.Lon);
                if (maxAlt >= 10)
                    res.Add(new SatPass(sat, start, maxT, u, maxAlt, sLook?.AzDeg ?? 0, eLook?.AzDeg ?? 0, visible, bestMag, vFrom, vTo));
                t = u;
                prev = -1;
                continue;
            }
            prev = cur;
            t = t2;
        }
        return res;
    }
}
