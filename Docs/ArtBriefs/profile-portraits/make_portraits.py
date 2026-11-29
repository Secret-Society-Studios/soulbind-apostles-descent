"""Cuts the profile pictures (256x256) from the card fronts and the Apostle avatar.

Run from the repo root: python Docs/ArtBriefs/profile-portraits/make_portraits.py
Writes Assets/Resources/ProfilePortraits/*.png and a contact sheet next to this file (_preview.png).
Tune a card's crop in CARDS: (centre x, centre y, side), all as fractions of the card's width/height
(side is a fraction of the width). Overwriting keeps the files' GUIDs, so re-running is safe.
"""
import colorsys, os
from PIL import Image, ImageDraw

ROOT = os.getcwd()
FRONTS = os.path.join(ROOT, 'Assets/Art/Sprites/Cards/Fronts')
AVATAR = os.path.join(ROOT, 'Assets/Art/Avatar')
OUT = os.path.join(ROOT, 'Assets/Resources/ProfilePortraits')  # Resources: loaded by id at runtime
HERE = os.path.dirname(os.path.abspath(__file__))
SIZE = 256

CARDS = {
    'the_fool':         (0.46, 0.29, 0.36),
    'the_magician':     (0.47, 0.17, 0.36),
    'high_priestess':   (0.47, 0.14, 0.36),
    'empress':          (0.45, 0.16, 0.38),
    'the_emperor':      (0.46, 0.15, 0.44),
    'the_hierophant':   (0.48, 0.20, 0.40),
    'the_lovers':       (0.47, 0.17, 0.56),
    'the_chariot':      (0.50, 0.30, 0.56),
    'strength':         (0.55, 0.16, 0.46),
    'hermit':           (0.52, 0.15, 0.38),
    'wheel_of_fortune': (0.47, 0.24, 0.52),
    'justice':          (0.44, 0.23, 0.36),
    'hanged_man':       (0.45, 0.38, 0.40),
    'death':            (0.46, 0.15, 0.44),
    'temperance':       (0.47, 0.20, 0.38),
    'devil':            (0.50, 0.18, 0.40),
    'the_tower':        (0.46, 0.20, 0.48),
    'the_star':         (0.45, 0.27, 0.50),
    'moon':             (0.31, 0.38, 0.42),
    'the_sun':          (0.62, 0.18, 0.38),
    'judgement':        (0.36, 0.14, 0.46),
    'the_world':        (0.46, 0.21, 0.52),
}

# Seat colours (ApostleColors), for tinted versions of the plain grey Apostle.
SEATS = {'red': (0.85, 0.25, 0.25), 'blue': (0.25, 0.50, 0.95), 'green': (0.30, 0.80, 0.40),
         'gold': (0.95, 0.80, 0.20), 'violet': (0.70, 0.40, 0.90), 'orange': (0.95, 0.55, 0.20)}
AVATAR_BG = (22, 21, 19, 255)   # UiKit.Inset, so the transparent sprite sits on a panel tone

def card_portrait(name, cx, cy, side):
    Image.MAX_IMAGE_PIXELS = None
    im = Image.open(os.path.join(FRONTS, name + '.png')).convert('RGB')
    w, h = im.size
    s = side * w
    x0 = min(max(0, cx * w - s / 2), w - s)
    # Keep clear of the card's outer border (about the top 5% and the side 5%).
    x0 = min(max(0.05 * w, x0), 0.95 * w - s)
    y0 = min(max(0.055 * h, cy * h - s / 2), h - s)
    return im.crop((round(x0), round(y0), round(x0 + s), round(y0 + s))).resize((SIZE, SIZE), Image.LANCZOS)

def tint(img, rgb):
    # Recolours the hood's greys with the seat colour, keeping their shading; the black face and white eyes stay.
    out = img.copy()
    px = out.load()
    for y in range(out.height):
        for x in range(out.width):
            r, g, b, a = px[x, y]
            if a == 0:
                continue
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            if s < 0.12 and 0.25 < v < 0.92:
                t = [c * (0.35 + 0.85 * v) for c in rgb]
                px[x, y] = tuple(min(255, round(c * 255)) for c in t) + (a,)
    return out

def avatar_portrait(sprite):
    # Head and shoulders: the top 32x32 of the 32x64 sprite, from the top of the hood, 8x with hard pixels.
    top = sprite.getchannel('A').getbbox()[1]
    head = sprite.crop((0, max(0, top - 2), 32, max(0, top - 2) + 32))
    big = head.resize((SIZE, SIZE), Image.NEAREST)
    bg = Image.new('RGBA', (SIZE, SIZE), AVATAR_BG)
    bg.alpha_composite(big)
    return bg.convert('RGB')

def first(path):
    files = sorted(f for f in os.listdir(path) if f.endswith('.png'))
    return Image.open(os.path.join(path, files[0])).convert('RGBA')

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    made = []
    for name, (cx, cy, side) in CARDS.items():
        img = card_portrait(name, cx, cy, side)
        img.save(os.path.join(OUT, 'card_' + name + '.png')); made.append(('card_' + name, img))
    grey = first(os.path.join(AVATAR, 'Idle'))
    forms = {'apostle': grey,
             'apostle_corrupted': first(os.path.join(AVATAR, 'Corrupted', 'IdleRight')),
             'apostle_severe': first(os.path.join(AVATAR, 'SevereCorrupted', '10+corr_walk-down'))}
    for seat, rgb in SEATS.items():
        forms['apostle_' + seat] = tint(grey, rgb)
    for name, sprite in forms.items():
        img = avatar_portrait(sprite)
        img.save(os.path.join(OUT, name + '.png')); made.append((name, img))

    cell, cols = 132, 8
    rows = (len(made) + cols - 1) // cols
    sheet = Image.new('RGB', (cols * cell, rows * (cell + 14)), (10, 10, 10))
    d = ImageDraw.Draw(sheet)
    for i, (name, img) in enumerate(made):
        x, y = (i % cols) * cell, (i // cols) * (cell + 14)
        sheet.paste(img.resize((128, 128), Image.LANCZOS), (x + 2, y + 2))
        d.text((x + 2, y + 131), name.replace('card_', '')[:20], fill=(217, 201, 168))
    sheet.save(os.path.join(HERE, '_preview.png'))
    print(len(made), 'portraits')
