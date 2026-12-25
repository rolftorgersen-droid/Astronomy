# Ändringslogg

Alla viktiga ändringar i Astronomy. Versionsnumret ändras i `Directory.Build.props`.

## [1.21.1] – 2026-12-25

- **Förbättrat**: När det är ljust ute förklarar Himlen nu varför stjärnorna inte syns, med knappen Visa stjärnorna ändå.
- **Rättat**: Väderstrecken längst ned på himlen hamnar inte längre ovanpå texten om synfält och riktning.

## [1.21.0] – 2026-12-25

- **Förbättrat**: Astronomy fungerar bättre i små fönster. Menyn visar bara ikoner (namnet syns när du pekar), sidopanelerna blir smalare och knapparna på Himlen nu tar mindre plats – så att himlen, diagrammen och planetsystemen får mer utrymme.
- **Förbättrat**: Hjälptexterna lägger sig inte längre ovanpå knapparna när himlen eller HR-diagrammet är litet.
- **Förbättrat**: Små tal skrivs så att de går att läsa, till exempel 0,00053 i stället för 5,286E−4.
- **Rättat**: Hela namnet Kometer och dvärgplaneter syns i menyn.
- **Rättat**: Exoplaneter i den beboeliga zonen beskrivs tydligare.
- **Nytt**: Astronomy har öppen källkod med MIT-licens. Bilderna och datan har egna licenser, som står under Om Astronomy.

## [1.20.0] – 2026-12-12

- **Nytt**: Riktiga rymdbilder i Flyg dit – 103 av Messiers 110 galaxer, nebulosor och stjärnhopar visas med äkta foton från ESA/Hubble, ESO och NOIRLab när du kommer fram, i rätt storlek och vridning som på himlen. Fotografen står under FRAMME.
- **Nytt**: Planeterna och månen visas med riktiga foton från NASA:s rymdsonder (bl.a. Cassini, Voyager, Viking, MESSENGER och Apollo 17) när du kommer fram.
- **Förbättrat**: Resan till galaxer och nebulosor går jämnt även på datorer utan eget grafikkort – bilden räknas fram en gång i stället för i varje bildruta.
- **Förbättrat**: Framme vid en galax, nebulosa eller planet med foto zoomar du med mushjulet (objektet vrids inte längre, så bilden alltid ser riktig ut).

## [1.19.5] – 2026-12-12

- **Rättat**: Planeter, solen, Vintergatan och nebulosor blir skarpa även på datorer där Windows skalar upp skärmen (till exempel 125 % eller 150 % på bärbara datorer). Bilderna räknas nu fram i skärmens riktiga upplösning i stället för att förstoras.

## [1.19.4] – 2026-12-12

- **Förbättrat**: Ramen längst upp (titelraden) har samma färger som programmet i Windows 11.

## [1.19.3] – 2026-12-12

- **Förbättrat**: Astronomy har fått en ny programikon och logotyp med en orange planet och ring, så att programmet är lättare att känna igen på skrivbordet och i aktivitetsfältet.

## [1.19.2] – 2026-11-15

- **Rättat**: N och Ö står innanför okularets kant och skymmer inte längre texten ovanför synfältet.

## [1.19.1] – 2026-11-15

- **Rättat**: okularets runda synfält får alltid plats i fönstret, med instrument och riktning ovanför. Stjärnbildslinjer och namn visas inte i kikaren och teleskopet, precis som i verkligheten.

## [1.19.0] – 2026-11-15

- **Nytt**: kikare och teleskop ser ut som på riktigt – mörk himmel i okularet även när det är ljust ute, planeterna med sin riktiga yta, fas och Saturnus ringar, månen med kratrar, strålar kring ljusa stjärnor i spegelteleskop och mörkare kant i synfältet.
- **Nytt**: en kompass uppe till höger på himlen visar åt vilket håll och hur högt du tittar. I kikaren och teleskopet står riktningen under synfältet, och himmelsnorr (N) och öster (Ö) är markerade på kanten.
- **Förbättrat**: planeterna och månen visas med riktig yta även när du zoomar in utan instrument.

## [1.18.1] – 2026-11-14

- **Rättat**: inzoomat på himlen ritas planeterna nära sin riktiga storlek, så att Jupiters månar syns bredvid planeten i stället för att döljas av en stor ljuspunkt. Vintergatan tonas bort vid stark förstoring där bilden blev suddig.

## [1.18.0] – 2026-11-14

