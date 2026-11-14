using System.Globalization;
using System.Text;
using System.Windows.Media;

namespace Astronomy.Astro;

/// <summary>En av planeternas större månar.</summary>
/// <param name="RadiusKm">Medelradie.</param>
/// <param name="DistanceKm">Banans storaxel (medelavstånd från planetens mitt).</param>
/// <param name="PeriodDays">Omloppstid; negativ för månar som går baklänges (retrograd).</param>
public sealed record PlanetMoon(string Name, double RadiusKm, double DistanceKm, double PeriodDays, Color Color, string Composition, string Note);

/// <summary>Planeternas månar: hur många som är kända och fakta om de största.</summary>
public static class Moons
{
    private static readonly CultureInfo Sv = new("sv-SE");
    private static Color C(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

    /// <summary>Antal månar med kända banor enligt IAU:s Minor Planet Center. Antalet växer när nya små månar hittas.</summary>
    public static (int Count, string AsOf) Known(string planetId) => planetId switch
    {
        "mars" => (2, ""),
        "jupiter" => (115, "april 2026"),
        "saturn" => (293, "juni 2026"),
        "uranus" => (29, "2025"),
        "neptune" => (16, "2024"),
        _ => (0, ""),
    };

    /// <summary>Namnen på Jupiters fyra galileiska månar, i samma ordning som <see cref="Galilean"/>.</summary>
    public static readonly string[] GalileanNames = ["Io", "Europa", "Ganymedes", "Callisto"];

    /// <summary>
    /// Var Jupiters fyra stora månar befinner sig just nu (Meeus, Astronomical Algorithms kap. 44, den enklare metoden,
    /// noggrann till några hundradels jupiterradier). Svaret är varje månes läge relativt Jupiters mitt i km, i samma
    /// koordinatsystem som <paramref name="jupiterToEarth"/> och <paramref name="pole"/>. Vinkeln u räknas från
    /// riktningen mot jorden (u = 0: månen står mitt framför Jupiter sett härifrån) och växer i banans riktning.
    /// </summary>
    public static Vec3[] Galilean(double jdTt, Vec3 jupiterToEarth, Vec3 pole)
    {
        const double Rj = 71_492; // km
        double D(double x) => x * AstroMath.Deg;
        double d = jdTt - 2451545.0;
        double V = 172.74 + 0.00111588 * d;
        double M = 357.529 + 0.9856003 * d;
        double N = 20.020 + 0.0830853 * d + 0.329 * Math.Sin(D(V));
        double J = 66.115 + 0.9025179 * d - 0.329 * Math.Sin(D(V));
        double A = 1.915 * Math.Sin(D(M)) + 0.020 * Math.Sin(D(2 * M));
        double B = 5.555 * Math.Sin(D(N)) + 0.168 * Math.Sin(D(2 * N));
        double K = J + A - B;
        double R = 1.00014 - 0.01671 * Math.Cos(D(M)) - 0.00014 * Math.Cos(D(2 * M));
        double r = 5.20872 - 0.25208 * Math.Cos(D(N)) - 0.00611 * Math.Cos(D(2 * N));
        double delta = Math.Sqrt(r * r + R * R - 2 * r * R * Math.Cos(D(K)));
        double psi = Math.Asin(Math.Clamp(R / delta * Math.Sin(D(K)), -1, 1)) * AstroMath.Rad;
        double t = d - delta / 173;   // ljustiden
        double u1 = 163.8069 + 203.4058646 * t + psi - B;
        double u2 = 358.4140 + 101.2916335 * t + psi - B;
        double u3 = 5.7176 + 50.2345180 * t + psi - B;
        double u4 = 224.8092 + 21.4879800 * t + psi - B;
        double G = 331.18 + 50.310482 * t;
        double H = 87.45 + 21.569231 * t;
        double c1 = 0.473 * Math.Sin(D(2 * (u1 - u2))), c2 = 1.065 * Math.Sin(D(2 * (u2 - u3)));
        double c3 = 0.165 * Math.Sin(D(G)), c4 = 0.843 * Math.Sin(D(H));
        double r1 = 5.9057 - 0.0244 * Math.Cos(D(2 * (u1 - u2)));
        double r2 = 9.3966 - 0.0882 * Math.Cos(D(2 * (u2 - u3)));
        double r3 = 14.9883 - 0.0216 * Math.Cos(D(G));
        double r4 = 26.3627 - 0.1939 * Math.Cos(D(H));

        var p = pole.Normalized();
        var f = jupiterToEarth - p * jupiterToEarth.Dot(p);
        f = f.Length < 1e-12 ? p.Cross(new Vec3(0.3, 0.5, 0.8)).Normalized() : f.Normalized();
        var g = p.Cross(f);   // banans riktning (moturs sett från norr)
        Vec3 At(double u, double rr) => (f * Math.Cos(D(u)) + g * Math.Sin(D(u))) * (rr * Rj);
        return [At(u1 + c1, r1), At(u2 + c2, r2), At(u3 + c3, r3), At(u4 + c4, r4)];
    }

    public static IReadOnlyList<PlanetMoon> Of(string planetId) => planetId switch
    {
        "mars" => Mars,
        "jupiter" => Jupiter,
        "saturn" => Saturn,
        "uranus" => Uranus,
        "neptune" => Neptune,
        _ => [],
    };

    private static readonly PlanetMoon[] Mars =
    [
        new("Phobos", 11.1, 9_376, 0.319, C(120, 105, 95), "Mörk, kolrik sten och damm – liknar en asteroid.",
            "Potatisformad (27 × 22 × 18 km). Den går ett varv på under 8 timmar, snabbare än Mars roterar, och närmar sig planeten: om ungefär 50 miljoner år slits den sönder eller störtar."),
        new("Deimos", 6.2, 23_463, 1.263, C(140, 125, 110), "Mörk, kolrik sten täckt av fint damm.",
            "Den minsta av de två (15 × 12 × 11 km). Troligen bildade båda månarna efter en jättekollision med Mars."),
    ];

    private static readonly PlanetMoon[] Jupiter =
    [
        new("Io", 1_821.6, 421_700, 1.769, C(225, 205, 110), "Silikatsten kring en järnkärna, ytan täckt av svavel och svaveldioxidfrost.",
            "Solsystemets mest vulkaniska kropp – över 400 aktiva vulkaner. Tidvattenkrafter från Jupiter knådar månen och värmer den inifrån."),
        new("Europa", 1_560.8, 671_034, 3.551, C(225, 215, 195), "Ett 15–25 km tjockt istäcke över ett globalt saltvattenhav, och därunder sten och en järnkärna.",
            "Havet under isen innehåller troligen dubbelt så mycket vatten som jordens alla hav – en av de bästa platserna att leta liv på. Sonderna Europa Clipper och JUICE är på väg."),
        new("Ganymedes", 2_634.1, 1_070_412, 7.155, C(170, 160, 145), "Ungefär hälften is och hälften sten, med en flytande järnkärna och ett saltvattenhav djupt under ytan.",
            "Solsystemets största måne – större än planeten Merkurius – och den enda månen med ett eget magnetfält."),
        new("Callisto", 2_410.3, 1_882_709, 16.689, C(120, 110, 100), "En blandning av is och sten som aldrig skiktats ordentligt, kanske med ett hav djupt inne.",
            "Den mest kraterbestrodda ytan i solsystemet – nästan oförändrad på fyra miljarder år."),
        new("Amalthea", 83.5, 181_366, 0.498, C(170, 95, 70), "Porös is och sten, rödaktig av svavel från Io.",
            "Avlång (250 × 146 × 128 km) och så lätt att den kan vara en hög av löst grus."),
        new("Himalia", 70, 11_461_000, 250.6, C(130, 125, 120), "Mörk sten, som en asteroid.",
            "Den största av Jupiters yttre, oregelbundna månar – troligen en infångad asteroid."),
    ];

    private static readonly PlanetMoon[] Saturn =
    [
        new("Mimas", 198.2, 185_539, 0.942, C(200, 200, 200), "Nästan bara vattenis med lite sten.",
            "Kratern Herschel är en tredjedel så bred som hela månen. Nya mätningar tyder på ett ungt hav under isen."),
        new("Enceladus", 252.1, 237_948, 1.370, C(245, 248, 252), "Is ovanpå en stenkärna, med ett globalt saltvattenhav.",
            "Gejsrar vid sydpolen sprutar ut vatten med salter och organiska ämnen – de bildar Saturnus E-ring. Den vitaste kroppen i solsystemet."),
        new("Tethys", 531.1, 294_619, 1.888, C(220, 220, 215), "Nästan ren vattenis.",
            "Har en 400 km bred krater (Odysseus) och en kanjon, Ithaca Chasma, som sträcker sig tre fjärdedelar runt månen."),
        new("Dione", 561.4, 377_396, 2.737, C(205, 205, 200), "Is runt en större stenkärna.",
            "Ljusa isklippor ritar ett nät över ena halvklotet. Kan ha ett hav djupt under ytan."),
        new("Rhea", 763.8, 527_108, 4.518, C(195, 192, 188), "Ungefär tre fjärdedelar is och en fjärdedel sten.",
            "Saturnus näst största måne, en gammal och kraterfylld isvärld."),
        new("Titan", 2_574.7, 1_221_870, 15.945, C(220, 160, 70), "Is och sten, med ett saltvattenhav under isen – och en tät atmosfär av kväve.",
            "Större än Merkurius och den enda månen med tjock atmosfär – trycket vid ytan är 1,5 gånger jordens. Det regnar metan som rinner i floder ut i sjöar och hav av flytande metan och etan. Huygens landade där 2005, och Dragonfly ska flyga där."),
        new("Hyperion", 135, 1_500_934, 21.28, C(170, 145, 120), "Mycket porös is – som en tvättsvamp.",
            "Oregelbunden (360 × 266 × 205 km) och tumlar kaotiskt: det går inte att förutsäga hur den roterar."),
        new("Iapetus", 734.5, 3_560_820, 79.32, C(150, 130, 110), "Mest is, med lite sten.",
            "Tvåfärgad: ena halvklotet är kolsvart, det andra snövitt. Ett 13 km högt berg löper längs ekvatorn som en söm."),
        new("Phoebe", 106.5, 12_929_400, -550.6, C(80, 75, 70), "Mörk is och sten, rik på kolföreningar.",
            "Går baklänges runt Saturnus – en infångad isklump från solsystemets utkant."),
    ];

    private static readonly PlanetMoon[] Uranus =
    [
        new("Miranda", 235.8, 129_390, 1.413, C(185, 185, 185), "Is och sten.",
            "Ett lapptäcke av olika terränger, och Verona Rupes – en klippa som är omkring 20 km hög, den högsta kända i solsystemet."),
        new("Ariel", 578.9, 191_020, 2.520, C(200, 200, 200), "Ungefär hälften is och hälften sten.",
            "Den ljusaste av Uranus månar, med dalar som tyder på att ytan förnyats av is som runnit fram."),
        new("Umbriel", 584.7, 266_000, 4.144, C(110, 110, 110), "Is och sten under en mörk yta.",
            "Den mörkaste av de stora månarna, med en gåtfull ljus ring (kratern Wunda)."),
        new("Titania", 788.4, 435_910, 8.706, C(180, 175, 170), "Ungefär hälften is och hälften sten.",
            "Uranus största måne, med kanjoner som är upp till 1 500 km långa."),
        new("Oberon", 761.4, 583_520, 13.46, C(160, 150, 145), "Is och sten.",
            "Den yttersta stora månen; kraterbotten har mörkt material. Ett 6 km högt berg syns vid kanten."),
    ];

    private static readonly PlanetMoon[] Neptune =
    [
        new("Proteus", 210, 117_647, 1.122, C(110, 105, 100), "Mörk is och sten.",
            "Nästan så stor som en kropp kan bli utan att dras ihop till ett klot."),
        new("Triton", 1_353.4, 354_759, -5.877, C(215, 200, 195), "Kväveis på ytan över vattenis och en stenkärna – kanske ett hav.",
            "Går baklänges runt Neptunus: en infångad dvärgplanet från Kuiperbältet. Voyager 2 såg gejsrar av kväve 8 km upp. Bär över 99,5 % av all massa som kretsar kring Neptunus."),
        new("Nereid", 170, 5_513_818, 360.1, C(160, 155, 150), "Is och sten.",
            "Har en av de mest avlånga banorna av alla månar – avståndet till Neptunus varierar mellan 1,4 och 9,7 miljoner km."),
    ];

    /// <summary>Texten "Kända månar" för informationspanelerna.</summary>
    public static string CountText(string planetId)
    {
        var (n, asOf) = Known(planetId);
        if (n == 0) return "Inga";
        var list = Of(planetId);
        string named = list.Count == 0 ? "" : planetId == "mars" ? " (Phobos och Deimos)" : "";
        return asOf.Length > 0 ? $"{n} kända ({asOf}){named}" : $"{n}{named}";
    }

    /// <summary>Fördjupningstext om planetens månar, med storlek, avstånd, omloppstid och sammansättning.</summary>
    public static string Describe(string planetId, string planetName)
    {
        var list = Of(planetId);
        var (n, asOf) = Known(planetId);
        if (list.Count == 0) return "";
        var sb = new StringBuilder();
        if (n > list.Count)
            sb.Append($"{planetName} har {n} kända månar{(asOf.Length > 0 ? $" ({asOf})" : "")}. De flesta är bara några kilometer stora, ")
              .Append("och många är infångade småkroppar som går i vida, lutande banor – ofta baklänges. Antalet ökar när teleskopen hittar allt mindre månar. ")
              .Append("Här är de största och mest kända:\n\n");
        foreach (var m in list)
        {
            double diam = m.RadiusKm * 2;
            string size = diam > 4880 * 0.98 ? $"{N(diam)} km i diameter – större än Merkurius"
                : diam > 3474 * 0.9 ? $"{N(diam)} km i diameter – ungefär som vår måne"
                : $"{N(diam)} km i diameter";
            string period = Math.Abs(m.PeriodDays) < 2 ? $"{N(Math.Abs(m.PeriodDays) * 24, 1)} timmar" : $"{N(Math.Abs(m.PeriodDays), 1)} dygn";
            string dist = m.DistanceKm >= 1e6 ? $"{N(m.DistanceKm / 1e6, 2)} miljoner km" : $"{N(m.DistanceKm)} km";
            sb.Append($"{m.Name} – {size}\n")
              .Append($"· {dist} från {planetName} · ett varv på {period}{(m.PeriodDays < 0 ? " (baklänges)" : "")}\n")
              .Append($"Består av: {m.Composition} {m.Note}\n\n");
        }
        return sb.ToString().TrimEnd();
    }

    private static string N(double v, int dec = 0) => v.ToString("N" + dec, Sv);
}
