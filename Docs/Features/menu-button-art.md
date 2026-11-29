# Pixel-art menu buttons and panel frame

## What changed

The flat ember and grey button art, and the old panel frame, were replaced with pixel-art frames drawn by the
team to `Docs/ArtBriefs/menu-buttons.md`:
- Primary buttons: dark stone with an antique gold trim and gold studs.
- Secondary buttons: the same shape, but quieter with a bronze trim.
- Each button has normal, hover and pressed images.
- The panel frame has a gold trim and diamond corner ornaments.

On the main menu each art pixel is drawn as a 3x3 block, so the frames look as chunky as the logo.

## How it was made

1. I drew starter PNGs from the brief in code (`Docs/ArtBriefs/menu-buttons/`).
2. The team drew over them on the same grid and saved them back with the same names (2026-11-28/29).
3. Before importing, I checked the drawn files:
   - each is the right size (48x16, panel 32x32);
   - there are no semi-transparent pixels;
   - the corners are transparent.
   - The middles have a light texture. Stretching smears it a little, but it's faint enough not to show
     (see `_preview_3x.png`).
4. I copied them **over the old files in place**, so their GUIDs and UiSkin slots stay the same:

| Drawn file | Game file | UiSkin slot |
|---|---|---|
| `menu_button_primary_normal.png` | `Assets/Art/UI/Buttons/default_ember.png` | `menuButton` |
| `menu_button_primary_hover.png` | `hover_ember.png` | `menuButtonHighlighted` |
| `menu_button_primary_pressed.png` | `pressed_ember.png` | `menuButtonPressed` |
| `menu_button_secondary_normal.png` | `default_gray.png` | `secondaryButton` |
| `menu_button_secondary_hover.png` | `hover_gray.png` | `secondaryButtonHighlighted` |
| `menu_button_secondary_pressed.png` | `pressed_gray.png` | `secondaryButtonPressed` |
| `menu_panel_frame.png` | `Assets/Art/UI/Panels/ui_frame.png` | `menuPanel`, `menuFrame` |

The old art is in git (commit `1b501f8`) if it's ever needed.

## Settings

- **Import:** the button 9-slice borders went from 5 to **6 px**. The panel frame stays at 8. The other
  settings were already right: Single, Point filter, no compression, Full Rect.
- **Scale:** `UiKit.MenuPixelScale = 3`.
  - While the main menu is up (`UiKit.MenuFrames`), skin art uses `pixelsPerUnitMultiplier = 1/3`.
  - So a 6 px button border shows as 18 canvas px, and the panel's 8 px border as 24.
  - Applies to buttons (`StyleButton`), panels (`UseSkinArt`) and frames (`UseFrameArt`).

## Fix: buttons looked stretched (2026-11-29)

- **Problem:** the gold studs sit in the art's **middle rows** (rows 7-8 of 16). A 9-slice stretches the middle rows
  to fill a taller button, so on PLAY (and the square icon tiles) the studs became tall bars. In the match the
  art was at 1x, so the frames looked thin and squashed.
- **Fix:** new `Assets/Scripts/UI/PixelArtFit.cs`. `UiKit.StyleButton` adds it to every button that uses skin art,
  on the menu and in the match.
  - It sets `pixelsPerUnitMultiplier` so the 16 px art is exactly as tall as the button, and updates it when the
    button resizes.
  - Nothing stretches vertically any more, and every art pixel stays square.
  - Only the middle columns stretch, sideways.
- **Trade-off:** a button's pixel size now follows its height. A ~50 px button gets about 3x pixels, and the
  taller PLAY button gets bigger ones (about 4.4x). The 3x `MenuPixelScale` still applies to **panels and
  frames** on the menu.

## Decisions

- **Panels: 3x only on the main menu.** The match uses the same skin slots (`GameButton`, `GamePanel` and
  `GameFrame` fall back to the menu art), so in-game panels show the new frame at **1x**.
  - In-game panels are smaller.
  - In-game **buttons** follow the button's height (see the fix above), so they no longer sit at 1x.
- **Overwrite, don't add files**, so no slot had to be re-pointed (CLAUDE.md: replacing by deleting breaks GUIDs).

## Check

- **Main menu, in Play mode:**
  - PLAY, Multiplayer, Tutorial and Quit buttons, with hover and pressed states;
  - the profile card and the icon tiles;
  - popups (Quit, profile).
- **Small menu buttons:** the ‹ › steppers and the Back arrow. Below 36 px tall, Unity shrinks the borders to
  fit, so their pixels may look uneven.
- **The match:** the new art at 1x. Decide whether it needs 2x.
- **On the phone:** the pixels should look crisp.

## Menu footer icons smaller (2026-11-29)

