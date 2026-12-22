"""Sets the pictures for social media from docs/marketing/art and docs/marketing/screenshots.

    python tools/marketing/build_posts.py        # needs Pillow

Type, colours and the megamendung cloud are those of the game. Every picture says whether it shows the game itself or an
illustration, so nobody mistakes the one for the other. The captions are in docs/marketing/README.md.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "docs/marketing"
FONTS = ROOT / "src/IndoWildWater.UI/Assets/Fonts"
BANDS = ["#CFEAE6", "#9FD6D2", "#63BDBF", "#2F97A3", "#177083", "#0D5061", "#07303B"]
FOAM, INK, SOFT, MARIGOLD, WHITE = "#E9F5F1", "#07303B", "#3E6671", "#F5A81C", "#F2FBF8"
SS = 3  # clouds are drawn this much larger and scaled down
GAME, DRAWN = "Cuplikan dalam gim", "Ilustrasi"
NAME = "INDO WILD WATER"


def font(name, size):
    return ImageFont.truetype(str(FONTS / f"{name}.ttf"), size)


def display(size):
    return font("Unbounded-ExtraBold", size)


def body(size, weight="Medium"):
    return font(f"PlusJakartaSans-{weight}", size)


def cover(path, size, focus=(0.5, 0.5)):
    """The picture scaled to fill size; focus says which part to keep, 0..1."""
    im = path if isinstance(path, Image.Image) else Image.open(path).convert("RGB")
    k = max(size[0] / im.width, size[1] / im.height)
    im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
    x, y = round((im.width - size[0]) * focus[0]), round((im.height - size[1]) * focus[1])
    return im.crop((x, y, x + size[0], y + size[1]))


def bank(im, top, lobes, step, count=5, last=FOAM, floor=0.115):
    """Clouds rising from the lower edge: contour after contour, each with the line of bare cloth batik leaves. Lobes and
    floor, which is where the valleys between them end, are in widths of the picture below top."""
    w, h = im.size
    for band in range(count, -1, -1):
        colour = last if band == 0 else BANDS[count - band]
        for grow, paint in ((band * step + max(2, step * 0.09), WHITE), (band * step, colour)):
            mask = Image.new("L", (w * SS, h * SS), 0)
            d = ImageDraw.Draw(mask)
            for x, y, rx, ry in lobes:
                cx, cy, a, b = x * w * SS, (top + y * w) * SS, (rx * w + grow) * SS, (ry * w + grow) * SS
                d.rounded_rectangle((cx - a, cy - b, cx + a, cy + b), radius=min(a, b), fill=255)
            d.rectangle((0, (top + floor * w - grow) * SS, w * SS, h * SS), fill=255)
            im.paste(Image.new("RGB", (w, h), paint), (0, 0), mask.resize((w, h), Image.LANCZOS))


def wrap(d, text, f, width):
    lines, line = [], ""
    for word in text.split():
        trial = f"{line} {word}".strip()
        if line and d.textlength(trial, font=f) > width:
            lines.append(line)
            line = word
        else:
            line = trial
    return lines + [line]


def write(d, at, text, f, fill, width, leading):
    x, y = at
    for part in text.split("\n"):
        for line in wrap(d, part, f, width):
            if fill:
                d.text((x, y), line, font=f, fill=fill)
            y += round(f.size * leading)
    return y


def label(im, text, at, size=24):
    d = ImageDraw.Draw(im, "RGBA")
    f = body(size, "Bold")
    w = d.textlength(text, font=f)
    x, y = at
    d.rounded_rectangle((x, y, x + w + size * 1.5, y + size * 1.9), radius=size, fill=(6, 42, 53, 185))
    d.text((x + size * 0.75, y + size * 0.33), text, font=f, fill=WHITE)


LEFT = [(0.10, 0.10, 0.22, 0.10), (0.34, 0.04, 0.20, 0.12), (0.62, 0.11, 0.24, 0.09), (0.90, 0.06, 0.20, 0.11)]
RIGHT = [(0.06, 0.05, 0.20, 0.11), (0.36, 0.11, 0.24, 0.09), (0.66, 0.03, 0.21, 0.13), (0.94, 0.10, 0.20, 0.10)]


def signature(im, colour, soft):
    d = ImageDraw.Draw(im)
    w, h = im.size
    m, base = round(w * 0.074), h - round(w * 0.082)
    d.text((m, base), NAME, font=display(26), fill=colour)
    end, f = "Gratis untuk Windows, macOS, Linux, Android", body(22)
    d.text((w - m - d.textlength(end, font=f), base + 4), end, font=f, fill=soft)


def post(name, picture, kind, title, text, focus=(0.5, 0.5), lobes=LEFT, size=(1080, 1350), scale=1.0, dark=False):
    """The picture above, the words below the clouds. The clouds rise as far as the words need."""
    w, h = size
    im = Image.new("RGB", size, INK if dark else FOAM)
    d = ImageDraw.Draw(im)
    m, big, small, gap = round(w * 0.074), display(round(62 * scale)), body(round(33 * scale)), round(18 * scale)
    tall = write(d, (0, 0), title, big, None, w - 2 * m, 1.16) + gap + write(d, (0, 0), text, small, None, w - 2 * m, 1.42)
    y = h - round(w * 0.082) - round(w * 0.045) - tall
    edge = y - round(w * 0.075)
    im.paste(cover(picture, (w, edge + round(w * 0.13)), focus), (0, 0))
    bank(im, edge, lobes, step=round(w * 0.019), last=INK if dark else FOAM)
    y = write(d, (m, y), title, big, WHITE if dark else INK, w - 2 * m, 1.16)
    write(d, (m, y + gap), text, small, BANDS[0] if dark else SOFT, w - 2 * m, 1.42)
    signature(im, MARIGOLD if dark else INK, BANDS[1] if dark else SOFT)
    label(im, kind, (m, round(w * 0.055)))
    im.save(OUT / f"{name}.jpg", quality=92, optimize=True)


def hanging(name, picture, kind, title, text, start, lobes, scale=0.8):
    """The other way up: clouds hang from the top with the words in them, for a picture whose subject is below."""
    w, h = 1080, 1350
    m = 80
    im = cover(picture, (w, h + start), (0.5, 0.0)).crop((0, start, w, start + h)).transpose(Image.FLIP_TOP_BOTTOM)
    bank(im, h - 285, lobes, step=16, count=4, last=INK, floor=0.045)
    im = im.transpose(Image.FLIP_TOP_BOTTOM)
    d = ImageDraw.Draw(im)
    y = write(d, (m, 52), title, display(round(62 * scale)), WHITE, w - 2 * m, 1.16)
    write(d, (m, y + 10), text, body(30), BANDS[0], w - 2 * m, 1.36)
    shade = Image.new("L", (1, 220))
    shade.putdata([round(190 * i / 219) for i in range(220)])
    im.paste(Image.new("RGB", (w, 220), INK), (0, h - 220), shade.resize((w, 220)))
    signature(im, MARIGOLD, BANDS[0])
    label(im, kind, (m, h - 170))
    im.save(OUT / f"{name}.jpg", quality=92, optimize=True)


def story(name, picture, title, text, focus=(0.5, 0.0)):
    post(name, picture, DRAWN, title, text, focus, RIGHT, (1080, 1920), 1.15)


def pair(left, right):
    """Two portraits side by side with a line of bare cloth between them."""
    im = Image.new("RGB", (1092, 1000), WHITE)
    im.paste(cover(left, (540, 1000)), (0, 0))
    im.paste(cover(right, (540, 1000)), (552, 0))
    return im


def arenas():
    """All nineteen arenas on one sheet, in the order of the menu."""
    w, h = 1080, 1350
    im = Image.new("RGB", (w, h), INK)
    order = "uluwatu kuta mentawai pangandaran nusatenggara megawave citarik citarum pekalen asahan kapuas mamberamo ciliwung jakartaflood semarang ikn tsunami toba poso".split()
    cw, ch = w // 4, 166
    for i, n in enumerate(order):
        im.paste(cover(ROOT / f"assets/art/arenas/{n}.jpg", (cw - 4, ch - 4)), (i % 4 * cw + 2, i // 4 * ch + 2))
    icon = Image.open(ROOT / "assets/art/icon.png").convert("RGBA").resize((132, 132), Image.LANCZOS)
    im.paste(icon, (3 * cw + (cw - 132) // 2, 4 * ch + (ch - 132) // 2), icon)
    bank(im, 955, [(0.10, 0.06, 0.22, 0.05), (0.36, 0.04, 0.20, 0.06), (0.64, 0.07, 0.24, 0.05), (0.92, 0.04, 0.20, 0.06)], step=16, last=FOAM, floor=0.06)
    d = ImageDraw.Draw(im)
    y = write(d, (80, 1052), "19 arena, satu negeri air", display(54), INK, 920, 1.16)
    write(d, (80, y + 14), "Enam ombak, enam sungai dan rawa, lima perairan kota, dua danau. Kota, banjir, dan tsunaminya fiktif.", body(32), SOFT, 920, 1.36)
    signature(im, INK, SOFT)
    label(im, GAME, (80, 32))
    im.save(OUT / "09-19-arena.jpg", quality=92, optimize=True)


def banner():
    """Wide, for link previews and headers."""
    w, h = 1280, 640
    im = cover(OUT / "art/mega.jpg", (w, h), (0.5, 0.42))
    shade = Image.new("L", (w, 1))
    shade.putdata([round(215 * max(0.0, 1 - x / (w * 0.62))) for x in range(w)])
    im.paste(Image.new("RGB", (w, h), INK), (0, 0), shade.resize((w, h)))
    d = ImageDraw.Draw(im)
    write(d, (72, 118), "INDO\nWILD\nWATER", display(92), WHITE, 700, 1.1)
    write(d, (76, 446), "Selancar, arung jeram, dan kayak di 19 arena Indonesia.", body(30), FOAM, 440, 1.4)
    label(im, DRAWN, (w - 160, h - 66), 20)
    im.save(OUT / "banner.jpg", quality=92, optimize=True)


def main():
    art, shot = OUT / "art", OUT / "screenshots"
    post("01-surf", art / "surf.jpg", DRAWN, "Baca ombaknya, lalu masuk", "Barrel Uluwatu cuma terbuka beberapa detik. Kamu di dalam, atau tergulung.", (0.5, 0.12))
    post("02-uluwatu", shot / "uluwatu.jpg", GAME, "Di bawah atap air", "Ombaknya sungguh melengkung di atas kepala. Makin lama kamu bertahan di dalam, makin besar poinnya.", (0.5, 1.0), RIGHT)
    post("03-jeram", art / "raft.jpg", DRAWN, "Empat dayung, satu jeram", "Condongkan badan sebelum batu, bukan sesudahnya. Kalau ada yang jatuh, lempar talinya.", (0.5, 0.26), RIGHT)
    post("04-citarik", shot / "citarik.jpg", GAME, "Balapan turun Citarik", "Enam perahu berebut jalur yang sama. Arus tercepat belum tentu yang paling aman.", (0.5, 1.0), RIGHT)
    hanging("05-kapuas", art / "river.jpg", DRAWN, "Sungai ini ada penghuninya", "Buaya, orang utan, rangkong. Lewat pelan-pelan, foto mereka, dan jaga jarak.", 40,
            [(0.02, 0.05, 0.16, 0.07), (0.62, 0.05, 0.20, 0.08), (0.94, 0.03, 0.20, 0.09)])
    post("06-kampung", shot / "mamberamo.jpg", GAME, "Mampir dulu ke kampung", "Warga tepi Mamberamo menyambutmu, memperbaiki perahumu, lalu melambai saat kamu berangkat lagi.", (0.62, 0.3), RIGHT)
    post("07-karakter", pair(shot / "nadia.jpg", shot / "bima.jpg"), GAME, "Pilih gayamu, bukan angkanya", "Perempuan dan laki-laki sama kuat di semua mode. Kulit, rambut, hijab olahraga, dan warna baju terserah kamu.", (0.5, 0.0))
    post("08-gelombang", shot / "megawave.jpg", GAME, "Setinggi gedung, sewarna senja", "Gelombang Nusantara adalah dunia fantasi. Ombaknya raksasa, hukum fisikanya agak longgar.", (0.5, 1.0), RIGHT, dark=True)
    arenas()
    story("story-surf", art / "surf.jpg", "Ombak sudah naik", "Unduh gratis, lalu turun ke air. Tautannya ada di profil.")
    story("story-jeram", art / "raft.jpg", "Ajak temanmu adu waktu", "Kirim kode tantangan. Sungainya, cuacanya, dan arusnya persis sama untuk kalian berdua.", (0.5, 0.0))
    banner()


if __name__ == "__main__":
    main()
