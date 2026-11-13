"""
Bygger världskartans kustlinjer ur Natural Earth (public domain), körs för hand.

  python tools/build_land_data.py <ne_110m_land.geojson> [utfil]

Källa: Natural Earth, 1:110m land – https://github.com/nvkelso/natural-earth-vector
"""
import json, sys
src = sys.argv[1]
out = sys.argv[2] if len(sys.argv) > 2 else "src/Astronomy/Data/land.txt"
g = json.load(open(src, encoding="utf-8"))
rings = []
for f in g["features"]:
    geom = f["geometry"]
    polys = geom["coordinates"] if geom["type"] == "MultiPolygon" else [geom["coordinates"]]
    for poly in polys:
        ring = poly[0]
        rings.append(" ".join(f"{lon:.1f},{lat:.1f}" for lon, lat in ring))
with open(out, "w", encoding="utf-8", newline="\n") as fo:
    fo.write("# Landkonturer (longitud,latitud). Källa: Natural Earth 1:110m (public domain)\n")
    for r in rings: fo.write(r + "\n")
print(len(rings), "polygoner")
