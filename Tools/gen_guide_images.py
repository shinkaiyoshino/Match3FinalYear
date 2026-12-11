"""Draws the How-to-play guide pictures (Assets/Textures/UI/Guide/guide_*.png) from the game's own art.

Each picture is a small board scene on the game's dark board panel: navy checker cells, the real gem sprites
(Assets/Textures/*Gem.png), the special-gem overlays (Assets/Textures/XmasFX/special_*.png), white arrows and
Lilita One text. Run from the project root:  python Tools/gen_guide_images.py
Replace any PNG with your own (same name) to change a page's picture; the page text is on the GuidePanel in the scene.
"""
import math
import os
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Textures", "UI", "Guide")
TEX = os.path.join(ROOT, "Assets", "Textures")
FX = os.path.join(TEX, "XmasFX")
FONT = os.path.join(ROOT, "Assets", "Fonts", "LilitaOne-Regular.ttf")

W, H = 720, 400          # final size
S = 2                    # drawn at 2x, then scaled down for smooth edges
CELL = 92                # cell size (1x)
GEM = 78                 # gem size inside a cell (1x)

CELL_A = (51, 74, 128, 255)    # Match3VfxConfig.cellColorA
CELL_B = (61, 87, 145, 255)    # Match3VfxConfig.cellColorB
PANEL = (18, 28, 59, 240)      # board panel
RIM = (204, 232, 255, 170)
GOLD = (255, 214, 102, 255)
OUTLINE = (61, 18, 13, 255)

_cache = {}


def sprite(path, size):
    key = (path, size)
    if key not in _cache:
        _cache[key] = Image.open(path).convert("RGBA").resize((size, size), Image.LANCZOS)
    return _cache[key]


def gem(kind):
    return os.path.join(TEX, f"{kind}Gem.png")


def special(name):
    return os.path.join(FX, f"special_{name}.png")


def font(px):
    return ImageFont.truetype(FONT, px * S)


def new_canvas():
    img = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([4 * S, 4 * S, (W - 4) * S, (H - 4) * S], radius=40 * S, fill=PANEL, outline=RIM, width=3 * S)
    return img


def cell(img, x, y, i=0, j=0, size=CELL):
    d = ImageDraw.Draw(img)
    color = CELL_A if (i + j) % 2 == 0 else CELL_B
    d.rounded_rectangle([x * S, y * S, (x + size - 4) * S, (y + size - 4) * S], radius=12 * S, fill=color)


def glow(img, cx, cy, r, color=(255, 236, 150), alpha=150):
    # blur only the alpha mask (blurring RGBA over transparent black leaves a dark fringe)
    mask = Image.new("L", img.size, 0)
    ImageDraw.Draw(mask).ellipse([(cx - r) * S, (cy - r) * S, (cx + r) * S, (cy + r) * S], fill=alpha)
    mask = mask.filter(ImageFilter.GaussianBlur(r * S * 0.35))
    layer = Image.new("RGBA", img.size, color + (0,))
    layer.putalpha(mask)
    img.alpha_composite(layer)


def put(img, path, cx, cy, size=GEM, alpha=1.0):
    s = sprite(path, size * S)
    if alpha < 1.0:
        s = s.copy()
        s.putalpha(s.getchannel("A").point(lambda a: int(a * alpha)))
    img.alpha_composite(s, (int((cx - size / 2) * S), int((cy - size / 2) * S)))


def gem_at(img, kind, cx, cy, overlay=None, size=GEM):
    if overlay == "colorbomb":
        put(img, special("colorbomb"), cx, cy, size)
        return
    put(img, gem(kind), cx, cy, size)
    if overlay:
        put(img, special(overlay), cx, cy, size)


def row_of_cells(img, x0, y0, n, size=CELL, start=0):
    centers = []
    for k in range(n):
        x = x0 + k * size
        cell(img, x, y0, k + start, 0, size)
        centers.append((x + (size - 4) / 2, y0 + (size - 4) / 2))
    return centers


