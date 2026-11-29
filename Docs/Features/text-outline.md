# Text outline helper (and outlines on ember buttons)

## What it does

`TextOutline.Add(text, colour, distance)` (`Assets/Scripts/UI/TextOutline.cs`) gives any TMP text a crisp dark
outline: 8 copies of the text in the outline colour, offset by `distance` px in 8 directions, placed just before
it as siblings (named `TextOutlineCopy`).

**Used on:** every **Primary (ember/orange) button** label, through `UiKit.StyleButton`, with colour (30, 8, 6),
2 px, or 3 px for labels of 28 pt and up. That covers PLAY, Multiplayer, Close buttons, selected tabs and filters,
and the HUD's End Turn and Strike buttons. Restyling a button away from Primary removes the outline, so tabs
toggle correctly.

## Why copies, not TMP's outline

The fonts (Silkscreen, Playfair Display SC) are made into TMP font assets at runtime, and their material doesn't
support TMP's `outlineWidth`. It showed nothing, as on the strike button first. The non-working
`outlineWidth` lines were removed from `UiKit.ApplyTypography`. The strike button's totals use the same copy
technique (`PlayQueue._totalOutline`).

## Keeping in sync

- In `LateUpdate`, the component compares the label's text, font, size, style, alignment, wrapping, overflow,
  autosize, spacing, alpha, enabled state, rect and sibling index with cached values. It updates the copies only
  when something changed, so it costs nothing when nothing changed. A text change strips rich-text tags for the
  copies.
- This covers labels that change at runtime, such as End Turn and "Opponent's turn".
- The copies hide when the label hides, and follow `CanvasGroup` fades because they share its parent.

## Rules for other code

- **Find a button's label with `TextOutline.FindLabel(root)`, not `GetComponentInChildren<TMP_Text>()`.** The
  copies sit before the label, so the plain call returns a copy. `ActionBar` and `DiscardViewer` were switched
  over.
- `TextOutline.IsCopy(text)` identifies a copy. `ApplyTypography` and `StyleButton` skip copies, so they aren't
  restyled into the label's colour. `GothicTheme`'s theme passes are safe too: their colour changes are keyed
  to specific text names, which the copies never have.

## Known limits

- Not yet checked in the Editor on autosized labels (End Turn). The copies use the same autosize settings and
  rect, so they should shrink exactly with it.
