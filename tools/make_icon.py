"""Ritar programikonen (Assets/Astronomy.ico, AppIcon.png) och loggan (Logo.png). Kräver Pillow."""
import io, math, random, struct, sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageChops

S = 1024  # rita stort, skala ned

def lerp(a, b, t): return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(len(a)))

def icon():
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    # Bakgrund: rundad ruta med diagonal gradient
    bg = Image.new("RGBA", (S, S))
    px = bg.load()
    c1, c2 = (14, 22, 52), (40, 22, 82)
    for y in range(S):
        for x in range(S):
            t = (x + y) / (2 * S)
            px[x, y] = lerp(c1, c2, t) + (255,)
    mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(mask).rounded_rectangle([24, 24, S - 24, S - 24], radius=220, fill=255)
    img.paste(bg, (0, 0), mask)

    # Stjärnor
    rnd = random.Random(7)
    stars = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(stars)
    for _ in range(70):
        x, y = rnd.randint(90, S - 90), rnd.randint(90, S - 90)
        r = rnd.choice([3, 4, 5, 6, 8])
        d.ellipse([x - r, y - r, x + r, y + r], fill=(255, 255, 255, rnd.randint(120, 230)))
    # Två stora glittrande stjärnor
    for (x, y, r) in [(250, 250, 46), (790, 760, 34)]:
        d.polygon([(x, y - r), (x + r * 0.22, y - r * 0.22), (x + r, y), (x + r * 0.22, y + r * 0.22),
                   (x, y + r), (x - r * 0.22, y + r * 0.22), (x - r, y), (x - r * 0.22, y - r * 0.22)],
                  fill=(255, 255, 255, 240))
    glow = stars.filter(ImageFilter.GaussianBlur(6))
    img = Image.alpha_composite(img, Image.composite(glow, Image.new("RGBA", (S, S)), mask))
    img = Image.alpha_composite(img, Image.composite(stars, Image.new("RGBA", (S, S)), mask))

    cx, cy, R = S * 0.52, S * 0.52, S * 0.24
    # Ring bakom planeten
    def ring(front):
        layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        dd = ImageDraw.Draw(layer)
        rx, ry = R * 1.85, R * 0.5
        for i, (w, col) in enumerate([(34, (34, 211, 238, 255)), (14, (139, 92, 246, 255))]):
            off = i * 46
            dd.ellipse([cx - rx - off, cy - ry - off * 0.27, cx + rx + off, cy + ry + off * 0.27], outline=col, width=w)
        layer = layer.rotate(-18, center=(cx, cy), resample=Image.BICUBIC)
        # behåll övre (bakre) eller nedre (främre) halvan
        m = Image.new("L", (S, S), 0)
        md = ImageDraw.Draw(m)
        if front:
            md.polygon([(0, cy + 10 + 0.32 * (0 - cx)), (S, cy + 10 + 0.32 * (S - cx)), (S, S), (0, S)], fill=255)
        else:
            md.polygon([(0, 0), (S, 0), (S, cy + 10 + 0.32 * (S - cx)), (0, cy + 10 + 0.32 * (0 - cx))], fill=255)
        out = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        out.paste(layer, (0, 0), ImageChops.multiply(layer.split()[3], m))
        return out
    img = Image.alpha_composite(img, ring(False))

    # Planet: klot med gradient och ljus från övre vänstra hörnet
    planet = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    pp = planet.load()
    lx, ly, lz = -0.55, -0.6, 0.58
    for y in range(int(cy - R) - 1, int(cy + R) + 2):
        for x in range(int(cx - R) - 1, int(cx + R) + 2):
            dx, dy = (x - cx) / R, (y - cy) / R
            rr = dx * dx + dy * dy
            if rr > 1: continue
            dz = math.sqrt(1 - rr)
            shade = max(0.0, dx * lx + dy * ly + dz * lz)
            t = (dx + dy + 2) / 4
            base = lerp((34, 211, 238), (139, 92, 246), t)
            k = 0.25 + 0.85 * shade
            col = tuple(min(255, int(c * k + 60 * shade ** 8)) for c in base)
            a = 255 if rr < 0.985 else int(255 * (1 - rr) / 0.015)
            pp[x, y] = col + (a,)
    img = Image.alpha_composite(img, planet)
    img = Image.alpha_composite(img, ring(True))
    return img

def write_ico(img, path):
    """Klassisk Windows-ikon: bitmappar för 16–128 px och PNG för 256 px."""
    sizes = [16, 24, 32, 48, 64, 128, 256]
    blobs = []
    for s in sizes:
        im = img.resize((s, s), Image.LANCZOS)
        if s == 256:
            b = io.BytesIO(); im.save(b, "PNG"); blobs.append(b.getvalue()); continue
        w = h = s
        header = struct.pack("<IiiHHIIiiII", 40, w, h * 2, 1, 32, 0, 0, 0, 0, 0, 0)
        data = bytearray()
        px = im.load()
        for y in range(h - 1, -1, -1):
            for x in range(w):
                r, g, b_, a = px[x, y]
                data += bytes((b_, g, r, a))
        row = ((w + 31) // 32) * 4
        andmask = bytearray()
        for y in range(h - 1, -1, -1):
            bits = bytearray(row)
            for x in range(w):
                if px[x, y][3] == 0:
                    bits[x // 8] |= 0x80 >> (x % 8)
            andmask += bits
        blobs.append(header + bytes(data) + bytes(andmask))
    out = struct.pack("<HHH", 0, 1, len(sizes))
    offset = 6 + 16 * len(sizes)
    for s, b in zip(sizes, blobs):
        out += struct.pack("<BBBBHHII", s % 256, s % 256, 0, 0, 1, 32, len(b), offset)
        offset += len(b)
    with open(path, "wb") as f:
        f.write(out + b"".join(blobs))

def logo(ic, path):
    W, H = 1200, 300
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    im.paste(ic.resize((260, 260), Image.LANCZOS), (20, 20), ic.resize((260, 260), Image.LANCZOS))
    d = ImageDraw.Draw(im)
    bold = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 120)
    reg = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 38)
    # Text med gradient
    text = Image.new("L", (W, H), 0)
    ImageDraw.Draw(text).text((320, 40), "Astronomy", font=bold, fill=255)
    grad = Image.new("RGBA", (W, H))
    gp = grad.load()
    for x in range(W):
        col = lerp((232, 236, 248), (34, 211, 238), max(0, min(1, (x - 320) / 700)))
        for y in range(H): gp[x, y] = col + (255,)
    im.paste(grad, (0, 0), text)
    d.text((326, 190), "Stjärnhimlen · solsystemet · astrofysik", font=reg, fill=(142, 153, 184, 255))
    im.save(path)

if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "src/Astronomy/Assets"
    ic = icon()
    ic.resize((256, 256), Image.LANCZOS).save(f"{out}/AppIcon.png")
    write_ico(ic, f"{out}/Astronomy.ico")
    logo(ic, f"{out}/Logo.png")
    print("klart")