def arrow(img, x0, y0, x1, y1, width=14, head=30, color=(255, 255, 255, 255)):
    """Straight arrow with a dark outline."""
    d = ImageDraw.Draw(img)
    ang = math.atan2(y1 - y0, x1 - x0)
    bx, by = x1 - head * 0.8 * math.cos(ang), y1 - head * 0.8 * math.sin(ang)
    px, py = -math.sin(ang), math.cos(ang)
    hw = head * 0.62
    tri = [(x1, y1), (bx + px * hw, by + py * hw), (bx - px * hw, by - py * hw)]
    for col, grow in ((OUTLINE, 5), (color, 0)):
        d.line([(x0 * S, y0 * S), (bx * S, by * S)], fill=col, width=int((width + grow * 2) * S))
        if grow:
            # outline triangle: push points outwards a little
            cx = sum(p[0] for p in tri) / 3
            cy = sum(p[1] for p in tri) / 3
            pts = [((p[0] + (p[0] - cx) * 0.22) * S, (p[1] + (p[1] - cy) * 0.22) * S) for p in tri]
        else:
            pts = [(p[0] * S, p[1] * S) for p in tri]
        d.polygon(pts, fill=col)


def swap_arrows(img, ax, ay, bx, by, bend=34):
    """Two curved arrows between two cells (a swap)."""
    mx, my = (ax + bx) / 2, (ay + by) / 2
    dx, dy = bx - ax, by - ay
    length = math.hypot(dx, dy)
    nx, ny = -dy / length, dx / length
    for sign, (sx, sy, ex, ey) in ((1, (ax, ay, bx, by)), (-1, (bx, by, ax, ay))):
        cx, cy = mx + nx * bend * sign, my + ny * bend * sign
        pts = []
        for t in [i / 24 for i in range(25)]:
            # quadratic curve from 25% to 75% of the way, bulging to one side
            t2 = 0.2 + t * 0.6
            x = (1 - t2) ** 2 * sx + 2 * (1 - t2) * t2 * cx + t2 ** 2 * ex
            y = (1 - t2) ** 2 * sy + 2 * (1 - t2) * t2 * cy + t2 ** 2 * ey
            pts.append((x, y))
        d = ImageDraw.Draw(img)
        for col, w in ((OUTLINE, 18), ((255, 255, 255, 255), 9)):
            d.line([(x * S, y * S) for x, y in pts[:-3]], fill=col, width=w * S, joint="curve")
        arrow(img, pts[-5][0], pts[-5][1], pts[-1][0], pts[-1][1], width=9, head=26)


def label(img, text, cx, cy, px=46, color=GOLD):
    d = ImageDraw.Draw(img)
    f = font(px)
    d.text((cx * S, cy * S), text, font=f, fill=color, anchor="mm", stroke_width=int(px * 0.12 * S), stroke_fill=OUTLINE)


def sparkle(img, cx, cy, size=120):
    glow(img, cx, cy, size * 0.55, (255, 240, 180), 170)
    put(img, os.path.join(FX, "fx_sparkle.png"), cx, cy, size)


def save(img, name):
    os.makedirs(OUT, exist_ok=True)
    img.resize((W, H), Image.LANCZOS).save(os.path.join(OUT, name))
    print("wrote", name)


# ---------------------------------------------------------------- pages
def page_swap():
    img = new_canvas()
    big = 128
    cy = H / 2 + 4
    lx, rx = W / 2 - 150, W / 2 + 150
    for k, (x, kind) in enumerate(((lx, "heart"), (rx, "star"))):
        cell(img, x - big / 2, cy - big / 2, k, 0, big)
        glow(img, x, cy, 74, alpha=110)
        gem_at(img, kind, x, cy - 2, size=108)
    swap_arrows(img, lx + 72, cy, rx - 72, cy, bend=46)
    save(img, "guide_01_swap.png")


def page_match3():
    img = new_canvas()
    kinds = ["diamond", "heart", "heart", "heart", "star"]
    x0, y0 = (W - 5 * CELL) / 2, 170
    centers = row_of_cells(img, x0, y0, 5)
    for k, (cx, cy) in enumerate(centers):
        if 1 <= k <= 3:
            glow(img, cx, cy, 56)
        gem_at(img, kinds[k], cx, cy)
    label(img, "+1,800", W / 2, 105, 58)
    save(img, "guide_02_match3.png")


