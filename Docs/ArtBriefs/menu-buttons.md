# Art brief: main menu buttons and frames (pixel art)

**Goal:** replace the flat orange and grey rectangles with pixel-art frames that match the logo: chunky pixels,
a dark outline, antique gold trim. The menu should look like one piece from the logo down.
**Status:** draft brief, 2026-11-28. The artist (you) draws the frames; code wiring is ready (slots exist).

**Starter PNGs (2026-11-28):** `menu-buttons/` next to this file holds code-drawn versions of all 7 frames, made
exactly to this brief (sizes, borders, palette), plus `_preview_3x.png` showing them stretched to menu width at 3x.
They're a base to paint over or to use as-is.

**Delivered (2026-11-29):** the team's drawn versions replaced these files and are now in the game. See
`Docs/Features/menu-button-art.md`.

## What to draw

| # | File (overwrite in place to keep its GUID) | UiSkin slot | Art size | 9-slice border (L,B,R,T) | Used for |
|---|---|---|---|---|---|
| 1 | `Assets/Art/UI/Buttons/default_ember.png` | `menuButton` | 48 x 16 | 6,6,6,6 | Primary: PLAY, Multiplayer |
| 2 | *(new)* `menu_button_primary_hover.png` | `menuButtonHighlighted` | 48 x 16 | 6,6,6,6 | Primary, hovered or focused |
| 3 | *(new)* `menu_button_primary_pressed.png` | `menuButtonPressed` | 48 x 16 | 6,6,6,6 | Primary, pressed |
| 4 | `Assets/Art/UI/Buttons/default_gray.png` | `secondaryButton` | 48 x 16 | 6,6,6,6 | Secondary: Tutorial, Quit, Back |
| 5 | *(new)* `menu_button_secondary_hover.png` | `secondaryButtonHighlighted` | 48 x 16 | 6,6,6,6 | Secondary, hovered |
| 6 | *(new)* `menu_button_secondary_pressed.png` | `secondaryButtonPressed` | 48 x 16 | 6,6,6,6 | Secondary, pressed |
| 7 | `Assets/Art/UI/Panels/ui_frame.png` | `menuPanel` / `menuFrame` | 32 x 32 | 8,8,8,8 | Popups, the profile card, the icon tiles (Collections, Avatar, Settings) |

The slots for 2, 3, 5 and 6 already point at older files. Either overwrite those files, or add new ones and say
so, and I'll repoint the slots.

## Look

**Shared for all buttons:**
- A **1 px outer outline** in near-black `#100F0D`, like the logo's dark edges.
- A **2-tone bevel**: 1 px light on the top and left edges, 1 px dark on the bottom and right, so it reads as a
  raised stone tablet.
- Corners **notched**, not rounded: cut 1-2 px off each corner. Rounded corners look vector, not pixel.
- The **centre must be flat** (one colour, or a stretchable 1-pixel pattern), because the 9-slice stretches it to
  any width. Put all detail in the borders.

**Primary (normal):**
- Fill: dark stone `#2D2B27`.
- Trim: a 2 px **antique gold band** inside the outline, `#8A6D3B` with `#DBB261` highlights on the top edge.
- Optional: a tiny gold rivet or gem at the left and right middle of the border (inside the 6 px border, so it
  doesn't stretch).

**Primary (hover):**
- Trim brightened to `#DBB261` / `#FFDB80`.
- An optional 1 px outer glow in `#FFDB80` at 50% (still inside the canvas).

**Primary (pressed):**
- The whole face 1 px lower, so the top bevel shrinks.
- Fill slightly darker, `#1C1B19`.
- Trim `#8A6D3B`.

**Secondary (normal / hover / pressed):**
- The same shape as primary, but quieter: fill `#1C1B19`, trim **bronze** `#5A4628` instead of gold.
- Hover brightens the trim to `#8A6D3B`.

**Panel frame (7):**
- The same outline, bevel and gold trim, with a dark fill `#1C1B19`.
- Corner ornaments are welcome (they stay fixed in the 8 px corners).

Palette reference: `Docs/ArtBible.md`. The logo's gold gradient (orange to yellow on "APOSTLE'S DESCENT") can be
echoed in the primary trim highlights.

```
 primary, 48x16, 6 px borders (# outline, G gold trim, . fill, ^ light bevel, v dark bevel)
   ##############################################
  #GGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGG#
 #G^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^G#
 #G^...........................................vG#
 #G^...........  (flat, stretched)  ...........vG#
 #G^...........................................vG#
 #GvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvG#
  #GGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGG#
   ##############################################
```

## Scale (why 16 px tall)

Menu buttons are about **50 canvas px tall** on the 1920x1080 canvas. Drawn at **3x** (each art pixel = 3 canvas
pixels), a 16 px tall frame lands at 48-50 px, so the pixels stay big and crisp like the logo's. Keep border
details on whole pixels; there is no anti-aliasing in pixel art.

## Import settings (each file)

- Texture Type **Sprite (2D and UI)**, Sprite Mode **Single** (new PNGs often import as Multiple; switch it).
- Filter **Point**, Compression **None**, Pixels Per Unit **100**, Mesh Type **Full Rect**.
- Set the **Border** in the Sprite Editor to the values in the table.

## Code side (I do this once you deliver)

- Menu buttons use their art with `pixelsPerUnitMultiplier = 1` today, so a 6 px border shows as 6 canvas px.
  For the 3x look I'll set the menu button and panel art to a pixel scale of 3 (multiplier 1/3), and check that
  text padding clears the 6 px x 3 = 18 px border.
- Button labels are Playfair Display SC (serif). With pixel frames, it's worth trying **Silkscreen** on the menu
  buttons so they match the logo. That's one line in `UiKit.ApplyTypography`; your call after you see them.
- Hover and pressed sprites are already swapped in by `UiKit.StyleButton` when the slots are set.
