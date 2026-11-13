"""
Bygger programmets exoplanetdata ur Open Exoplanet Catalogue (körs för hand).

  python tools/build_exoplanet_data.py <open_exoplanet_catalogue/systems> [utfil]

Källa: Open Exoplanet Catalogue, Hanno Rein m.fl. (MIT-licens) – https://github.com/OpenExoplanetCatalogue/open_exoplanet_catalogue
Bara bekräftade planeter ("Confirmed planets") tas med.
"""
import glob, os, sys
import xml.etree.ElementTree as ET

src = sys.argv[1]
out = sys.argv[2] if len(sys.argv) > 2 else "src/Astronomy/Data/exoplanets.tsv"

def num(el, tag):
    if el is None: return ""
    x = el.find(tag)
    if x is None or x.text is None: return ""
    t = x.text.strip()
    try:
        float(t); return t
    except ValueError:
        return ""

def txt(el, tag):
    x = el.find(tag) if el is not None else None
    return (x.text or "").strip() if x is not None and x.text else ""

def hms(s, hours):
    p = s.split()
    if len(p) < 2: return ""
    try:
        sign = -1 if p[0].startswith("-") else 1
        v = abs(float(p[0])) + float(p[1]) / 60 + (float(p[2]) / 3600 if len(p) > 2 else 0)
        v *= sign
        return f"{v * (15 if hours else 1):.5f}"
    except ValueError:
        return ""

rows = []
for path in sorted(glob.glob(os.path.join(src, "*.xml"))):
    try:
        sysel = ET.parse(path).getroot()
    except ET.ParseError:
        continue
    sname = txt(sysel, "name")
    ra = hms(txt(sysel, "rightascension"), True)
    dec = hms(txt(sysel, "declination"), False)
    dist = num(sysel, "distance")
    # Hitta varje planet och närmaste stjärna ovanför den
    parent = {c: p for p in sysel.iter() for c in p}
    for pl in sysel.iter("planet"):
        lists = [l.text or "" for l in pl.findall("list")]
        if not any("Confirmed planets" in l for l in lists):
            continue
        star = parent.get(pl)
        while star is not None and star.tag != "star":
            star = parent.get(star)
        if star is None:
            star_el = next(sysel.iter("star"), None)  # cirkumbinär: ta första stjärnan
        else:
            star_el = star
        name = txt(pl, "name")
        if not name: continue
        fields = [
            name, txt(star_el, "name") if star_el is not None else sname, ra, dec, dist,
            num(star_el, "mass"), num(star_el, "radius"), num(star_el, "temperature"), num(star_el, "metallicity"),
            num(star_el, "spectraltype") if False else (txt(star_el, "spectraltype") if star_el is not None else ""),
            num(pl, "mass"), num(pl, "radius"), num(pl, "period"), num(pl, "semimajoraxis"), num(pl, "eccentricity"),
            num(pl, "inclination"), num(pl, "temperature"), txt(pl, "discoverymethod"), txt(pl, "discoveryyear"),
            "1" if star is None and sum(1 for _ in sysel.iter("star")) > 1 else "0",
        ]
        if any("\t" in f for f in fields): continue
        rows.append(fields)

rows.sort(key=lambda r: (float(r[4]) if r[4] else 1e9, r[0]))
with open(out, "w", encoding="utf-8", newline="\n") as f:
    f.write("# planet\tstar\tra_deg\tdec_deg\tdist_pc\tstar_mass\tstar_radius\tstar_teff\tstar_feh\tstar_spect\tmass_mj\tradius_rj\tperiod_d\ta_au\tecc\tincl\tteq_k\tmethod\tyear\tcircumbinary\n")
    f.write("# Källa: Open Exoplanet Catalogue (MIT), https://github.com/OpenExoplanetCatalogue/open_exoplanet_catalogue\n")
    for r in rows:
        f.write("\t".join(r) + "\n")
print(len(rows), "planeter")
