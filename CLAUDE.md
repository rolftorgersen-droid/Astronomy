# Astronomy – instruktioner för Claude

Astronomy är ett WPF-program (.NET 10, Windows 10/11) av Rolf Torgersen: stjärnhimlen just nu, solsystemet och astrofysik
som läromedel. Fokus på riktig fysik – aldrig astrologi. All text i programmet, i commits och i dokumentation skrivs på **svenska**.

## Arbetssätt

- Programmet följer samma upplägg som NetTester: mörkt tema (`Themes/Theme.xaml`), sidomeny, version i `Directory.Build.props`,
  `CHANGELOG.md`, svenskt gränssnitt och bygge med GitHub Actions vid push.
- Pusha ändringar direkt till `main`. Rolf hämtar dem i Visual Studio och testar.
- **Publicering sker automatiskt** (sedan 1.0.0): varje push till `main` med ny version bygger installationsfilen, skapar release
  `vX.Y.Z` på GitHub och laddar upp den till `rolfit.se/program/astronomy/` (FTP-hemligheterna `ROLFIT_FTP_HOST`, `ROLFIT_FTP_USER`,
  `ROLFIT_FTP_PASSWORD`). Kortet på `rolfit.se/program/` läggs in/uppdateras från `web/card.json`. Kontrollera efteråt att
  `https://rolfit.se/program/astronomy/version.json` visar den nya versionen.
- Höj versionen vid varje ändring (rättning → PATCH, ny funktion → MINOR) och skriv ett avsnitt överst i `CHANGELOG.md`.
- Säg ärligt att programmet inte har körts – det finns ingen Windows-dator i molnmiljön, så kontrollen är att bygget blir grönt.

## Kodstruktur

- `Astro/` – beräkningar: tid och koordinater (`SkyFrame`), planetbanor (`Orbits`), Sol/Måne/planeter (`SolarSystem`),
  stjärnkatalog, stjärnbilder, upp/nedgång, fysiktexter (`ObjectInfo`).
- `Controls/SkyCanvas.cs` – ritar himlen (stereografisk projektion) och sköter musen.
- `Controls/OrbitCanvas.cs` – Solsystemet i 3D med egen perspektivprojektion och fri kamera.
- `Controls/HrCanvas.cs`, `StarVisual.cs` och `Astro/StellarEvolution.cs` – Stjärnors liv (HR-diagram och förenklad utvecklingsmodell).
- `Astro/Exoplanets.cs` + `Controls/ExoSystemCanvas.cs`, `ExoScatter.cs`, `TransitCanvas.cs`, `RvCanvas.cs` – Exoplaneter.
- `Controls/GravityCanvas.cs`, `BlackbodyCanvas.cs`, `SpectrumCanvas.cs` + `Views/LabView` – Fysiklabb.
- `Astro/AstroEvents.cs` + `Views/EventsView` – Händelser (månfaser, förmörkelser, oppositioner, konjunktioner, meteorskurar). `Astro/DeepSky.cs` – Messierobjekt.
- `Astro/Sgp4.cs`, `Services/SatelliteService.cs`, `Controls/WorldMapCanvas.cs` + `Views/SatellitesView` – ISS och satelliter (TLE från CelesTrak, cache i %LocalAppData%).
- `Controls/CosmosCanvases.cs` + `Views/CosmosView` – Kosmologi (skala, tidslinje, expansion, rotationskurva).
- `Astro/QuizBank.cs` + `Views/QuizView` – Quiz (rätt svar står först i banken, alternativen blandas vid visning).
- `Controls/StarChart.cs` (`ChartRenderer`, A4) + `Views/StarChartView` – Stjärnkarta att skriva ut (PrintDialog → PDF, PNG).
- `Views/SkyScreenWindow.cs` (`SkyScreens`), `SkyScreensDialog` + `Services/DesktopScreens.cs` – helskärm och levande skrivbordsbakgrund (WorkerW bakom ikonerna, även Windows 11 24H2).
- `Astro/Tours.cs` + `Views/ToursView.cs` – guidade turer; stegen spelas upp i `SkyView` (TourPanel).
- `Astro/TonightPlanner.cs`, `Services/WeatherService.cs` (SMHI snow1g, reserv MET Norway) + `Views/TonightView` – I kväll: mörker, måne, moln och vad som syns.
- `Astro/SmallBody.cs`, `Services/SmallBodyService.cs` + `Views/SmallBodiesView` – kometer (MPC CometEls.txt) och dvärgplaneter/asteroider (JPL SBDB), Kepler för ellips/parabel/hyperbel; ritas i SkyCanvas och FlyCanvas.
- `Astro/Moons.cs` – planeternas månar: antal kända (uppdatera vid nya upptäckter) och fakta om de största; ritas i FlyCanvas.
- `Controls/MilkyWay.cs` – Vintergatan (`Assets/Sky/milkyway.jpg`, ESO/S. Brunier CC BY 4.0) per bildpunkt via galaktiska koordinater; i SkyCanvas och FlyCanvas.
- `Infrastructure/Screenshots.cs` + `.github/workflows/screenshots.yml` – `Astronomy.exe --skarmbilder <mapp>` tar bilder av sidorna; arbetsflödet lägger dem på grenen `skarmbilder` för granskning.
- `Controls/SphereTextures.cs` – riktiga ytkartor (`Assets/Planets`, Solar System Scope CC BY 4.0) lagda på klot per bildpunkt; stjärnytor från solkartan.
- `Controls/PlanetRenderer.cs` – planeternas och månens ytor, poler, fas, atmosfär och ringar (används av FlyCanvas och OrbitCanvas).
- `Controls/DsoModel.cs` – Messierobjekt i 3D av partiklar (spiral/elliptisk galax, klotformig/öppen hop, nebulosa, planetarisk, supernovarest) med eget additivt ritverk; används i FlyCanvas.
- `Astro/Journey.cs` + `Controls/FlyCanvas.cs` + `Views/FlyWindow.cs` – Flyg dit (3D-resa genom stjärnornas verkliga lägen, restider på riktigt, tidsdilatation).
- `Services/Updater.cs` – uppdateringar (version.json på rolfit.se, reserv GitHub-release); samma lösning som i Rolfs andra program.
- `installer/Astronomy.iss` (Inno Setup), `web/` (nedladdningssida, version.json, programkort) och `.github/workflows/build.yml`.
- `Views/` – sidorna. `InfoRenderer` ritar informationspanelerna.
- `Data/` – stjärnor (HYG 4.1), stjärnbildslinjer (Stellarium) och exoplaneter (Open Exoplanet Catalogue), byggs med skripten i `tools/`.
