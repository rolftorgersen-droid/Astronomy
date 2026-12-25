# Licenser för bilder och data

Programkoden i Astronomy har MIT-licens, se [LICENSE](LICENSE). **Den licensen gäller bara koden.**
Bilderna och datafilerna här under kommer från andra och har egna licenser, som fortsätter att gälla när du sprider dem vidare.

## Data

| Fil | Källa | Licens |
|---|---|---|
| `src/Astronomy/Data/stars.tsv` | [HYG-databasen 4.1](https://github.com/astronexus/HYG-Database), David Nash. Urval och omräkning med `tools/build_star_data.py` | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) |
| `src/Astronomy/Data/messier.tsv` | [HYG-databasens djuprymdskatalog](https://github.com/astronexus/HYG-Database), David Nash. Urval av Messierobjekten | [CC BY-SA 2.5](https://creativecommons.org/licenses/by-sa/2.5/) |
| `src/Astronomy/Data/constellations.txt` | [Stellarium](https://github.com/Stellarium/stellarium), modern sky culture. Omgjort till eget format | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) |
| `src/Astronomy/Data/exoplanets.tsv` | [Open Exoplanet Catalogue](https://github.com/OpenExoplanetCatalogue/open_exoplanet_catalogue), Hanno Rein m.fl. Omgjort till tabell med `tools/build_exoplanet_data.py` | MIT (texten står längst ned) |
| `src/Astronomy/Data/land.txt` | [Natural Earth](https://www.naturalearthdata.com/) 1:110m | Public domain |

Filerna med CC BY-SA är bearbetade och sprids vidare under samma licens som originalen.

Satelliternas banor (CelesTrak), kometer och asteroider (Minor Planet Center och JPL) och molnprognosen (SMHI och MET Norway) hämtas
när programmet körs och finns inte i det här repot.

## Bilder

| Mapp | Källa | Licens |
|---|---|---|
| `src/Astronomy/Assets/Planets/` | [Solar System Scope](https://www.solarsystemscope.com/textures/), byggda på NASA:s bilder | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| `src/Astronomy/Assets/Sky/` | [The Milky Way panorama](https://www.eso.org/public/images/eso0932a/), ESO/S. Brunier | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| `src/Astronomy/Assets/Dso/` | [ESA/Hubble](https://esahubble.org), [ESO](https://www.eso.org) och [NOIRLab](https://noirlab.edu). Fotograf och länk för varje bild står i `credits.tsv`. Beskurna, vridna med norr upp och med mjuk kant | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| `src/Astronomy/Assets/PlanetPhotos/` | [NASA](https://images.nasa.gov). Rymdsond och länk för varje bild står i `credits.tsv` | Fria att använda enligt NASA:s riktlinjer |
| `docs/` | Skärmbilder ur programmet, som visar bilderna ovan | Samma som bilderna de visar |

ESA, ESO, NOIRLab och NASA står inte bakom Astronomy och har inte godkänt programmet.

## Open Exoplanet Catalogue – licenstext

```
Copyright (C) 2012 Hanno Rein

Permission is hereby granted, free of charge, to any person obtaining a copy of this database and associated scripts (the "Database"), to deal in the Database without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Database, and to permit persons to whom the Database is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Database.
A reference to the Database shall be included in all scientific publications that make use of the Database.

THE DATABASE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE DATABASE OR THE USE OR OTHER DEALINGS IN THE DATABASE.
```
