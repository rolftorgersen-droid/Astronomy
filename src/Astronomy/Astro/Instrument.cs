namespace Astronomy.Astro;

/// <summary>Ett optiskt instrument: kikare eller teleskop med ett visst okular.</summary>
public sealed record Instrument(string Name, string Short, double ApertureMm, int Magnification, double FovDeg, double LimitMag, double FocalMm, double EyepieceMm)
{
    public override string ToString() => Short;

    /// <summary>Upplösning enligt Dawes gräns (bågsekunder).</summary>
    public double DawesArcsec => 116.0 / ApertureMm;
    /// <summary>Hur mycket mer ljus än ögat (7 mm pupill).</summary>
    public double LightGain => Math.Pow(ApertureMm / 7.0, 2);
    /// <summary>Utgångspupill (mm): ljusknippet som når ögat.</summary>
    public double ExitPupilMm => ApertureMm / Magnification;

    public static IReadOnlyList<Instrument?> All { get; } =
    [
        null,
        new("Kikare 8×42", "Kikare 8×42", 42, 8, 7.5, 10.0, 0, 0),
        new("Kikare 10×50", "Kikare 10×50", 50, 10, 6.5, 10.5, 0, 0),
        new("Teleskop 114 mm, 25 mm okular", "Teleskop 114 mm · 36×", 114, 36, 1.4, 12.3, 900, 25),
        new("Teleskop 200 mm, 25 mm okular", "Teleskop 200 mm · 48×", 200, 48, 1.08, 13.5, 1200, 25),
        new("Teleskop 200 mm, 10 mm okular", "Teleskop 200 mm · 120×", 200, 120, 0.43, 13.5, 1200, 10),
    ];
}
