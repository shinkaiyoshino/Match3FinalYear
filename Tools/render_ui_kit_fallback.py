"""Renders the UI-kit pieces of the Figma file "MerryXmatch-3 Logo" > page "UI Kit" that could not be exported
through the Figma MCP (the Starter plan's monthly read limit was reached). Each piece re-creates the exact
Figma spec used there (same sizes, shapes, gradients, rims). Replace any PNG with a real Figma export at any time
(the frames in Figma already have PNG export settings): same file name, same size.

Run:  python Tools/render_ui_kit_fallback.py            (keeps existing files)
      python Tools/render_ui_kit_fallback.py --force    (redraws them)
"""
import math, os, re, sys
from PIL import Image, ImageDraw

ROOT = os.path.join(os.path.dirname(__file__), "..", "Assets", "Textures", "UI")
FRAMES = os.path.join(ROOT, "Frames")
SHOP = os.path.join(ROOT, "Shop")
ICONS = os.path.join(ROOT, "Icons")
FORCE = "--force" in sys.argv
SS = 4  # supersampling


def hexc(h, a=1.0):
    h = h.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), int(255 * a))


def canvas(w, h):
    return Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))


def finish(img, name, folder=FRAMES):
    path = os.path.join(folder, name + ".png")
    if os.path.exists(path) and not FORCE:
        print("keep ", name)
        return
    w, h = img.size[0] // SS, img.size[1] // SS
    img.resize((w, h), Image.LANCZOS).save(path)
    print("write", name, (w, h))


def vgrad(w, h, top, bottom):
    g = Image.new("RGBA", (w, h))
    px = g.load()
    for y in range(h):
        t = y / max(1, h - 1)
        c = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(4))
        for x in range(w):
            px[x, y] = c
    return g


def rr_mask(size, box, radius):
    """radius: number or (tl, tr, br, bl)"""
    m = Image.new("L", size, 0)
    d = ImageDraw.Draw(m)
    x0, y0, x1, y1 = box
    if isinstance(radius, (int, float)):
        d.rounded_rectangle(box, radius=radius, fill=255)
        return m
    tl, tr, br, bl = radius
    d.rectangle(box, fill=255)
    for (cx, cy, r, quad) in ((x0, y0, tl, 0), (x1, y0, tr, 1), (x1, y1, br, 2), (x0, y1, bl, 3)):
        if r <= 0:
            continue
        # cut the corner square, then add back a quarter circle
        sq = [(cx, cy, cx + r, cy + r), (cx - r, cy, cx, cy + r), (cx - r, cy - r, cx, cy), (cx, cy - r, cx + r, cy)][quad]
        d.rectangle(sq, fill=0)
        ox = cx + r if quad in (0, 3) else cx - r
        oy = cy + r if quad in (0, 1) else cy - r
        d.ellipse((ox - r, oy - r, ox + r, oy + r), fill=255)
    return m


def fill_mask(img, mask, paint):
    """paint: RGBA tuple or an RGBA image the size of img"""
    layer = paint if isinstance(paint, Image.Image) else Image.new("RGBA", img.size, paint)
    a = layer.split()[3]
    a = Image.composite(a, Image.new("L", img.size, 0), mask)
    l2 = layer.copy()
    l2.putalpha(a)
    img.alpha_composite(l2)


def S(*v):
    return tuple(int(round(x * SS)) for x in v)


def rect(img, x, y, w, h, radius, paint=None, stroke=None, weight=0):
    box = S(x, y, x + w, y + h)
    rad = radius * SS if isinstance(radius, (int, float)) else tuple(r * SS for r in radius)
    outer = rr_mask(img.size, box, rad)
    if paint is not None:
        if isinstance(paint, tuple) and len(paint) == 2:  # gradient (top, bottom)
            g = Image.new("RGBA", img.size, (0, 0, 0, 0))
            g.paste(vgrad(box[2] - box[0], box[3] - box[1], paint[0], paint[1]), (box[0], box[1]))
            fill_mask(img, outer, g)
        else:
            fill_mask(img, outer, paint)
    if stroke is not None and weight > 0:
        wv = weight * SS
        ib = (box[0] + wv, box[1] + wv, box[2] - wv, box[3] - wv)
        irad = max(0, rad - wv) if isinstance(rad, (int, float)) else tuple(max(0, r - wv) for r in rad)
        inner = rr_mask(img.size, ib, irad)
        ring = Image.composite(Image.new("L", img.size, 0), outer, inner)
        fill_mask(img, ring, stroke)


