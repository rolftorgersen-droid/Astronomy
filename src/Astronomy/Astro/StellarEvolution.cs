namespace Astronomy.Astro;

public enum StageKind
{
    Cloud, Protostar, MainSequence, BlueDwarf, Subgiant, RedGiant, HeliumFlash, Agb, PlanetaryNebula, WhiteDwarf,
    BlueSupergiant, RedSupergiant, WolfRayet, FinalBurning, Supernova, NeutronStar, BlackHole,
}

/// <summary>Ett skede i en stjärnas liv: var i HR-diagrammet den är (från → till) och hur länge.</summary>
public sealed class Stage
{
    public required StageKind Kind { get; init; }
    public required string Name { get; init; }
    /// <summary>Vad som händer i kärnan.</summary>
    public required string Core { get; init; }
    public required string Description { get; init; }
    /// <summary>Fördjupning med fysiken (kan innehålla formelrader som börjar med fyra mellanslag).</summary>
    public string Deep { get; init; } = "";
    public double T0 { get; init; }
    public double L0 { get; init; }
    public double T1 { get; init; }
    public double L1 { get; init; }
    /// <summary>Hur länge skedet varar (år).</summary>
    public double Years { get; init; }
    /// <summary>Ålder när skedet börjar (år).</summary>
    public double StartAge { get; set; }
    /// <summary>Skedet syns inte i HR-diagrammet (gasmoln, neutronstjärna, svart hål).</summary>
    public bool OffDiagram { get; init; }
    /// <summary>Radie i solradier om den inte följer av L och T (kompakta objekt).</summary>
    public double? FixedRadius { get; init; }
}

/// <summary>
/// En förenklad modell av hur en stjärna utvecklas beroende på massan. Siffrorna bygger på
/// välkända samband (massa–luminositet, livstid ∝ M/L) och typiska värden från stjärnmodeller.
/// Den är tänkt att visa förloppet och storleksordningarna rätt, inte att ersätta riktiga modeller.
/// </summary>
public static class StellarEvolution
{
    public const double UniverseAgeYears = 13.8e9;

    /// <summary>Luminositet på nollålders huvudserien (L☉) för massan M (M☉).</summary>
    public static double ZamsLuminosity(double m) => m switch
    {
        < 0.43 => 0.23 * Math.Pow(m, 2.3),
        < 2 => Math.Pow(m, 4),
        < 55 => 1.4 * Math.Pow(m, 3.5),
        _ => 32000 * m,
    };

    public static double ZamsRadius(double m) => m <= 1 ? Math.Pow(m, 0.8) : Math.Pow(m, 0.57);

    public static double Temperature(double lum, double radius) => StarPhysics.SunTemperature * Math.Pow(lum / (radius * radius), 0.25);

    /// <summary>Tid på huvudserien (år): bränslet ∝ M, förbrukningen ∝ L, normerat mot solens 10 miljarder år.</summary>
    public static double MainSequenceYears(double m) => Math.Max(3e6, 1e10 * Math.Pow(m, -2.5));

    /// <summary>Massan hos den vita dvärg som blir kvar (samband mellan begynnelsemassa och slutmassa).</summary>
    public static double WhiteDwarfMass(double m) => Math.Min(1.35, 0.109 * m + 0.394);

    public static string Fate(double m) => m switch
    {
        < 0.5 => "röd dvärg som lever längre än universum hittills funnits och till sist blir en vit dvärg av helium",
        < 8 => $"vit dvärg på ≈ {WhiteDwarfMass(m):0.00} solmassor, omgiven av en planetarisk nebulosa",
        < 25 => "supernova som lämnar en neutronstjärna efter sig",
        _ => "supernova (eller direkt kollaps) som lämnar ett svart hål efter sig",
    };