The Collections, Avatar and Settings tiles (88x72) now have a thicker frame border, about 27 px at that height.
The 44 px icons ran into the gold trim, so they're now **32 px, centred** (`MainMenuView.AddFooterButton`).

## Side fix: menu ember error spam

`MenuAmbience.Tick` threw a NullReferenceException every frame after a script recompile during Play mode: Unity
resets `readonly` arrays while the object lives on. It now skips when its embers are gone. Players never hit this.

## v2: thicker bezels, matte buttons (2026-11-29)

**Asked:** thicker bezels and corners (2 to 4 px), no shine on the buttons, keep the shine on the frame.

- **New PNGs** are code-drawn by `Docs/ArtBriefs/menu-buttons-v2/make_frames.py` (re-run it to tweak colours).
  The previous team-drawn set is kept unchanged in `Docs/ArtBriefs/menu-buttons/` (byte-identical to what was
  in the game), so going back is a copy.
- They were copied **over the game files in place** (same table as above), so GUIDs, slots and `.meta` files
  are untouched. Sizes and 9-slice borders are the same (buttons 48x16 / 6 px, panel 32x32 / 8 px).
- **Buttons:** 1 px outline + a **3 px bezel** + 1 px dark inner line, all inside the 6 px border.
  - Matte: no light top row, no grey sheen on the face, no white glint on the studs. The bevel is only two
    flat tones (top/left lighter, bottom/right darker). The face is one flat colour (no noise texture), so
    stretching can't smear it.
  - Primary studs are now small matte 2x2 bolts set into the side bezel (they had to move out of the face to
    keep the 6 px border).
  - Pressed: the bevel is inverted and the face gets a 1 px shadow row under the top, so it reads as pushed in.
  - Secondary has no studs, as before it is the quieter bronze version.
- **Panel frame:** also a 3 px bezel, and it **keeps its shine**: the outer top/left row is bright gold
  `#DBB261` and the corner diamonds have a bright `#FFDB80` gem. The corner notch is 2 px for a chunkier look.
  The diamonds sit at (6,6) so they stay inside the 8 px corner and never stretch.
- **Why 3 px:** with 16 px tall art, 3 px of bezel leaves a 6 px face, which is still clearly a "slab". 4 px
  would leave 4 px of face and crowd the label; 2 px was the old look.
- Preview: `Docs/ArtBriefs/menu-buttons-v2/_preview_4x.png`.

### v2.1: 2 px outline, 2 px bezel (2026-11-29)

The user asked for a **2 px outline and a 2 px bezel** on the buttons (was 1 px outline + 3 px bezel).
Still 1 px dark inner line, so the frame is 5 px and stays inside the 6 px border (no `.meta` change).
The corner notch grew to match the thicker outline. The bolts now fill the 2 px side bezel. The panel frame is
unchanged (still 1 px outline + 3 px bezel, with its shine). Made by `make_frames.py` (`button()` passes
`outline=2`, `band = 2`), copied over the game files in place again.

### Rolled back (2026-11-29)

The user preferred the team-drawn buttons, so all six button PNGs were copied back from
`Docs/ArtBriefs/menu-buttons/` (in place, same GUIDs). The v2 panel frame (3 px bezel, kept shine) is still in
the game. The v2 files and `make_frames.py` stay in `Docs/ArtBriefs/menu-buttons-v2/` for reference.

## Secondary button recolours: tried and dropped (2026-11-29)

The user asked for a "negative style or other colour" on the secondary buttons (Tutorial, Quit, Back). The
team-drawn secondary art was recoloured in code (each pixel's brightness kept, hue swapped) into four styles:
pewter, oxblood, muted ember and muted pewter. Muted ember and then muted pewter were tried in the game.

**Outcome:** the user chose the original team-drawn gold-bronze secondary buttons. They were copied back in
place from `Docs/ArtBriefs/menu-buttons/` (same GUIDs), and the recolour files and script were deleted.
Red (oxblood) was never installed because the Art Bible reserves red for the Vessel (HP).

## Team remake installed (2026-11-29)

The team redrew the six buttons and added them as new files (`menu_button_primary_*.png`,
`menu_button_secondary_*.png`) in `Assets/Art/UI/Buttons/`. Those imported with the wrong settings
(Sprite Mode Multiple, Bilinear, compressed, no 9-slice border), and nothing pointed at them.
Their art was copied **over** the six slotted files (`default_ember.png` etc.), so the UiSkin links and the
correct import settings (Single, Point, no compression, 6 px border) were kept. The extra `menu_button_*`
files and their `.meta` were then deleted, as the user asked to remove the old buttons. The panel frame was
not remade and is still v2. Backups of earlier versions remain in `Docs/ArtBriefs/menu-buttons/` (team v1)
and `Docs/ArtBriefs/menu-buttons-v2/` (code-drawn v2).