- **Nytt**: Jupiters fyra stora månar – Io, Europa, Ganymedes och Callisto – står på sina verkliga platser. Zooma in på Jupiter på himlen (eller välj kikare/teleskop) så ser du dem i rad bredvid planeten, precis som i ett riktigt teleskop i kväll. Samma lägen används i Solsystemet 3D och i Flyg dit.
- **Rättat**: himlen går nu att zooma in till 0,3° synfält. Tidigare stannade zoomen vid 4°, så teleskopvyerna visade för stort synfält.

## [1.17.4] – 2026-11-14

- **Rättat**: jorden ser ut som jorden – riktig karta med hav och kontinenter, ljus och skugga och en tunn blå atmosfär, i Kosmologi, Solsystemet 3D och Flyg dit. Solen i Kosmologi har också fått sin riktiga yta.

## [1.17.3] – 2026-11-14

- **Rättat**: ingen mörk skarv i den beboeliga zonen där bandet går från bakom till framför stjärnan.

## [1.17.2] – 2026-11-14

- **Rättat**: den beboeliga zonen ritas nu som ett jämnt band utan glapp vid sidorna av stjärnan.

## [1.17.1] – 2026-11-14

- **Rättat**: den beboeliga zonen i exoplanetsystemen hade runda klumpar i kanterna där bandet delas framför och bakom stjärnan.

## [1.17.0] – 2026-11-14

- **Nytt**: flyg till exoplanetsystem. Välj en planet på *Exoplaneter* och tryck *Flyg till …* – väl framme kretsar planeterna runt sin stjärna (en sekund är ett dygn), med den beboeliga zonen i grönt. TRAPPIST-1 med sina sju jordstora planeter, Kepler-90 med åtta och tusentals andra.
- **Nytt**: panelen listar systemets planeter med avstånd, omloppstid, temperatur och om de ligger i den beboeliga zonen, och förklarar varför vi ser många system från kanten – det är därför transitmetoden fungerar.

## [1.16.0] – 2026-11-14

- **Nytt**: *Guidade turer* – programmet styr himlen och berättar, steg för steg: *En stjärnas liv* (från Orionnebulosan via Plejaderna, solen och Betelgeuse till Krabbnebulosan), *Vintergatan – vår galax*, *Varför har vi årstider?* och *Avstånd i universum*. Tiderna väljs så att objekten står bra från Sverige, och från många steg kan du flyga dit direkt.
- **Förbättrat**: *I kväll* säger nu till när månen bara står uppe en kort stund under mörkret, i stället för att varna i onödan.

## [1.15.0] – 2026-11-14

- **Nytt**: *I kväll* – kvällens observationsplan för din stad. När det blir mörkt (och om det bara blir skymning under ljusa sommarnätter), hur mycket månen lyser och när den går upp och ned, och vad som är värt att titta på: planeterna, ISS-passager, kometer, de ljusaste stjärnorna och Messierobjekt för kikare och teleskop – med bästa tid, höjd och riktning. *Visa på himlen* tar dig dit vid rätt tid.
- **Nytt**: molnprognos timme för timme från SMHI (med MET Norway/yr.no som reserv), med en sammanfattning som "Klart 22–03" eller "Mulet – en kväll för Flyg dit", och temperaturen när det blir mörkt.

## [1.14.1] – 2026-11-14

- **Rättat**: listan på *Kometer och dvärgplaneter* blev trasig i ett smalt fönster. Varje rad visar nu namn och ljusstyrka överst och synlighet, höjd och avstånd under.
- **Förbättrat**: kometens svansar i Flyg dit har mjuka kanter – en smal blå jonsvans och en bredare gulvit dammsvans.

## [1.14.0] – 2026-11-14

- **Nytt**: *Kometer och dvärgplaneter* – en ny sida med de kometer som är ljusast just nu och solsystemets dvärgplaneter (Ceres, Pluto, Eris, Haumea, Makemake) och kända asteroider som Vesta, Apophis och Bennu. Du ser hur ljusa de är, om de syns med blotta ögat, kikare eller teleskop, och om de står över horisonten.
- **Nytt**: banorna hämtas från NASA/JPL:s småkroppsdatabas och IAU:s Minor Planet Center och sparas, så att det fungerar utan internet efteråt. Lägena räknas ut med Keplers lagar – även för kometer i öppna paraboliska och hyperboliska banor.
- **Nytt**: kometerna syns på himlen med koma och en svans som pekar bort från solen, och dvärgplaneter och asteroider som prickar med namn. Kan stängas av med *Kometer och asteroider*.
- **Nytt**: flyg till Pluto, Ceres och kometer. Pluto har sitt ljusa "hjärta", Ceres sina saltfläckar, och kometen sin koma och svans.
- **Nytt**: informationen förklarar varför kometer har två svansar, hur deras ljusstyrka beror på avståndet till solen, och Keplers tredje lag med uträkning.

