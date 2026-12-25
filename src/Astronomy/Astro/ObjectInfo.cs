using System.Globalization;

namespace Astronomy.Astro;

/// <summary>Text för informationspanelen om ett valt objekt: grunddata och fördjupning.</summary>
public sealed class ObjectInfo
{
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public System.Windows.Media.Color Accent { get; set; } = System.Windows.Media.Colors.White;
    /// <summary>Läge och data som ändras med tiden.</summary>
    public List<(string Label, string Value)> Rows { get; } = [];
    /// <summary>Fasta fakta.</summary>
    public List<(string Label, string Value)> Facts { get; } = [];
    public string Description { get; set; } = "";
    /// <summary>Fördjupning: rubrik och text, ofta med formler och uträkningar för just det här objektet.</summary>
    public List<(string Heading, string Text)> Deep { get; } = [];
    /// <summary>Avsnitt som alltid syns (inte gömda under Fördjupning), t.ex. planetens månar.</summary>
    public List<(string Heading, string Text)> Sections { get; } = [];
}

/// <summary>Bygger informationstexterna. All fysik räknas fram för det valda objektet.</summary>
public static class ObjectInfoBuilder
{
    private static readonly CultureInfo Sv = new("sv-SE");

    private static string N(double v, int dec = 1) => v.ToString("N" + dec, Sv);
    private static string Big(double v) => v switch
    {
        >= 1e12 => $"{N(v / 1e12, 1)} biljoner",
        >= 1e9 => $"{N(v / 1e9, 1)} miljarder",
        >= 1e6 => $"{N(v / 1e6, 1)} miljoner",
        _ => N(v, 0),
    };
    private static string Time(DateTime? t) => t is { } x ? x.ToString("HH:mm", Sv) : "–";

    private static string AltAzText(double alt, double az) =>
        $"{N(alt, 1)}° · {AstroMath.CompassName(az)} ({N(az, 0)}°)" + (alt < 0 ? "  – under horisonten" : "");

    private static void AddPosition(ObjectInfo info, Vec3 j2000, Vec3 horizon, SkyFrame f)
    {
        var (alt, az) = SkyFrame.AltAz(horizon);
        double appAlt = alt + SkyFrame.RefractionDeg(alt);
        info.Rows.Add(("Höjd · riktning", AltAzText(appAlt, az)));
        var (ra, dec) = f.EquatorialOfDate(j2000);
        info.Rows.Add(("Rektascension", AstroMath.FormatRa(ra)));
        info.Rows.Add(("Deklination", AstroMath.FormatDms(dec)));
    }

    private static void AddRiseSet(ObjectInfo info, RiseSetResult rs, string dayText)
    {
        if (rs.AlwaysUp)
            info.Rows.Add(("Upp och ned", $"Cirkumpolär här – går aldrig ned {dayText}. Högst {N(rs.TransitAltDeg, 0)}° kl. {Time(rs.Transit)}"));
        else if (rs.NeverUp)
            info.Rows.Add(("Upp och ned", $"Går inte upp här {dayText}"));
        else
        {
            info.Rows.Add(("Går upp", Time(rs.Rise)));
            info.Rows.Add(("Högst på himlen", $"{Time(rs.Transit)} ({N(rs.TransitAltDeg, 0)}°)"));
            info.Rows.Add(("Går ned", Time(rs.Set)));
        }
    }

    // =====================================================================
    //  Stjärna
    // =====================================================================

    /// <summary>Dvärgplanet, asteroid eller komet.</summary>
    public static ObjectInfo ForSmallBody(SmallBody b, SkyFrame f, City city)
    {
        var st = b.State(f);
        string kind = b.Kind switch { SmallKind.Dwarf => "Dvärgplanet", SmallKind.Asteroid => "Asteroid", _ => "Komet" };
        var info = new ObjectInfo
        {
            Title = b.Name,
            Subtitle = kind + (b.Kind == SmallKind.Comet ? (b.E >= 1 ? " · kommer en gång och försvinner sedan" : b.PeriodYears < 200 ? " · periodisk" : " · långperiodisk") : ""),
            Accent = b.Kind == SmallKind.Comet ? System.Windows.Media.Color.FromRgb(140, 230, 190) : System.Windows.Media.Color.FromRgb(200, 185, 160),
        };
        if (!double.IsNaN(st.Magnitude))
            info.Rows.Add(("Ljusstyrka", $"magnitud {N(st.Magnitude, 1)} – " + st.Magnitude switch
            {
                < 6 => "syns med blotta ögat i mörker",
                < 9 => "syns i kikare",
                < 12 => "syns i ett mindre teleskop",
                < 15 => "kräver ett större teleskop",
                _ => "för svag för amatörteleskop",
            }));
        AddPosition(info, st.Dir, f.ToHorizon(st.Dir), f);
        AddRiseSet(info, RiseSet.Compute(f.Local, city.Lat, city.Lon, fr => SkyFrame.AltAz(fr.ToHorizon(st.Dir)).AltDeg, -0.567), "i dag");
        info.Rows.Add(("Avstånd till jorden", $"{N(st.EarthDistance, 2)} AU ({Big(st.EarthDistance * AstroMath.AuKm / 1e6)} miljoner km)"));
        info.Rows.Add(("Avstånd till solen", $"{N(st.SunDistance, 2)} AU"));
        double lightMin = st.EarthDistance * AstroMath.AuKm / AstroMath.LightKmS / 60;
        info.Rows.Add(("Ljusets restid", lightMin < 120 ? $"{N(lightMin, 0)} minuter" : $"{N(lightMin / 60, 1)} timmar"));

        info.Facts.Add(("Perihelium (närmast solen)", $"{N(b.Q, 3)} AU · {JdToText(b.Tp)}"));
        if (b.E < 1)
        {
            info.Facts.Add(("Aphelium (längst bort)", $"{N(b.Aphelion, 2)} AU"));
            info.Facts.Add(("Ett varv runt solen", b.PeriodYears < 1000 ? $"{N(b.PeriodYears, 1)} år" : $"≈ {Big(Math.Round(b.PeriodYears / 100) * 100)} år"));
        }
        info.Facts.Add(("Excentricitet", N(b.E, 4) + (b.E >= 1 ? " (öppen bana – återkommer aldrig)" : b.E > 0.9 ? " (mycket avlång)" : "")));
        info.Facts.Add(("Lutning mot ekliptikan", $"{N(b.I, 1)}°" + (b.I > 90 ? " (går baklänges runt solen)" : "")));
        if (!double.IsNaN(b.DiameterKm)) info.Facts.Add(("Diameter", $"{Big(b.DiameterKm)} km"));
        if (!double.IsNaN(b.H)) info.Facts.Add(("Absolut magnitud H", N(b.H, 1)));

        info.Description = b.Kind == SmallKind.Comet
            ? "En komet är en smutsig snöboll av is, damm och sten, några kilometer stor, som kommer från solsystemets yttre delar. " +
              "När den närmar sig solen förångas isen och bildar ett moln (koma) och svansar som alltid pekar bort från solen."
            : b.About;

        if (b.Kind == SmallKind.Comet)
            info.Deep.Add(("Varför har kometen svansar?",
                "Kometkärnan är fryst vatten, kolmonoxid och koldioxid blandat med damm. Innanför ungefär 3 AU från solen börjar isen sublimera – gå direkt från fast form till gas – och drar med sig damm.\n\n" +
                "Två svansar bildas: dammsvansen trycks bort av solljusets strålningstryck och böjer sig bakåt längs banan, gulvit av reflekterat solljus. " +
                "Jonsvansen består av joniserad gas som solvinden blåser rakt bort från solen i 400 km/s, och lyser blått av kolmonoxidjoner.\n\n" +
                "Därför pekar svansen alltid bort från solen – även när kometen är på väg bort, då går den med svansen före.\n\n" +
                "Kometens ljusstyrka växer mycket snabbare än för en asteroid när den närmar sig solen, eftersom mer is förångas:\n\n" +
                $"    m = H + 5·log₁₀ Δ + 2,5·n·log₁₀ r = {N(b.H, 1)} + 5·log₁₀ {N(st.EarthDistance, 2)} + {N(2.5 * b.G, 1)}·log₁₀ {N(st.SunDistance, 2)} ≈ {N(st.Magnitude, 1)}\n\n" +
                "där Δ är avståndet till jorden och r till solen (AU). Kometers ljusstyrka är svår att förutsäga – de kan blossa upp eller falla sönder."));
        if (b.E < 1)
            info.Deep.Add(("Keplers tredje lag",
                "Omloppstiden följer direkt av banans storlek: kvadraten på omloppstiden (år) är lika med kuben på halva storaxeln (AU).\n\n" +
                $"    a = q / (1 − e) = {N(b.Q, 3)} / (1 − {N(b.E, 4)}) = {N(b.A, 3)} AU\n" +
                $"    P = a^1,5 = {N(b.A, 3)}^1,5 ≈ {(b.PeriodYears < 1000 ? N(b.PeriodYears, 1) : Big(b.PeriodYears))} år"));
        return info;
    }

