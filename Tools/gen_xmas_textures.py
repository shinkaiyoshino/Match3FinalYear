"""Generates the procedural Christmas FX / special-gem textures used by the Match-3 game.
Run:  python Tools/gen_xmas_textures.py [--force]
Existing files are kept unless --force is given, so art you replace by hand is never overwritten.
Every PNG lands in Assets/Textures/XmasFX and is imported as a Sprite by XmasFxTextureImporter.cs."""
import math, os, sys
from PIL import Image, ImageDraw, ImageFilter, ImageChops

OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "Textures", "XmasFX")
FORCE = "--force" in sys.argv
SS = 4  # supersampling for clean edges

def save(img, name):
    path = os.path.join(OUT, name)
    if os.path.exists(path) and not FORCE:
        print("keep ", name); return
    img.save(path); print("write", name, img.size)

def radial(size, fn):
    img = Image.new("RGBA", (size, size))
    px = img.load(); c = (size - 1) / 2
    for y in range(size):
        for x in range(size):
            d = math.hypot(x - c, y - c) / c
            a = max(0.0, min(1.0, fn(d)))
            px[x, y] = (255, 255, 255, int(a * 255))
    return img

def down(img, size): return img.resize((size, size) if isinstance(size, int) else size, Image.LANCZOS)

# --- soft glow (gaussian falloff)
save(radial(256, lambda d: math.exp(-(d * 2.2) ** 2) if d < 1 else 0), "fx_soft_glow.png")
# --- soft ring
save(radial(256, lambda d: math.exp(-((d - 0.78) / 0.09) ** 2) * (1 if d < 1 else 0)), "fx_ring.png")
# --- puff (snow powder blob, slightly lumpy)
def puff():
    S = 128 * SS; img = Image.new("L", (S, S)); d = ImageDraw.Draw(img)
    for ang, r, o in [(0, .30, .12), (60, .26, .18), (130, .28, .16), (200, .24, .2), (280, .27, .15), (0, .33, 0)]:
        cx = S / 2 + math.cos(math.radians(ang)) * o * S; cy = S / 2 + math.sin(math.radians(ang)) * o * S
        d.ellipse([cx - r * S, cy - r * S, cx + r * S, cy + r * S], fill=255)
    img = img.filter(ImageFilter.GaussianBlur(S * 0.06))
    out = Image.new("RGBA", (S, S), (255, 255, 255, 0)); out.putalpha(img)
    return down(out, 128)
save(puff(), "fx_snow_puff.png")
# --- sparkle (4-point star with soft core)
def sparkle(size=128):
    S = size * SS; img = Image.new("L", (S, S)); d = ImageDraw.Draw(img); c = S / 2
    for ang in (0, 90):
        a = math.radians(ang); w = S * 0.07
        pts = [(c + math.cos(a) * c * 0.98, c + math.sin(a) * c * 0.98), (c + math.cos(a + math.pi / 2) * w, c + math.sin(a + math.pi / 2) * w),
               (c - math.cos(a) * c * 0.98, c - math.sin(a) * c * 0.98), (c - math.cos(a + math.pi / 2) * w, c - math.sin(a + math.pi / 2) * w)]
        d.polygon(pts, fill=255)
    img = img.filter(ImageFilter.GaussianBlur(S * 0.012))
    glow = radial(S, lambda r: 0.55 * math.exp(-(r * 3.2) ** 2)).split()[3]
    img = ImageChops.lighter(img, glow)
    out = Image.new("RGBA", (S, S), (255, 255, 255, 0)); out.putalpha(img); return down(out, size)
save(sparkle(), "fx_sparkle.png")

def snowflake_mask(S, arm=0.46, width=0.035, branches=True):
    img = Image.new("L", (S, S)); d = ImageDraw.Draw(img); c = S / 2; w = max(1, int(S * width))
    for k in range(6):
        a = math.radians(k * 60 + 90); ex, ey = c + math.cos(a) * S * arm, c - math.sin(a) * S * arm
        d.line([(c, c), (ex, ey)], fill=255, width=w)
        d.ellipse([ex - w, ey - w, ex + w, ey + w], fill=255)
        if branches:
            for t, L in ((0.55, 0.16), (0.78, 0.10)):
                bx, by = c + math.cos(a) * S * arm * t, c - math.sin(a) * S * arm * t
                for s in (-1, 1):
                    b = a + s * math.radians(45)
                    d.line([(bx, by), (bx + math.cos(b) * S * L, by - math.sin(b) * S * L)], fill=255, width=w)
    d.ellipse([c - S * .06, c - S * .06, c + S * .06, c + S * .06], fill=255)
    return img

