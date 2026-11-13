# Astronomy – instruktioner för Claude

Astronomy är ett WPF-program (.NET 10, Windows 10/11) av Rolf Torgersen: stjärnhimlen just nu, solsystemet och astrofysik
som läromedel. Fokus på riktig fysik – aldrig astrologi. All text i programmet, i commits och i dokumentation skrivs på **svenska**.

## Arbetssätt

- Programmet följer samma upplägg som NetTester: mörkt tema (`Themes/Theme.xaml`), sidomeny, version i `Directory.Build.props`,
  `CHANGELOG.md`, svenskt gränssnitt och bygge med GitHub Actions vid push.
- Pusha ändringar direkt till `main`. Rolf hämtar dem i Visual Studio och testar.
- **Ingen publicering till rolfit.se ännu.** Rolf testar först; publicering (installationsprogram, uppdateringar, rolfit.se) läggs
  till först när han säger till.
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
- `Views/` – sidorna. `InfoRenderer` ritar informationspanelerna.
- `Data/` – stjärnor (HYG 4.1), stjärnbildslinjer (Stellarium) och exoplaneter (Open Exoplanet Catalogue), byggs med skripten i `tools/`.