    private static string JdToText(double jd)
    {
        try
        {
            var t = new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc).AddDays(jd - 2451545.0);
            return t.ToLocalTime().ToString("d MMMM yyyy", Sv);
        }
        catch (ArgumentOutOfRangeException) { return "–"; }
    }

    public static ObjectInfo ForStar(Star s, SkyFrame f, City city)
    {
        var info = new ObjectInfo { Title = s.DisplayName };
        string con = Constellations.SwedishName(s.Con);
        var parts = new List<string> { $"Stjärna i {con} ({Constellations.LatinName(s.Con)})" };
        if (s.Proper.Length > 0 && s.BayerName.Length > 0) parts.Add(s.BayerName);
        if (s.Hip > 0) parts.Add($"HIP {s.Hip}");
        info.Subtitle = string.Join(" · ", parts);

        double temp = StarPhysics.TemperatureFromBV(s.BV);
        double lum = StarPhysics.BolometricLuminosity(s, temp); // total utstrålning, även infraröd
        info.Accent = StarPhysics.ColorFromTemperature(temp);
        var (cls, lumCls) = StarPhysics.ParseSpectrum(s.Spect);

        info.Rows.Add(("Skenbar magnitud", N(s.Mag, 2)));
        AddPosition(info, s.Dir, f.ToHorizon(s.Dir), f);
        AddRiseSet(info, RiseSet.Compute(f.Local, city.Lat, city.Lon, fr => SkyFrame.AltAz(fr.ToHorizon(s.Dir)).AltDeg, -0.567), "i dag");

        if (s.DistPc > 0)
            info.Facts.Add(("Avstånd", $"{N(s.DistLy, s.DistLy < 100 ? 1 : 0)} ljusår ({N(s.DistPc, 2)} parsek)"));
        else
            info.Facts.Add(("Avstånd", "okänt"));
        if (s.Spect.Length > 0)
            info.Facts.Add(("Spektraltyp", s.Spect + (StarPhysics.LumClassShort(lumCls) is { Length: > 0 } ls ? $" – {ls}" : "")));
        if (!double.IsNaN(temp)) info.Facts.Add(("Yttemperatur", $"≈ {N(Math.Round(temp / 50) * 50, 0)} K"));
        if (!double.IsNaN(lum) && s.DistPc > 0) info.Facts.Add(("Utstrålning", $"{FormatFactor(lum)} × solens"));
        double radius = StarPhysics.RadiusSolar(lum, temp);
        if (!double.IsNaN(radius) && s.DistPc > 0) info.Facts.Add(("Radie (beräknad)", $"{FormatFactor(radius)} × solens"));
        if (s.DistPc > 0)
        {
            double ly = s.DistLy;
            int year = DateTime.Now.Year;
            info.Facts.Add(("Ljuset lämnade stjärnan",
                ly < 2000 ? $"omkring år {year - (int)Math.Round(ly)}" : $"för ungefär {Big(Math.Round(ly / 100) * 100)} år sedan"));
        }

        info.Description = string.Join(" ", new[] { StarPhysics.ClassDescription(cls), StarPhysics.LumClassDescription(lumCls) }
            .Where(x => x.Length > 0));

        // --- Fördjupning
        double times6 = Math.Pow(10, 0.4 * (6 - s.Mag));
        info.Deep.Add(("Magnitudskalan",
            "Ljusstyrkan anges i magnituder, en skala från antikens Grekland där 1 var de ljusaste stjärnorna och 6 de svagaste. " +
            "Skalan är logaritmisk och baklänges: 5 magnituder är exakt 100 gånger i ljusstyrka, så ett steg är ≈ 2,512 gånger.\n\n" +
            $"{s.DisplayName} har m = {N(s.Mag, 2)} och är alltså 10^(0,4 · (6 − {N(s.Mag, 2)})) ≈ {FormatFactor(times6)} gånger ljusare " +
            "än de svagaste stjärnorna du kan se med blotta ögat (m ≈ 6)."));

        if (s.DistPc > 0 && !double.IsNaN(s.AbsMag))
        {
            double mod = s.Mag - s.AbsMag;
            info.Deep.Add(("Avstånd och absolut magnitud",
                "Hur ljus en stjärna ser ut beror både på hur mycket ljus den sänder ut och på avståndet. " +
                "Den absoluta magnituden M är hur ljus stjärnan skulle se ut på 10 parseks (32,6 ljusårs) avstånd. " +
                "Sambandet kallas avståndsmodulen:\n\n" +
                "    m − M = 5 · log₁₀(d / 10 pc)\n\n" +
                $"För {s.DisplayName}: {N(s.Mag, 2)} − ({N(s.AbsMag, 2)}) = {N(mod, 2)}, vilket ger " +
                $"d = 10^(({N(mod, 2)} + 5) / 5) ≈ {N(s.DistPc, 1)} pc ≈ {N(s.DistLy, 0)} ljusår.\n\n" +
                "Avståndet till de närmaste stjärnorna mäts med parallax: när jorden går runt solen ser stjärnan ut att flytta sig " +
                $"lite fram och tillbaka. Parallaxen p (bågsekunder) ger avståndet d = 1/p parsek. För {s.DisplayName} är " +
                $"p ≈ {N(1000 / s.DistPc, 2)} millibågsekunder – ungefär som en tjugokrona sedd på {N(0.027 * s.DistPc * 206.265, 0)} km avstånd."));
        }

        if (!double.IsNaN(temp))
        {
            double peakNm = 2.897771955e6 / temp;
            string band = peakNm < 380 ? "i ultraviolett (osynligt), så stjärnan ser blåvit ut"
                : peakNm > 750 ? "i infrarött (osynligt), så stjärnan ser orange-röd ut"
                : "i synligt ljus";
            info.Deep.Add(("Färg och temperatur",
                $"Färgindexet B−V = {N(s.BV, 2)} jämför ljusstyrkan i blått och gult filter. Ju blåare, desto lägre B−V och desto hetare yta. " +
                $"Ur färgindexet blir yttemperaturen ≈ {N(Math.Round(temp / 50) * 50, 0)} K (solen: 5 772 K).\n\n" +
                "En stjärna strålar ungefär som en svart kropp. Wiens förskjutningslag ger våglängden där strålningen är som starkast:\n\n" +
                "    λmax = b / T   (b = 2,898 mm·K)\n\n" +
                $"λmax = 2 898 000 nm·K / {N(temp, 0)} K ≈ {N(peakNm, 0)} nm – {band}."));
        }

        if (!double.IsNaN(radius) && s.DistPc > 0)
        {
            double km = radius * 696_340;
            double au = km / AstroMath.AuKm;
            string compare = au > 1.52 ? " Om den låg där solen är skulle den sträcka sig förbi Mars bana!"
                : au > 1.0 ? " Om den låg där solen är skulle jorden befinna sig inne i stjärnan!"
                : au > 0.39 ? " Om den låg där solen är skulle Merkurius bana ligga inne i stjärnan."
                : radius < 0.5 ? " Den är mindre än solen." : "";
            info.Deep.Add(("Hur stor är stjärnan?",
                "Stefan–Boltzmanns lag säger att utstrålningen växer med ytan och temperaturen upphöjt till fyra:\n\n" +
                "    L = 4πR² · σT⁴\n\n" +
                "Jämför man med solen försvinner konstanterna:\n\n" +
                "    R / R☉ = √(L / L☉) · (T☉ / T)²\n\n" +
                "L måste vara den totala utstrålningen, inte bara det synliga ljuset. Röda stjärnor strålar mest i infrarött, " +
                "så den synliga ljusstyrkan rättas med en bolometrisk korrektion BC som beror på temperaturen:\n\n" +
                $"    M_bol = M_V + BC = {N(double.IsNaN(s.AbsMag) ? s.Mag - 5 * Math.Log10(s.DistPc / 10) : s.AbsMag, 2)} + ({N(StarPhysics.BolometricCorrection(temp), 2)}),   L / L☉ = 10^(−0,4 · (M_bol − 4,74))\n\n" +
                $"Med L = {FormatFactor(lum)} L☉ och T = {N(temp, 0)} K blir R ≈ {FormatFactor(radius)} solradier, " +
                $"alltså ≈ {Big(km)} km.{compare}"));
        }

        if (lumCls == "V" && !double.IsNaN(lum) && lum > 0 && s.DistPc > 0)
        {
            double mass = Math.Pow(lum, 1 / 3.5);
            double life = 10 * Math.Pow(mass, -2.5);
            info.Deep.Add(("Hur länge lever den?",
                "För stjärnor på huvudserien gäller ungefär att utstrålningen växer kraftigt med massan, L ∝ M³·⁵. " +
                "Bränslet (vätet) växer bara i proportion till massan, så tunga stjärnor gör av med det mycket snabbare:\n\n" +
                "    livstid ≈ 10 miljarder år · (M / M☉)^(−2,5)\n\n" +
                $"Med L = {FormatFactor(lum)} L☉ blir massan ≈ {N(mass, 1)} solmassor och livstiden på huvudserien ≈ " +
                (life >= 1 ? $"{N(life, 1)} miljarder år." : $"{N(life * 1000, 0)} miljoner år.") +
                (mass > 8 ? " Så tunga stjärnor slutar som supernovor och lämnar efter sig en neutronstjärna eller ett svart hål."
                    : mass > 0.5 ? " När vätet tar slut sväller den till en röd jätte och slutar som en vit dvärg." : "")));
        }
        return info;
    }

    // =====================================================================
    //  Solen, Månen och planeterna
    // =====================================================================

    public static ObjectInfo ForBody(BodyState b, SkyFrame f, City city, IReadOnlyList<BodyState> all)
    {
        var bi = b.Info;
        var info = new ObjectInfo { Title = bi.Name, Subtitle = bi.Type, Accent = bi.Color };
        var h = Topocentric.Horizon(b, f);
        var (alt, _) = SkyFrame.AltAz(h);

        if (bi.Kind != BodyKind.Sun) info.Rows.Add(("Skenbar magnitud", N(b.Magnitude, 1)));
        AddPosition(info, b.Geo.Normalized(), h, f);

        // Upp/ned: solen räknas vid övre kanten (−0,833°), månen vid sin mitt med parallax (+0,125°).
        double h0 = bi.Kind switch { BodyKind.Sun => -0.833, BodyKind.Moon => 0.125, _ => -0.567 };
        var rs = RiseSet.Compute(f.Local, city.Lat, city.Lon, fr =>
        {
            var st = SolarSystem.ComputeBody(bi, fr.T);
            return SkyFrame.AltAz(fr.ToHorizon(st.Geo.Normalized())).AltDeg;
        }, h0);
        AddRiseSet(info, rs, "i dag");

        double lightS = b.LightTimeSeconds;
        string lightText = lightS < 60 ? $"{N(lightS, 2)} sekunder"
            : lightS < 3600 ? $"{(int)(lightS / 60)} min {(int)(lightS % 60)} s"
            : $"{(int)(lightS / 3600)} h {(int)(lightS % 3600 / 60)} min";

        switch (bi.Kind)
        {
            case BodyKind.Sun:
                info.Rows.Add(("Avstånd", $"{N(b.DistanceAu, 4)} AU ({Big(b.DistanceKm)} km)"));
                info.Rows.Add(("Ljusets restid", lightText));
                info.Rows.Add(("Ljusläge", TwilightName(alt)));
                break;
            case BodyKind.Moon:
            {
                double e = SolarSystem.MoonPhaseAngle(f.T);
                info.Rows.Insert(0, ("Fas", SolarSystem.MoonPhaseName(e)));
                info.Rows.Insert(1, ("Belyst del", $"{N(b.Illuminated * 100, 0)} %"));
                info.Rows.Add(("Ålder", $"{N(e / 360 * 29.530589, 1)} dygn sedan nymåne"));
                info.Rows.Add(("Avstånd", $"{N(b.DistanceKm, 0)} km"));
                info.Rows.Add(("Ljusets restid", lightText));
                info.Rows.Add(("Nästa fullmåne", SolarSystem.NextMoonPhase(f.Utc, 180).ToLocalTime().ToString("d MMMM HH:mm", Sv)));
                info.Rows.Add(("Nästa nymåne", SolarSystem.NextMoonPhase(f.Utc, 0).ToLocalTime().ToString("d MMMM HH:mm", Sv)));
                break;
            }
            default:
            {
                var sun = all.First(x => x.Info.Kind == BodyKind.Sun);
                double dLon = AstroMath.Norm180(b.EclipticLongitude - sun.EclipticLongitude);
                info.Rows.Add(("Avstånd från jorden", $"{N(b.DistanceAu, 3)} AU ({Big(b.DistanceKm)} km)"));
                info.Rows.Add(("Ljusets restid", lightText));
                info.Rows.Add(("Avstånd från solen", $"{N(b.SunDistanceAu, 3)} AU"));
                info.Rows.Add(("Vinkel från solen", $"{N(b.ElongationDeg, 0)}° {(dLon >= 0 ? "öster (kvällshimlen)" : "väster (morgonhimlen)")}"));
                if (bi.Id is "mercury" or "venus" or "mars")
                    info.Rows.Add(("Belyst del", $"{N(b.Illuminated * 100, 0)} %"));
                break;
            }
        }

        info.Facts.Add(("Diameter", bi.Diameter));
        info.Facts.Add(("Massa", bi.Mass));
        info.Facts.Add(("Rotation", bi.Day));
        info.Facts.Add((bi.Kind == BodyKind.Planet ? "Ett varv runt solen" : bi.Kind == BodyKind.Moon ? "Månad" : "Galaktiskt år", bi.Year));
        info.Facts.Add(("Temperatur", bi.Temperature));
        if (bi.Kind == BodyKind.Sun) info.Facts.Add(("Planeter", bi.Moons));
        else if (bi.Kind == BodyKind.Planet)
        {
            info.Facts.Add(("Månar", Moons.CountText(bi.Id)));
            if (Moons.Describe(bi.Id, bi.Name) is { Length: > 0 } md) info.Sections.Add(("MÅNARNA", md));
        }

        switch (bi.Kind)
        {
            case BodyKind.Sun: AddSunDeep(info, b, f, city, rs); break;
            case BodyKind.Moon: AddMoonDeep(info, b, f); break;
            default: AddPlanetDeep(info, b, f, lightText); break;
        }
        return info;
    }

    private static string TwilightName(double sunAlt) => sunAlt switch
    {
        >= 0 => "Dag – solen är uppe",
        >= -6 => "Borgerlig skymning (solen 0–6° under horisonten)",
        >= -12 => "Nautisk skymning (6–12° under)",
        >= -18 => "Astronomisk skymning (12–18° under)",
        _ => "Natt – helt mörkt (solen mer än 18° under)",
    };

    private static void AddSunDeep(ObjectInfo info, BodyState b, SkyFrame f, City city, RiseSetResult rs)
    {
        var (_, dec) = f.EquatorialOfDate(b.Geo.Normalized());
        info.Description = "Solen är en helt vanlig stjärna – den enda vi ser på nära håll. Den är ungefär 4,6 miljarder år gammal och halvvägs genom sitt liv på huvudserien.";
        info.Deep.Add(("Varför lyser solen?",
            "I kärnan är det ≈ 15 miljoner grader och trycket enormt. Där smälter vätekärnor samman till helium (fusion). " +
            "Fyra vätekärnor väger lite mer än en heliumkärna, och skillnaden blir energi enligt Einsteins E = mc².\n\n" +
            "Solen strålar ut L = 3,83 · 10²⁶ W. Massan som omvandlas varje sekund blir\n\n" +
            "    m = L / c² = 3,83 · 10²⁶ / (3,00 · 10⁸)² ≈ 4,3 miljoner ton per sekund.\n\n" +
            "Ändå räcker vätet i ungefär 5 miljarder år till."));
        info.Deep.Add(("Ljuset är gammalt",
            $"Solen ligger {N(b.DistanceAu, 4)} AU bort. Med ljusets hastighet c = 299 792 km/s tar ljuset " +
            $"{N(b.LightTimeSeconds / 60, 1)} minuter på sig. Du ser alltså solen som den var för drygt 8 minuter sedan. " +
            "Energin som når ytan har däremot varit på väg i tiotusentals år inifrån kärnan, där fotonerna studsar runt i den täta plasman."));
        info.Deep.Add(("Årstider",
            $"Jordaxeln lutar 23,44° mot banplanet. Därför ändras solens deklination under året: i dag är den {AstroMath.FormatDms(dec)}. " +
            $"Solens högsta höjd över horisonten blir ungefär 90° − latitud + deklination = 90° − {N(city.Lat, 1)}° + ({N(dec, 1)}°) " +
            $"= {N(90 - city.Lat + dec, 1)}°. " +
            (rs.Rise is { } r && rs.Set is { } s2 ? $"Dagen i {city.Name} är {(int)(s2 - r).TotalHours} h {(s2 - r).Minutes} min lång. " : "") +
            "Högt stående sol värmer mer: ljuset faller brantare och sprids över en mindre yta. Det är lutningen – inte avståndet – som ger årstiderna. " +
            "Jorden är faktiskt närmast solen i början av januari."));
    }

    private static void AddMoonDeep(ObjectInfo info, BodyState b, SkyFrame f)
    {
        info.Description = "Månen bildades troligen när en himlakropp stor som Mars kolliderade med den unga jorden för ≈ 4,5 miljarder år sedan.";
        info.Deep.Add(("Varför har månen faser?",
            "Månen lyser inte själv – den reflekterar solljus. Halva månen är alltid belyst, men hur mycket av den belysta halvan vi ser " +
            "beror på vinkeln Sol–Måne–Jord (fasvinkeln).\n\n" +
            "    belyst andel = (1 + cos i) / 2\n\n" +
            $"Just nu är fasvinkeln i = {N(b.PhaseAngleDeg, 0)}°, så (1 + cos {N(b.PhaseAngleDeg, 0)}°) / 2 = {N(b.Illuminated * 100, 0)} % av skivan är belyst. " +
            "En synodisk månad – från nymåne till nymåne – är 29,53 dygn, längre än ett varv runt jorden (27,32 dygn), " +
            "eftersom jorden samtidigt har flyttat sig i sin bana runt solen."));
        double par = Math.Asin(AstroMath.EarthRadiusKm / b.DistanceKm) * AstroMath.Rad;
        info.Deep.Add(("Parallax – månen är nära",
            $"Månen är bara {N(b.DistanceKm, 0)} km bort (mellan ≈ 356 500 och 406 700 km under en månad, eftersom banan är elliptisk). " +
            $"Det är så nära att din plats på jorden spelar roll: sett från dig hamnar månen upp till {N(par, 2)}° lägre än sett från " +
            "jordens mitt – nästan två måndiametrar. Programmet räknar med det."));
        info.Deep.Add(("Bunden rotation och tidvatten",
            "Månen roterar ett varv på samma tid som den går ett varv runt jorden, så vi ser alltid samma sida. " +
            "Det beror på tidvattenkrafter: jordens dragning har bromsat månens rotation. Månen drar på samma sätt i jordens hav – " +
            "det ger ebb och flod – och bromsar jordens rotation, så att dygnet blir ≈ 2 millisekunder längre per sekel. " +
            "Samtidigt glider månen bort från oss med 3,8 cm per år (uppmätt med laser mot speglar som Apollo-astronauterna ställde dit)."));
    }

    private static void AddPlanetDeep(ObjectInfo info, BodyState b, SkyFrame f, string lightText)
    {
        var orbit = b.Info.Orbit!;
        double a = orbit.SemiMajorAxis(f.T);
        double e = orbit.E + orbit.DE * f.T;
        double p = orbit.PeriodYears(f.T);
        bool inner = a < 1;
        info.Description = inner
            ? $"{b.Info.Name} går innanför jordens bana och syns därför aldrig långt från solen – som morgon- eller kvällsstjärna."
            : $"{b.Info.Name} går utanför jordens bana och kan stå var som helst längs ekliptikan, även mitt i natten.";

        info.Deep.Add(("Keplers tredje lag",
            "Johannes Kepler upptäckte 1619 att omloppstiden P och banans storlek a hänger ihop. Med P i år och a i AU gäller:\n\n" +
            "    P² = a³\n\n" +
            $"För {b.Info.Name} är a = {N(a, 3)} AU, så P = {N(a, 3)}^1,5 = {N(p, 2)} år" +
            (p < 2 ? $" ({N(p * 365.25, 0)} dygn)." : ".") +
            " Newton visade senare att lagen följer av gravitationen: P² = 4π²a³ / (G·M☉)."));

        info.Deep.Add(("En elliptisk bana",
            $"Banans excentricitet är e = {N(e, 4)}. Avståndet till solen varierar därför mellan " +
            $"a(1 − e) = {N(a * (1 - e), 3)} AU (perihelium) och a(1 + e) = {N(a * (1 + e), 3)} AU (aphelium). " +
            "Enligt Keplers andra lag går planeten snabbast när den är närmast solen."));

        // Rörelse mot stjärnorna: jämför läget ett dygn senare
        var later = SolarSystem.ComputeBody(b.Info, f.T + 1 / 36525.0);
        double dLon = AstroMath.Norm180(later.EclipticLongitude - b.EclipticLongitude);
        string motion = dLon >= 0
            ? $"Just nu rör sig {b.Info.Name} österut (direkt rörelse) bland stjärnorna med {N(dLon, 2)}° per dygn."
            : $"Just nu rör sig {b.Info.Name} BAKLÄNGES (retrograd rörelse) västerut bland stjärnorna med {N(-dLon, 2)}° per dygn!";
        info.Deep.Add(("Retrograd rörelse",
            motion + "\n\n" +
            (inner
                ? "En inre planet ser ut att vända och gå baklänges när den passerar mellan jorden och solen och kör om oss på innerbanan."
                : "En yttre planet ser ut att gå baklänges när jorden kör om den på innerbanan, ungefär som en långsammare bil " +
                  "ser ut att glida bakåt när du kör om den. Det händer runt oppositionen, när planeten står mitt emot solen och syns hela natten.") +
            " Retrograd rörelse var ett av de stora pusslen för den gamla jordcentrerade världsbilden, och Copernicus heliocentriska modell förklarade den enkelt."));

        info.Deep.Add(("Du ser det förflutna",
            $"Ljuset från {b.Info.Name} har varit {lightText} på väg. Programmet tar hänsyn till det (ljustidskorrektion): " +
            "planeten ritas där den var när ljuset lämnade den, inte där den är just nu."));

        if (inner)
            info.Deep.Add(("Faser som månen",
                $"Inre planeter visar faser i en kikare. Just nu är fasvinkeln {N(b.PhaseAngleDeg, 0)}° och {N(b.Illuminated * 100, 0)} % av skivan är belyst. " +
                "Galileo såg 1610 att Venus har alla faser från smal skära till nästan full – ett starkt bevis för att Venus går runt solen och inte runt jorden."));
    }

    // =====================================================================
    //  Solsystemet i 3D
    // =====================================================================

    /// <summary>Information om ett objekt sett "utifrån" i 3D-vyn: banan, farten och skalan.</summary>
    public static ObjectInfo ForOrbitView(BodyInfo b, double t, Vec3 helio, Vec3 earth)
    {
        var info = new ObjectInfo { Title = b.Name, Subtitle = b.Type, Accent = b.Color };
        double r = helio.Length;

        if (b.Kind == BodyKind.Sun)
        {
            info.Rows.Add(("Avstånd till jorden", $"{N(earth.Length, 4)} AU"));
            info.Rows.Add(("Ljusets restid till jorden", $"{N(earth.Length * AstroMath.AuKm / AstroMath.LightKmS / 60, 1)} minuter"));
        }
        else if (b.Kind == BodyKind.Moon)
        {
            double km = (helio - earth).Length * AstroMath.AuKm;
            info.Rows.Add(("Avstånd till jorden", $"{N(km, 0)} km"));
            info.Rows.Add(("Fart runt jorden", "≈ 1,02 km/s (3 680 km/h)"));
            info.Deep.Add(("Månen i rätt skala",
                $"Månen är {N(km, 0)} km bort – ungefär 30 jorddiametrar. Får jorden plats på en fotboll (22 cm) är månen en tennisboll " +
                "7 meter bort. I läsbar skala har avståndet förstorats kraftigt, annars skulle månen ligga inne i jordens prick."));
        }
        else
        {
            var o = b.Orbit!;
            double a = o.SemiMajorAxis(t);
            double e = o.E + o.DE * t;
            double rKm = r * AstroMath.AuKm, aKm = a * AstroMath.AuKm;
            double v = Math.Sqrt(SolarSystem.GmSunKm3S2 * (2 / rKm - 1 / aKm));
            double vPeri = Math.Sqrt(SolarSystem.GmSunKm3S2 * (2 / (aKm * (1 - e)) - 1 / aKm));
            double vAph = Math.Sqrt(SolarSystem.GmSunKm3S2 * (2 / (aKm * (1 + e)) - 1 / aKm));
            info.Rows.Add(("Avstånd till solen", $"{N(r, 3)} AU ({Big(rKm)} km)"));
            info.Rows.Add(("Fart i banan just nu", $"{N(v, 1)} km/s ({N(v * 3600, 0)} km/h)"));
            if (b.Id != "earth")
            {
                double d = (helio - earth).Length;
                info.Rows.Add(("Avstånd till jorden", $"{N(d, 3)} AU"));
                info.Rows.Add(("Ljusets restid till jorden", $"{N(d * AstroMath.AuKm / AstroMath.LightKmS / 60, 1)} minuter"));
            }
            info.Rows.Add(("Banans storlek (a)", $"{N(a, 3)} AU"));
            info.Rows.Add(("Excentricitet (e)", N(e, 4)));
            info.Rows.Add(("Banans lutning", $"{N(o.I + o.DI * t, 2)}° mot ekliptikan"));

            info.Deep.Add(("Hur fort går planeten?",
                "Farten i en ellipsbana ges av vis-viva-ekvationen, som följer av att rörelseenergi plus lägesenergi är konstant:\n\n" +
                "    v² = G·M☉ · (2/r − 1/a)\n\n" +
                $"Med G·M☉ = 1,327 · 10¹¹ km³/s², r = {Big(rKm)} km och a = {Big(aKm)} km blir v ≈ {N(v, 2)} km/s.\n\n" +
                $"Närmast solen (perihelium) går {b.Name} {N(vPeri, 2)} km/s och längst bort (aphelium) {N(vAph, 2)} km/s. " +
                "Det är Keplers andra lag: en linje från solen till planeten sveper över lika stora ytor på lika lång tid."));
            info.Deep.Add(("Omloppstiden",
                "Keplers tredje lag, P² = a³ (år och AU), ger\n\n" +
                $"    P = {N(a, 3)}^1,5 = {N(o.PeriodYears(t), 3)} år\n\n" +
                "Ju längre ut, desto långsammare och desto längre väg. Neptunus har gått runt solen bara en gång sedan den upptäcktes 1846 (varvet fullbordades 2011)."));
            if (b.Id == "earth")
                info.Deep.Add(("Vi rusar fram",
                    $"Jorden går {N(v, 1)} km/s runt solen – från Stockholm till Göteborg på mindre än 15 sekunder. " +
                    "I januari är vi närmast solen och går som fortast; i juli längst bort och långsammast. Därför är vinterhalvåret på norra halvklotet några dygn kortare än sommarhalvåret."));
        }

        info.Facts.Add(("Diameter", b.Diameter));
        info.Facts.Add(("Massa", b.Mass));
        info.Facts.Add(("Rotation", b.Day));
        info.Facts.Add((b.Kind == BodyKind.Planet ? "Ett varv runt solen" : b.Kind == BodyKind.Moon ? "Månad" : "Galaktiskt år", b.Year));
        info.Facts.Add(("Temperatur", b.Temperature));
        if (b.Kind == BodyKind.Sun) info.Facts.Add(("Planeter", b.Moons));
        else if (b.Kind == BodyKind.Planet)
        {
            info.Facts.Add(("Månar", Moons.CountText(b.Id)));
            if (Moons.Describe(b.Id, b.Name) is { Length: > 0 } md) info.Sections.Add(("MÅNARNA", md));
        }

        info.Deep.Add(("Solsystemet är tomt",
            "Krymp solen till en apelsin (10 cm). Då är jorden ett sandkorn 11 meter bort, Jupiter en körsbärskärna 56 meter bort " +
            "och Neptunus ett pepparkorn 320 meter bort. Närmaste stjärna, Proxima Centauri, skulle ligga 2 900 km bort – ungefär som från Stockholm till Lissabon. " +
            "Slå på Verklig skala för att se hur små planeterna egentligen är."));
        return info;
    }

    // =====================================================================
    //  Exoplanet
    // =====================================================================

    public static ObjectInfo ForExoplanet(Exoplanet p)
    {
        var info = new ObjectInfo
        {
            Title = p.Name,
            Subtitle = $"{p.Kind} runt {p.Star}" + (p.Circumbinary ? " (kretsar runt två stjärnor)" : ""),
            Accent = PlanetColor(p),
        };
        if (!double.IsNaN(p.DistPc)) info.Rows.Add(("Avstånd", $"{N(p.DistLy, p.DistLy < 100 ? 1 : 0)} ljusår"));
        info.Rows.Add(("Upptäckt", $"{p.MethodSwedish}" + (p.Year > 0 ? $", {p.Year}" : "")));
        if (!double.IsNaN(p.MassJ))
            info.Rows.Add((p.Method == "RV" ? "Massa (minst)" : "Massa",
                p.MassEarth < 300 ? $"{N(p.MassEarth, p.MassEarth < 10 ? 2 : 0)} jordmassor" : $"{N(p.MassJ, 2)} Jupitermassor"));
        if (!double.IsNaN(p.RadiusJ))
            info.Rows.Add(("Radie", p.RadiusEarth < 6 ? $"{N(p.RadiusEarth, 2)} jordradier" : $"{N(p.RadiusJ, 2)} Jupiterradier"));
        if (!double.IsNaN(p.PeriodDays))
            info.Rows.Add(("Ett varv runt stjärnan", p.PeriodDays < 2 ? $"{N(p.PeriodDays * 24, 1)} timmar"
                : p.PeriodDays < 1000 ? $"{N(p.PeriodDays, 1)} dygn" : $"{N(p.PeriodDays / 365.25, 1)} år"));
        if (!double.IsNaN(p.A)) info.Rows.Add(("Avstånd till stjärnan", $"{N(p.A, p.A < 0.1 ? 4 : 3)} AU"));
        if (!double.IsNaN(p.Ecc)) info.Rows.Add(("Excentricitet", N(p.Ecc, 3)));
        double teq = p.Teq;
        if (!double.IsNaN(teq)) info.Rows.Add(("Jämviktstemperatur", $"≈ {N(teq, 0)} K ({N(teq - 273.15, 0)} °C)"));
        var (hzIn, hzOut) = p.HabitableZone;
        if (!double.IsNaN(hzIn))
            info.Rows.Add(("Beboelig zon", $"{N(hzIn, 2)}–{N(hzOut, 2)} AU – planeten är {(p.InHabitableZone ? "i zonen" : double.IsNaN(p.A) ? "okänd" : p.A < hzIn ? "för nära (för varm)" : "för långt ut (för kall)")}"));

        info.Facts.Add(("Stjärna", p.Star));
        if (p.StarSpect.Length > 0) info.Facts.Add(("Spektraltyp", p.StarSpect));
        if (!double.IsNaN(p.StarTeff)) info.Facts.Add(("Yttemperatur", $"{N(p.StarTeff, 0)} K"));
        if (!double.IsNaN(p.StarMass)) info.Facts.Add(("Massa", $"{N(p.StarMass, 2)} solmassor"));
        if (!double.IsNaN(p.StarRadius)) info.Facts.Add(("Radie", $"{N(p.StarRadius, 2)} solradier"));
        if (!double.IsNaN(p.StarLum)) info.Facts.Add(("Utstrålning", $"{FormatFactor(p.StarLum)} × solens"));

        info.Description = p.Kind switch
        {
            "Jordlik stenplanet" => "En planet ungefär lika stor som jorden – troligen av sten och metall.",
            "Superjord" => "Större än jorden men mindre än Neptunus. Sådana planeter saknas i vårt solsystem men är vanliga runt andra stjärnor.",
            "Mini-Neptunus" => "Troligen en fast kärna med tjock atmosfär av väte och helium – en vanlig planettyp som inte finns i solsystemet.",
            "Neptunuslik" => "En isjätte som Uranus och Neptunus.",
            "Gasjätte" => p.A < 0.1 ? "En het Jupiter – en gasjätte så nära sin stjärna att ett år bara är några dygn. Upptäckten av 51 Pegasi b 1995 visade att planetsystem kan se helt annorlunda ut än vårt." : "En gasjätte som Jupiter och Saturnus.",
            _ => "",
        };

        // --- Fördjupning
        if (!double.IsNaN(teq) && double.IsNaN(p.TeqCatalog) && !double.IsNaN(p.StarRadius) && !double.IsNaN(p.A))
        {
            info.Deep.Add(("Hur varm är planeten?",
                "Jämviktstemperaturen är den temperatur där planeten strålar ut lika mycket värme som den tar emot från stjärnan:\n\n" +
                "    T = T★ · √(R★ / 2a) · (1 − A)^¼\n\n" +
                $"Med T★ = {N(p.StarTeff, 0)} K, R★ = {N(p.StarRadius, 2)} R☉, a = {N(p.A, 3)} AU och albedo A = 0,3 (som jorden) blir T ≈ {N(teq, 0)} K. " +
                "För jorden ger formeln 255 K (−18 °C) – växthuseffekten lyfter medeltemperaturen till +15 °C."));
        }
        else if (!double.IsNaN(teq))
            info.Deep.Add(("Hur varm är planeten?",
                $"Katalogen anger jämviktstemperaturen ≈ {N(teq, 0)} K ({N(teq - 273.15, 0)} °C) – utan hänsyn till växthuseffekt. För jorden är motsvarande värde 255 K."));

        if (!double.IsNaN(hzIn))
            info.Deep.Add(("Den beboeliga zonen",
                "Den beboeliga zonen är avstånden där en jordlik planet kan ha flytande vatten på ytan. Strålningen avtar med kvadraten på avståndet, så zonen skalar med roten ur stjärnans utstrålning:\n\n" +
                "    d = √(L / S)   (S ≈ 1,1 innerkant, 0,53 ytterkant)\n\n" +
                $"Stjärnan strålar L = R²·(T/5772)⁴ = {FormatFactor(p.StarLum)} L☉, så zonen ligger mellan {N(hzIn, 2)} och {N(hzOut, 2)} AU. " +
                "Att ligga i zonen betyder inte att det finns liv – atmosfär, magnetfält och mycket annat spelar in."));

        if (!double.IsNaN(p.PeriodDays) && !double.IsNaN(p.StarMass) && !double.IsNaN(p.A))
            info.Deep.Add(("Keplers tredje lag runt en annan stjärna",
                "Med stjärnans massa M (i solmassor) blir Keplers lag\n\n    P² = a³ / M\n\n" +
                $"Här: a = {N(p.A, 3)} AU och M = {N(p.StarMass, 2)} M☉ ger P = √({N(p.A, 3)}³ / {N(p.StarMass, 2)}) = {N(Math.Sqrt(Math.Pow(p.A, 3) / p.StarMass) * 365.25, 1)} dygn. " +
                $"Uppmätt: {N(p.PeriodDays, 1)} dygn. Omvänt kan man väga stjärnan om man känner banan."));

        if (!double.IsNaN(p.MassJ) && !double.IsNaN(p.RadiusJ))
        {
            double me = p.MassEarth, re = p.RadiusEarth;
            double rho = 5.51 * me / (re * re * re);
            string what = rho > 4.5 ? "sten och järn, som jorden" : rho > 2.5 ? "sten blandat med is eller vatten" : rho > 1.0 ? "mycket is eller en tjock atmosfär" : "mest gas – lättare än vatten, som Saturnus (0,69 g/cm³)";
            info.Deep.Add(("Vad är den gjord av?",
                "Känner man både massa och radie kan man räkna ut medeltätheten:\n\n    ρ = M / (4/3 · π · R³)\n\n" +
                $"Med {N(me, 1)} jordmassor och {N(re, 2)} jordradier blir ρ ≈ {N(rho, 2)} g/cm³ (jorden: 5,51). Det tyder på {what}."));
        }

        switch (p.Method)
        {
            case "transit" when !double.IsNaN(p.RadiusJ) && !double.IsNaN(p.StarRadius):
            {
                double depth = Math.Pow(p.RadiusJ * 69911 / (p.StarRadius * 696340), 2);
                info.Deep.Add(("Så hittades den: transitmetoden",
                    "När planeten passerar framför stjärnan skymmer den en liten del av ljuset. Hur mycket ljuset minskar avslöjar planetens storlek:\n\n" +
                    "    djup = (R_planet / R★)²\n\n" +
                    $"Här: ({N(p.RadiusJ * 69911, 0)} km / {N(p.StarRadius * 696340, 0)} km)² = {N(depth * 100, depth < 0.001 ? 4 : 3)} %. " +
                    "Jorden framför solen ger bara 0,0084 %. Rymdteleskopen Kepler och TESS har hittat tusentals planeter så. Pröva i fliken Transitmetoden."));
                break;
            }
            case "RV" when !double.IsNaN(p.MassJ) && !double.IsNaN(p.PeriodDays) && !double.IsNaN(p.StarMass):
            {
                double k = 28.43 * p.MassJ * Math.Pow(p.StarMass, -2.0 / 3) * Math.Pow(p.PeriodDays / 365.25, -1.0 / 3);
                info.Deep.Add(("Så hittades den: radialhastighet",
                    "Planeten och stjärnan kretsar kring en gemensam tyngdpunkt, så stjärnan gungar fram och tillbaka. Gungningen syns som en dopplerförskjutning i stjärnans spektrum:\n\n" +
                    "    K = 28,4 m/s · (M_p / M_J) · (M★ / M☉)^(−2/3) · (P / år)^(−1/3)\n\n" +
                    $"Här blir K ≈ {N(k, k < 10 ? 2 : 1)} m/s. Jupiter får solen att röra sig 12,5 m/s, jorden bara 0,09 m/s. " +
                    "Metoden ger minimimassan M·sin i, eftersom vi inte vet hur banan lutar. Pröva i fliken Radialhastighet."));
                break;
            }
            case "imaging":
                info.Deep.Add(("Så hittades den: direkt avbildning",
                    "Planeten har fotograferats direkt – mycket svårt, eftersom stjärnan är miljoner till miljarder gånger ljusare. Ljuset från stjärnan blockeras med en koronagraf, " +
                    "och man fotograferar oftast i infrarött där unga, varma jätteplaneter lyser starkast."));
                break;
            case "microlensing":
                info.Deep.Add(("Så hittades den: gravitationell mikrolinsning",
                    "När stjärnan passerade framför en avlägsen bakgrundsstjärna böjde dess gravitation ljuset som en lins (allmän relativitetsteori), " +
                    "så bakgrundsstjärnan blev tillfälligt ljusare. En planet runt linsstjärnan ger en extra kort topp i ljuskurvan. Händelsen inträffar bara en gång."));
                break;
            case "timing":
                info.Deep.Add(("Så hittades den: tidsmätning",
                    "Planeten avslöjades av små förskjutningar i när regelbundna signaler kommer fram – till exempel pulsar-pulser eller förmörkelser i en dubbelstjärna. " +
                    "De allra första exoplaneterna (1992) hittades så, runt pulsaren PSR B1257+12."));
                break;
        }

        if (!double.IsNaN(p.DistPc))
        {
            double km = p.DistPc * 3.0857e13;
            double voyagerYears = km / 17.0 / 3.156e7;
            info.Deep.Add(("Hur långt bort är det?",
                $"Ljuset från {p.Star} har varit {N(p.DistLy, p.DistLy < 100 ? 1 : 0)} år på väg. Rymdsonden Voyager 1, som rör sig 17 km/s, skulle behöva " +
                $"≈ {Big(Math.Round(voyagerYears / 1000) * 1000)} år för att komma dit."));
        }
        return info;
    }

    /// <summary>Ungefärlig färg för en planettyp (för prickar och rubriker).</summary>
    public static System.Windows.Media.Color PlanetColor(Exoplanet p) => p.Kind switch
    {
        "Jordlik stenplanet" => System.Windows.Media.Color.FromRgb(120, 200, 140),
        "Superjord" => System.Windows.Media.Color.FromRgb(150, 210, 110),
        "Mini-Neptunus" => System.Windows.Media.Color.FromRgb(110, 190, 230),
        "Neptunuslik" => System.Windows.Media.Color.FromRgb(100, 140, 255),
        "Gasjätte" => System.Windows.Media.Color.FromRgb(240, 200, 140),
        _ => System.Windows.Media.Color.FromRgb(200, 180, 220),
    };

    // =====================================================================
    //  Djuprymdsobjekt (Messier)
    // =====================================================================

    public static ObjectInfo ForDso(DeepSkyObject d, SkyFrame f, City city)
    {
        var info = new ObjectInfo
        {
            Title = d.DisplayName,
            Subtitle = $"{d.KindName} i {Constellations.SwedishName(d.Con)}" + (d.Other.Length > 0 && d.Swedish.Length > 0 ? $" · {d.Other}" : ""),
            Accent = d.Kind switch
            {
                DsoKind.Galaxy => System.Windows.Media.Color.FromRgb(255, 170, 120),
                DsoKind.PlanetaryNebula => System.Windows.Media.Color.FromRgb(110, 220, 230),
                DsoKind.Nebula or DsoKind.ClusterNebula or DsoKind.SupernovaRemnant => System.Windows.Media.Color.FromRgb(130, 220, 150),
                _ => System.Windows.Media.Color.FromRgb(250, 215, 110),
            },
        };
        if (!double.IsNaN(d.Mag)) info.Rows.Add(("Ljusstyrka", $"magnitud {N(d.Mag, 1)}" + (d.Mag <= 5.5 ? " – syns med blotta ögat i mörker" : d.Mag <= 9 ? " – kikare räcker" : " – kräver teleskop")));
        if (!double.IsNaN(d.SizeArcmin))
            info.Rows.Add(("Skenbar storlek", $"{N(d.SizeArcmin, d.SizeArcmin < 10 ? 1 : 0)}′" + (d.SizeArcmin >= 15 ? $" ({N(d.SizeArcmin / 31, 1)} × fullmånen)" : "")));
        AddPosition(info, d.Dir, f.ToHorizon(d.Dir), f);
        AddRiseSet(info, RiseSet.Compute(f.Local, city.Lat, city.Lon, fr => SkyFrame.AltAz(fr.ToHorizon(d.Dir)).AltDeg, 0), "i dag");

        if (d.DistLy > 0)
        {
            info.Facts.Add(("Avstånd", d.DistLy >= 1e6 ? $"{N(d.DistLy / 1e6, 1)} miljoner ljusår" : $"{N(d.DistLy, 0)} ljusår"));
            if (!double.IsNaN(d.SizeArcmin))
            {
                double sizeLy = d.DistLy * d.SizeArcmin / 60 * AstroMath.Deg;
                info.Facts.Add(("Verklig storlek", $"≈ {N(sizeLy, sizeLy < 10 ? 1 : 0)} ljusår tvärs över"));
            }
            info.Facts.Add(("Ljuset lämnade det", d.DistLy >= 1e6 ? $"för {N(d.DistLy / 1e6, 1)} miljoner år sedan" : $"för {N(d.DistLy, 0)} år sedan"));
        }
        if (d.Other.Length > 0) info.Facts.Add(("Andra kataloger", d.Other));

        string typeText = d.Kind switch
        {
            DsoKind.Galaxy => "En galax är ett eget stjärnsystem med hundratals miljarder stjärnor, gas, stoft och mörk materia – precis som vår Vintergata.",
            DsoKind.GlobularCluster => "En klotformig stjärnhop är ett tätt klot av hundratusentals mycket gamla stjärnor som kretsar runt Vintergatans centrum.",
            DsoKind.OpenCluster => "En öppen stjärnhop är en grupp unga stjärnor som föddes ur samma gasmoln och ännu inte hunnit spridas ut.",
            DsoKind.PlanetaryNebula => "En planetarisk nebulosa är det utblåsta gasskalet från en döende stjärna som solen. I mitten lyser en het vit dvärg.",
            DsoKind.Nebula or DsoKind.ClusterNebula => "En emissionsnebulosa är ett moln av väte som lyses upp av unga, heta stjärnor – en stjärnfabrik.",
            DsoKind.SupernovaRemnant => "En supernovarest är det expanderande molnet efter en exploderad stjärna.",
            DsoKind.StarCloud => "Ett tätt område av Vintergatans skiva där vi ser långt in mot galaxens centrum mellan stoftmolnen.",
            _ => "",
        };
        info.Description = string.Join(" ", new[] { d.Note, typeText }.Where(x => x.Length > 0));

        switch (d.Kind)
        {
            case DsoKind.Galaxy:
                info.Deep.Add(("Hur vet vi att det är en galax?",
                    "Länge trodde man att \"spiralnebulosorna\" låg inne i Vintergatan. 1923 hittade Edwin Hubble pulserande stjärnor, cepheider, i Andromedagalaxen. " +
                    "Deras pulsperiod avslöjar den verkliga ljusstyrkan (Henrietta Leavitts period–luminositetssamband), och då kunde avståndet räknas ut med avståndsmodulen:\n\n" +
                    "    m − M = 5 · log₁₀(d / 10 pc)\n\n" +
                    "Svaret var miljoner ljusår – långt utanför Vintergatan. Universum var plötsligt enormt mycket större." +
                    (d.DistLy > 0 ? $"\n\nLjuset du ser från {d.Code} lämnade galaxen för {N(d.DistLy / 1e6, 1)} miljoner år sedan." : "")));
                break;
            case DsoKind.GlobularCluster:
                info.Deep.Add(("Bland de äldsta stjärnorna",
                    "Klotformiga hopar är 10–13 miljarder år gamla. Alla stjärnor i hopen föddes samtidigt, så i ett HR-diagram syns exakt var stjärnorna börjar lämna huvudserien " +
                    "(\"avvikelsepunkten\"). Bara stjärnor lättare än ≈ 0,8 solmassor finns kvar där – tyngre stjärnor har redan dött. Det ger hopens ålder.\n\n" +
                    "Harlow Shapley använde 1918 de klotformiga hoparnas fördelning för att visa att solen inte ligger i Vintergatans mitt."));
                break;
            case DsoKind.OpenCluster or DsoKind.ClusterNebula:
                info.Deep.Add(("Syskonstjärnor",
                    "Stjärnorna i en öppen hop föddes samtidigt ur samma moln och har samma sammansättning. Skillnaden mellan dem är nästan bara massan – " +
                    "därför är hopar perfekta laboratorier för att testa teorierna om stjärnors liv. Med tiden drar Vintergatans tidvattenkrafter isär hopen; " +
                    "solen föddes troligen själv i en sådan hop för 4,6 miljarder år sedan."));
                break;
            case DsoKind.PlanetaryNebula:
                info.Deep.Add(("Solens framtid",
                    "När en stjärna som solen har blivit en röd jätte blåser den bort sina yttre lager. Den blottade kärnan är över 100 000 K och dess UV-ljus " +
                    "får gasen att lysa i spektrallinjer: grönt från joniserat syre (O III, 501 nm) och rött från väte (Hα, 656 nm). Skalet expanderar med 20–30 km/s " +
                    "och är borta efter några tiotusentals år. Se Stjärnors liv för hela förloppet."));
                break;
            case DsoKind.Nebula:
                info.Deep.Add(("Varför lyser gasen?",
                    "Unga O- och B-stjärnor sänder ut så mycket ultraviolett ljus att vätet runt dem joniseras. När elektronerna fångas in igen sänds ljus ut vid bestämda " +
                    "våglängder – mest Hα vid 656 nm, därför ser nebulosorna röda ut på foton. Med Bohrs modell: elektronen hoppar från nivå 3 till 2. Se Fysiklabb → Spektrum."));
                break;
            case DsoKind.SupernovaRemnant:
                info.Deep.Add(("En exploderad stjärna",
                    "Krabbnebulosan expanderar med ≈ 1 500 km/s. Mäter man hur fort den växer på bilder och räknar baklänges hamnar man runt år 1054 – just när den \"nya stjärnan\" sågs. " +
                    "Pulsaren i mitten är en neutronstjärna som snurrar 30 varv per sekund och förser hela nebulosan med energi."));
                break;
        }
        info.Deep.Add(("Messiers katalog",
            "Charles Messier var en fransk kometjägare. 1774–1781 listade han suddiga objekt som kunde förväxlas med kometer, för att slippa bli lurad. " +
            "Listan på 110 objekt blev i stället en samling av himlens vackraste mål för kikare och små teleskop. Alla syns från Sverige."));
        return info;
    }

    // =====================================================================
    //  Satellit
    // =====================================================================

    public static ObjectInfo ForSatellite(Services.SatLook l, City city)
    {
        var tle = l.Sat.Tle;
        bool iss = tle.Norad == 25544, css = tle.Norad == 48274;
        var info = new ObjectInfo
        {
            Title = iss ? "ISS – Internationella rymdstationen" : css ? "Tiangong – Kinas rymdstation" : tle.Name,
            Subtitle = $"Satellit · NORAD {tle.Norad}",
            Accent = System.Windows.Media.Color.FromRgb(200, 220, 255),
        };
        double alt = l.AltDeg + SkyFrame.RefractionDeg(l.AltDeg);
        info.Rows.Add(("Höjd · riktning", AltAzText(alt, l.AzDeg)));
        info.Rows.Add(("Avstånd till dig", $"{N(l.RangeKm, 0)} km"));
        info.Rows.Add(("Höjd över jorden", $"{N(l.HeightKm, 0)} km"));
        info.Rows.Add(("Fart", $"{N(l.SpeedKmS, 2)} km/s ({N(l.SpeedKmS * 3600, 0)} km/h)"));
        info.Rows.Add(("Belyst av solen", l.Sunlit ? "ja" : "nej – i jordens skugga, syns inte"));
        if (l.Sunlit && alt > 0) info.Rows.Add(("Ljusstyrka (ungefär)", $"magnitud {N(l.Magnitude, 1)}"));
        info.Rows.Add(("Rakt under satelliten", $"{N(Math.Abs(l.SubLatDeg), 1)}° {(l.SubLatDeg >= 0 ? "N" : "S")}, {N(Math.Abs(l.SubLonDeg), 1)}° {(l.SubLonDeg >= 0 ? "O" : "V")}"));

        info.Facts.Add(("Varv runt jorden", $"{N(tle.PeriodMinutes, 1)} minuter ({N(tle.RevsPerDay, 2)} varv per dygn)"));
        info.Facts.Add(("Banans lutning", $"{N(tle.Incl * AstroMath.Rad, 1)}°"));
        info.Facts.Add(("Banelementens ålder", $"{N((DateTime.UtcNow - tle.EpochUtc).TotalDays, 1)} dygn"));
        if (iss)
        {
            info.Facts.Add(("Storlek", "109 × 73 meter – lika stor som en fotbollsplan"));
            info.Facts.Add(("Massa", "≈ 420 ton"));
            info.Facts.Add(("Bemannad sedan", "2 november 2000"));
        }
        info.Description = iss
            ? "Ett samarbete mellan USA, Ryssland, Europa, Japan och Kanada. Ombord bor oftast 6–7 astronauter som forskar i tyngdlöshet. Den syns som en klar, stadig ljuspunkt som rör sig över himlen på några minuter – utan att blinka."
            : css ? "Kinas rymdstation, permanent bemannad sedan 2022."
            : "En konstgjord satellit. Den syns när solen lyser på den medan det är mörkt där du står.";

        double rKm = l.HeightKm + Sgp4.EarthRadiusKm;
        const double gm = 398600.4418; // km³/s²
        double vCirc = Math.Sqrt(gm / rKm);
        double aKm = Math.Cbrt(gm * Math.Pow(tle.PeriodMinutes * 60 / (2 * Math.PI), 2));
        info.Deep.Add(("Varför faller den inte ned?",
            "Den faller hela tiden – men den rör sig så fort i sidled att jordytan kröker sig bort lika fort som den faller. För en cirkelbana gäller\n\n" +
            "    v = √(G·M_jorden / r)\n\n" +
            $"Med r = {N(Sgp4.EarthRadiusKm, 0)} + {N(l.HeightKm, 0)} = {N(rKm, 0)} km blir v = √(398 600 / {N(rKm, 0)}) ≈ {N(vCirc, 2)} km/s – nästan exakt den uppmätta farten.\n\n" +
            "Keplers tredje lag gäller också satelliter: ur omloppstiden P fås banans storlek\n\n" +
            "    a = ∛(G·M · (P / 2π)²)\n\n" +
            $"P = {N(tle.PeriodMinutes, 1)} min ger a ≈ {N(aKm, 0)} km."));
        info.Deep.Add(("Varför syns den bara i skymningen?",
            "En satellit lyser inte själv – vi ser solljus som den reflekterar. Den syns bäst när det är mörkt där du står, men solen fortfarande lyser på satelliten högre upp. " +
            "Det händer några timmar efter solnedgången och före soluppgången. Mitt i natten (på vintern) är den oftast inne i jordens skugga och försvinner plötsligt mitt på himlen.\n\n" +
            "På sommaren i Sverige, när solen aldrig går långt under horisonten, kan ISS synas flera gånger samma natt."));
        info.Deep.Add(("Luftmotstånd och banelement",
            $"På {N(l.HeightKm, 0)} km höjd finns fortfarande lite luft. Den bromsar satelliten så att banan sjunker – ISS förlorar ≈ 2 km per månad och måste lyftas med raketmotorer. " +
            "Därför uppdateras banelementen (TLE) flera gånger i veckan, och beräkningen blir sämre ju äldre de är. " +
            "Programmet använder SGP4, samma modell som NORAD tar fram elementen för – den tar hänsyn till jordens avplattning och luftmotståndet."));
        if (iss)
            info.Deep.Add(("Bara i södra himlen från Sverige",
                $"ISS bana lutar {N(tle.Incl * AstroMath.Rad, 1)}° mot ekvatorn, så den flyger aldrig över platser norr om ≈ 52° latitud. Från {city.Name} ({N(city.Lat, 1)}° N) " +
                "syns den därför alltid i söder, och ju längre norrut, desto lägre."));
        return info;
    }

    // =====================================================================
    //  Stjärnbild
    // =====================================================================

    public static ObjectInfo ForConstellation(Constellation c, SkyFrame f, City city)
    {
        var info = new ObjectInfo
        {
            Title = c.Swedish,
            Subtitle = $"{c.Latin} ({c.Abbr})" + (c.Zodiac ? " · i djurkretsen" : ""),
            Accent = System.Windows.Media.Color.FromRgb(120, 150, 205),
        };
        var h = f.ToHorizon(c.Center);
        var (alt, az) = SkyFrame.AltAz(h);
        info.Rows.Add(("Mitten står", AltAzText(alt, az)));
        AddRiseSet(info, RiseSet.Compute(f.Local, city.Lat, city.Lon, fr => SkyFrame.AltAz(fr.ToHorizon(c.Center)).AltDeg, 0), "i dag");

        var stars = StarCatalog.Instance.Stars.Where(s => s.Con == c.Abbr).OrderBy(s => s.Mag).ToList();
        info.Facts.Add(("Stjärnor (blotta ögat)", stars.Count(s => s.Mag <= 6).ToString(Sv)));
        if (stars.Count > 0) info.Facts.Add(("Ljusaste stjärna", $"{stars[0].DisplayName} (mag {N(stars[0].Mag, 1)})"));

        info.Description = c.Zodiac
            ? "Stjärnbilden ligger längs ekliptikan. Solen, månen och planeterna passerar därför genom den."
            : "En av de 88 stjärnbilder som Internationella astronomiska unionen fastställde 1922. De täcker tillsammans hela himlen.";

        var withDist = stars.Where(s => s.DistPc > 0).Take(6).ToList();
        if (withDist.Count >= 2)
        {
            var lines = string.Join("\n", withDist.Select(s => $"    {s.DisplayName}: {N(s.DistLy, 0)} ljusår"));
            double min = withDist.Min(s => s.DistLy), max = withDist.Max(s => s.DistLy);
            info.Deep.Add(("Stjärnorna hör inte ihop",
                "En stjärnbild är bara ett mönster sett från jorden. Stjärnorna ligger oftast på helt olika avstånd och har inget med varandra att göra:\n\n" +
                lines + "\n\n" +
                $"Den avlägsnaste är {N(max / Math.Max(min, 0.1), 0)} gånger längre bort än den närmaste. " +
                "Från en annan stjärna skulle mönstren se helt annorlunda ut, och om några hundratusen år har stjärnornas egna rörelser ändrat formen även härifrån."));
        }
        if (c.Zodiac)
            info.Deep.Add(("Djurkretsen är astronomi, inte astrologi",
                "Ekliptikan är solens skenbara väg över himlen under ett år – egentligen jordens banplan. Stjärnbilderna längs den kallas djurkretsen. " +
                "På grund av precessionen (jordaxeln vrider sig ett varv på ≈ 25 800 år) har solens läge vid vårdagjämningen flyttat från Väduren till Fiskarna " +
                "sedan antiken. Solen passerar dessutom även Ormbäraren, som inte räknas in i astrologins tolv tecken. Stjärnornas lägen säger ingenting om människors öden."));
        return info;
    }

    /// <summary>Faktor som "2,7", "50" eller "13 800".</summary>
    private static string FormatFactor(double x) => x switch
    {
        >= 1000 => N(Math.Round(x / 100) * 100, 0),
        >= 100 => N(x, 0),
        >= 10 => N(x, 0),
        >= 1 => N(x, 1),
        >= 0.01 => N(x, 2),
        // Små tal med två värdesiffror, t.ex. 0,00053 i stället för 5,286E−4.
        >= 1e-6 => Small(x),
        _ => x.ToString("0.###E+0", Sv),
    };

    private static string Small(double x)
    {
        int decimals = 1 - (int)Math.Floor(Math.Log10(x));
        return Math.Round(x, decimals).ToString("0." + new string('#', decimals), Sv);
    }
}