# --- snow sheet: [soft dot | delicate snowflake], used by the Snowfall particle system (2x1 texture sheet)
def snow_sheet(tile=64):
    sheet = Image.new("RGBA", (tile * 2, tile), (255, 255, 255, 0))
    dot = radial(tile, lambda d: (1 - d) ** 1.6 if d < 1 else 0)
    sheet.paste(dot, (0, 0))
    S = tile * SS; m = snowflake_mask(S, 0.44, 0.05).filter(ImageFilter.GaussianBlur(S * 0.008))
    fl = Image.new("RGBA", (S, S), (255, 255, 255, 0)); fl.putalpha(m); sheet.paste(down(fl, tile), (tile, 0))
    return sheet
save(snow_sheet(), "fx_snow_sheet.png")

# --- beam (for line blasts): bright core, soft vertical falloff, faded ends
def beam(w=512, h=64):
    img = Image.new("RGBA", (w, h)); px = img.load()
    for y in range(h):
        v = abs(y - (h - 1) / 2) / ((h - 1) / 2)
        core = math.exp(-(v * 2.6) ** 2)
        for x in range(w):
            u = x / (w - 1); edge = min(1, u / 0.12, (1 - u) / 0.12)
            px[x, y] = (255, 255, 255, int(255 * core * (edge ** 1.5)))
    return img
save(beam(), "fx_beam.png")

# ---------------- special gem overlays (512x512, drawn over the gem sprite) ----------------
def overlay_line(horizontal=True, S=512):
    big = S * SS; m = Image.new("L", (big, big)); d = ImageDraw.Draw(m); c = big / 2
    # three soft stripes across the gem
    for off, th in ((-0.11, 0.035), (0, 0.05), (0.11, 0.035)):
        y = c + off * big; d.rounded_rectangle([big * 0.22, y - th * big / 2, big * 0.78, y + th * big / 2], radius=th * big / 2, fill=170)
    # chevrons at both ends
    for s in (-1, 1):
        tip = c + s * big * 0.47; base = c + s * big * 0.36
        d.polygon([(tip, c), (base, c - big * 0.12), (base + s * big * 0.035, c), (base, c + big * 0.12)], fill=255)
    m = m.filter(ImageFilter.GaussianBlur(big * 0.004))
    shadow = m.filter(ImageFilter.GaussianBlur(big * 0.02)).point(lambda a: int(a * 0.45))
    img = Image.new("RGBA", (big, big), (40, 60, 120, 0)); img.putalpha(shadow)
    white = Image.new("RGBA", (big, big), (255, 255, 255, 0)); white.putalpha(m)
    img = Image.alpha_composite(img, white)
    if not horizontal: img = img.rotate(90)
    return down(img, S)
save(overlay_line(True), "special_line_h.png")
save(overlay_line(False), "special_line_v.png")

def overlay_gift(S=512):
    """'Wrapped' bomb: gold ribbon cross + bow, like a Christmas present."""
    big = S * SS; img = Image.new("RGBA", (big, big), (0, 0, 0, 0)); d = ImageDraw.Draw(img); c = big / 2
    gold, gold_hi, gold_lo = (246, 196, 72, 255), (255, 232, 150, 255), (200, 140, 40, 255)
    rw = big * 0.075
    d.rectangle([c - rw / 2, big * 0.16, c + rw / 2, big * 0.86], fill=gold)
    d.rectangle([big * 0.14, c - rw / 2 + big * .04, big * 0.86, c + rw / 2 + big * .04], fill=gold)
    d.rectangle([c - rw / 2, big * 0.16, c - rw / 2 + rw * .3, big * 0.86], fill=gold_hi)
    # bow
    by = big * 0.2
    for s in (-1, 1):
        d.ellipse([c + s * big * 0.03 - (big * 0.17 if s < 0 else 0), by - big * 0.08, c + s * big * 0.03 + (big * 0.17 if s > 0 else 0), by + big * 0.07], fill=gold, outline=gold_lo, width=int(big * .012))
    d.ellipse([c - big * .05, by - big * .05, c + big * .05, by + big * .05], fill=gold_hi, outline=gold_lo, width=int(big * .01))
    sh = img.split()[3].filter(ImageFilter.GaussianBlur(big * 0.015)).point(lambda a: int(a * 0.5))
    base = Image.new("RGBA", (big, big), (90, 40, 10, 0)); base.putalpha(sh)
    return down(Image.alpha_composite(base, img), S)
save(overlay_gift(), "special_bomb.png")