## [1.13.1] – 2026-11-14

- **Rättat**: Saturnus skugga på ringarna hade en trappstegsformad kant. Nu räknas skuggan ut exakt – där skuggcylindern bakom planeten skär ringplanet – och har en jämn, rak kant.

## [1.13.0] – 2026-11-14

- **Nytt**: välj själv hur svaga stjärnor som ska synas – reglaget *Stjärnor till mag* på Himlen nu och i helskärm. Ett lägre tal ger färre men tydligare stjärnor, ungefär som himlen från en stad; 6 är gränsen för blotta ögat under en mörk himmel. Valet gäller också i Flyg dit.
- **Nytt**: reglaget *Vintergatan* styr hur starkt Vintergatan syns, från inte alls till fullt.
- **Förbättrat**: standardläget visar stjärnor till magnitud 6 och en något svagare Vintergatan, så att himlen blir mindre grötig.

## [1.12.2] – 2026-11-14

- **Förbättrat**: galaxerna i Flyg dit visar sina svaga yttre delar och spiralarmar tydligare, utan att kärnan blir en vit fläck – samma ljusskala (asinh) som astronomer använder för galaxbilder.

## [1.12.1] – 2026-11-14

- **Förbättrat**: solen har sin gulorange yta när man flyger dit och i Solsystemet 3D (den såg grå ut).
- **Förbättrat**: nebulosorna i Flyg dit har tovor, klumpar och oregelbunden form i stället för ett jämnt moln, med blågrön gas runt de heta stjärnorna i mitten. Stjärnorna i dem är runda.
- **Förbättrat**: spiralgalaxernas armar är mer öppna och mindre ringformade.

## [1.12.0] – 2026-11-14

- **Nytt**: galaxer, stjärnhopar och nebulosor i Flyg dit är byggda i 3D av tusentals stjärnor och gaspartiklar. Spiralgalaxer har en gulaktig kärna, blåa spiralarmar med rosa stjärnbildningsområden och mörka stoftband, och lutar som på himlen. Klotformiga hopar är täta klot av gamla stjärnor, Plejaderna ligger i ett blått stoftmoln, nebulosorna är glödande gasmoln med mörka stoftstråk och heta unga stjärnor, och planetariska nebulosor är gasskal – som ser ut som ringar just för att vi ser genom skalets kant. Flyg runt dem och se dem från alla håll.
- **Förbättrat**: Saturnus ringar är jämnare och skuggan på dem har en mjuk, rak kant.
- **Förbättrat**: månarnas namn ritas inte längre ovanpå planeten.

## [1.11.0] – 2026-11-14

- **Nytt**: Vintergatan på himlen – ett riktigt foto av hela himlen (ESO:s panorama) med Vintergatans band av ljus, mörka stoftmoln och Magellanska molnen, på exakt rätt plats. Den tonar fram i skymningen när solen sjunker under −8° och syns fullt när det är riktigt mörkt, och dämpas nära horisonten. Kan stängas av med *Vintergatan* bland lagren.
- **Nytt**: Vintergatan syns också i bakgrunden i Flyg dit – och bleknar när du reser så långt bort att himlen inte längre ser ut som hemifrån.

## [1.10.0] – 2026-11-14

- **Nytt**: flyg runt målet i Flyg dit. Väl framme drar du med musen för att flyga runt planeten, stjärnan eller galaxen och rullar för att komma närmare – se nattsidan, Saturnus ringar snett ovanifrån eller månarna från andra hållet.
- **Nytt**: månarna med namn i Solsystemet 3D. Zooma in på en planet så dyker de stora månarna upp i sina banor, i rätt storlek och avstånd i förhållande till planeten.
- **Förbättrat**: månarnas namn, storlek, avstånd, omloppstid och sammansättning syns nu direkt i informationspanelen under *Månarna* – inte gömda under Fördjupning.

## [1.9.0] – 2026-11-14

- **Nytt**: planeternas månar. Informationen om Mars, Jupiter, Saturnus, Uranus och Neptunus visar hur många månar som är kända i dag (Saturnus 293, Jupiter 115, Uranus 29, Neptunus 16, Mars 2), och under Fördjupning finns de största månarna med storlek, avstånd, omloppstid, vad de består av och vad som gör dem speciella – Io:s vulkaner, havet under Europas is, Titans metansjöar, gejsrarna på Enceladus, Triton som går baklänges och mycket mer.
- **Nytt**: i Flyg dit syns de stora månarna i sina banor runt planeten, med namn, när du närmar dig – Io, Europa, Ganymedes och Callisto runt Jupiter, Titan och de andra runt Saturnus. Väl framme listas månarna i panelen.