    public static List<Stage> Track(double m)
    {
        double l0 = ZamsLuminosity(m), r0 = ZamsRadius(m), t0 = Temperature(l0, r0);
        double tms = MainSequenceYears(m);
        double lEnd = l0 * (m < 0.5 ? 1.3 : m < 1.5 ? 2.0 : 1.6);
        double rEnd = r0 * (m < 0.5 ? 1.1 : 1.6);
        double tEnd = Temperature(lEnd, rEnd);
        double preMs = Math.Min(5e8, 3e7 * Math.Pow(m, -2.5));
        var s = new List<Stage>();

        // --- Gasmoln och kollaps
        s.Add(new Stage
        {
            Kind = StageKind.Cloud, Name = "Gasmoln som kollapsar", OffDiagram = true, Years = 1e6,
            T0 = 10, L0 = 0, T1 = 10, L1 = 0,
            Core = "Ingen fusion – gravitationen drar ihop gasen",
            Description = "Allt börjar i ett kallt molekylmoln av väte och helium, bara 10–20 grader över absoluta nollpunkten. " +
                          "När en del av molnet blir tätt nog vinner gravitationen över gasens tryck och klumpen faller ihop. " +
                          "Ett moln brukar splittras i många klumpar, så stjärnor föds i grupper.",
            Deep = "Molnet kollapsar om dess massa är större än Jeansmassan – se räknaren längst ned. " +
                   "Fallet tar ungefär en frifallstid:\n\n    t_ff = √(3π / (32·G·ρ))\n\n" +
                   "För ett typiskt moln (10⁴ molekyler/cm³) blir det några hundratusen år. När gasen pressas ihop omvandlas lägesenergi till värme.",
        });

        // --- Protostjärna
        s.Add(new Stage
        {
            Kind = StageKind.Protostar, Name = "Protostjärna", Years = preMs,
            T0 = m < 8 ? 3300 : t0 * 0.55, L0 = m < 8 ? Math.Max(l0 * 15, 3) : l0 * 0.7,
            T1 = t0, L1 = l0,
            Core = "Ingen fusion ännu – den lyser av värmen från sammandragningen",
            Description = "Den unga stjärnan är omgiven av en skiva av gas och stoft, där planeter kan bildas. " +
                          "Den drar ihop sig och blir hetare inuti. Först är den stor och ljusstark men sval på ytan; " +
                          "sedan krymper den nedåt och åt vänster i HR-diagrammet tills kärnan når ≈ 10 miljoner grader och fusionen tänds.",
            Deep = "Energin kommer från gravitationen. Kelvin–Helmholtz-tiden är hur länge en stjärna kan lysa bara genom att dra ihop sig:\n\n" +
                   "    t_KH ≈ G·M² / (R·L)\n\n" +
                   $"För solen blir det ≈ 30 miljoner år. Med {m:0.##} solmassor tar det här skedet omkring {Years(preMs)}. " +
                   "På 1800-talet trodde man att solen fick all sin energi så – vilket gav en alldeles för låg ålder för jorden. Svaret var kärnfusion.",
        });

        // --- Huvudserien
        string fusionCore = m < 1.3
            ? "Väte → helium genom proton–proton-kedjan"
            : "Väte → helium genom CNO-cykeln (kol, kväve och syre som katalysatorer)";
        s.Add(new Stage
        {
            Kind = StageKind.MainSequence, Name = "Huvudserien", Years = tms,
            T0 = t0, L0 = l0, T1 = tEnd, L1 = lEnd,
            Core = fusionCore,
            Description = $"Stjärnan är i jämvikt: trycket från den heta gasen håller emot gravitationen. Här tillbringar den ≈ 90 % av sitt liv – " +
                          $"för {m:0.##} solmassor omkring {Years(tms)}. Medan väte blir helium ökar ljusstyrkan sakta." +
                          (tms > UniverseAgeYears ? " Det är längre än universums ålder, så ingen sådan stjärna har ännu hunnit lämna huvudserien." : ""),
            Deep = "Fyra vätekärnor blir en heliumkärna. Heliumkärnan väger 0,7 % mindre, och skillnaden blir energi:\n\n" +
                   "    E = Δm·c²   (26,7 MeV per heliumkärna)\n\n" +
                   "Massa–luminositetssambandet säger att tunga stjärnor lyser mycket starkare:\n\n" +
                   "    L ∝ M^3,5\n\n" +
                   $"Med M = {m:0.##} M☉ blir L ≈ {Lum(l0)} L☉ i början. Bränslet räcker en tid ∝ M/L ∝ M^(−2,5) – " +
                   "därför lever tunga stjärnor kort och lätta mycket länge. " +
                   (m >= 1.3 ? "Över ≈ 1,3 solmassor dominerar CNO-cykeln, som är mycket känslig för temperaturen (∝ T¹⁷), så kärnan blir konvektiv."
                             : "Proton–proton-kedjan börjar med att två protoner slås ihop – ett så osannolikt steg (svag växelverkan) att det är därför solen lever så länge."),
        });

        if (m < 0.5)
        {
            s.Add(new Stage
            {
                Kind = StageKind.BlueDwarf, Name = "Blå dvärg (teoretisk)", Years = tms * 0.1,
                T0 = tEnd, L0 = lEnd, T1 = tEnd * 2.4, L1 = lEnd * 6,
                Core = "Det sista vätet fuserar – stjärnan blir hetare",
                Description = "Röda dvärgar blandar om hela stjärnan (de är helt konvektiva) och kan använda nästan allt sitt väte. " +
                              "Modeller förutsäger att de blir hetare och blåare mot slutet. Inga sådana finns ännu – universum är för ungt.",
                Deep = "En röd dvärg på 0,1 solmassor beräknas leva i flera biljoner år, hundratals gånger universums nuvarande ålder (13,8 miljarder år).",
            });
            double wdm = Math.Max(0.1, m * 0.9);
            s.Add(WhiteDwarf(wdm, tEnd * 2.4, lEnd * 6, helium: true));
            return WithAges(s);
        }

        if (m < 8)
        {
            bool flash = m < 2;
            double lTip = flash ? 2500 : lEnd * 15;
            double lHb = Math.Max(50, lEnd * 5);
            double lAgb = Math.Max(5000, lEnd * 40);
            s.Add(new Stage
            {
                Kind = StageKind.Subgiant, Name = "Underjätte", Years = tms * (m < 2 ? 0.08 : 0.02),
                T0 = tEnd, L0 = lEnd, T1 = m < 1.5 ? 5000 : tEnd * 0.6, L1 = lEnd * 1.3,
                Core = "Vätet i kärnan är slut. Väte fuserar i ett skal runt en heliumkärna",
                Description = "Kärnan av helium drar ihop sig och blir hetare, medan de yttre lagren börjar svälla. Stjärnan rör sig åt höger i diagrammet.",
                Deep = "Utan fusion i mitten finns inget som håller emot – heliumkärnan krymper och värms upp. " +
                       "Värmen tänder ett skal av väte runt kärnan, som lyser starkare än kärnan gjorde.",
            });
            s.Add(new Stage
            {
                Kind = StageKind.RedGiant, Name = "Röd jätte", Years = tms * 0.06,
                T0 = m < 1.5 ? 5000 : tEnd * 0.6, L0 = lEnd * 1.3, T1 = flash ? 3100 : 4000, L1 = lTip,
                Core = "Vätefusion i ett skal, heliumkärnan växer och blir allt tätare",
                Description = "Stjärnan sväller till hundra gånger sin tidigare storlek. Ytan svalnar till orangeröd, men den totala ljusstyrkan ökar enormt. " +
                              "När solen blir en röd jätte om ≈ 5 miljarder år slukar den troligen Merkurius och Venus – och kanske jorden.",
                Deep = "Radien följer av Stefan–Boltzmanns lag, R ∝ √L / T². En röd jätte med L = 2 500 L☉ och T = 3 100 K blir\n\n" +
                       "    R = √2500 · (5772/3100)² ≈ 170 R☉ ≈ 0,8 AU\n\n" +
                       "Stjärnan blåser samtidigt bort en stor del av sina yttre lager med en kraftig stjärnvind.",
            });
            s.Add(new Stage
            {
                Kind = StageKind.HeliumFlash, Name = flash ? "Heliumflash och röd klump" : "Heliumfusion (horisontalgren)",
                Years = tms * 0.012, T0 = flash ? 3100 : 4000, L0 = lTip, T1 = 4800, L1 = lHb,
                Core = "Helium → kol och syre (trippel-alfa-processen)",
                Description = flash
                    ? "När kärnan når ≈ 100 miljoner grader tänds helium explosivt – en heliumflash. Under några minuter strålar kärnan som en hel galax, " +
                      "men energin stannar inuti. Sedan krymper stjärnan och lugnar ner sig med lugn heliumfusion i kärnan."
                    : "Kärnan når ≈ 100 miljoner grader och helium börjar fusera lugnt. Stjärnan krymper och blir hetare en tid.",
                Deep = "Tre heliumkärnor (alfapartiklar) slås ihop till kol:\n\n    3 ⁴He → ¹²C + energi\n\n" +
                       "och en del kol fångar ytterligare en heliumkärna och blir syre. Nästan allt kol och syre i din kropp har bildats så, inne i stjärnor. " +
                       (flash ? "Heliumflashen beror på att kärnan är degenererad: trycket beror inte på temperaturen, så kärnan expanderar inte och kyls när den värms – fusionen skenar." : ""),
            });
            s.Add(new Stage
            {
                Kind = StageKind.Agb, Name = "Asymptotiska jättegrenen", Years = tms * 0.002,
                T0 = 4800, L0 = lHb, T1 = 3000, L1 = lAgb,
                Core = "Helium och väte fuserar i två skal runt en kärna av kol och syre",
                Description = "Stjärnan sväller igen, ännu större. Den pulserar och blåser bort sina yttre lager med en kraftig vind. " +
                              "Här bildas också många tyngre grundämnen genom långsam neutroninfångning (s-processen).",
                Deep = "Kärnan av kol och syre blir aldrig varm nog att fusera vidare i en stjärna under ≈ 8 solmassor. " +
                       "Den hålls uppe av elektronernas degenerationstryck – en kvantmekanisk effekt (Paulis uteslutningsprincip).",
            });
            s.Add(new Stage
            {
                Kind = StageKind.PlanetaryNebula, Name = "Planetarisk nebulosa", Years = 3e4,
                T0 = 3000, L0 = lAgb, T1 = 100000, L1 = lAgb * 0.8,
                Core = "Fusionen slocknar – den heta kärnan blir blottad",
                Description = "De yttre lagren driver iväg som ett glödande skal som lyses upp av UV-ljuset från den heta kärnan. " +
                              "Namnet kommer från att de i gamla teleskop såg ut som planeter. Skalet sprider sig ut i rymden på några tiotusentals år.",
                Deep = "Den blottade kärnan är över 100 000 K – UV-strålningen joniserar gasen, som sedan lyser i bestämda färger (spektrallinjer) när elektronerna fångas in igen. " +
                       "Kolet, kvävet och syret som stjärnan bildat återförs till rymden och blir material till nya stjärnor och planeter.",
            });
            s.Add(WhiteDwarf(WhiteDwarfMass(m), 100000, lAgb * 0.8, helium: false));
            return WithAges(s);
        }

        // --- Massiva stjärnor
        bool wr = m >= 30;
        s.Add(new Stage
        {
            Kind = StageKind.BlueSupergiant, Name = "Blå superjätte", Years = tms * 0.01,
            T0 = tEnd, L0 = lEnd, T1 = wr ? tEnd * 0.8 : tEnd * 0.55, L1 = lEnd * 1.1,
            Core = "Vätet i kärnan är slut. Kärnan drar ihop sig mot heliumfusion",
            Description = "Stjärnan lämnar huvudserien och sväller. Den rör sig nästan vågrätt åt höger i diagrammet – ljusstyrkan är ungefär densamma men ytan svalnar.",
            Deep = "Rigel i Orion är en blå superjätte, ≈ 80 000 gånger ljusare än solen.",
        });
        if (wr)
            s.Add(new Stage
            {
                Kind = StageKind.WolfRayet, Name = "Wolf–Rayet-stjärna", Years = tms * 0.1,
                T0 = tEnd * 0.8, L0 = lEnd * 1.1, T1 = 90000, L1 = lEnd * 1.2,
                Core = "Helium → kol och syre i kärnan",
                Description = "Så tunga stjärnor blåser bort hela sitt väteskal med en våldsam stjärnvind. Kvar blir en extremt het, blottad kärna.",
                Deep = "Stjärnvinden kan föra bort en jordmassa varje dag. Strålningstrycket från den enorma luminositeten driver vinden.",
            });
        else
            s.Add(new Stage
            {
                Kind = StageKind.RedSupergiant, Name = "Röd superjätte", Years = tms * 0.1,
                T0 = tEnd * 0.55, L0 = lEnd * 1.1, T1 = 3500, L1 = lEnd * 1.3,
                Core = "Helium → kol och syre i kärnan, väte i ett skal",
                Description = "Stjärnan har svällt till en av de största i universum. Betelgeuse i Orion är en röd superjätte – placerad där solen är skulle den nå ut förbi Mars bana.",
                Deep = "Med L = 100 000 L☉ och T = 3 500 K ger Stefan–Boltzmann\n\n    R = √100000 · (5772/3500)² ≈ 860 R☉ ≈ 4 AU",
            });
        double tLast = wr ? 90000 : 3500, lLast = lEnd * (wr ? 1.2 : 1.3);
        s.Add(new Stage
        {
            Kind = StageKind.FinalBurning, Name = "De sista åren: lökskal", Years = 1000,
            T0 = tLast, L0 = lLast, T1 = tLast, L1 = lLast,
            Core = "Kol → neon → syre → kisel → järn i allt snabbare steg",
            Description = "Kärnan fuserar allt tyngre grundämnen i lager som ett lökskal. Kolet räcker ≈ 1 000 år, neon ≈ 1 år, syre några månader och kisel bara ett dygn. " +
                          "Sedan är kärnan av järn – och ur järn kan ingen energi utvinnas genom fusion.",
            Deep = "Järn-56 har den högsta bindningsenergin per nukleon av alla atomkärnor. Fusion av lättare kärnor ger energi; fusion av järn kostar energi. " +
                   "Utan energikälla kollapsar järnkärnan när den passerar Chandrasekhar-gränsen ≈ 1,4 solmassor.",
        });
        s.Add(new Stage
        {
            Kind = StageKind.Supernova, Name = "Supernova", Years = 0.5,
            T0 = tLast, L0 = lLast, T1 = 15000, L1 = 1e7,
            Core = "Kärnan kollapsar på under en sekund – en stötvåg slungar ut resten av stjärnan",
            Description = "Järnkärnan störtar ihop med en fjärdedel av ljusets hastighet. Protoner och elektroner pressas ihop till neutroner och ett enormt neutrinoutbrott " +
                          "driver ut resten av stjärnan. I några veckor kan en supernova lysa starkare än hela sin galax.",
            Deep = "99 % av energin försvinner som neutriner – 1987 fångades 25 neutriner från supernovan SN 1987A i detektorer på jorden. " +
                   "I explosionen bildas grundämnen tyngre än järn genom snabb neutroninfångning (r-processen). Guld och uran bildas framför allt när neutronstjärnor kolliderar.",
        });

        if (m < 25)
        {
            const double nsMass = 1.4;
            s.Add(new Stage
            {
                Kind = StageKind.NeutronStar, Name = "Neutronstjärna", Years = 1e10, OffDiagram = true, FixedRadius = 12 / 696340.0,
                T0 = 1e6, L0 = 0.1, T1 = 1e5, L1 = 1e-5,
                Core = "Ingen fusion – neutronernas degenerationstryck håller emot",
                Description = $"Kvar blir en kula av neutroner på ≈ {nsMass} solmassor men bara ≈ 24 km i diameter. En tesked av materialet väger en miljard ton. " +
                              "Den snurrar upp till hundratals varv per sekund, och om strålen från magnetpolerna sveper över jorden ser vi en pulsar.",
                Deep = "Rotationen ökar när stjärnan krymper, eftersom rörelsemängdsmomentet bevaras (som en konståkare som drar in armarna):\n\n" +
                       "    ω·R² = konstant\n\n" +
                       "Krymper en stjärna med solens rotation (≈ 25 dygn) till 12 km radie skulle den snurra hundratals varv per sekund. " +
                       "Tätheten är ≈ 4 · 10¹⁷ kg/m³ – som en atomkärna.",
            });
        }
        else
        {
            double bh = m * 0.3;
            double rsKm = 2 * 6.674e-11 * bh * 1.989e30 / (2.998e8 * 2.998e8) / 1000;
            s.Add(new Stage
            {
                Kind = StageKind.BlackHole, Name = "Svart hål", Years = 1e10, OffDiagram = true, FixedRadius = rsKm / 696340,
                T0 = 0, L0 = 0, T1 = 0, L1 = 0,
                Core = "Ingenting kan hålla emot – kärnan kollapsar helt",
                Description = $"Kärnan är så tung (≈ {bh:0} solmassor) att inte ens neutronernas tryck räcker. Den kollapsar till ett svart hål, " +
                              "ett område där gravitationen är så stark att inte ens ljus kommer ut.",
                Deep = "Händelsehorisonten har Schwarzschild-radien\n\n    r_s = 2·G·M / c²\n\n" +
                       $"För {bh:0} solmassor blir r_s = 2 · 6,674·10⁻¹¹ · {bh:0} · 1,989·10³⁰ / (2,998·10⁸)² ≈ {rsKm:0} km. " +
                       "För solen skulle den vara 3 km och för jorden 9 mm. Hösten 2015 mätte LIGO för första gången gravitationsvågor från två svarta hål som slogs ihop.",
            });
        }
        return WithAges(s);
    }

