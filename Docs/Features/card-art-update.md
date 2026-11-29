# Card art update (2026-11-29)

## What changed

All 22 card fronts in `Assets/Art/Sprites/Cards/Fronts/` were replaced with the team's new set.

## How

- **Source:** a folder of 17 PDFs and 5 PNGs from the team (Downloads/cards). Checked first: all 22 Major
  Arcana present, one file each, no duplicates (an earlier copy had Death missing and two Moon / two Sun files).
- **Converted** the PDFs with PyMuPDF at 1 pt = 1 px, so every card is **2600 x 3640** (the PDF page size,
  and the size of the 5 PNGs). Renamed to the game's file names (`the_fool.png`, `hanged_man.png`, ...).
- **Hermit fix:** `THE HERMIT NEW NEW NEW.png` had a 26x78 px patch of nearly transparent pixels (alpha 0-5)
  on the black outline of the hand holding the lantern, an export slip. Their colour was already black, so the
  image was flattened to opaque RGB, which restores the outline. All cards are now opaque RGB.
- **Installed in place** over the old PNGs, so GUIDs and the `CardArtLibrary` links are unchanged.

## Import settings changed (and why)

The fronts import as **Sprite Mode: Multiple** with one sprite rect covering the old 7223 x 10112 image, and
`CardArtLibrary` points at that sub-sprite's ID. The new images are smaller, so in each `.meta`:
- the sprite rect went from 7223 x 10112 to **2600 x 3640** (same 5:7 shape), keeping its sprite ID;
- **pixels per unit 100 → 36** (100 x 2600 / 7223), so each sprite keeps the same size in Unity units.

Max texture size is 2048 as before, so the in-game resolution is unchanged (both sets were downscaled to 2048
tall on import).

## Undo

The old art is in git: `git checkout -- Assets/Art/Sprites/Cards/Fronts`.
