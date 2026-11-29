"""Combines the two-people icon with the circular arrows (clock removed) into the Turn Queue icon.

Run: python make_icon.py <people.png> <arrows.png>   (needs Pillow). Writes next to this file:
turn_queue_icon_white.png (for tinting in Unity), turn_queue_icon_black.png, and a preview.
"""
import os, sys
from PIL import Image, ImageChops, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
PEOPLE_WIDTH = 0.58     # people width as a share of the canvas: fills the ring without touching the arrows
CLEAR_RADIUS = 175      # everything inside this radius of the arrows image (the clock) is erased

people = Image.open(sys.argv[1]).convert('RGBA')
arrows = Image.open(sys.argv[2]).convert('RGBA')
size = arrows.size[0]

# Remove the clock from the middle of the arrows.
mask = Image.new('L', arrows.size, 255)
c = size / 2
ImageDraw.Draw(mask).ellipse((c - CLEAR_RADIUS, c - CLEAR_RADIUS, c + CLEAR_RADIUS, c + CLEAR_RADIUS), fill=0)
alpha = Image.composite(arrows.getchannel('A'), Image.new('L', arrows.size, 0), mask)

# Crop the people to their shape, scale them to fit the ring, and centre them.
people = people.crop(people.getchannel('A').getbbox())
w = round(size * PEOPLE_WIDTH)
h = round(people.height * w / people.width)
people = people.resize((w, h), Image.LANCZOS)
layer = Image.new('L', arrows.size, 0)
layer.paste(people.getchannel('A'), ((size - w) // 2, (size - h) // 2))
alpha = ImageChops.lighter(alpha, layer)

for name, rgb in (('white', (255, 255, 255)), ('black', (0, 0, 0))):
    out = Image.new('RGBA', arrows.size, rgb + (0,))
    out.putalpha(alpha)
    out.save(os.path.join(HERE, f'turn_queue_icon_{name}.png'))

# Preview: gold on a dark panel, at full size and at the in-game sizes (48 and 64 px).
gold = Image.new('RGBA', arrows.size, (219, 178, 97, 0)); gold.putalpha(alpha)
sheet = Image.new('RGBA', (size + 64 + 48 + 48, size), (28, 27, 25, 255))
sheet.paste(gold, (0, 0), gold)
for i, s in enumerate((64, 48)):
    small = gold.resize((s, s), Image.LANCZOS)
    sheet.paste(small, (size + 16 + i * 80, size // 2 - s // 2), small)
sheet.save(os.path.join(HERE, '_preview.png'))
