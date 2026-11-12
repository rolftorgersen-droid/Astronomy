"""
Bygger programmets stjärndata från öppna källor (körs för hand, resultatet ligger i src/Astronomy/Data).

  python tools/build_star_data.py <hygdata_v41.csv> <stellarium/skycultures/modern/index.json>

Källor (båda CC BY-SA 4.0):
  * HYG-databasen 4.1, David Nash / astronexus – https://github.com/astronexus/HYG-Database
  * Stjärnbildslinjer, Stellarium "modern sky culture" – https://github.com/Stellarium/stellarium
"""
import csv, json, sys

MAG_LIMIT = 6.0
hyg_path, sc_path = sys.argv[1], sys.argv[2]
out_dir = sys.argv[3] if len(sys.argv) > 3 else "src/Astronomy/Data"

sc = json.load(open(sc_path, encoding="utf-8"))
lines_out = []
needed = set()
for c in sc["constellations"]:
    abbr = c["id"].split()[-1]
    polys = []
    for poly in c["lines"]:
        hips = [int(h) for h in poly if isinstance(h, (int, float))]
        if len(hips) >= 2:
            polys.append(hips)
            needed.update(hips)
    lines_out.append((abbr, polys))

def num(s, default=""):
    s = (s or "").strip()
    return s if s else default

rows = []
found = set()
with open(hyg_path, encoding="utf-8") as f:
    for r in csv.DictReader(f):
        if r["proper"] == "Sol":
            continue
        hip = int(r["hip"]) if r["hip"].strip() else 0
        mag = float(r["mag"])
        if mag > MAG_LIMIT and hip not in needed:
            continue
        if hip and hip in found:
            continue
        if hip:
            found.add(hip)
        dist = float(r["dist"]) if r["dist"] else 0.0
        if dist >= 100000:
            dist = 0.0  # okänt avstånd
        fields = [
            str(hip),
            f'{float(r["ra"]):.6f}',
            f'{float(r["dec"]):.5f}',
            f"{mag:.2f}",
            num(r["ci"]),
            f"{dist:.3f}" if dist else "",
            r["spect"].strip(),
            r["proper"].strip(),
            r["bayer"].strip(),
            r["flam"].strip(),
            r["con"].strip(),
            f'{float(r["lum"]):.4g}' if r["lum"] else "",
            f'{float(r["absmag"]):.2f}' if r["absmag"] else "",
        ]
        if any("\t" in x for x in fields):
            raise SystemExit("tab i data")
        rows.append((mag, fields))

rows.sort(key=lambda x: x[0])
with open(f"{out_dir}/stars.tsv", "w", encoding="utf-8", newline="\n") as f:
    f.write("# hip\tra_h\tdec_deg\tmag\tbv\tdist_pc\tspect\tproper\tbayer\tflam\tcon\tlum\tabsmag\n")
    f.write("# Källa: HYG-databasen 4.1 (CC BY-SA 4.0), https://github.com/astronexus/HYG-Database\n")
    for _, fl in rows:
        f.write("\t".join(fl) + "\n")

missing = needed - found
with open(f"{out_dir}/constellations.txt", "w", encoding="utf-8", newline="\n") as f:
    f.write("# Förkortning, sedan linjer som HIP-nummer (| skiljer linjerna åt)\n")
    f.write("# Källa: Stellarium, modern sky culture (CC BY-SA 4.0), https://github.com/Stellarium/stellarium\n")
    for abbr, polys in lines_out:
        f.write(abbr + "\t" + "|".join(" ".join(str(h) for h in p) for p in polys) + "\n")

print(f"{len(rows)} stjärnor, {len(lines_out)} stjärnbilder, saknas: {sorted(missing)[:20]} ({len(missing)})")
