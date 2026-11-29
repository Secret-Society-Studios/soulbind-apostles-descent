"""Preview: what the 128x128 UI icons would look like as pixel art.

Run from the repo root: python Docs/ArtBriefs/pixel-icon-preview/make_preview.py
For each icon it shows the original, then auto-converted versions at 16 and 24 px, drawn at 3x and 2x
(48 px each, about their size on the HUD). The conversion is: box-shrink, alpha forced to on/off at 50%,
colours reduced to 6. This is only a starting point: real pixel art would still be cleaned up by hand.
"""
import os
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ICONS = [
    ('chat', 'Assets/Art/UI/InGame/chat_icon.png'),
    ('menu', 'Assets/Art/UI/InGame/menu_icon.png'),
    ('re-center', 'Assets/Art/UI/InGame/re-center_icon.png'),
    ('avatar', 'Assets/Art/UI/MainMenu/Icons/avatar_icon.png'),
    ('collection', 'Assets/Art/UI/MainMenu/Icons/collection_icon.png'),
    ('settings', 'Assets/Art/UI/MainMenu/Icons/settings_icon.png'),
    ('turn queue', 'Docs/ArtBriefs/turn-queue-icon/turn_queue_icon_white_128.png'),
]
SIZES = (16, 24)
SHOW = 48            # every version is drawn 48 px tall, like on the HUD
ZOOM = 3             # the whole sheet is enlarged so the pixels are easy to see
BG, PANEL, TEXT = (16, 15, 13, 255), (28, 27, 25, 255), (217, 201, 168, 255)

def pixelate(img, size):
    small = img.resize((size, size), Image.BOX)
    alpha = small.getchannel('A').point(lambda a: 255 if a >= 128 else 0)
    rgb = small.convert('RGB').quantize(colors=6, method=Image.Quantize.MEDIANCUT).convert('RGB')
    out = rgb.convert('RGBA')
    out.putalpha(alpha)
    return out

cols = 1 + len(SIZES)
cell = SHOW + 16
label_w = 90
sheet = Image.new('RGBA', (label_w + cols * cell + 8, 24 + len(ICONS) * cell), BG)
draw = ImageDraw.Draw(sheet)
font = ImageFont.load_default()
for c, title in enumerate(['original 128'] + [f'{s}px x{SHOW // s if SHOW % s == 0 else round(SHOW / s, 1)}' for s in SIZES]):
    draw.text((label_w + c * cell, 6), title, fill=TEXT, font=font)
for r, (name, path) in enumerate(ICONS):
    y = 24 + r * cell
    draw.text((6, y + cell // 2 - 6), name, fill=TEXT, font=font)
    src = Image.open(path).convert('RGBA')
    versions = [src.resize((SHOW, SHOW), Image.LANCZOS)]
    for s in SIZES:
        versions.append(pixelate(src, s).resize((SHOW, SHOW), Image.NEAREST))
    for c, v in enumerate(versions):
        x = label_w + c * cell
        draw.rectangle((x, y, x + SHOW + 8, y + SHOW + 8), fill=PANEL)
        sheet.paste(v, (x + 4, y + 4), v)
sheet.resize((sheet.width * ZOOM, sheet.height * ZOOM), Image.NEAREST).save(os.path.join(HERE, '_preview_3x.png'))