def ellipse(img, x, y, w, h, paint=None, stroke=None, weight=0):
    box = S(x, y, x + w, y + h)
    m = Image.new("L", img.size, 0)
    ImageDraw.Draw(m).ellipse(box, fill=255)
    if paint is not None:
        if isinstance(paint, tuple) and len(paint) == 2:
            g = Image.new("RGBA", img.size, (0, 0, 0, 0))
            g.paste(vgrad(box[2] - box[0], box[3] - box[1], paint[0], paint[1]), (box[0], box[1]))
            fill_mask(img, m, g)
        else:
            fill_mask(img, m, paint)
    if stroke is not None and weight > 0:
        wv = weight * SS
        inner = Image.new("L", img.size, 0)
        ImageDraw.Draw(inner).ellipse((box[0] + wv, box[1] + wv, box[2] - wv, box[3] - wv), fill=255)
        fill_mask(img, Image.composite(Image.new("L", img.size, 0), m, inner), stroke)


def path_points(d, ox=0, oy=0, scale=1.0, steps=24):
    """Tiny SVG path flattener for M L H V Q C Z (absolute) as used in the Figma kit."""
    toks = re.findall(r"[MLHVQCZ]|-?\d*\.?\d+", d)
    i, cmd, pts, cur, polys = 0, None, [], (0, 0), []
    def P(x, y):
        return (ox + x * scale, oy + y * scale)
    while i < len(toks):
        t = toks[i]
        if t in "MLHVQCZ":
            cmd = t; i += 1
            if cmd == "Z":
                if pts: polys.append(pts); pts = []
                continue
        if cmd == "M":
            cur = (float(toks[i]), float(toks[i + 1])); i += 2
            if pts: polys.append(pts)
            pts = [P(*cur)]; cmd = "L"
        elif cmd == "L":
            cur = (float(toks[i]), float(toks[i + 1])); i += 2; pts.append(P(*cur))
        elif cmd == "H":
            cur = (float(toks[i]), cur[1]); i += 1; pts.append(P(*cur))
        elif cmd == "V":
            cur = (cur[0], float(toks[i])); i += 1; pts.append(P(*cur))
        elif cmd == "Q":
            c1 = (float(toks[i]), float(toks[i + 1])); e = (float(toks[i + 2]), float(toks[i + 3])); i += 4
            s = cur
            for k in range(1, steps + 1):
                u = k / steps
                x = (1 - u) ** 2 * s[0] + 2 * (1 - u) * u * c1[0] + u * u * e[0]
                y = (1 - u) ** 2 * s[1] + 2 * (1 - u) * u * c1[1] + u * u * e[1]
                pts.append(P(x, y))
            cur = e
        elif cmd == "C":
            c1 = (float(toks[i]), float(toks[i + 1])); c2 = (float(toks[i + 2]), float(toks[i + 3])); e = (float(toks[i + 4]), float(toks[i + 5])); i += 6
            s = cur
            for k in range(1, steps + 1):
                u = k / steps
                x = (1-u)**3*s[0] + 3*(1-u)**2*u*c1[0] + 3*(1-u)*u*u*c2[0] + u**3*e[0]
                y = (1-u)**3*s[1] + 3*(1-u)**2*u*c1[1] + 3*(1-u)*u*u*c2[1] + u**3*e[1]
                pts.append(P(x, y))
            cur = e
        else:
            i += 1
    if pts: polys.append(pts)
    return polys


def draw_path(img, d, paint, ox=0, oy=0, scale=1.0, stroke=None, weight=0):
    polys = path_points(d, ox, oy, scale)
    m = Image.new("L", img.size, 0)
    dr = ImageDraw.Draw(m)
    for p in polys:
        dr.polygon([(x * SS, y * SS) for x, y in p], fill=255)
    if paint is not None:
        if isinstance(paint, tuple) and len(paint) == 2:
            bb = m.getbbox()
            g = Image.new("RGBA", img.size, (0, 0, 0, 0))
            if bb:
                g.paste(vgrad(bb[2] - bb[0], bb[3] - bb[1], paint[0], paint[1]), (bb[0], bb[1]))
            fill_mask(img, m, g)
        else:
            fill_mask(img, m, paint)
    if stroke is not None:
        sm = Image.new("L", img.size, 0)
        ds = ImageDraw.Draw(sm)
        for p in polys:
            q = [(x * SS, y * SS) for x, y in p]
            ds.line(q + [q[0]], fill=255, width=int(weight * SS), joint="curve")
        fill_mask(img, sm, stroke)