def colorbomb(S=512):
    """Rainbow Christmas bauble: replaces the gem sprite for the colour bomb."""
    big = S * SS; img = Image.new("RGBA", (big, big), (0, 0, 0, 0)); c = big / 2; R = big * 0.36; cy = c + big * 0.04
    cols = [(232, 72, 82), (247, 170, 60), (250, 222, 90), (96, 196, 120), (80, 150, 230), (160, 110, 220)]
    px = img.load()
    for y in range(int(cy - R), int(cy + R) + 1):
        for x in range(int(c - R), int(c + R) + 1):
            dx, dy = (x - c) / R, (y - cy) / R; r2 = dx * dx + dy * dy
            if r2 > 1: continue
            t = (math.atan2(dy, dx) / (2 * math.pi) + 0.5 + dy * 0.15) * len(cols)
            i = int(t) % len(cols); f = t - int(t); a, b = cols[i], cols[(i + 1) % len(cols)]
            col = [a[k] + (b[k] - a[k]) * f for k in range(3)]
            shade = 0.72 + 0.28 * (1 - math.hypot(dx + 0.35, dy + 0.35) / 1.6)
            px[x, y] = tuple(int(min(255, v * shade)) for v in col) + (255,)
    d = ImageDraw.Draw(img)
    hl = Image.new("L", (big, big)); ImageDraw.Draw(hl).ellipse([c - R * .62, cy - R * .7, c - R * .1, cy - R * .25], fill=200)
    hl = hl.filter(ImageFilter.GaussianBlur(big * 0.02))
    white = Image.new("RGBA", (big, big), (255, 255, 255, 0)); white.putalpha(hl); img = Image.alpha_composite(img, white)
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([c - big * .07, cy - R - big * .07, c + big * .07, cy - R + big * .02], radius=big * .015, fill=(240, 200, 90, 255), outline=(190, 140, 50, 255), width=int(big * .008))
    d.ellipse([c - big * .035, cy - R - big * .13, c + big * .035, cy - R - big * .06], outline=(220, 180, 80, 255), width=int(big * .012))
    sparkle_m = sparkle(int(big * .22)).split()[3]
    for sx, sy in ((c + R * .45, cy - R * .5), (c - R * .3, cy + R * .45)):
        w = Image.new("RGBA", sparkle_m.size, (255, 255, 255, 0)); w.putalpha(sparkle_m)
        img.alpha_composite(w, (int(sx - sparkle_m.size[0] / 2), int(sy - sparkle_m.size[1] / 2)))
    return down(img, S)
save(colorbomb(), "special_colorbomb.png")

def seeker_overlay(S=512):
    """Frosty snowflake emblem drawn on top of the gem (2x2 'seeker' special)."""
    big = S * SS; m = snowflake_mask(big, 0.27, 0.03); c = big / 2
    m = m.filter(ImageFilter.GaussianBlur(big * 0.003))
    sh = m.filter(ImageFilter.GaussianBlur(big * 0.02)).point(lambda a: int(a * 0.55))
    img = Image.new("RGBA", (big, big), (30, 70, 140, 0)); img.putalpha(sh)
    white = Image.new("RGBA", (big, big), (255, 255, 255, 0)); white.putalpha(m)
    return down(Image.alpha_composite(img, white), S)
save(seeker_overlay(), "special_seeker.png")

# small flying snowflake used for the seeker projectile
def snowflake_small(S=128):
    big = S * SS; m = snowflake_mask(big, 0.44, 0.06).filter(ImageFilter.GaussianBlur(big * 0.006))
    glow = radial(big, lambda r: 0.5 * math.exp(-(r * 2.4) ** 2)).split()[3]
    m = ImageChops.lighter(m, glow)
    img = Image.new("RGBA", (big, big), (255, 255, 255, 0)); img.putalpha(m); return down(img, S)
save(snowflake_small(), "fx_snowflake.png")

# hint / selection soft square frame
def soft_frame(S=256):
    big = S * SS; m = Image.new("L", (big, big)); d = ImageDraw.Draw(m)
    d.rounded_rectangle([big * .06, big * .06, big * .94, big * .94], radius=big * .16, outline=255, width=int(big * .05))
    m = m.filter(ImageFilter.GaussianBlur(big * .02))
    img = Image.new("RGBA", (big, big), (255, 255, 255, 0)); img.putalpha(m); return down(img, S)
save(soft_frame(), "fx_soft_frame.png")

# rounded board panel (9-sliced in Unity: border 48 px on each side)
def board_panel(S=128, radius=40):
    big = S * SS; m = Image.new("L", (big, big)); d = ImageDraw.Draw(m)
    d.rounded_rectangle([0, 0, big - 1, big - 1], radius=radius * SS, fill=255)
    img = Image.new("RGBA", (big, big), (255, 255, 255, 0)); img.putalpha(m); return down(img, S)
