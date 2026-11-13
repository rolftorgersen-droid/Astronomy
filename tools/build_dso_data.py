"""
Bygger Messierkatalogen ur HYG-projektets dso.csv (körs för hand).

  python tools/build_dso_data.py <HYG-Database/misc/dso.csv> [utfil]

Källa: HYG-databasens djuprymdskatalog, David Nash / astronexus (CC BY-SA 2.5) – https://github.com/astronexus/HYG-Database
"""
import csv, sys
src = sys.argv[1]
out = sys.argv[2] if len(sys.argv) > 2 else "src/Astronomy/Data/messier.tsv"
rows = []
for r in csv.DictReader(open(src, encoding="utf-8")):
    if r["cat1"] == "M": m, ngc = r["id1"], (r["id2"] if r["cat2"] in ("NGC", "IC") else "")
    elif r["cat2"] == "M": m, ngc = r["id2"], (r["id1"] if r["cat1"] in ("NGC", "IC") else "")
    else: continue
    cat = r["cat2"] if r["cat1"] == "M" else r["cat1"]
    rows.append((int(m), [m, (cat + " " + ngc) if ngc else "", f'{float(r["ra"]) * 15:.4f}', f'{float(r["dec"]):.4f}',
                          r["type"], r["const"], r["mag"], r["r1"], r["r2"], r["angle"]]))
rows.sort()
with open(out, "w", encoding="utf-8", newline="\n") as f:
    f.write("# m\tother\tra_deg\tdec_deg\ttype\tcon\tmag\tsize_arcmin\tsize2_arcmin\tangle\n")
    f.write("# Källa: HYG-databasens djuprymdskatalog (CC BY-SA 2.5), https://github.com/astronexus/HYG-Database\n")
    for _, fl in rows:
        f.write("\t".join(fl) + "\n")
print(len(rows), "Messierobjekt")
