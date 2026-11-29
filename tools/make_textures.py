"""Generate Rimfluence's textures (buildings, podcast icon, mod preview).

All three buildings are 3x1, drawn on a square 3x3 canvas (drawSize (3,3)).
Each is drawn once for the North rotation, with its work side (the
side the interaction cell is on) at the bottom, then rotated so every
Graphic_Multi texture shows the work side where RimWorld puts the cell:
    _north: bottom   _east: left   _south: top   _west: right

Run from anywhere:  python tools/make_textures.py   (needs Pillow)
"""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

# Config
REPO_ROOT = Path(__file__).resolve().parent.parent
BUILDING_DIR = REPO_ROOT / "Textures" / "Things" / "Building" / "Rimfluence"
UI_DIR = REPO_ROOT / "Textures" / "UI" / "Rimfluence"
PREVIEW_PATH = REPO_ROOT / "About" / "Preview.png"
CELL_PX = 128          # texture pixels per map cell
SUPERSAMPLE = 4        # draw at 4x, then downscale for smooth edges
FONT_CANDIDATES = ["C:/Windows/Fonts/segoeuib.ttf", "C:/Windows/Fonts/arialbd.ttf", "DejaVuSans-Bold.ttf"]

OUTLINE = (24, 26, 31, 255)
ROTATIONS = {"north": 0, "east": -90, "south": 180, "west": 90}  # PIL angles are counter-clockwise


def canvas(width_px, height_px):
    s = SUPERSAMPLE
    img = Image.new("RGBA", (width_px * s, height_px * s), (0, 0, 0, 0))
    return img, ImageDraw.Draw(img), s


def finish(img, width_px, height_px):
    return img.resize((width_px, height_px), Image.LANCZOS)


def box(d, s, xy, fill, outline=OUTLINE, width=2, radius=6):
    x0, y0, x1, y1 = xy
    d.rounded_rectangle((x0 * s, y0 * s, x1 * s, y1 * s), radius=radius * s, fill=fill, outline=outline, width=width * s)


def ellipse(d, s, xy, fill, outline=OUTLINE, width=2):
    x0, y0, x1, y1 = xy
    d.ellipse((x0 * s, y0 * s, x1 * s, y1 * s), fill=fill, outline=outline, width=width * s)


def line(d, s, points, fill, width):
    d.line([(x * s, y * s) for x, y in points], fill=fill, width=int(width * s), joint="curve")


