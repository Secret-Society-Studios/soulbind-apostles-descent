# Effect layering on the board (rings under figures, hits under HP bars)

## What it fixes

Seen in play (2026-11-29 screenshot): the red attack-target ring painted across the Apostle figures (its own
piece and the neighbour on the next tile), and strike effects (slash, flash, arcs, sparks, Arcana frame
effects) drew over the name plates, covering the HP and Souls bars right when they show the damage.

## How (sorting orders, all on the Default sorting layer)

| Order | What |
|---|---|
| 7-9 | Drag preview aura, turn-queue glow, awakened halo, turn aura, DEF glow, under-piece frame effects |
| 10 | Discs, preview ripple rings |
| 11 | DEF ring (`TableEffects.RingOrder`) |
| 12 | Attack-target / combo pick ring (`TableEffects.PickOrder`) |
| **13** | **Floating tile icons** (Heal, Purify, Soul; `BoardView.IconSortingOrder`, was 10) |
| **14** | **Standing figures** (`ApostleView.PieceSortingOrder`, was 11) and 3D piece models |
| 15 | Drag preview effect icon above the head |
| **40-43** | **Strike flash and slash, HitFx arcs and sparks, over-piece frame effects** (were 60-63) |
| 50 | Name plates with HP/Souls bars (screen-space-camera canvas) |
| 52 | Turn-queue number badges (`TurnQueueView.BadgeSortingOrder`, own canvas; were 100 and covered cards) |
| 55 | Draw and discard piles |
| 60 | Hand (when on screen; also explicit `overrideSorting` 60 inside the HUD overlay) |
| 70 | Floating damage numbers (kept above everything on purpose) |

## Files

- `Assets/Scripts/Entities/ApostleView.cs`: `PieceSortingOrder` 11 -> 14.
- `Assets/Scripts/UI/TableEffects.cs`: `StrikeOrder` 60 -> 40; ring comments.
- `Assets/Scripts/UI/HitFx.cs`: `ArcOrder` 62 -> 42, `SparkOrder` 63 -> 43.
- `Assets/Scripts/UI/FrameFx.cs`: `OverPieces` 60 -> 40.
- `Assets/Scripts/UI/BoardView.cs`: comment only.

## Decisions

- **Raise the figures instead of lowering the rings.** The rings must stay above the discs (10) and the DEF
  ring above the DEF glow; there was no room under 11. Moving the figures to 14 leaves space for both rings.
- **Hits go under the name plates, not over.** The bars are what the player reads during a Strike; the
  plate's own damage pop and bar trail already show the hit there. Hits still draw over every piece.
- **Hits now also sit under the piles (55) and the hand (60)**, which they used to tie with or cover.
- **Floating numbers stay at 70.** They are the damage readout, so they should never be hidden.
- The match HUD panels are a Screen Space Overlay canvas and were never covered; only the name plates were.

## Limits

- A strike effect that overlaps a name plate now looks cut by the plate's backing; intended.
- Figures on neighbouring tiles still overlap each other by camera distance (same order), as before.
- Needs a check in Play mode: drag an attack card onto a neighbour, and Strike next to a name plate.

## Follow-up: tile icons over the discs (2026-11-29)

Seen in play: a floating Heal heart on the tile next to an Apostle was partly covered by that Apostle's blue
disc and glow. Both were on order 10, so Unity picked by camera distance. **Confirmed fixed in play (2026-11-29).** The icons moved to 13: above the
discs and rings, still under the standing figures (14), so a heart never covers a robe.