## [1.8.0] – 2026-11-14

- **Nytt**: planeterna, månen och solen har fått riktiga ytor, sammansatta av rymdsondernas bilder (kartor från Solar System Scope, byggda på NASA:s data). Kartan läggs på ett klot bildpunkt för bildpunkt och belyses från solens håll – i Flyg dit och i Solsystemet 3D.
- **Nytt**: ljuset följer fysiken: gasjättarna och Venus mörknar mot kanten, medan månen och Merkurius (utan atmosfär) är jämnt ljusa ända ut – Lommel–Seeligers lag. Saturnus ringar har sin verkliga uppdelning och kastar skugga på planeten, och planeten kastar skugga på ringarna.
- **Nytt**: stjärnor man flyger till har solens granulering i sin egen färg – med jättelika celler för röda superjättar som Betelgeuse.
- **Förbättrat**: den kända sidan vänds mot dig – Stora röda fläcken på Jupiter, Syrtis Major på Mars och månens framsida.

## [1.7.0] – 2026-11-14

- **Nytt**: planeterna och månen har fått riktiga ytor när man kommer nära – i Flyg dit och i Solsystemet 3D. Jupiter har sina bälten och zoner med virvlar och Stora röda fläcken, Saturnus mjuka band och blågrå nordpol, Mars rödbrun yta med mörka områden, Valles Marineris och polarisar, Venus sitt ljusa molntäcke, Neptunus djupblå band med mörk fläck och vita moln, Merkurius och månen kratrar – månen med sina hav, Tycho och Copernicus.
- **Nytt**: planeterna lutar som i verkligheten efter sina nordpoler, Jupiter och Saturnus är tillplattade och Uranus ligger på sidan. Fasen ger en skarp gräns mellan dag och natt, kanten är mörkare och planeter med atmosfär har ett tunt sken runt sig.
- **Förbättrat**: Saturnus ringar är uppdelade i C-, B- och A-ringen med Cassinis delning, och planetens skugga faller på ringarna. Uranus har fått sina tunna ringar.

## [1.6.3] – 2026-11-14

- **Rättat**: solen i samma skala syntes inte bredvid stora stjärnor – den lilla pricken drunknade i stjärnans sken. Nu står den i en egen mörk ruta bredvid stjärnan, med en ring runt pricken när solen är för liten för att synas annars.

## [1.6.2] – 2026-11-14

- **Rättat**: röda stjärnors storlek blev för liten, eftersom bara det synliga ljuset räknades. Röda jättar strålar mest i infrarött, så nu räknas den totala utstrålningen fram med en bolometrisk korrektion. Betelgeuse får radien ≈ 500 solradier (i stället för ≈ 270) och skulle nå ut i asteroidbältet om den låg där solen är. Gäller både Flyg dit, informationspanelen och Stjärnors liv, och uträkningen visas under Fördjupning.

## [1.6.1] – 2026-11-14

- **Rättat**: stjärnorna man flög till såg nästan likadana ut – blekt gulvita. Nu har ytan stjärnans egen färg efter temperaturen: Betelgeuse är djupt orangeröd, Rigel och Spica blåvita och solen gul.
- **Nytt**: stjärnans yta har konvektionsceller som passar stjärnan: röda superjättar som Betelgeuse har några få jättelika celler, jättar färre och större än solen, som har fin granulering. Kanten är mörkare och rödare, eftersom vi där bara ser de svalare yttre lagren.
- **Nytt**: väl framme visas solen i samma skala bredvid stjärnan, och panelen berättar vilken sorts stjärna det är (röd superjätte, gul dvärg …), hur många solar som skulle rymmas i den och hur långt ut ytan skulle nå om den låg där solen är – Betelgeuse förbi Mars eller längre.

## [1.6.0] – 2026-11-14

