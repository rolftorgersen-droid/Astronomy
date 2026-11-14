namespace Astronomy.Astro;

/// <summary>Ett steg i en guidad tur: himlen ställs in (tid, objekt, synfält) och en text berättar.</summary>
public sealed record TourStep(string Title, string Text, Func<DateTime>? Time = null, Func<SkySelection?>? Target = null,
    double Fov = double.NaN, double Az = double.NaN, double Alt = double.NaN, bool OfferFly = false);

public sealed record Tour(string Title, string Summary, string Minutes, IReadOnlyList<TourStep> Steps);

/// <summary>De guidade turerna. Tiderna är valda så att objekten står bra från Sverige.</summary>
public static class Tours
{
    private static DateTime Local(int y, int m, int d, int h, int min = 0) =>
        TimeZoneInfo.ConvertTimeToUtc(new DateTime(y, m, d, h, min, 0, DateTimeKind.Unspecified), TimeZoneInfo.Local);

    private static int NextYear(int month) => DateTime.Now.Month <= month ? DateTime.Now.Year : DateTime.Now.Year + 1;

    private static SkySelection? Star(string name) =>
        StarCatalog.Instance.Stars.FirstOrDefault(s => s.Proper == name) is { } s ? new SkySelection(Star: s) : null;

    private static SkySelection? M(int m) => DeepSky.All.FirstOrDefault(d => d.M == m) is { } d ? new SkySelection(Dso: d) : null;

    private static SkySelection? Con(string abbr) =>
        Constellations.All.FirstOrDefault(c => c.Abbr == abbr) is { } c ? new SkySelection(Constellation: c) : null;

