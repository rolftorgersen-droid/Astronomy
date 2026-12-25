# Astronomy – instruktioner för Claude

Astronomy är ett WPF-program (.NET 10, Windows 10/11) av Rolf Torgersen: stjärnhimlen just nu, solsystemet och astrofysik
som läromedel. Fokus på riktig fysik – aldrig astrologi. All text i programmet, i commits och i dokumentation skrivs på **svenska**.

## Ändringar och släpp

Rolf testar själv i Visual Studio innan något släpps. Repot är publikt, så GitHub Actions är gratis: arbetsflödet **Kontroll**
kontrollerar varje push. Publiceringen körs **bara vid släpp**.

1. **Gör ändringen** på en gren (eller direkt på `main` om Rolf vill), följ befintlig stil och pusha.
   Rolf hämtar i Visual Studio, bygger och testar. Vänta tills **Kontroll** är grön innan du svarar
   att ändringen är klar – är den röd, läs loggen, rätta och pusha igen.
2. **När Rolf säger "släpp":**
   - Höj versionen i `Directory.Build.props` (`VersionPrefix`): rättningar → PATCH, nya funktioner → MINOR.
   - Skriv ett nytt avsnitt överst i `CHANGELOG.md`: `## [X.Y.Z] – ÅÅÅÅ-MM-DD` med punkter som börjar med
     `**Nytt**:`, `**Förbättrat**:` eller `**Rättat**:` (skrivet för användaren). Uppdatera versionen i `README.md` om den står där.
   - Commit till `main` med **`[släpp]`** i meddelandet (t.ex. `X.Y.Z: … [släpp]`) – vid merge av en gren:
     squash-merge med `[släpp]` i titeln. Bara då startar arbetsflödet **Bygg** och publicerar release `vX.Y.Z`
     på GitHub och filerna på `rolfit.se/program/astronomy/`. Commits utan `[släpp]` kontrolleras bara, inget publiceras.
   - Rött bygge: läs loggen, rätta och gör en ny commit med `[släpp]`. Hoppa aldrig över eller stäng av kontroller.
3. **Kontrollera** att `https://rolfit.se/program/astronomy/version.json` visar den nya versionen och svara Rolf kort:
   vad som ändrades, ny version och länken https://rolfit.se/program/astronomy/.

Säg ärligt att programmet inte har körts i molnmiljön – kontrollen där är att koden kompilerar och att installationsfilen byggs.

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
- `Controls/Display.cs` – skärmens skalning (sätts i MainWindow); bilder som räknas punkt för punkt görs i skärmens riktiga upplösning.
- `Controls/SphereTextures.cs` – riktiga ytkartor (`Assets/Planets`, Solar System Scope CC BY 4.0) lagda på klot per bildpunkt; stjärnytor från solkartan.
- `Controls/PlanetRenderer.cs` – planeternas och månens ytor, poler, fas, atmosfär och ringar (används av FlyCanvas och OrbitCanvas).
- `Controls/DsoModel.cs` – Messierobjekt i Flyg dit: varje objekt räknas fram en gång i bakgrunden som en detaljerad bild (brus, spiralarmar, stoft, skal, stjärnor) och läggs ut i rymden – spiralgalaxer som lutande skiva + rund kärna, övriga som bild vänd mot kameran, öppna hopar som stjärnor i 3D. Billigt att rita per bildruta.
- `Controls/DsoPhotos.cs` + `Assets/Dso/` – riktiga bilder av Messierobjekt (ESA/Hubble, ESO och NOIRLab, alla CC BY 4.0; fotograf och källa i `credits.tsv`), norr upp, svart himmel, mjuk kant; tas fram med `tools/dso_photos*.py` (bildflödena `…/images/d2d/` med himmelskoordinater). Visas i Flyg dit sett från jordens håll; galaxer och nebulosor går inte att vrida (bara zooma). Framräknad bild bara där foto saknas eller inte täcker objektet.
- `Controls/PlanetPhotos.cs` + `Assets/PlanetPhotos/` – riktiga foton av planeterna och månen (NASA, fria; rymdsond/fotograf och skivans storlek i `credits.tsv`, tas fram med `tools/planet_photos.py`). Tonas in över klotet sista biten i Flyg dit; planeter med foto vrids inte (bara zoom). Solen har inget foto.
- `Astro/Journey.cs` + `Controls/FlyCanvas.cs` + `Views/FlyWindow.cs` – Flyg dit (3D-resa genom stjärnornas verkliga lägen, restider på riktigt, tidsdilatation).
- `Services/Updater.cs` – uppdateringar (version.json på rolfit.se, reserv GitHub-release); samma lösning som i Rolfs andra program.
- `installer/Astronomy.iss` (Inno Setup), `web/` (nedladdningssida, version.json, programkort) och `.github/workflows/build.yml`.
- `Infrastructure/Responsive.cs` – smalare sidopaneler i små fönster (kopplas i `MainWindow.Navigate`); menyn blir ikoner under 1280 bildpunkter (`SetCompactMenu`).
- `LICENSE` (MIT) gäller bara koden. Bilder och data: `DATA-LICENSER.md` – fyll på när en ny bild eller datakälla läggs till.
- `Views/` – sidorna. `InfoRenderer` ritar informationspanelerna.
- `Data/` – stjärnor (HYG 4.1), stjärnbildslinjer (Stellarium) och exoplaneter (Open Exoplanet Catalogue), byggs med skripten i `tools/`.
