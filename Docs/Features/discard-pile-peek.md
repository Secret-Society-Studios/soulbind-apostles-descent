# Discard pile peeks from the screen edge

## What it does

The on-screen discard pile (`DiscardPileView`, pinned to the camera at the right edge) rests mostly
hidden behind the right screen edge. Only part of the tilted card peeks out. Hovering (desktop) or tapping
(mobile) slides it fully into view and straightens it, and it tucks back when you move away.

## Files

- `Assets/Scripts/UI/DiscardPileView.cs`: `PositionPreview` and the `peekVisible` setting (header
  **On screen**).

## Decisions

- **The resting spot comes from one setting, `peekVisible`** (0.15: only about 15% of the tilted card's
  width peeks out, and the rest hides behind the edge). 0.45 was tried first and didn't hide enough. The
  range now goes down to 0.1. It used to come from the pile's x position in the scene, clamped so at least about 75% of the
  card showed. The slide-out was a fixed 100 px (at 1080p), and the resting spot was limited to one slide
  from fully visible. Together those kept most of the card on screen however the scene was set up.
- **The slide distance is now worked out**, not fixed: from the peeking spot to the revealed spot, so it
  ends in the same place on any screen width.
- **Revealed spot: `revealInset` = 100 card units** from the right edge to the card's centre (the slot is
  180 x 252), straight, at the same height. It used to be worked out to fit the jittered cards under the top
  one fully: half the tilted card (112) + jitter (14) + 8 = 134. That left about a quarter of a card's width
  of empty space at the edge, so it was pulled in to 100. The top card's right edge now sits 10 units in from
  the edge. The jittered cards under it (up to 10 degrees and 10 units off) can poke slightly past the edge.
- **The pile's x position in the scene is no longer used** for on-screen placement. Its tilt and the rest
  of its transform still are.

## Tuning

On the DiscardPileView component in SampleScene:
- `peekVisible` (range 0.1 to 1): lower hides more at rest.
- `revealInset` (range 90 to 200): the revealed centre's distance from the edge. 134 fits the jittered cards
  fully.

## Known limits

At 0.15 the visible strip is thin. Check in Play mode, especially on a phone:
- **Tap target:** tapping the strip opens the pile, but it is a small target for a thumb.
- **Drop target:** no longer applies. The pile isn't a drop target any more, because cards are dragged only into
  the play queue (see [drop-target-cue.md](drop-target-cue.md)), so it stays tucked away during drags.
