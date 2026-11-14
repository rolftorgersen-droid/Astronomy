namespace Astronomy.Astro;

/// <summary>Det objekt som användaren har valt på himlen.</summary>
public sealed record SkySelection(Star? Star = null, BodyInfo? Body = null, Constellation? Constellation = null, DeepSkyObject? Dso = null, Sgp4? Sat = null,
    SmallBody? Small = null)
{
    public string Name => Star?.DisplayName ?? Body?.Name ?? Dso?.DisplayName ?? Sat?.Tle.Name ?? Small?.Name ?? Constellation?.Swedish ?? "";

    public bool Same(SkySelection? o) =>
        o is not null && ReferenceEquals(Star, o.Star) && ReferenceEquals(Body, o.Body) && ReferenceEquals(Constellation, o.Constellation)
        && ReferenceEquals(Dso, o.Dso) && ReferenceEquals(Sat, o.Sat) && ReferenceEquals(Small, o.Small);
}

/// <summary>Hjälp för att räkna fram var ett objekt syns för observatören.</summary>
public static class Topocentric
{
    /// <summary>
    /// Horisontvektor för ett solsystemsobjekt sett från observatörens plats (inte jordens mitt).
    /// För månen gör det upp till en grad: den står så nära att jordradien märks (parallax).
    /// </summary>
    public static Vec3 Horizon(BodyState b, SkyFrame f)
    {
        var h = f.ToHorizon(b.Geo.Normalized());
        if (b.Info.Kind == BodyKind.Moon)
        {
            double distEarthRadii = b.DistanceKm / AstroMath.EarthRadiusKm;
            h = (h * distEarthRadii - new Vec3(0, 0, 1)).Normalized();
        }
        return h;
    }

    /// <summary>Höjd och azimut (grader, geometriska) för ett objekt.</summary>
    public static (double Alt, double Az) AltAz(SkySelection sel, SkyFrame f, IReadOnlyList<BodyState> bodies)
    {
        var h = HorizonOf(sel, f, bodies);
        return h is { } v ? SkyFrame.AltAz(v) : (double.NaN, double.NaN);
    }

    public static Vec3? HorizonOf(SkySelection sel, SkyFrame f, IReadOnlyList<BodyState> bodies)
    {
        if (sel.Star is { } s) return f.ToHorizon(s.Dir);
        if (sel.Constellation is { } c) return f.ToHorizon(c.Center);
        if (sel.Dso is { } d) return f.ToHorizon(d.Dir);
        if (sel.Small is { } sb) return f.ToHorizon(sb.State(f).Dir);
        if (sel.Sat is { } sat) return Services.SatelliteService.Look(sat, f.Utc, f.LatitudeDeg, f.LongitudeDeg)?.Horizon;
        if (sel.Body is { } bi)
        {
            var b = bodies.FirstOrDefault(x => ReferenceEquals(x.Info, bi));
            if (b is not null) return Horizon(b, f);
        }
        return null;
    }

    /// <summary>J2000-riktning (för upp/nedgångsberäkning av en stjärna eller stjärnbild).</summary>
    public static Vec3? J2000Of(SkySelection sel) => sel.Star?.Dir ?? sel.Dso?.Dir ?? sel.Constellation?.Center;
}