- **Nytt**: *Flyg dit* – res till en stjärna, nebulosa, galax, planet, månen eller solen på några sekunder. Stjärnorna ligger på sina verkliga avstånd, så de närmaste sveper förbi, stjärnbilderna förvrids och målet växer från en prick till en skiva med rätt färg och storlek.
- **Nytt**: under resan visas hur fort du färdas (ofta miljoner gånger ljusets hastighet), hur långt du kommit och hur lång tid ljuset hade behövt. Bredvid står hur lång tid resan skulle ta på riktigt – med ljuset, ett framtida ljussegel, Parker Solar Probe, Voyager 1, jetplan, bil och till fots – och när ljuset vi ser i kväll lämnade målet.
- **Nytt**: för resor till stjärnor och galaxer förklaras tidsdilatationen: med 99 % av ljusets hastighet går tiden ombord sju gånger långsammare än på jorden.
- **Nytt**: väl framme visas fakta om målet, och du kan flyga hem till jorden igen. Knappen *Flyg dit* finns i informationspanelen på Himlen nu och i helskärm.
- **Förbättrat**: i helskärm heter knapparna nu *Följ hela tiden* och *Centrera en gång*, med Följ först.

## [1.5.1] – 2026-11-14

- **Rättat**: objektet man följer i helskärm hamnade till vänster om mitten, eftersom informationspanelen täcker högra delen av skärmen. Nu ligger himlens mitt mitt i den fria ytan bredvid panelen, så objektet står centrerat hela tiden. När panelen stängs flyttas mitten tillbaka.

## [1.5.0] – 2026-11-14

- **Nytt**: *Följ* i helskärm. Markera ett objekt och tryck *Följ* i panelen, så hålls det i mitten medan himlen vrider sig – särskilt snyggt när tiden går snabbare. Dra i himlen eller tryck Esc för att släppa; zooma går bra utan att följningen avbryts.

## [1.4.0] – 2026-11-14

- **Nytt**: Messierobjekten ritas som de ser ut på fotografier i stället för atlassymboler. Galaxer är avlånga med gulaktig kärna och blåare utkanter, vridna som på himlen, och de vi ser från kanten har ett mörkt stoftband. Klotformiga hopar är täta bollar av gula stjärnor, öppna hopar glesa grupper av blåvita stjärnor, nebulosor rosaröda gasmoln och planetariska nebulosor blågröna ringar.
- **Förbättrat**: hur starkt ett objekt lyser beror på dess ytljusstyrka, så stora och ljussvaga galaxer blir svagare än små och ljusstarka. I kikar- och teleskopvyn visas de fortfarande som de gråa fläckar ögat ser.

## [1.3.0] – 2026-11-14

- **Rättat**: tiden stod still i helskärm om tiden på Himlen nu var stoppad. Nu går helskärmen alltid vidare av sig själv, med en klocka som visar sekunderna.
- **Nytt**: välj hur fort tiden ska gå i helskärm – realtid, 1 minut, 10 minuter eller 1 timme per sekund – och se himlen vrida sig kring Polstjärnan. *Nu* tar dig tillbaka till klockan.
- **Nytt**: tindrande stjärnor i helskärm. Luftens turbulens får stjärnljuset att fladdra, mest nära horisonten där ljuset går genom mest luft – precis som en klar kväll ute.

## [1.2.1] – 2026-11-14

- **Rättat**: helskärm och skrivbordsbakgrund visade inga stjärnor på dagen, bara stjärnbildslinjerna, eftersom *Verkligt ljus* släckte stjärnorna när solen var uppe. Nu är himlen mörk och stjärnklar även på dagen – med knappen *Stjärnor även på dagen* kan du välja det verkliga dagsljuset i stället.
- **Rättat**: helskärmen följer nu tiden på Himlen nu. Har du stegat fram till kvällen eller spelar upp tiden snabbare syns samma sak i helskärm.
- **Förbättrat**: på stora skärmar visas fler stjärnor – upp till knappt en magnitud svagare på en 4K-skärm.
- **Förbättrat**: knappen *Avsluta helskärm* nere till höger.

## [1.2.0] – 2026-11-14

- **Nytt**: klicka på en stjärna, planet, nebulosa eller stjärnbild i helskärm så visas samma information som på Himlen nu – läge, upp- och nedgång, fakta och fördjupningen – i en panel vid sidan. Panelen uppdateras medan himlen vrider sig.
- **Nytt**: *Centrera* i panelen vänder blicken mot objektet. Esc stänger först panelen och sedan helskärmen.

## [1.1.0] – 2026-11-14

- **Nytt**: stjärnhimlen som levande skrivbordsbakgrund – himlen läggs bakom ikonerna på skrivbordet och följer klockan, på en eller flera skärmar. Tryck *Skrivbordsbakgrund* nere till höger på himlen.
- **Nytt**: helskärm – himlen över hela skärmen, där du kan dra, zooma och klicka som vanligt. Tryck *Helskärm* eller F11; Esc tar dig tillbaka.
- **Nytt**: med flera skärmar kan du välja vilka som ska visa himlen, och om de ska visa samma vy, ett panorama över horisonten bredvid varandra eller hela himlen rakt upp.