    public static IReadOnlyList<Tour> All { get; } =
    [
        new("En stjärnas liv", "Från gasmoln där stjärnor föds, via unga hopar och vår medelålders sol, till röda jättar och resterna efter en supernova – allt i och kring Orion.", "8 minuter",
        [
            new("Orion – en stjärnfabrik",
                "Orion är vinterhimlens tydligaste stjärnbild. Den ligger i riktning mot ett enormt moln av gas och stoft, cirka 1 300 ljusår bort, där nya stjärnor bildas just nu. " +
                "I Orion kan du se en stjärnas hela liv – från födelse till död.",
                () => Local(NextYear(1), 1, 15, 22), () => Con("Ori"), 60),
            new("Födelsen: Orionnebulosan (M42)",
                "Under Orions bälte hänger svärdet, och i det en suddig fläck: Orionnebulosan. Här drar gravitationen ihop gas till nya stjärnor. " +
                "De fyra heta stjärnorna i mitten, Trapezet, är bara omkring en miljon år gamla och får gasen att lysa med sitt ultravioletta ljus. " +
                "Ett gasmoln kollapsar om det är tyngre än Jeansmassan – då vinner gravitationen över gasens tryck.",
                () => Local(NextYear(1), 1, 15, 22), () => M(42), 6, OfferFly: true),
            new("Ungdomen: Plejaderna (M45)",
                "Plejaderna, Sjustjärnan, är en ung stjärnhop – omkring 100 miljoner år. Stjärnorna föddes ur samma moln och är fortfarande nära varandra. " +
                "De är heta och blåvita: de tyngsta stjärnorna har ännu inte hunnit åldras. Om några hundra miljoner år har hopen löst upp sig.",
                () => Local(NextYear(1), 1, 15, 22), () => M(45), 8, OfferFly: true),
            new("Medelåldern: solen",
                "Vår sol är 4,6 miljarder år och ungefär halvvägs genom sitt liv på huvudserien. I kärnan smälts väte till helium; " +
                "varje sekund omvandlas fyra miljoner ton massa till energi enligt E = mc². Solen kommer att lysa stadigt i ytterligare fem miljarder år.",
                () => Local(NextYear(6), 6, 21, 13), () => new SkySelection(Body: SolarSystem.Sun), 60),
            new("Ålderdomen: Betelgeuse",
                "Betelgeuse i Orions axel är en röd superjätte – så stor att den skulle nå ut i asteroidbältet om den låg där solen är. " +
                "Den är bara omkring tio miljoner år, men tunga stjärnor lever fort. Betelgeuse har bränt sitt väte och smälter nu tyngre grundämnen i kärnan. " +
                "Inom de närmaste hundratusen åren exploderar den som en supernova – och kommer då att synas på dagen.",
                () => Local(NextYear(1), 1, 15, 22), () => Star("Betelgeuse"), 25, OfferFly: true),
            new("Döden: Krabbnebulosan (M1)",
                "År 1054 såg kinesiska astronomer en ny stjärna i Oxen, så ljus att den syntes på dagen i tre veckor. I dag ser vi resterna: Krabbnebulosan, " +
                "ett moln som expanderar med 1 500 km/s. I mitten snurrar en neutronstjärna – en atomkärna stor som en stad – 30 varv i sekunden. " +
                "Grundämnena som slungades ut blir en dag del av nya stjärnor och planeter – så som järnet i ditt blod en gång bildades i en stjärna.",
                () => Local(NextYear(1), 1, 15, 22), () => M(1), 4, OfferFly: true),
        ]),
        new("Vintergatan – vår galax", "Följ Vintergatans band över sommarhimlen, se mot galaxens centrum och hitta Andromedagalaxen, vår granne.", "6 minuter",
        [
            new("Bandet över himlen",
                "En mörk augustinatt ser du ett blekt band över himlen: Vintergatan. Det är vår egen galax, sedd inifrån – hundratals miljarder stjärnor i en platt skiva, " +
                "100 000 ljusår bred. Vi bor i skivan, 26 000 ljusår från centrum, och ser därför skivan som ett band runt hela himlen.",
                () => Local(NextYear(8), 8, 20, 23), null, 170, Az: 180, Alt: 35),
            new("Svanen och den mörka sprickan",
                "Mitt i Vintergatan ligger Svanen, med Deneb högst upp. Längs bandet syns en mörk klyfta – Stora sprickan. Det är inte tomt där: " +
                "moln av stoft skymmer stjärnorna bakom. Samma stoft är råvaran till nya stjärnor och planeter.",
                () => Local(NextYear(8), 8, 20, 23), () => Con("Cyg"), 70),
            new("Mot centrum: Skytten",
                "Lågt i söder står Skytten. Bakom molnen där, 26 000 ljusår bort, ligger galaxens centrum med ett svart hål som väger fyra miljoner solar – Sagittarius A*. " +
                "Andrea Ghez och Reinhard Genzel fick Nobelpriset 2020 för att ha följt stjärnor som kretsar runt det.",
                () => Local(NextYear(8), 8, 20, 22), () => Con("Sgr"), 60),
            new("Andromedagalaxen (M31)",
                "Det suddiga ljuset i Andromeda är en annan galax, 2,5 miljoner ljusår bort – det mest avlägsna du kan se med blotta ögat. " +
                "Ljuset lämnade den när de första människoarterna levde. Andromeda och Vintergatan närmar sig varandra med 110 km/s och smälter troligen samman om några miljarder år.",
                () => Local(NextYear(10), 10, 15, 22), () => M(31), 10, OfferFly: true),
        ]),
        new("Varför har vi årstider?", "Se hur högt solen står vid middagstid under året – och varför det beror på jordaxelns lutning, inte avståndet till solen.", "4 minuter",
        [
            new("Midsommar",
                "Vid middagstid den 21 juni står solen högt i söder i Stockholm – cirka 54° över horisonten. Solljuset faller brant och värmer mycket per kvadratmeter, och dagen är 18 timmar lång.",
                () => Local(NextYear(6), 6, 21, 13), () => new SkySelection(Body: SolarSystem.Sun), 120, Az: 180, Alt: 30),
            new("Vintersolstånd",
                "Ett halvår senare, den 21 december, når solen bara 7° vid middagstid. Ljuset sprids över en sju gånger större yta och dagen är sex timmar lång. " +
                "Skillnaden mellan sommar och vinter är 47° – två gånger jordaxelns lutning på 23,4°.",
                () => Local(NextYear(12), 12, 21, 12), () => new SkySelection(Body: SolarSystem.Sun), 120, Az: 180, Alt: 15),
            new("Inte avståndet",
                "Det är inte avståndet till solen som ger årstiderna: jorden är faktiskt närmast solen i början av januari, mitt i vår vinter. " +
                "Det är lutningen som avgör – därför har Australien sommar när vi har vinter. Under året följer solen ekliptikan, den gula linjen, och den lutar mot ekvatorn.",
                () => Local(NextYear(3), 3, 20, 12), () => new SkySelection(Body: SolarSystem.Sun), 140, Az: 180, Alt: 25),
        ]),
        new("Avstånd i universum", "Från månen, en ljussekund bort, till Andromedagalaxen två och en halv miljon ljusår bort – och hur lång tid ljuset tar.", "5 minuter",
        [
            new("Månen – 1,3 ljussekunder",
                "Månen är 384 000 km bort. Ljuset behöver 1,3 sekunder – du ser månen som den var för en dryg sekund sedan. Apollo-astronauterna behövde tre dygn.",
                () => DateTime.UtcNow, () => new SkySelection(Body: SolarSystem.Moon), 30, OfferFly: true),
            new("Jupiter – 40 ljusminuter",
                "Jupiter är omkring 700 miljoner km bort. Ljuset tar 35–50 minuter. När sonden Juno ska styras får man vänta nästan en och en halv timme på svar.",
                () => DateTime.UtcNow, () => new SkySelection(Body: SolarSystem.Jupiter), 30, OfferFly: true),
            new("Sirius – 8,6 ljusår",
                "Sirius är natthimlens ljusaste stjärna och en av de närmaste: 8,6 ljusår. Ljuset du ser i kväll lämnade den för knappt nio år sedan. Med Voyager 1:s fart skulle resan ta 150 000 år.",
                () => Local(NextYear(2), 2, 1, 21), () => Star("Sirius"), 40, OfferFly: true),
            new("Orionnebulosan – 1 300 ljusår",
                "Ljuset från Orionnebulosan lämnade den på vikingatiden. Ändå är den en granne i Vintergatan, som är 100 000 ljusår bred.",
                () => Local(NextYear(1), 1, 15, 22), () => M(42), 8, OfferFly: true),
            new("Andromeda – 2,5 miljoner ljusår",
                "Andromedagalaxen är så långt bort att ljuset lämnade den innan det fanns människor av vår art. Och den är en av de närmaste galaxerna – det observerbara universum är 93 miljarder ljusår tvärs över.",
                () => Local(NextYear(10), 10, 15, 22), () => M(31), 12, OfferFly: true),
        ]),
    ];
}
