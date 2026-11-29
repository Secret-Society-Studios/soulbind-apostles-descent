"""Draws the v2 menu buttons and panel frame (thicker bezels, matte buttons).

Run: python make_frames.py   (needs Pillow). Writes the PNGs next to this file.
Buttons: 48x16, 9-slice border 6. Panel: 32x32, border 8. Same sizes and borders as v1,
so the game files can be overwritten in place with no .meta or code change.
"""
import os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))

def rgb(h):
    h = h.lstrip('#')
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (255,)

OUTLINE = rgb('100f0d')
CLEAR = (0, 0, 0, 0)

def corner_sum(x, y, w, h):
    # Distance along both axes into the nearest corner, for notching corners.
    return min(x, w - 1 - x) + min(y, h - 1 - y)

def frame(w, h, band, light, dark, inner_light, inner_dark, face, notch_clear, notch_outline,
          pressed=False, outline=1):
    img = Image.new('RGBA', (w, h), CLEAR)
    px = img.load()
    for y in range(h):
        for x in range(w):
            s = corner_sum(x, y, w, h)
            if s <= notch_clear:
                continue
            d_lt = min(x, y)                      # distance to top or left edge
            d_rb = min(w - 1 - x, h - 1 - y)      # distance to bottom or right edge
            d = min(d_lt, d_rb)
            if d < outline or s <= notch_outline:
                px[x, y] = OUTLINE
                continue
            lit = d_lt <= d_rb                    # top/left side of the bevel
            if pressed:
                lit = not lit                     # a pressed button's bevel is inverted
            b = d - outline                       # 0-based step into the bezel
            if b < band:
                px[x, y] = light[b] if lit else dark[b]
            elif b == band:
                px[x, y] = inner_light if lit else inner_dark
            else:
                px[x, y] = face
    return img

def button(light, dark, face, pressed=False, stud=None):
    # 2 px outline + 2 px bezel + 1 px inner line = 5 px, inside the 6 px 9-slice border.
    band = 2
    img = frame(48, 16, band, [light] * band, [dark] * band, OUTLINE, OUTLINE, face,
                notch_clear=0, notch_outline=3, pressed=pressed, outline=2)
    px = img.load()
    if pressed:
        # The face reads as pushed in: a shadow row under the top bevel.
        for x in range(5, 43):
            px[x, 5] = OUTLINE
    if stud:
        # A matte 2x2 bolt set into the side bands (no glint), in the rows the 9-slice never stretches.
        for sx in (2, 44):
            for dy in (0, 1):
                for dx in (0, 1):
                    px[sx + dx, 7 + dy] = stud[1] if (dx == 1 and dy == 1) else stud[0]
    return img

def panel():
    gold_hi, gold, bronze, bronze_dk = rgb('dbb261'), rgb('8a6d3b'), rgb('5a4628'), rgb('3a2e1c')
    img = frame(32, 32, 3,
                light=[gold_hi, gold, gold],          # the shiny top/left edge stays on the frame
                dark=[bronze_dk, bronze, bronze],
                inner_light=rgb('282820'), inner_dark=OUTLINE, face=rgb('1c1b19'),
                notch_clear=1, notch_outline=3)
    px = img.load()
    # Diamond ornaments in each corner with a bright gem, inside the 8 px 9-slice corners.
    for cx, cy in ((6, 6), (25, 6), (6, 25), (25, 25)):
        for dx, dy in ((0, -1), (-1, 0), (1, 0), (0, 1)):
            px[cx + dx, cy + dy] = gold
        px[cx, cy] = rgb('ffdb80')
    return img

GOLD, GOLD_HI, BRONZE, BRONZE_DK, BRONZE_DEEP = (rgb(c) for c in
    ('8a6d3b', 'dbb261', '5a4628', '3a2e1c', '2a2014'))
STONE, STONE_DK, INK = rgb('2d2b27'), rgb('1c1b19'), rgb('141310')
STUD_DARK = (BRONZE_DK, OUTLINE)
STUD_GOLD = (BRONZE, BRONZE_DK)

FILES = {
    'menu_button_primary_normal.png':    button(GOLD, BRONZE, STONE, stud=STUD_DARK),
    'menu_button_primary_hover.png':     button(GOLD_HI, GOLD, STONE, stud=STUD_GOLD),
    'menu_button_primary_pressed.png':   button(GOLD, BRONZE, STONE_DK, pressed=True, stud=STUD_DARK),
    'menu_button_secondary_normal.png':  button(BRONZE, BRONZE_DK, STONE_DK),
    'menu_button_secondary_hover.png':   button(GOLD, BRONZE, STONE_DK),
    'menu_button_secondary_pressed.png': button(BRONZE, BRONZE_DEEP, INK, pressed=True),
    'menu_panel_frame.png':              panel(),
}

def nine_slice(img, border, w, h):
    # A plain 9-slice stretch, to preview the art at menu sizes.
    sw, sh = img.size
    out = Image.new('RGBA', (w, h), CLEAR)
    xs = [(0, border, 0, border), (border, sw - border, border, w - border), (sw - border, sw, w - border, w)]
    ys = [(0, border, 0, border), (border, sh - border, border, h - border), (sh - border, sh, h - border, h)]
    for sx0, sx1, dx0, dx1 in xs:
        for sy0, sy1, dy0, dy1 in ys:
            if dx1 > dx0 and dy1 > dy0:
                out.paste(img.crop((sx0, sy0, sx1, sy1)).resize((dx1 - dx0, dy1 - dy0), Image.NEAREST), (dx0, dy0))
    return out

if __name__ == '__main__':
    for name, img in FILES.items():
        img.save(os.path.join(HERE, name))
    # Preview: buttons at 96x16 and the panel at 64x48, all drawn at 4x on a dark backdrop.
    names = [n for n in FILES if 'button' in n]
    sheet = Image.new('RGBA', (2 * 104 + 8, 3 * 22 + 8 + 56), rgb('0b0a09'))
    for i, n in enumerate(names):
        col, row = (0 if 'primary' in n else 1), ('normal', 'hover', 'pressed').index(n.split('_')[-1][:-4])
        sheet.paste(nine_slice(FILES[n], 6, 96, 16), (8 + col * 104, 8 + row * 22), FILES[n] and nine_slice(FILES[n], 6, 96, 16))
    p = nine_slice(FILES['menu_panel_frame.png'], 8, 64, 48)
    sheet.paste(p, (8, 74), p)
    sheet.resize((sheet.width * 4, sheet.height * 4), Image.NEAREST).save(os.path.join(HERE, '_preview_4x.png'))