## [1.0.0] – 2026-11-13

- **Nytt**: Astronomy är klart för användning – installera från rolfit.se/program/astronomy och få nya versioner automatiskt.
- **Nytt**: programmet uppdaterar sig självt: när en ny version finns visas en rad överst i fönstret, och *Installera nu* laddar ner och installerar den. Under *Om Astronomy* kan du söka efter uppdateringar själv eller stänga av den automatiska sökningen.
- **Nytt**: installationsprogram på svenska. Inga administratörsrättigheter behövs, och .NET följer med.
- **Nytt**: allt i ett program: himlen nu med kikar- och teleskopvy, händelser, ISS och satelliter, solsystemet i 3D, stjärnors liv, exoplaneter, kosmologi, fysiklabb, quiz och stjärnkarta att skriva ut.

## [0.13.1] – 2026-11-13

- **Förbättrat**: i *Stjärnors liv* visas stjärnan du klickar på i HR-diagrammet nu överst i högerspalten, och spalten rullar upp dit – du behöver inte leta längst ned.

## [0.13.0] – 2026-11-13

- **Nytt**: *Stjärnkarta att skriva ut* – en karta över hela himlen för din stad och kvällen du väljer, att ta med ut. Skriv ut den eller spara som PDF (välj ”Microsoft Print to PDF”), eller spara som bild.
- **Nytt**: kartan visar stjärnor, stjärnbilder med namn, ekliptikan, planeterna och månen med belysningsgrad, de ljusaste Messierobjekten, väderstreck och en teckenförklaring.
- **Nytt**: programmet föreslår själv klockslaget då det blivit mörkt nog, och säger till under ljusa sommarnätter. Välj vit karta (sparar bläck) eller mörk, och hur svaga stjärnor som ska med beroende på hur mörkt du har.

## [0.12.0] – 2026-11-13

- **Nytt**: *kikar- och teleskopvy* på himlen. Välj kikare (8×42 eller 10×50) eller teleskop (114 eller 200 mm) så visas himlen genom okularet: rätt synfält, svagare stjärnor och nebulosor och galaxer som gråa dimfläckar, så som de faktiskt ser ut för ögat.
- **Nytt**: en panel för instrumentet med förstoring, synfält, ljusinsamling, svagaste stjärnor och upplösning – och fördjupning om varför öppningen är viktigast.
- **Förbättrat**: stjärnkatalogen har utökats från 5 000 till drygt 41 000 stjärnor (ned till magnitud 8), så att kikare och teleskop har något att visa.

## [0.11.0] – 2026-11-13

- **Nytt**: *Quiz* – tio frågor åt gången i sex ämnen (stjärnhimlen, solsystemet, stjärnors liv, exoplaneter, fysiken och kosmologi) eller blandat. Efter varje svar visas en förklaring. Svarsalternativen blandas varje gång, och ditt bästa resultat sparas.
- **Förbättrat**: sidomenyn är uppdelad i *Utforska* och *Lär dig*, och kan rullas om fönstret är lågt.

## [0.10.0] – 2026-11-13

- **Nytt**: *Kosmologi* med fyra delar och fördjupning.
- **Nytt**: *Universums skala* – dra i reglaget eller tryck *Res ut* och följ med från jorden, förbi solsystemet, Voyager 1, närmaste stjärnorna och Vintergatan ut till hela det observerbara universum, med hur länge ljuset tar.
- **Nytt**: *Big Bang och tidslinjen* – universums historia på en logaritmisk tidsaxel, från Plancktiden och inflationen via de första atomkärnorna och bakgrundsstrålningen till de första stjärnorna och i dag. Klicka på ett skede för temperatur och fysik.
- **Nytt**: *Det expanderande universum* – Hubbles lag med verkliga galaxhopar, ett reglage för Hubblekonstanten som visar universums ålder, och ett expanderande rutnät där alla galaxer flyr från varandra.
- **Nytt**: *Mörk materia och mörk energi* – en snurrande galax och dess rotationskurva med och utan mörk materia, och universums innehåll enligt Planck-satelliten.

## [0.9.0] – 2026-11-13

- **Nytt**: *ISS och satelliter* – en världskarta med dag och natt som visar var rymdstationerna ISS och Tiangong är just nu, deras markspår och området där de syns över horisonten.
- **Nytt**: kommande överflygningar över din stad de närmaste tio dygnen, med tider, riktning, största höjd, ljusstyrka och om de syns med blotta ögat. Klicka för att se överflygningen på himlen.
- **Nytt**: satelliter på himlen – ISS, Tiangong och de ljusaste satelliterna, med ISS väg över himlen. Lagret *Satelliter* kan slås av och på, och du kan söka på *ISS*.
- **Nytt**: fördjupning om varför satelliter inte faller ned, varför de bara syns i skymningen och hur luftmotståndet påverkar banan.
- Banelementen hämtas från CelesTrak (kräver internet) och sparas, så att programmet fungerar en tid utan anslutning. Lägena räknas med SGP4, samma modell som NORAD använder.

