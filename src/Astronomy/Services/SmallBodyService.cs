using System.Globalization;
using System.Text.Json;
using Astronomy.Astro;
using Astronomy.Infrastructure;

namespace Astronomy.Services;

/// <summary>
/// Hämtar banor för dvärgplaneter och kända asteroider från JPL:s småkroppsdatabas (SBDB) och alla kometer från
/// IAU:s Minor Planet Center (CometEls.txt). Allt sparas lokalt, så att det fungerar utan internet efter första hämtningen.
/// </summary>
public sealed class SmallBodyService
{
    public static SmallBodyService Instance { get; } = new();

    /// <summary>Dvärgplaneter och asteroider som hämtas: sökord i SBDB, namn på svenska, sort och en kort beskrivning.</summary>
    private static readonly (string Query, string Name, SmallKind Kind, string About)[] Known =
    [
        ("1", "Ceres", SmallKind.Dwarf, "Den största kroppen i asteroidbältet och den enda dvärgplaneten där. Sonden Dawn kretsade runt den 2015–2018 och såg ljusa saltfläckar i kratern Occator – rester av saltvatten från djupet."),
        ("134340", "Pluto", SmallKind.Dwarf, "Räknades som planet 1930–2006. New Horizons flög förbi 2015 och såg glaciärer av kväveis, berg av vattenis och en tunn, blåaktig atmosfär. Har fem månar; den största, Charon, är halva Plutos storlek."),
        ("136199", "Eris", SmallKind.Dwarf, "Nästan lika stor som Pluto men lite tyngre – upptäckten 2005 var orsaken till att Pluto blev dvärgplanet. Ligger i dag omkring 96 AU från solen."),
        ("136108", "Haumea", SmallKind.Dwarf, "Snurrar ett varv på under fyra timmar och har därför formen av en avlång rugbyboll. Har en ring och två månar."),
        ("136472", "Makemake", SmallKind.Dwarf, "En av de ljusaste kropparna i Kuiperbältet, täckt av metanis."),
        ("4", "Vesta", SmallKind.Asteroid, "Den ljusaste asteroiden – ibland synlig för blotta ögat. Dawn kretsade runt den 2011–2012. Ett jättenedslag vid sydpolen skickade ut bitar som har landat på jorden som meteoriter."),
        ("2", "Pallas", SmallKind.Asteroid, "Den näst största asteroiden, med en starkt lutande bana."),
        ("10", "Hygiea", SmallKind.Asteroid, "Den fjärde största kroppen i asteroidbältet – nästan rund, så kanske en dvärgplanet."),
        ("3", "Juno", SmallKind.Asteroid, "En av de första fyra asteroiderna som upptäcktes (1804)."),
        ("433", "Eros", SmallKind.Asteroid, "Jordnära asteroid som sonden NEAR Shoemaker landade på år 2001."),
        ("99942", "Apophis", SmallKind.Asteroid, "En 340 m stor asteroid som passerar bara 32 000 km från jorden den 13 april 2029 – närmare än de geostationära satelliterna. Den syns då med blotta ögat från Europa och Afrika. Ingen risk för nedslag."),
        ("101955", "Bennu", SmallKind.Asteroid, "OSIRIS-REx hämtade prover från Bennu som landade på jorden 2023. De innehåller aminosyror och salter från solsystemets barndom."),
    ];

    public IReadOnlyList<SmallBody> Dwarfs { get; private set; } = [];
    public IReadOnlyList<SmallBody> Comets { get; private set; } = [];
    public IEnumerable<SmallBody> All => Dwarfs.Concat(Comets);
    public string Status { get; private set; } = "Banor för kometer och dvärgplaneter har inte lästs in ännu.";
    public bool Loading { get; private set; }
    public event Action? Updated;

    private Task? _task;

    public Task EnsureLoadedAsync(bool force = false)
    {
        if (force || _task is null || (_task.IsCompleted && !Dwarfs.Any() && !Comets.Any()))
            _task = Task.Run(() => LoadAsync(force));
        return _task;
    }

    private static string PathOf(string file) => Path.Combine(AppInfo.DataFolder, file);

    private async Task LoadAsync(bool force)
    {
        Loading = true;
        Status = "Hämtar banor från JPL och Minor Planet Center …";
        Updated?.Invoke();
        bool failed = false;
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"Astronomy/{AppInfo.Version} (+{AppInfo.Repository})");

        // --- Dvärgplaneter och asteroider (JPL SBDB), uppdateras högst en gång i månaden
        var dwarfs = new List<SmallBody>();
        foreach (var (query, name, kind, about) in Known)
        {
            string file = PathOf($"sbdb-{query}.json");
            bool fresh = File.Exists(file) && DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < TimeSpan.FromDays(30);
            if (force || !fresh)
            {
                try
                {
                    var json = await http.GetStringAsync($"https://ssd-api.jpl.nasa.gov/sbdb.api?sstr={query}&phys-par=1&full-prec=1").ConfigureAwait(false);
                    if (ParseSbdb(json, name, kind, about) is not null) await File.WriteAllTextAsync(file, json).ConfigureAwait(false);
                }
                catch (Exception ex) { failed = true; Log.Error($"Banan för {name} kunde inte hämtas", ex); }
            }
            if (File.Exists(file))
            {
                try
                {
                    if (ParseSbdb(await File.ReadAllTextAsync(file).ConfigureAwait(false), name, kind, about) is { } b) dwarfs.Add(b);
                }
                catch (Exception ex) { Log.Error($"Sparad bana för {name} kunde inte läsas", ex); }
            }
        }