def stroke_lines(img, segments, color, width):
    m = Image.new("L", img.size, 0)
    d = ImageDraw.Draw(m)
    for (x0, y0, x1, y1) in segments:
        d.line(S(x0, y0, x1, y1), fill=255, width=int(width * SS))
        r = width * SS / 2
        for (x, y) in ((x0, y0), (x1, y1)):
            d.ellipse((x * SS - r, y * SS - r, x * SS + r, y * SS + r), fill=255)
    fill_mask(img, m, color)


W = hexc("#FFFFFF")


def button(name, top, bottom, lip, rim):
    img = canvas(300, 132)
    rect(img, 0, 12, 300, 120, 60, hexc(lip))
    rect(img, 0, 0, 300, 120, 60, (hexc(top), hexc(bottom)), hexc(rim), 5)
    rect(img, 22, 10, 256, 44, 22, (hexc("#FFFFFF", .55), hexc("#FFFFFF", .05)))
    ellipse(img, 34, 22, 16, 12, hexc("#FFFFFF", .9))
    finish(img, name)


def main():
    os.makedirs(FRAMES, exist_ok=True); os.makedirs(SHOP, exist_ok=True)
    button("btn_green", "#8BE69A", "#28A055", "#15652F", "#FFFFFF")

    img = canvas(240, 84)
    rect(img, 0, 0, 240, 84, 42, (hexc("#16224A", .92), hexc("#0B1430", .92)), hexc("#F5C04A"), 5)
    rect(img, 14, 8, 212, 26, 13, (hexc("#FFFFFF", .22), hexc("#FFFFFF", 0)))
    finish(img, "pill_counter")

    img = canvas(200, 100)
    rect(img, 0, 0, 200, 100, 30, (hexc("#2A3C74", .95), hexc("#1A2754", .95)), hexc("#8FA8E8", .7), 3)
    finish(img, "row_normal")

    img = canvas(400, 176)
    rect(img, 0, 0, 400, 176, (44, 44, 0, 0), (hexc("#FFF6E6"), hexc("#EBD3AE")))
    rect(img, 0, 0, 400, 20, (44, 44, 0, 0), (hexc("#E0393E"), hexc("#B3162A")))
    rect(img, 0, 20, 400, 5, 0, hexc("#F5C04A"))
    rect(img, 30, 32, 340, 40, 20, (hexc("#FFFFFF", .55), hexc("#FFFFFF", 0)))
    finish(img, "bottom_bar")

    img = canvas(176, 176)
    rect(img, 0, 0, 176, 176, (40, 40, 18, 18), (hexc("#FF7B6B"), hexc("#C3132F")), hexc("#F5C04A"), 5)
    rect(img, 16, 12, 144, 50, 24, (hexc("#FFFFFF", .4), hexc("#FFFFFF", 0)))
    finish(img, "tab_selected")

    img = canvas(132, 68); rect(img, 0, 0, 132, 68, 34, (hexc("#6FD98B"), hexc("#1E8A4C")), W, 4); finish(img, "toggle_on")
    img = canvas(132, 68); rect(img, 0, 0, 132, 68, 34, (hexc("#8C9BB8"), hexc("#55648A")), W, 4); finish(img, "toggle_off")

    img = canvas(64, 64)
    ellipse(img, 2, 4, 60, 60, hexc("#2A1A10", .25))
    ellipse(img, 2, 0, 60, 60, (hexc("#FFFFFF"), hexc("#E3E9F5")), hexc("#C9D3E8"), 2)
    ellipse(img, 14, 8, 22, 14, hexc("#FFFFFF", .95))
    finish(img, "toggle_knob")

    img = canvas(96, 100)
    ellipse(img, 0, 6, 96, 94, hexc("#7E1320"))
    ellipse(img, 0, 0, 96, 94, (hexc("#FF8A8D"), hexc("#D02A36")), W, 5)
    stroke_lines(img, [(36, 35, 60, 59), (60, 35, 36, 59)], W, 8)
    finish(img, "btn_close")

    img = canvas(52, 52)
    ellipse(img, 0, 0, 52, 52, (hexc("#6FD98B"), hexc("#1E8A4C")), W, 4)
    stroke_lines(img, [(26, 17, 26, 35), (17, 26, 35, 26)], W, 6)
    finish(img, "badge_plus")

    img = canvas(600, 150)
    draw_path(img, "M0 50 H120 V130 H0 L36 90 Z", hexc("#9E1424"))
    draw_path(img, "M600 50 H480 V130 H600 L564 90 Z", hexc("#9E1424"))
    draw_path(img, "M90 108 L120 130 V108 Z", hexc("#5E0A18"))
    draw_path(img, "M510 108 L480 130 V108 Z", hexc("#5E0A18"))
    draw_path(img, "M90 22 Q300 0 510 22 V108 Q300 86 90 108 Z", (hexc("#FF6F73"), hexc("#C3132F")), stroke=hexc("#F5C04A"), weight=6)
    draw_path(img, "M110 34 Q300 16 490 34 V52 Q300 36 110 52 Z", hexc("#FFFFFF", .25))
    finish(img, "ribbon_title")

    star = "M24 2 L30 17 L46 18 L34 28 L38 44 L24 35 L10 44 L14 28 L2 18 L18 17 Z"
    for name, a, b in (("medal_1", "#FFEDB0", "#E39A1E"), ("medal_2", "#F4F7FB", "#9AA6B8"), ("medal_3", "#F6C79A", "#B0662C")):
        img = canvas(96, 96)
        ellipse(img, 0, 0, 96, 96, (hexc(a), hexc(b)), W, 5)
        draw_path(img, star, hexc("#FFFFFF", .85), ox=24, oy=24)
        finish(img, name)

    img = canvas(96, 96); ellipse(img, 0, 0, 96, 96, (hexc("#DDE8FF"), hexc("#9DB4E8")), hexc("#F5C04A"), 6); finish(img, "avatar_ring")

    img = canvas(420, 72)
    draw_path(img, "M14 30 Q14 6 60 8 Q110 -2 160 10 Q210 0 260 10 Q312 -2 360 8 Q406 6 406 30 Q406 44 392 44 Q380 62 362 46 Q340 66 318 46 Q300 54 286 44 Q262 68 238 46 Q214 58 196 44 Q170 70 146 46 Q122 58 104 44 Q82 66 62 46 Q44 58 30 44 Q14 44 14 30 Z", W)
    pts = path_points("M40 16 Q120 4 210 14 Q300 4 380 16")[0]
    m = Image.new("L", img.size, 0)
    ImageDraw.Draw(m).line([(x * SS, y * SS) for x, y in pts], fill=255, width=6 * SS, joint="curve")
    fill_mask(img, m, hexc("#DCE8FF"))
    finish(img, "snow_cap")

    # --- heart packs, built from the Figma-exported heart icon (same layout as the Figma frames)
    heart = Image.open(os.path.join(ICONS, "icon_heart.png")).convert("RGBA")
    hb = heart.getbbox(); heart = heart.crop(hb)

    def place(img, size, cx, cy, rot=0):
        h = heart.resize((int(size * SS * heart.width / max(heart.size)), int(size * SS * heart.height / max(heart.size))), Image.LANCZOS)
        if rot: h = h.rotate(rot, resample=Image.BICUBIC, expand=True)
        img.alpha_composite(h, (int(cx * SS - h.width / 2), int(cy * SS - h.height / 2)))

    img = canvas(300, 240)
    place(img, 150, 150, 100); place(img, 110, 85, 150, 14); place(img, 110, 215, 150, -14)
    finish(img, "pack_hearts_3", SHOP)

    img = canvas(300, 240)
    for cx, cy in ((108, 82), (192, 82), (62, 160), (150, 160), (238, 160)):
        place(img, 100, cx, cy)
    finish(img, "pack_hearts_5", SHOP)

    img = canvas(300, 240)
    place(img, 190, 140, 115)
    ox, oy, sc = 180, 120, 112 / 120
    ellipse(img, ox + 6 * sc, oy + 10 * sc, 108 * sc, 108 * sc, hexc("#9A5A14"))
    ellipse(img, ox + 6 * sc, oy + 4 * sc, 108 * sc, 108 * sc, (hexc("#FFEDB0"), hexc("#F2A92E")), W, 6 * sc)
    pts = path_points("M60 58 C48 40 22 40 22 58 C22 76 48 76 60 58 C72 40 98 40 98 58 C98 76 72 76 60 58 Z", ox, oy, sc)[0]
    m = Image.new("L", img.size, 0)
    ImageDraw.Draw(m).line([(x * SS, y * SS) for x, y in pts], fill=255, width=int(11 * sc * SS), joint="curve")
    fill_mask(img, m, hexc("#B3162A"))
    finish(img, "pack_hearts_unlimited", SHOP)


if __name__ == "__main__":
    main()