## [0.8.0] – 2026-11-13

- **Nytt**: *Händelser* – kommande astronomiska händelser för din stad, för de kommande 12 månaderna eller ett valt år: månfaser och supermånar, sol- och månförmörkelser, dagjämningar och solstånd, när jorden är närmast solen, planeternas oppositioner och största elongationer, planeter som möts, månen nära planeter och ljusa stjärnor, och meteorskurarnas maximum.
- **Nytt**: för solförmörkelser räknas ut om och hur mycket som syns från din stad (andel av solen som täcks och klockslag). För meteorskurar visas radiantens höjd, månskenet och hur många meteorer du kan räkna med.
- **Nytt**: *Visa på himlen* hoppar till himlen vid rätt tidpunkt och markerar objektet. Varje typ av händelse har en fördjupning.
- **Förbättrat**: månens läge räknas nu med de största termerna i månteorin ELP-2000 (Meeus kap. 47) – ≈ 50 gånger noggrannare än tidigare.

## [0.7.0] – 2026-11-13

- **Nytt**: Messierkatalogens 109 nebulosor, stjärnhopar och galaxer på himlen, med symboler som i en stjärnatlas: ellips för galax, ring med kors för klotformig hop, streckad ring för öppen hop och ruta för nebulosa. Stora objekt som Andromedagalaxen och Plejaderna ritas i rätt storlek.
- **Nytt**: klicka på ett objekt för typ, ljusstyrka, skenbar och verklig storlek, avstånd och när det går upp och ned – och fördjupning om hur galaxer, stjärnhopar och nebulosor fungerar.
- **Nytt**: sök på t.ex. *M42*, *M31* eller *Orionnebulosan*. Lagret *Messierobjekt* kan slås av och på.

## [0.6.0] – 2026-11-13

- **Nytt**: *Fysiklabb* med fyra interaktiva labb och fördjupning med formler i varje.
- **Nytt**: *Gravitation och Keplers lagar* – en kropp kretsar fritt runt en stjärna enligt Newtons gravitationslag. Dra med musen för att skjuta iväg den, eller välj cirkel, ellips, komet, flykthastighet eller hyperbel. Färgade ytor visar Keplers andra lag, och panelen visar fart, flykthastighet, excentricitet och kontroll av Keplers tredje lag.
- **Nytt**: *Svartkroppsstrålning* – Plancks kurva för valfri temperatur från 300 till 50 000 K, med Wiens topp, synligt ljus markerat, färgen och utstrålningen jämförd med solen.
- **Nytt**: *Spektrum och rödförskjutning* – spektrallinjer för väte, helium, natrium, kalcium, syre och järn i absorption eller emission, förskjutna med valfri rödförskjutning. Hastighet och avstånd enligt Hubbles lag, och väteatomens energinivåer med Balmerövergångarna.
- **Nytt**: *Din vikt i rymden* – skriv in din massa och se tyngden, hopphöjden och flykthastigheten på planeterna, månen, solen, en vit dvärg och en neutronstjärna.

## [0.5.0] – 2026-11-13

- **Nytt**: *Exoplaneter* – drygt 5 000 bekräftade planeter runt andra stjärnor. Sök, filtrera (t.ex. planeter i beboelig zon, jordlika eller närmast oss) och sortera.
- **Nytt**: planetsystemet visas ovanifrån med planeterna i rörelse på sina banor, den beboeliga zonen i grönt och jordens, Merkurius och Jupiters banor som jämförelse.
- **Nytt**: för varje planet räknas jämviktstemperatur, beboelig zon, täthet (vad den är gjord av), Keplers lag och upptäcktsmetodens signal ut under Fördjupning.
- **Nytt**: *Alla upptäckter* – varje känd planet i ett diagram (avstånd mot massa eller radie), färgad efter upptäcktsmetod, med solsystemets planeter som jämförelse.
- **Nytt**: labb för *transitmetoden* – planeten passerar framför stjärnan och ljuskurvan ritas, med randförmörkning. Ändra planetens storlek, stjärntyp och hur banan lutar.
- **Nytt**: labb för *radialhastighet* – stjärnan gungar runt tyngdpunkten och spektrallinjerna förskjuts mot blått och rött. Se hur stor signal Jupiter, jorden eller 51 Pegasi b ger.

