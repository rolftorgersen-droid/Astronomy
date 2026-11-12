namespace Astronomy.Astro;

/// <summary>Resultat av en upp- och nedgångsberäkning för ett dygn.</summary>
public sealed record RiseSetResult(DateTime? Rise, DateTime? Transit, DateTime? Set, double TransitAltDeg, bool AlwaysUp, bool NeverUp);

public static class RiseSet
{
    /// <summary>
    /// Söker upp- och nedgång samt kulmination under ett lokalt dygn (midnatt till midnatt) genom att
    /// räkna höjden var tionde minut och interpolera där den passerar h0.
    /// </summary>
    /// <param name="localDate">Dagen (lokal tid).</param>
    /// <param name="altitude">Geometrisk höjd (grader) vid en given tid och plats.</param>
    /// <param name="h0">Höjden som räknas som upp/ned, t.ex. −0,833° för solen (refraktion + solens radie).</param>
    public static RiseSetResult Compute(DateTime localDate, double lat, double lon, Func<SkyFrame, double> altitude, double h0)
    {
        var startLocal = DateTime.SpecifyKind(localDate.Date, DateTimeKind.Unspecified);
        DateTime startUtc;
        try { startUtc = TimeZoneInfo.ConvertTimeToUtc(startLocal, TimeZoneInfo.Local); }
        catch { startUtc = DateTime.SpecifyKind(startLocal, DateTimeKind.Utc); }

        const int steps = 144;
        var alts = new double[steps + 1];
        var times = new DateTime[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            times[i] = startUtc.AddMinutes(i * 10);
            alts[i] = altitude(new SkyFrame(times[i], lat, lon));
        }

        DateTime? rise = null, set = null;
        int maxI = 0;
        for (int i = 0; i < steps; i++)
        {
            if (alts[i + 1] > alts[maxI]) maxI = i + 1;
            double a = alts[i] - h0, b = alts[i + 1] - h0;
            if (a < 0 && b >= 0 && rise is null) rise = Interp(times[i], a, b);
            else if (a >= 0 && b < 0 && set is null) set = Interp(times[i], a, b);
        }

        // Finjustera kulminationen med en parabel genom tre punkter.
        DateTime transit = times[maxI];
        double transitAlt = alts[maxI];
        if (maxI > 0 && maxI < steps)
        {
            double y0 = alts[maxI - 1], y1 = alts[maxI], y2 = alts[maxI + 1];
            double denom = y0 - 2 * y1 + y2;
            if (Math.Abs(denom) > 1e-9)
            {
                double off = 0.5 * (y0 - y2) / denom; // i steg, −0,5…0,5
                transit = times[maxI].AddMinutes(off * 10);
                transitAlt = y1 - 0.25 * (y0 - y2) * off;
            }
        }

        bool always = alts.All(a => a >= h0);
        bool never = alts.All(a => a < h0);
        return new RiseSetResult(
            rise?.ToLocalTime(), never ? null : transit.ToLocalTime(), set?.ToLocalTime(),
            transitAlt, always, never);

        static DateTime Interp(DateTime t0, double a, double b) => t0.AddMinutes(10 * (a / (a - b)));
    }
}