    /// <summary>Massan på huvudserien som ger luminositeten L (söks numeriskt, eftersom sambandet är styckvis).</summary>
    public static double MassForLuminosity(double lum)
    {
        double lo = 0.08, hi = 150;
        for (int i = 0; i < 60; i++)
        {
            double mid = Math.Sqrt(lo * hi);
            if (ZamsLuminosity(mid) < lum) lo = mid; else hi = mid;
        }
        return Math.Sqrt(lo * hi);
    }

    /// <summary>
    /// Grov uppskattning av en verklig stjärnas massa och vilket skede den är i, utifrån spektraltyp,
    /// temperatur och utstrålning. Används för att kunna "följa" en stjärna ur katalogen i simulatorn.
    /// </summary>
    public static (double Mass, StageKind Stage, string Note) Estimate(Star s)
    {
        double t = StarPhysics.TemperatureFromBV(s.BV);
        double lum = double.IsNaN(s.Lum) || s.Lum <= 0 ? 1 : s.Lum;
        var (cls, lc) = StarPhysics.ParseSpectrum(s.Spect);

        if (cls == "D")
            return (3, StageKind.WhiteDwarf, "En vit dvärg – stjärnan var troligen 1–6 solmassor när den föddes.");

        if (lc.Length == 0)
        {
            // Ingen luminositetsklass: avgör med hur ljus den är jämfört med en huvudseriestjärna med samma temperatur.
            double mGuess = MassForLuminosity(lum);
            double lMs = ZamsLuminosity(mGuess);
            double tMs = Temperature(lMs, ZamsRadius(mGuess));
            lc = !double.IsNaN(t) && t < tMs * 0.75 ? (lum > 5000 ? "I" : "III") : "V";
        }

        switch (lc)
        {
            case "V" or "VI":
            {
                double m = Math.Clamp(MassForLuminosity(lum / 1.3), 0.1, 60);
                return (m, StageKind.MainSequence, "Massan är uppskattad ur utstrålningen med massa–luminositetssambandet L ∝ M^3,5.");
            }
            case "IV":
            {
                double m = Math.Clamp(MassForLuminosity(lum / 2.2), 0.5, 7);
                return (m, StageKind.Subgiant, "En underjätte – massan är uppskattad ur utstrålningen.");
            }
            case "III" or "II":
            {
                double m = Math.Clamp(1.8 * Math.Pow(lum / 100, 0.22), 0.9, 7.5);
                return (m, StageKind.RedGiant, "Jättars massa går inte att läsa ut ur ljusstyrkan lika säkert – det här är en grov gissning.");
            }
            default:
            {
                double m = Math.Clamp(MassForLuminosity(lum / 1.5), 8.5, 60);
                bool red = !double.IsNaN(t) && t < 6500;
                if (red && m >= 30) m = 25; // tyngre stjärnor blir inte röda superjättar i modellen
                return (m, red ? StageKind.RedSupergiant : StageKind.BlueSupergiant,
                    "En superjätte – massan är uppskattad ur utstrålningen och är osäker.");
            }
        }
    }