## [0.4.0] – 2026-11-12

- **Nytt**: zooma i HR-diagrammet – rulla med musen för att zooma kring muspekaren och dra för att flytta. Dubbelklicka eller tryck *Hela diagrammet* för att visa allt. Axlarna får tätare skala när du zoomar in.
- **Nytt**: när du har zoomat in visas stjärnornas namn direkt i diagrammet, och namn, temperatur och utstrålning visas när du håller muspekaren över en stjärna.
- **Nytt**: sök efter en stjärna (t.ex. Betelgeuse, Vega eller Sirius) – diagrammet zoomar in och markerar den.
- **Nytt**: *Följ stjärnan genom livet* – välj en stjärna i diagrammet så startar simulatorn med en uppskattad massa i det skede stjärnan är i nu, och du kan spela upp resten av dess liv.

## [0.3.0] – 2026-11-12

- **Nytt**: *Stjärnors liv* – ett Hertzsprung–Russell-diagram med drygt 4 000 av katalogens stjärnor, områden för huvudserien, jättar och vita dvärgar och linjer som visar stjärnornas radie. Klicka på en stjärna för att se vad den är.
- **Nytt**: simulator där du väljer stjärnans massa (0,1–60 solmassor) och spelar upp hela livet: gasmoln, protostjärna, huvudserien, röd jätte, heliumflash, planetarisk nebulosa och vit dvärg – eller superjätte, supernova, neutronstjärna och svart hål. Vägen ritas i diagrammet.
- **Nytt**: en bild av stjärnan i varje skede med storleken jämförd med solen, och för varje skede vad som händer i kärnan och fysiken bakom (fusion, E = mc², Stefan–Boltzmann, Chandrasekhar-gränsen, Schwarzschild-radien m.m.).
- **Nytt**: räknare för Jeansmassan – ställ in temperatur, täthet och massa och se om ett gasmoln kollapsar och bildar stjärnor, och hur lång tid det tar.

## [0.2.0] – 2026-11-12

- **Nytt**: *Solsystemet 3D* – solen och alla planeter på sina verkliga platser i banorna, med fri kamera: dra för att vrida, högerklicka och dra för att flytta, rulla för att zooma. Klicka på en planet så flyger kameran dit och följer den.
- **Nytt**: växla mellan läsbar och *verklig skala* – med mjuk övergång – och se hur små planeterna är jämfört med avstånden.
- **Nytt**: spela upp tiden från ett dygn till tio år per sekund (även baklänges). *Siktlinje från jorden* visar varför planeter ibland ser ut att gå baklänges.
- **Nytt**: Saturnus ringar i rätt lutning, månen runt jorden, asteroidbältet (illustration) och stjärnhimlen i bakgrunden. Planeterna belyses från solen och visar fas.
- **Nytt**: informationspanel med avstånd, fart i banan just nu och fördjupning: vis-viva-ekvationen, Keplers andra och tredje lag och solsystemet i skalmodell.

## [0.1.0] – 2026-11-12

Första versionen (testversion, inte publicerad).

- **Nytt**: *Himlen nu* – stjärnhimlen för vald svensk ort, just nu eller vid valfri tid. Drygt 5 000 stjärnor ned till magnitud 6, alla 88 stjärnbilder med linjer och svenska namn, Solen, Månen med rätt fas och alla planeter.
- **Nytt**: dra för att titta runt, rulla för att zooma, klicka för att välja och dubbelklicka för att centrera. Snabbknappar för väderstrecken, zenit och hela himlen.
- **Nytt**: tidsreglage – stega ±10 min, ±1 h och ±1 dygn, spela upp med valbar hastighet (även baklänges) eller skriv in ett datum. *Nu* tar dig tillbaka.
- **Nytt**: informationspanel för stjärnor, planeter, Solen, Månen och stjärnbilder: läge, upp- och nedgång, avstånd och fakta – och en *Fördjupning* med fysiken bakom (magnitudskalan, avståndsmodulen, Wiens lag, Stefan–Boltzmann, Keplers lagar, retrograd rörelse, månfaser m.m.) uträknad för just det objektet.
- **Nytt**: lager som kan slås av och på: stjärnbilder, namn, ekliptikan, höjd/azimut-nät, ekvatoriellt nät, genomskinlig mark, verkligt dagsljus och rött nattläge.
- **Nytt**: sök efter stjärnor, planeter och stjärnbilder (t.ex. Vega, Mars, Orion).
