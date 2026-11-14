using System.Globalization;
using System.Text.Json;
using Astronomy.Astro;
using Astronomy.Infrastructure;

namespace Astronomy.Services;

/// <summary>Molnighet för en timme: andel av himlen som täcks av moln (0–100 %).</summary>
public sealed record CloudHour(DateTime Utc, double CloudPct, double? TempC);

/// <summary>
/// Molnprognos för orten: i första hand SMHI:s öppna prognoser (SNOW, snow1g), i andra hand MET Norway (yr.no).
/// Prognosen sparas en timme i minnet.
/// </summary>
public static class WeatherService
{
    private static readonly Dictionary<string, (DateTime Fetched, List<CloudHour> Hours, string Source)> Cache = [];

    public static async Task<(List<CloudHour> Hours, string Source)> GetCloudsAsync(City city)
    {
        string key = city.Name;
        if (Cache.TryGetValue(key, out var c) && DateTime.UtcNow - c.Fetched < TimeSpan.FromHours(1)) return (c.Hours, c.Source);
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"Astronomy/{AppInfo.Version} (+{AppInfo.Repository})");
        var ci = CultureInfo.InvariantCulture;
        string lat = city.Lat.ToString("0.0000", ci), lon = city.Lon.ToString("0.0000", ci);

        // SMHI SNOW (snow1g)
        try
        {
            var json = await http.GetStringAsync($"https://opendata-download-metfcst.smhi.se/api/category/snow1g/version/1/geotype/point/lon/{lon}/lat/{lat}/data.json").ConfigureAwait(false);
            var hours = ParseSmhi(json);
            if (hours.Count > 0)
            {
                Cache[key] = (DateTime.UtcNow, hours, "SMHI");
                return (hours, "SMHI");
            }
        }
        catch (Exception ex) { Log.Error("SMHI:s prognos kunde inte hämtas", ex); }

        // MET Norway (yr.no) som reserv
        try
        {
            var json = await http.GetStringAsync($"https://api.met.no/weatherapi/locationforecast/2.0/compact?lat={lat}&lon={lon}").ConfigureAwait(false);
            var hours = ParseMet(json);
            if (hours.Count > 0)
            {
                Cache[key] = (DateTime.UtcNow, hours, "MET Norway (yr.no)");
                return (hours, "MET Norway (yr.no)");
            }
        }
        catch (Exception ex) { Log.Error("MET Norways prognos kunde inte hämtas", ex); }
        return ([], "");
    }

    /// <summary>
    /// SMHI:s svar läses tåligt: tid i "time" (eller "validTime"), värden antingen som ett objekt "data" med namn → värde
    /// eller som en lista "parameters" med name/values. Molnigheten kan vara i oktas (0–8) eller procent.
    /// </summary>
    private static List<CloudHour> ParseSmhi(string json)
    {
        var list = new List<CloudHour>();
        bool anyOctas = false;
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("timeSeries", out var ts)) return list;
        foreach (var step in ts.EnumerateArray())
        {
            string? t = step.TryGetProperty("time", out var tt) ? tt.GetString() : step.TryGetProperty("validTime", out var vt) ? vt.GetString() : null;
            if (t is null || !DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc)) continue;
            double? cloud = null, temp = null;
            bool octas = false;
            void Consider(string name, double v)
            {
                string n = name.ToLowerInvariant();
                if (n is "tcc_mean" or "tcc") { cloud ??= v; octas = true; }
                else if (n.Contains("cloud") && (n.Contains("total") || n == "cloud_area_fraction" || n == "cloud_cover")) { cloud = v; octas = n.Contains("octa"); }
                else if (n is "t" or "air_temperature") temp = v;
            }
            if (step.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
                foreach (var p in data.EnumerateObject())
                    if (p.Value.ValueKind == JsonValueKind.Number) Consider(p.Name, p.Value.GetDouble());
            if (step.TryGetProperty("parameters", out var pars) && pars.ValueKind == JsonValueKind.Array)
                foreach (var p in pars.EnumerateArray())
                    if (p.TryGetProperty("name", out var nm) && p.TryGetProperty("values", out var vals) && vals.GetArrayLength() > 0
                        && vals[0].ValueKind == JsonValueKind.Number)
                        Consider(nm.GetString() ?? "", vals[0].GetDouble());
            if (cloud is null || cloud < 0 || cloud > 100) continue;
            if (octas) anyOctas = true;
            list.Add(new CloudHour(utc, octas ? cloud.Value / 8 * 100 : cloud.Value, temp));
        }
        // Om alla värden ligger mellan 0 och 8 är det oktas, inte procent.
        if (!anyOctas && list.Count > 0 && list.All(h => h.CloudPct <= 8.0001))
            list = list.Select(h => h with { CloudPct = h.CloudPct / 8 * 100 }).ToList();
        return list;
    }

    private static List<CloudHour> ParseMet(string json)
    {
        var list = new List<CloudHour>();
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("properties", out var props) || !props.TryGetProperty("timeseries", out var ts)) return list;
        foreach (var step in ts.EnumerateArray())
        {
            if (!DateTime.TryParse(step.GetProperty("time").GetString(), CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc)) continue;
            var det = step.GetProperty("data").GetProperty("instant").GetProperty("details");
            if (!det.TryGetProperty("cloud_area_fraction", out var cf)) continue;
            double? temp = det.TryGetProperty("air_temperature", out var at) ? at.GetDouble() : null;
            list.Add(new CloudHour(utc, cf.GetDouble(), temp));
        }
        return list;
    }
}