        // --- Kometer (MPC), uppdateras högst varannan dag – nya kometer upptäcks hela tiden
        var comets = new List<SmallBody>();
        string cfile = PathOf("CometEls.txt");
        bool cfresh = File.Exists(cfile) && DateTime.UtcNow - File.GetLastWriteTimeUtc(cfile) < TimeSpan.FromDays(2);
        if (force || !cfresh)
        {
            try
            {
                var text = await http.GetStringAsync("https://minorplanetcenter.net/iau/MPCORB/CometEls.txt").ConfigureAwait(false);
                if (ParseComets(text).Count > 50) await File.WriteAllTextAsync(cfile, text).ConfigureAwait(false);
            }
            catch (Exception ex) { failed = true; Log.Error("Kometbanor kunde inte hämtas", ex); }
        }
        if (File.Exists(cfile))
        {
            try { comets = ParseComets(await File.ReadAllTextAsync(cfile).ConfigureAwait(false)); }
            catch (Exception ex) { Log.Error("Sparade kometbanor kunde inte läsas", ex); }
        }

        Dwarfs = dwarfs;
        Comets = comets;
        var when = File.Exists(cfile) ? File.GetLastWriteTime(cfile) : (DateTime?)null;
        Status = dwarfs.Count + comets.Count == 0
            ? (failed ? "Banorna kunde inte hämtas – kontrollera internetanslutningen." : "Inga banor.")
            : $"{dwarfs.Count} dvärgplaneter och asteroider (JPL) · {comets.Count} kometer (Minor Planet Center" +
              (when is { } w ? $", {w.ToString("d MMM HH:mm", new CultureInfo("sv-SE"))})" : ")") +
              (failed ? " · kunde inte uppdateras, äldre data används" : "");
        Loading = false;
        Updated?.Invoke();
    }

    private static SmallBody? ParseSbdb(string json, string name, SmallKind kind, string about)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!root.TryGetProperty("orbit", out var orbit) || !orbit.TryGetProperty("elements", out var els)) return null;
        double Get(string n)
        {
            foreach (var e in els.EnumerateArray())
                if (e.GetProperty("name").GetString() == n && e.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.String
                    && double.TryParse(v.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return d;
            return double.NaN;
        }
        double Phys(string n)
        {
            if (!root.TryGetProperty("phys_par", out var pp) || pp.ValueKind != JsonValueKind.Array) return double.NaN;
            foreach (var e in pp.EnumerateArray())
                if (e.GetProperty("name").GetString() == n && e.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.String
                    && double.TryParse(v.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return d;
            return double.NaN;
        }
        double q = Get("q"), e = Get("e"), tp = Get("tp");
        if (double.IsNaN(q) || double.IsNaN(e) || double.IsNaN(tp)) return null;
        double g = Phys("G");
        return new SmallBody
        {
            Name = name, Kind = kind, Q = q, E = e, I = Get("i"), Node = Get("om"), Peri = Get("w"), Tp = tp,
            H = Phys("H"), G = double.IsNaN(g) ? 0.15 : g, DiameterKm = Phys("diameter"), About = about,
        };
    }

    /// <summary>MPC:s exportformat för kometbanor (fasta kolumner).</summary>
    public static List<SmallBody> ParseComets(string text)
    {
        var list = new List<SmallBody>();
        var ci = CultureInfo.InvariantCulture;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.Length < 102) continue;
            string F(int from, int to) => line.Substring(from - 1, Math.Min(to, line.Length) - from + 1).Trim();
            if (!int.TryParse(F(15, 18), out int year) || !int.TryParse(F(20, 21), out int month)
                || !double.TryParse(F(23, 29), NumberStyles.Float, ci, out double day)) continue;
            if (!double.TryParse(F(31, 39), NumberStyles.Float, ci, out double q) || !double.TryParse(F(42, 49), NumberStyles.Float, ci, out double e)
                || !double.TryParse(F(52, 59), NumberStyles.Float, ci, out double w) || !double.TryParse(F(62, 69), NumberStyles.Float, ci, out double node)
                || !double.TryParse(F(72, 79), NumberStyles.Float, ci, out double inc)) continue;
            double h = double.TryParse(F(92, 95), NumberStyles.Float, ci, out var hh) ? hh : double.NaN;
            double g = double.TryParse(F(97, 100), NumberStyles.Float, ci, out var gg) ? gg : 4.0;
            string name = line.Length >= 103 ? F(103, Math.Min(158, line.Length)) : "";
            if (name.Length == 0) continue;
            // Datum (TT) → julianskt dygn
            int d0 = (int)Math.Floor(day);
            DateTime t;
            try { t = new DateTime(year, month, Math.Max(1, d0), 0, 0, 0, DateTimeKind.Utc).AddDays(day - d0); }
            catch (ArgumentOutOfRangeException) { continue; }
            double tp = SkyFrame.JulianDay(t);
            list.Add(new SmallBody
            {
                Name = name, Kind = SmallKind.Comet, Q = q, E = e, I = inc, Node = node, Peri = w, Tp = tp, H = h, G = g,
                About = "",
            });
        }
        return list;
    }

    /// <summary>Lägen för allt som är tillräckligt ljust just nu (kometer svagare än <paramref name="cometLimit"/> hoppas över).</summary>
    public List<SmallState> StatesNow(SkyFrame f, double cometLimit = 15)
    {
        var list = new List<SmallState>();
        foreach (var b in Dwarfs) list.Add(b.State(f));
        foreach (var c in Comets)
        {
            // Snabb gallring: kometer långt från solen är svaga.
            var s = c.State(f);
            if (!double.IsNaN(s.Magnitude) && s.Magnitude <= cometLimit) list.Add(s);
        }
        return list;
    }
}