save(board_panel(), "board_panel.png")

# gem shard: a small faceted chip (light top facet, darker lower facet) tinted with the gem colour by particles
def shard(S=64):
    big = S * SS; img = Image.new("RGBA", (big, big), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    pts = [(big * .5, big * .06), (big * .92, big * .42), (big * .62, big * .94), (big * .14, big * .7), (big * .1, big * .3)]
    d.polygon(pts, fill=(255, 255, 255, 255))
    d.polygon([pts[0], pts[1], (big * .5, big * .5), pts[4]], fill=(255, 255, 255, 255))
    d.polygon([(big * .5, big * .5), pts[1], pts[2], pts[3]], fill=(205, 205, 205, 255))
    d.polygon([(big * .5, big * .5), pts[3], pts[4]], fill=(230, 230, 230, 255))
    return down(img, S)
save(shard(), "fx_shard.png")

# Christmas-night sky: deep night at the top, indigo, then a warm glow of Christmas lights at the bottom.
# Stretched to fill the screen (a smooth vertical ramp, so any aspect works). Light dithering avoids banding.
def night_gradient(W=64, H=1024):
    import random
    rnd = random.Random(7)
    stops = [(0.00, (8, 12, 36)), (0.40, (22, 30, 74)), (0.66, (46, 38, 92)),
             (0.84, (112, 56, 84)), (0.94, (186, 98, 70)), (1.00, (238, 158, 84))]
    img = Image.new("RGB", (W, H)); px = img.load()
    for y in range(H):
        t = y / (H - 1)
        for i in range(len(stops) - 1):
            if stops[i][0] <= t <= stops[i + 1][0]:
                a, b = stops[i], stops[i + 1]; f = (t - a[0]) / (b[0] - a[0]); f = f * f * (3 - 2 * f)
                c = [a[1][k] + (b[1][k] - a[1][k]) * f for k in range(3)]; break
        for x in range(W):
            px[x, y] = tuple(max(0, min(255, int(v + rnd.uniform(-1.2, 1.2)))) for v in c)
    return img
save(night_gradient(), "bg_xmas_night.png")

def paste_clipped(dst, src, x, y):
    # alpha_composite with a patch that may hang over the edges
    sx0, sy0 = max(0, -x), max(0, -y)
    sx1, sy1 = min(src.width, dst.width - x), min(src.height, dst.height - y)
    if sx1 <= sx0 or sy1 <= sy0:
        return
    dst.alpha_composite(src.crop((sx0, sy0, sx1, sy1)), (x + sx0, y + sy0))

# Blurred Christmas lights (bokeh) along the bottom of the screen, kept at a fixed aspect so the circles stay round
def christmas_lights(W=2048, H=512):
    import random
    rnd = random.Random(12)
    cols = [(255, 196, 92), (255, 120, 90), (120, 220, 140), (255, 232, 170), (255, 150, 60), (240, 90, 110), (150, 200, 255)]
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    for blur, count, rmin, rmax, amax in ((18, 26, 40, 90, 120), (8, 40, 16, 40, 170), (3, 60, 5, 14, 220)):
        for _ in range(count):
            x = rnd.uniform(0, W); y = H - abs(rnd.gauss(0, H * 0.38)); r = rnd.uniform(rmin, rmax)
            a = int(amax * (0.45 + 0.55 * (y / H)))
            c = rnd.choice(cols)
            # each light is blurred on a patch already filled with its own colour, so edges never go dark
            pad = int(r + blur * 3 + 2); size = pad * 2
            patch = Image.new("RGBA", (size, size), c + (0,))
            ImageDraw.Draw(patch).ellipse([pad - r, pad - r, pad + r, pad + r], fill=c + (a,))
            patch = patch.filter(ImageFilter.GaussianBlur(blur))
            layer.alpha_composite(patch, (int(x) - pad, int(y) - pad)) if 0 <= int(x) - pad and int(x) + pad <= W and 0 <= int(y) - pad and int(y) + pad <= H else paste_clipped(layer, patch, int(x) - pad, int(y) - pad)
    # warm haze rising from the bottom edge
    haze = Image.new("RGBA", (W, H), (255, 170, 90, 0)); hp = haze.load()
    for y in range(H):
        a = int(110 * ((y / H) ** 2.2))
        for x in range(W):
            hp[x, y] = (255, 170, 90, a)
    return Image.alpha_composite(haze, layer)
save(christmas_lights(), "bg_xmas_lights.png")
