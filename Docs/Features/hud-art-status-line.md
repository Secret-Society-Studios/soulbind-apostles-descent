# HUD art: no status line

## What changed

The text line under each Apostle's HUD art ("CORRUPTED • SOULS LOCKED", or "OUT" when knocked out) is gone.

## Files

- `Assets/Scripts/UI/ApostleHudArt.cs`: the `_fullStatus` label is no longer created or set.

## Decisions

- **The same information is already on the art:**
  - **Souls locked:** the LOCK badge on the Souls bar.
  - **Corrupted:** the "!" mark on the radial HP ring, which also turns purple.
  - The line repeated it as text and made the HUD busier.
- **Kept:** the "TURN" / "AWAKENED" / "OUT" / "CLICK TO PICK" badge at the top of the panel (`ApostlePanelView`
  `statusText`) is a separate label and stays.

## Known limits

- An eliminated Apostle's HUD art no longer says "OUT" under it. The panel's own "OUT" badge still shows.