def page_from_shape(name, cells, kind, result_overlay, cols, rows, size=CELL):
    """Left: the matching shape (glowing gems in a small grid). Right: the special gem it makes."""
    img = new_canvas()
    grid_w, grid_h = cols * size, rows * size
    x0 = 40 + max(0, (420 - grid_w) / 2)
    y0 = (H - grid_h) / 2
    for j in range(rows):
        for i in range(cols):
            cell(img, x0 + i * size, y0 + j * size, i, j, size)
    for (i, j) in cells:
        cx, cy = x0 + i * size + (size - 4) / 2, y0 + j * size + (size - 4) / 2
        glow(img, cx, cy, size * 0.6, alpha=110)
        gem_at(img, kind, cx, cy, size=int(size * 0.85))
    ax = x0 + grid_w + 18
    arrow(img, ax, H / 2, ax + 78, H / 2)
    rx = ax + 78 + 30 + 60
    cell(img, rx - 58, H / 2 - 58, 0, 0, 120)
    glow(img, rx, H / 2, 78, (255, 246, 200), 150)
    gem_at(img, kind, rx, H / 2, result_overlay, size=104)
    save(img, name)


def page_specials():
    img = new_canvas()
    rows = [(110, ("star", "line_h"), ("heart", None), "BOOM!"),
            (290, ("heart", "bomb"), ("diamond", "line_v"), "COMBO!")]
    for cy, (k1, o1), (k2, o2), word in rows:
        x = 70
        cell(img, x, cy - 46, 0, 0)
        gem_at(img, k1, x + 44, cy - 2, o1)
        cell(img, x + 200, cy - 46, 1, 0)
        gem_at(img, k2, x + 244, cy - 2, o2)
        swap_arrows(img, x + 92, cy - 2, x + 196, cy - 2, bend=22)
        arrow(img, x + 312, cy - 2, x + 380, cy - 2)
        sparkle(img, x + 430, cy - 4, 112)
        label(img, word, x + 548, cy - 2, 42)
    save(img, "guide_07_specials.png")


def page_goal():
    img = new_canvas()
    d = ImageDraw.Draw(img)
    # moves box (red) and target box (cream), like the game HUD
    boxes = [((90, 120, 300, 300), (210, 52, 62, 255), "MOVES", "15", (255, 255, 255, 255)),
             ((420, 120, 630, 300), (255, 237, 199, 255), "TARGET", "8,000", (176, 32, 38, 255))]
    for (x0, y0, x1, y1), fill, title, value, tcol in boxes:
        d.rounded_rectangle([x0 * S, y0 * S, x1 * S, y1 * S], radius=26 * S, fill=fill, outline=(255, 214, 102, 255), width=5 * S)
        label(img, title, (x0 + x1) / 2, y0 + 48, 34, (255, 255, 255, 255) if title == "MOVES" else tcol)
        label(img, value, (x0 + x1) / 2, y0 + 118, 64, (255, 255, 255, 255) if title == "MOVES" else tcol)
    glow(img, 360, 210, 70, alpha=120)
    put(img, os.path.join(TEX, "UI", "Icons", "icon_leaderboard.png"), 360, 210, 120)
    save(img, "guide_08_goal.png")


if __name__ == "__main__":
    page_swap()
    page_match3()
    page_from_shape("guide_03_striped.png", [(0, 0), (1, 0), (2, 0), (3, 0)], "star", "line_v", 4, 1)
    page_from_shape("guide_04_gift.png", [(0, 0), (0, 1), (0, 2), (1, 2), (2, 2)], "heart", "bomb", 3, 3, size=88)
    page_from_shape("guide_05_rainbow.png", [(i, 0) for i in range(5)], "diamond", "colorbomb", 5, 1, size=80)
    page_from_shape("guide_06_snowflake.png", [(0, 0), (1, 0), (0, 1), (1, 1)], "circle", "seeker", 2, 2)
    page_specials()
    page_goal()