    private static Stage WhiteDwarf(double wdMass, double t0, double l0, bool helium)
    {
        double radius = 0.0126 * Math.Pow(wdMass / 0.6, -1.0 / 3);
        return new Stage
        {
            Kind = StageKind.WhiteDwarf, Name = helium ? "Vit dvärg av helium" : "Vit dvärg", Years = 1e10,
            T0 = t0, L0 = l0, T1 = 4500, L1 = Math.Pow(10, -4.5),
            FixedRadius = radius,
            Core = "Ingen fusion – elektronernas degenerationstryck håller emot gravitationen",
            Description = $"Kvar blir den heta kärnan: ≈ {wdMass:0.00} solmassor i en kula stor som jorden. En tesked väger flera ton. " +
                          "Den har ingen energikälla kvar och svalnar långsamt under miljarder år, nedåt till höger i diagrammet.",
            Deep = "Ju tyngre en vit dvärg är, desto mindre blir den – degenerationstrycket måste öka. Över Chandrasekhar-gränsen\n\n" +
                   "    M_Ch ≈ 1,4 M☉\n\n" +
                   "räcker inte elektronernas tryck alls. Subrahmanyan Chandrasekhar räknade ut gränsen 1930, 19 år gammal, och fick Nobelpriset 1983. " +
                   $"Den här vita dvärgen har radien ≈ {radius * 696340:0} km. Vita dvärgar svalnar så långsamt att ingen ännu har hunnit bli en kall, svart dvärg.",
        };
    }

