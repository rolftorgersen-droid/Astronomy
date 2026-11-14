using System.Text.Json;

namespace Astronomy.Services;

/// <summary>Programinställningar, sparas i %LocalAppData%\Astronomy\settings.json.</summary>
public sealed class AppSettings
{
    private static readonly string FilePath = Path.Combine(AppInfo.DataFolder, "settings.json");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static AppSettings Current { get; } = Load();

    /// <summary>Leta efter nya versioner automatiskt (vid start och var tolfte timme).</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>Egen adress för uppdateringar (tom = rolfit.se med GitHub som reserv).</summary>
    public string UpdateUrl { get; set; } = "";

    /// <summary>Version som användaren valt att hoppa över.</summary>
    public string SkippedVersion { get; set; } = "";

    /// <summary>Vald ort.</summary>
    public string City { get; set; } = "Stockholm";

    // Vad som visas på himlen
    public bool ShowConstellationLines { get; set; } = true;
    public bool ShowConstellationNames { get; set; } = true;
    public bool ShowStarNames { get; set; } = true;
    public bool ShowAltAzGrid { get; set; }
    public bool ShowEquatorialGrid { get; set; }
    public bool ShowEcliptic { get; set; } = true;
    public bool ShowDeepSky { get; set; } = true;
    /// <summary>Vintergatan (ESO:s panorama) som bakgrund när det är mörkt.</summary>
    public bool ShowMilkyWay { get; set; } = true;
    /// <summary>Kometer, dvärgplaneter och asteroider på himlen.</summary>
    public bool ShowSmallBodies { get; set; } = true;
    /// <summary>Svagaste stjärnor som ritas (magnitud). Lägre tal = färre och tydligare stjärnor.</summary>
    public double StarMagLimit { get; set; } = 6.0;
    /// <summary>Vintergatans styrka, 0–1.</summary>
    public double MilkyWayStrength { get; set; } = 0.8;
    public bool ShowSatellites { get; set; } = true;
    public bool ShowBelowHorizon { get; set; }
    /// <summary>Dagsljus och skymning döljer svaga stjärnor, som i verkligheten.</summary>
    public bool RealisticSky { get; set; } = true;
    /// <summary>Helskärm och skrivbordsbakgrund: mörk himmel med stjärnor även när solen är uppe.</summary>
    public bool ScreenAlwaysNight { get; set; } = true;
    /// <summary>Helskärm: stjärnorna tindrar (mest nära horisonten, där luften är tjockast).</summary>
    public bool ScreenTwinkle { get; set; } = true;
    /// <summary>Rött nattläge som bevarar mörkerseendet.</summary>
    public bool NightMode { get; set; }

    /// <summary>Bästa resultat per quizämne (antal rätt av 10).</summary>
    public Dictionary<string, int> QuizBest { get; set; } = [];

    // Senaste blickriktning
    public double ViewAz { get; set; } = 180;
    public double ViewAlt { get; set; } = 30;
    public double ViewFov { get; set; } = 100;

    private static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch (Exception ex)
        {
            Infrastructure.Log.Error("Inställningarna kunde inte läsas – standardvärden används", ex);
        }
        return new AppSettings();
    }

    public void Save()
    {
        try { File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json)); }
        catch (Exception ex) { Infrastructure.Log.Error("Inställningarna kunde inte sparas", ex); }
    }
}
