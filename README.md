<p align="center"><img src="src/Astronomy/Assets/Logo.png" alt="Astronomy" height="110"></p>

<p align="center"><b>Version 1.21.1</b> · Windows 10/11 · WPF på .NET 10</p>

Astronomy visar stjärnhimlen just nu – eller vid vilken tid som helst – och är tänkt som ett läromedel i astronomi och astrofysik.
Fokus ligger på riktig fysik: varje objekt har en *Fördjupning* där formlerna räknas ut för just det objektet.

**Ladda ner:** [rolfit.se/program/astronomy](https://rolfit.se/program/astronomy/) – installationsprogram för Windows 10/11, inga administratörsrättigheter behövs.
Programmet uppdaterar sig självt när en ny version finns.

| Saturnus | Andromedagalaxen | Orionnebulosan |
|---|---|---|
| ![Saturnus i Flyg dit](docs/saturnus.jpg) | ![Andromedagalaxen i Flyg dit](docs/andromeda.jpg) | ![Orionnebulosan i Flyg dit](docs/orionnebulosan.jpg) |

*Bilder ur programmets Flyg dit. Fotografer och licenser står i [DATA-LICENSER.md](DATA-LICENSER.md).*

## Himlen nu

- Stjärnhimlen för en svensk ort med drygt 41 000 stjärnor (ned till magnitud 8), de 88 stjärnbilderna, Solen, Månen (med fas) och planeterna
- Dra, zooma, klicka och sök – tidsreglage, uppspelning och valfritt datum
- Informationspanel med läge, upp- och nedgång, avstånd och fakta, plus fördjupning med fysiken bakom
- Ekliptikan, koordinatnät, genomskinlig mark, verkligt dagsljus och rött nattläge
- Kikar- och teleskopvy: se himlen genom kikare eller teleskop, med rätt synfält och svagare stjärnor
- Stjärnkarta att skriva ut: hela kvällshimlen för din stad som PDF eller bild att ta med ut
- Helskärm och levande skrivbordsbakgrund: himlen bakom ikonerna, på en eller flera skärmar
- Flyg dit: res till stjärnor, nebulosor, galaxer och planeter – och se hur lång tid det skulle ta på riktigt
- Kometer och dvärgplaneter: banor från JPL och Minor Planet Center, på himlen och i Flyg dit
- I kväll: mörker, måne, molnprognos från SMHI och vad som syns – med bästa tid och riktning
- Guidade turer: programmet visar himlen och berättar – en stjärnas liv, Vintergatan, årstiderna och avstånden i universum
- Messierkatalogens nebulosor, stjärnhopar och galaxer med atlas-symboler, avstånd, verklig storlek och fysik

## Händelser

- Månfaser, supermånar, sol- och månförmörkelser (med hur mycket som syns från din stad), dagjämningar och solstånd, perihelium
- Planeternas oppositioner och största elongationer, konjunktioner, månen nära planeter och ljusa stjärnor
- Meteorskurarnas maximum med radiantens höjd och månskenet
- *Visa på himlen* hoppar till rätt tid och objekt

## ISS och satelliter

- Banelement (TLE) hämtas från CelesTrak och räknas med SGP4 – samma modell som NORAD
- ISS, Tiangong och de ljusaste satelliterna på himlen, med ISS väg över himlen
- Världskarta med dag och natt, markspår och synlighetsområde
- Kommande överflygningar över din stad, med vilka som syns med blotta ögat

## Solsystemet 3D

- Planeternas verkliga lägen i sina banor, med fri kamera (vrid, flytta, zooma) och mjuk flygning till varje planet
- Läsbar och verklig skala, Saturnus ringar, asteroidbältet och stjärnhimlen i bakgrunden
- Tiden kan spelas upp från ett dygn till tio år per sekund – och siktlinjen från jorden visar retrograd rörelse
- Fart i banan (vis-viva), Keplers lagar och skalmodeller under Fördjupning

## Stjärnors liv

- Hertzsprung–Russell-diagram med katalogens stjärnor, linjer för samma radie och klickbara stjärnor – zooma, flytta och sök
- Följ en verklig stjärna (t.ex. Betelgeuse) genom resten av livet i simulatorn
- Simulator: välj massa och följ stjärnan från gasmoln och protostjärna via huvudserien till vit dvärg, neutronstjärna eller svart hål
- Bild av stjärnan i varje skede (storlek jämfört med solen) och fysiken bakom varje steg
- Räknare för Jeansmassan – när ett gasmoln kollapsar och bildar stjärnor

## Exoplaneter

- Katalog med drygt 5 000 bekräftade planeter: sök, filtrera (t.ex. i beboelig zon) och sortera
- Planetsystemet ovanifrån med animerade banor, beboelig zon och solsystemets banor som jämförelse
- Alla upptäckter i ett diagram (avstånd mot massa eller radie) – urvalseffekter och solsystemet som jämförelse
- Labb för transitmetoden (ljuskurva med randförmörkning) och radialhastighetsmetoden (dopplerförskjutet spektrum)

## Kosmologi

- Universums skala: en resa i tiopotenser från jorden till det observerbara universum
- Big Bang-tidslinjen från Plancktiden till i dag, med bakgrundsstrålning och nukleosyntes
- Hubbles lag med verkliga galaxhopar, universums ålder och ett expanderande rutnät
- Mörk materia: galaxens rotationskurva med och utan mörk materia, och universums innehåll

## Quiz

- 60 frågor i sex ämnen med förklaring efter varje svar, blandade alternativ och personligt rekord

## Fysiklabb

- Gravitation och Keplers lagar: skjut iväg en kropp runt en stjärna och se ellipser, flykthastighet och lika stora ytor på lika lång tid
- Svartkroppsstrålning: Plancks kurva, Wiens lag och Stefan–Boltzmann – från människokroppen till O-stjärnor
- Spektrum och rödförskjutning: grundämnenas spektrallinjer, väteatomens energinivåer, dopplereffekten och Hubbles lag
- Din vikt i rymden: tyngd, hopphöjd och flykthastighet på planeter, solen, en vit dvärg och en neutronstjärna

## Bygga

Öppna `Astronomy.slnx` i Visual Studio 2022 (17.14 eller senare) och kör. Versionsnumret ändras bara i `Directory.Build.props`.
GitHub Actions kontrollerar varje ändring, men publicerar bara när en ny version släpps.

## Licens

Programkoden har [MIT-licens](LICENSE) – fri att använda, ändra och sprida. Licensen gäller **bara koden**.
Bilderna och datafilerna har egna licenser (bl.a. CC BY 4.0 och CC BY-SA 4.0) – se [DATA-LICENSER.md](DATA-LICENSER.md).

## Data

| Data | Källa | Licens |
|---|---|---|
| Stjärnor (`src/Astronomy/Data/stars.tsv`) | [HYG-databasen 4.1](https://github.com/astronexus/HYG-Database), David Nash | CC BY-SA 4.0 |
| Stjärnbildslinjer (`src/Astronomy/Data/constellations.txt`) | [Stellarium](https://github.com/Stellarium/stellarium), modern sky culture | CC BY-SA 4.0 |
| Exoplaneter (`src/Astronomy/Data/exoplanets.tsv`) | [Open Exoplanet Catalogue](https://github.com/OpenExoplanetCatalogue/open_exoplanet_catalogue), Hanno Rein m.fl. | MIT |
| Messierobjekt (`src/Astronomy/Data/messier.tsv`) | [HYG-databasens djuprymdskatalog](https://github.com/astronexus/HYG-Database) | CC BY-SA 2.5 |
| Världskarta (`src/Astronomy/Data/land.txt`) | [Natural Earth](https://www.naturalearthdata.com/) 1:110m | Public domain |
| Satelliter | [CelesTrak](https://celestrak.org/) (hämtas när programmet körs) | – |
| Planetbanor | E. M. Standish, JPL: *Keplerian Elements for Approximate Positions of the Major Planets* | Offentlig |

Datafilerna byggs om med `tools/build_star_data.py` och `tools/build_exoplanet_data.py`. Ikonen och loggan ritas av `tools/make_icon.py`.

Planetytor: Solar System Scope (solarsystemscope.com), CC BY 4.0, byggda på NASA:s bilder.
Vintergatan: The Milky Way panorama, ESO/S. Brunier, CC BY 4.0.