def add_glow(img, s, xy, color, blur):
    """Soft additive glow under a rectangle (screens, ring light)."""
    glow = Image.new("RGBA", img.size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    x0, y0, x1, y1 = xy
    gd.rectangle((x0 * s, y0 * s, x1 * s, y1 * s), fill=color)
    glow = glow.filter(ImageFilter.GaussianBlur(blur * s))
    img.alpha_composite(glow)


def drop_shadow(img, s, xy, radius, offset=(0, 0), alpha=90):
    shadow = Image.new("RGBA", img.size, (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    x0, y0, x1, y1 = xy
    ox, oy = offset
    sd.rounded_rectangle(((x0 + ox) * s, (y0 + oy) * s, (x1 + ox) * s, (y1 + oy) * s), radius=radius * s, fill=(0, 0, 0, alpha))
    shadow = shadow.filter(ImageFilter.GaussianBlur(4 * s))
    img.alpha_composite(shadow)


# ---- Streamer computer: 3x1 footprint, drawn on a square 3x3 canvas ----------

def draw_streamer_computer():
    size = CELL_PX * 3
    img, d, s = canvas(size, size)
    top, bottom = CELL_PX + 8, 2 * CELL_PX - 6           # desk spans the middle row
    left, right = 6, size - 6

    drop_shadow(img, s, (left, top, right, bottom), 10)
    d = ImageDraw.Draw(img)
    box(d, s, (left, top, right, bottom), (58, 62, 72, 255), radius=10, width=3)
    box(d, s, (left + 6, top + 6, right - 6, top + 22), (70, 75, 86, 255), outline=None, radius=6)  # back lip highlight

    # Three monitors on the back edge, screens facing the work side (down).
    monitors = [(28, top + 10, 128, top + 34), (140, top + 6, 244, top + 34), (256, top + 10, 356, top + 34)]
    for x0, y0, x1, y1 in monitors:
        add_glow(img, s, (x0 + 6, y1, x1 - 6, y1 + 20), (90, 170, 255, 120), 9)
    d = ImageDraw.Draw(img)
    for x0, y0, x1, y1 in monitors:
        cx = (x0 + x1) // 2
        ellipse(d, s, (cx - 10, y0 - 6, cx + 10, y0 + 6), (40, 42, 48, 255), width=2)  # stand base
        box(d, s, (x0, y0, x1, y1), (32, 34, 40, 255), radius=4, width=2)
        box(d, s, (x0 + 4, y1 - 7, x1 - 4, y1 - 2), (130, 210, 255, 255), outline=None, radius=2)  # lit screen edge
    ellipse(d, s, (230, top + 9, 238, top + 17), (235, 60, 60, 255), outline=None)  # "live" light

    # Keyboard and mouse at the work side.
    box(d, s, (140, bottom - 46, 244, bottom - 20), (196, 200, 208, 255), radius=4, width=2)
    for row in range(3):
        for col in range(12):
            kx = 146 + col * 8
            ky = bottom - 42 + row * 7
            d.rectangle((kx * s, ky * s, (kx + 5) * s, (ky + 4) * s), fill=(150, 154, 164, 255))
    ellipse(d, s, (256, bottom - 44, 270, bottom - 24), (190, 194, 202, 255), width=2)

    # Boom microphone on the left.
    line(d, s, [(22, top + 14), (60, top + 40), (96, bottom - 40)], (30, 30, 34, 255), 5)
    box(d, s, (86, bottom - 52, 108, bottom - 26), (20, 20, 24, 255), radius=9, width=2)
    for gy in range(bottom - 47, bottom - 30, 4):
        line(d, s, [(90, gy), (104, gy)], (90, 90, 96, 255), 1.2)

    # Ring light on the right.
    add_glow(img, s, (318, top + 40, 366, top + 88), (255, 230, 200, 110), 10)
    d = ImageDraw.Draw(img)
    ellipse(d, s, (318, top + 40, 366, top + 88), (255, 244, 228, 255), width=2)
    ellipse(d, s, (328, top + 50, 356, top + 78), (58, 62, 72, 255), width=2)

    # LED strip along the front edge.
    add_glow(img, s, (left + 14, bottom - 7, right - 14, bottom - 3), (170, 90, 255, 160), 5)
    d = ImageDraw.Draw(img)
    box(d, s, (left + 14, bottom - 7, right - 14, bottom - 3), (190, 120, 255, 255), outline=None, radius=2)

    return finish(img, size, size)


# ---- Desks: 3x1 footprint, same square 3x3 canvas and frame as the computer --

def desk_frame(color, grain):
    """Long desk across the middle row of a 3x3 canvas; work side at the bottom."""
    size = CELL_PX * 3
    img, d, s = canvas(size, size)
    x0, y0 = 6, CELL_PX + 8
    x1, y1 = size - 6, 2 * CELL_PX - 6
    drop_shadow(img, s, (x0, y0, x1, y1), 10)
    d = ImageDraw.Draw(img)
    box(d, s, (x0, y0, x1, y1), color, radius=10, width=3)
    for gy in range(y0 + 12, y1 - 6, 11):
        line(d, s, [(x0 + 10, gy), (x1 - 10, gy + 2)], grain, 1.2)
    return img, d, s, (x0, y0, x1, y1)


def draw_manager_desk():
    img, d, s, (x0, y0, x1, y1) = desk_frame((156, 110, 68, 255), (136, 94, 56, 255))
    # Left: report with a rising bar chart, and a planner page.
    box(d, s, (x0 + 18, y0 + 14, x0 + 74, y0 + 74), (240, 238, 230, 255), radius=3, width=2)
    for i, h in enumerate((14, 22, 30, 40)):
        d.rectangle(((x0 + 26 + i * 11) * s, (y0 + 66 - h) * s, (x0 + 33 + i * 11) * s, (y0 + 66) * s), fill=(70, 170, 90, 255))
    box(d, s, (x0 + 86, y0 + 20, x0 + 132, y0 + 70), (250, 248, 238, 255), radius=3, width=2)
    d.rectangle(((x0 + 86) * s, (y0 + 20) * s, (x0 + 132) * s, (y0 + 30) * s), fill=(210, 70, 70, 255))
    for gy in range(y0 + 36, y0 + 66, 8):
        for gx in range(x0 + 92, x0 + 128, 9):
            d.rectangle((gx * s, gy * s, (gx + 5) * s, (gy + 4) * s), fill=(190, 186, 176, 255))
    # Centre: open laptop, screen bar at the back facing the work side.
    box(d, s, (148, y0 + 10, 236, y0 + 22), (40, 42, 50, 255), radius=3, width=2)
    box(d, s, (152, y0 + 17, 232, y0 + 20), (130, 210, 255, 255), outline=None, radius=1)
    box(d, s, (148, y0 + 24, 236, y0 + 70), (176, 180, 190, 255), radius=4, width=2)
    for row in range(3):
        for col in range(9):
            kx, ky = 156 + col * 8, y0 + 30 + row * 7
            d.rectangle((kx * s, ky * s, (kx + 5) * s, (ky + 4) * s), fill=(140, 144, 154, 255))
    box(d, s, (178, y0 + 54, 206, y0 + 66), (150, 154, 164, 255), outline=None, radius=2)
    # Right: desk phone, coffee mug and a potted plant.
    box(d, s, (256, y0 + 26, 292, y0 + 62), (36, 38, 44, 255), radius=5, width=2)
    box(d, s, (262, y0 + 32, 286, y0 + 44), (110, 190, 250, 255), outline=None, radius=2)
    for i in range(3):
        ellipse(d, s, (263 + i * 8, y0 + 49, 268 + i * 8, y0 + 54), (150, 150, 160, 255), outline=None)
    ellipse(d, s, (304, y0 + 40, 326, y0 + 62), (230, 90, 70, 255), width=2)
    ellipse(d, s, (309, y0 + 45, 321, y0 + 57), (80, 50, 30, 255), outline=None)
    ellipse(d, s, (336, y0 + 12, 368, y0 + 44), (190, 120, 80, 255), width=2)
    for dx, dy in ((-8, -6), (8, -6), (0, -11), (-9, 5), (9, 5), (0, 0)):
        ellipse(d, s, (352 + dx - 7, y0 + 28 + dy - 7, 352 + dx + 7, y0 + 28 + dy + 7), (70, 160, 80, 255), width=1)
    return finish(img, CELL_PX * 3, CELL_PX * 3)


def draw_editor_desk():
    img, d, s, (x0, y0, x1, y1) = desk_frame((88, 92, 104, 255), (78, 82, 94, 255))
    left_screen = (44, y0 + 8, 182, y0 + 28)
    right_screen = (202, y0 + 8, 340, y0 + 28)
    for sx0, sy0, sx1, sy1 in (left_screen, right_screen):
        add_glow(img, s, (sx0 + 8, sy1, sx1 - 8, sy1 + 18), (120, 200, 255, 110), 8)
    d = ImageDraw.Draw(img)
    # Studio speakers at both back corners.
    for sx in (x0 + 10, x1 - 32):
        box(d, s, (sx, y0 + 8, sx + 22, y0 + 34), (30, 30, 34, 255), radius=3, width=2)
        ellipse(d, s, (sx + 5, y0 + 15, sx + 17, y0 + 27), (70, 70, 78, 255), width=1)
    # Left monitor: preview frame with a play button.
    box(d, s, left_screen, (30, 32, 38, 255), radius=3, width=2)
    box(d, s, (50, y0 + 18, 176, y0 + 25), (80, 140, 220, 255), outline=None, radius=1)
    d.polygon([(108 * s, (y0 + 18) * s), (108 * s, (y0 + 25) * s), (117 * s, (y0 + 21.5) * s)], fill=(240, 240, 245, 255))
    # Right monitor: colourful edit timeline.
    box(d, s, right_screen, (30, 32, 38, 255), radius=3, width=2)
    clips = [(232, 90, 90), (250, 190, 70), (90, 200, 120), (90, 160, 250), (190, 110, 240), (240, 140, 90)]
    span = (right_screen[2] - right_screen[0] - 12) / len(clips)
    for i, c in enumerate(clips):
        cx0 = right_screen[0] + 6 + i * span
        d.rectangle((cx0 * s, (y0 + 18) * s, (cx0 + span - 2) * s, (y0 + 25) * s), fill=c + (255,))
    # Work side: headphones, keyboard, mouse and a jog wheel.
    d.arc((72 * s, (y0 + 38) * s, 112 * s, (y0 + 76) * s), 180, 360, fill=(30, 30, 34, 255), width=4 * s)
    ellipse(d, s, (68, y0 + 52, 80, y0 + 70), (200, 60, 70, 255), width=2)
    ellipse(d, s, (104, y0 + 52, 116, y0 + 70), (200, 60, 70, 255), width=2)
    box(d, s, (140, y1 - 44, 244, y1 - 18), (196, 200, 208, 255), radius=4, width=2)
    for row in range(3):
        for col in range(12):
            kx, ky = 146 + col * 8, y1 - 40 + row * 7
            d.rectangle((kx * s, ky * s, (kx + 5) * s, (ky + 4) * s), fill=(150, 154, 164, 255))
    ellipse(d, s, (254, y1 - 42, 268, y1 - 22), (190, 194, 202, 255), width=2)
    ellipse(d, s, (284, y1 - 50, 320, y1 - 14), (36, 38, 44, 255), width=2)
    ellipse(d, s, (296, y1 - 38, 308, y1 - 26), (150, 150, 160, 255), outline=None)
    return finish(img, CELL_PX * 3, CELL_PX * 3)


# ---- Podcast command icon -----------------------------------------------------

def draw_podcast_icon():
    size = 128
    img, d, s = canvas(size, size)
    pale = (236, 236, 242, 255)
    box(d, s, (44, 12, 84, 78), pale, radius=20, width=4)
    for gy in range(26, 70, 9):
        line(d, s, [(52, gy), (76, gy)], (120, 120, 132, 255), 3)
    d.arc((30 * s, 30 * s, 98 * s, 96 * s), 0, 180, fill=pale, width=7 * s)
    line(d, s, [(64, 96), (64, 112)], pale, 7)
    box(d, s, (40, 110, 88, 118), pale, radius=3, width=3)
    ellipse(d, s, (92, 10, 118, 36), (235, 60, 60, 255), width=3)
    return finish(img, size, size)


# ---- Ticket inbox command icon ---------------------------------------------------

def draw_tickets_icon():
    size = 128
    img, d, s = canvas(size, size)
    pale = (236, 236, 242, 255)
    ink = (120, 120, 132, 255)
    # Back ticket, offset up and right, then the front ticket over it.
    box(d, s, (26, 22, 120, 76), (196, 196, 206, 255), radius=8, width=4)
    box(d, s, (8, 44, 104, 104), pale, radius=8, width=4)
    # Notches on both short sides of the front ticket (punched out).
    for cx in (8, 104):
        d.ellipse(((cx - 9) * s, 65 * s, (cx + 9) * s, 83 * s), fill=(0, 0, 0, 0), outline=OUTLINE, width=4 * s)
        d.ellipse(((cx - 7) * s, 67 * s, (cx + 7) * s, 81 * s), fill=(0, 0, 0, 0))
    # Tear-off line and text lines.
    for gy in range(52, 100, 9):
        line(d, s, [(34, gy), (34, gy + 4)], ink, 3)
    for gy, x1 in ((60, 92), (72, 84), (84, 90)):
        line(d, s, [(44, gy), (x1, gy)], ink, 4)
    ellipse(d, s, (94, 6, 120, 32), (235, 60, 60, 255), width=3)
    return finish(img, size, size)


# ---- Mod preview -----------------------------------------------------------------

def load_font(size):
    for candidate in FONT_CANDIDATES:
        try:
            return ImageFont.truetype(candidate, size)
        except OSError:
            continue
    return ImageFont.load_default()


def draw_preview(computer, manager, editor):
    w, h = 640, 360
    img = Image.new("RGBA", (w, h), (0, 0, 0, 255))
    d = ImageDraw.Draw(img)
    for y in range(h):
        t = y / h
        d.line((0, y, w, y), fill=(int(36 + 30 * t), int(24 + 10 * t), int(58 + 40 * t), 255))
    # Each texture is a 3x3 canvas with the 3x1 building in its middle third.
    img.alpha_composite(computer.resize((300, 300), Image.LANCZOS), (170, 25))
    img.alpha_composite(manager.resize((264, 264), Image.LANCZOS), (24, 150))
    img.alpha_composite(editor.resize((264, 264), Image.LANCZOS), (352, 150))
    d = ImageDraw.Draw(img)
    title = load_font(58)
    sub = load_font(22)
    d.text((w // 2, 46), "Rimfluence", font=title, fill=(255, 255, 255, 255), anchor="mm")
    d.text((w // 2, 92), "Run an influencer house", font=sub, fill=(220, 200, 255, 255), anchor="mm")
    return img.convert("RGB")


def save_rotations(base, name):
    for suffix, angle in ROTATIONS.items():
        base.rotate(angle, resample=Image.BICUBIC).save(BUILDING_DIR / f"{name}_{suffix}.png")


def main():
    BUILDING_DIR.mkdir(parents=True, exist_ok=True)
    UI_DIR.mkdir(parents=True, exist_ok=True)
    computer = draw_streamer_computer()
    manager = draw_manager_desk()
    editor = draw_editor_desk()
    save_rotations(computer, "StreamerComputer")
    save_rotations(manager, "ManagerDesk")
    save_rotations(editor, "EditorDesk")
    draw_podcast_icon().save(UI_DIR / "Podcast.png")
    draw_tickets_icon().save(UI_DIR / "Tickets.png")
    draw_preview(computer, manager, editor).save(PREVIEW_PATH)
    print("Textures written to", BUILDING_DIR, "and", UI_DIR, "; preview at", PREVIEW_PATH)


if __name__ == "__main__":
    main()