    private static List<Stage> WithAges(List<Stage> s)
    {
        double age = 0;
        foreach (var st in s) { st.StartAge = age; age += st.Years; }
        return s;
    }

    /// <summary>Radie (R☉) mitt i ett skede vid andelen f (0–1).</summary>
    public static double RadiusAt(Stage st, double f)
    {
        if (st.FixedRadius is { } r) return r;
        var (t, l) = PointAt(st, f);
        if (st.Kind == StageKind.Cloud) return 1e6;
        return Math.Sqrt(l) * Math.Pow(StarPhysics.SunTemperature / t, 2);
    }

    /// <summary>Temperatur och luminositet vid andelen f av skedet (interpolerat logaritmiskt).</summary>
    public static (double T, double L) PointAt(Stage st, double f)
    {
        f = Math.Clamp(f, 0, 1);
        if (st.T0 <= 0 || st.L0 <= 0 || st.T1 <= 0 || st.L1 <= 0) return (st.T0, st.L0);
        double t = Math.Pow(10, Math.Log10(st.T0) + (Math.Log10(st.T1) - Math.Log10(st.T0)) * f);
        double l = Math.Pow(10, Math.Log10(st.L0) + (Math.Log10(st.L1) - Math.Log10(st.L0)) * f);
        return (t, l);
    }

    public static string Years(double y) => y switch
    {
        >= 1e12 => $"{y / 1e12:0.#} biljoner år",
        >= 1e9 => $"{y / 1e9:0.##} miljarder år",
        >= 1e6 => $"{y / 1e6:0.#} miljoner år",
        >= 1e3 => $"{y / 1e3:0} 000 år",
        >= 1 => $"{y:0} år",
        _ => $"{y * 365:0} dygn",
    };

    private static string Lum(double l) => l switch
    {
        >= 1000 => $"{l:N0}".Replace(',', ' '),
        >= 10 => $"{l:0}",
        >= 0.1 => $"{l:0.##}",
        _ => $"{l:0.####}",
    };
}
