# Show me on cards (2026-12-01)

A Settings toggle, **Show me on cards** (Controls > Camera, on by default). While you hover or grab a card in your hand,
the camera brings your Apostle into view if the hand or the lifted card would hide it, so you can see the card's
effects on your character. The user asked for it for both hovering and grabbing.

## How it works

- `TableHandsView` calls `MatchCamera.NoteCardFocus()` every frame a card in your hand is hovered (or held by a
  finger on a phone) or dragged.
- `MatchCamera.UpdateCardFocus` (inside `Follow`): when a hover starts, it checks whether your Apostle's feet and
  head are both in the open part of the screen (viewport x 0.06 to 0.94, y 0.42 to 0.90). Only if they aren't
  does the camera ease over (0.35 s, scaled by Game speed / Reduce motion) to look a little below your Apostle
  (`distance × 0.11`), which puts it in the upper middle.
- The decision is made once per hover session, not every frame, so a view that already shows you never moves, and
  the camera doesn't drift while you browse the hand. A 0.3 s grace between cards stops it bouncing.
- Your pan, turn and zoom are kept. Letting go of the cards eases back to the view you had.
- It is off during the spawn pick and the opening sweep, and while you are panning or turning the camera.

## Files

- `Assets/Scripts/UI/MatchCamera.cs`: `ShowSelfOnCards` (PlayerPrefs `cameraShowSelfOnCards`), `NoteCardFocus`,
  `UpdateCardFocus`, `SelfInView`
- `Assets/Scripts/UI/TableHandsView.cs`: calls `NoteCardFocus` after `UpdateHover`
- `Assets/Scripts/UI/SettingsPanel.cs`: the toggle (row 5 of Camera; the help note moved to row 6)

## Tuning

`CardFocusSafeBottom` (0.42) is how high the hand reaches; raise it if the Apostle still ends up behind a big card.
`CardFocusLowerShare` (0.11) is how high the Apostle sits while shown.

## Bug fixes (2026-12-01)

The user reported that it didn't work properly. There were two bugs:

1. **The big card preview was ignored.** On hover, the large preview card shows on the right side of the screen
   (1.6× size, a little above the middle; `MatchHudBuilder`). The visibility check only treated the bottom of the
   screen (the hand) as covered, so an Apostle behind the preview counted as visible and the camera never moved.
   Now `TableHandsView.PreviewScreenRect()` passes the preview's screen rectangle (plus a 2% margin) through
   `MatchCamera.NoteCardFocus(Rect)`, and `InSafeArea` treats a point inside it as hidden.
2. **It bounced between cards.** If you hovered again while the camera was still easing back (blend above 0),
   nothing happened until it had fully returned, and then it swung out again. Now an ease-back in progress
   switches straight back to showing the Apostle.

## Apostle placed beside the preview (2026-12-01)

The user pointed out that the big hover preview can sit in the middle of the screen, so moving the Apostle to the
upper middle (the old `distance × 0.11` look-down) put it right behind the card. Now:
- `CardFocusSpot` picks where the Apostle's middle should go: centred in the space to the **right** of the preview
  (the user's choice), or to its left if the right has less than 14% of the screen width and the left has more, or
  the middle when no preview is up. Height 62% up the screen, always above the hand.
- `CardFocusGoal` turns that into a look-at point. It aims a ray from the camera through that spot and slides the
  camera along the board (turn and zoom unchanged) until the ray passes through the Apostle. Sliding moves
  everything on screen together, so the target stays put as the camera eases over.
- `CardFocusLowerShare` was removed.

## Trial: the preview goes beside the play queue (2026-12-01)

The user asked to try showing the big card preview at the far left, close to the play queue, so skimming the hand
doesn't nudge the camera and your Apostle can stay in the middle.
- `TableHandsView.PlacePreviewBesideQueue` (called from `ShowPreview`) puts the preview just right of the play queue
  (12 canvas units gap), level with it, measured from the queue's corners each time it shows. With no queue showing
  it sits 30 units from the left edge. The "can't play" reason line goes under it, left-aligned.
- Nothing changed in the camera. Its check reads the preview's real screen rectangle, so with the preview on the left
  an Apostle in the middle already counts as visible and the camera stays still. It only moves when the Apostle is
  actually hidden, and then puts it to the right of the preview.
- To go back: untick **Preview Beside Queue** on the TableHandsView component (SampleScene and DebugScene). The
  preview then returns to the spot set in the scene.

## Trial fixes (2026-12-01)

The user reported two problems with the trial:
1. **The preview clipped off the screen while skimming.** `PositionPreview` re-places the preview every frame,
   centre-anchored above the hovered card. The trial had re-anchored it to the left edge, so that per-frame maths
   came out half a screen off. The anchors are no longer touched. `PositionPreview` now asks
   `PreviewBesideQueue(parent, half, out centre)` for a centre-anchored spot beside the queue and runs it through
   the same safe-area clamp. It no longer follows the hovered card, so skimming leaves it still.
2. **Skimming didn't bring you back.** The camera only moved when the Apostle was fully hidden. Now it also moves
   when the Apostle is visible but more than 0.22 of the screen width off the middle (`CardFocusCentreBand`).
   When the preview leaves the middle clear, as it does beside the queue, the target is the middle of the screen,
   62% up (`CardFocusSpot`). The beside-the-preview placement is only a fallback. Letting go of the cards still
   returns to your own pan.

## Trial switched off: the preview follows the card again (2026-12-01)

The user wanted the preview's "relative peek" back: it pops up right above the hovered card, from where that card is
now, and moves with it as you skim. **Preview Beside Queue** now defaults to off. The scenes never saved the
setting, so they follow the default. The beside-queue code stays in case it is wanted again. The camera changes
stay. It reads the preview's real screen rectangle, so with the preview above a middle card, your Apostle goes
beside it (to the right when there is room). With the preview off to one side, it goes to the middle.

## Beside the queue again, with a fly-in (2026-12-01)

The user clarified: keep the far-left slot, but let the hovered card fly into it. **Preview Beside Queue** is back
on by default. In `PositionPreview`, each newly hovered card (or the first one after the preview was hidden) starts
at its old spot just above the card, at 60% size, and flies into the slot by the queue in 0.22 s (`MotionStyle.Out`,
scaled by Game speed; instant with Reduce motion). It grows to full size as it goes. Skimming re-flies from each new
card. While it is flying, `PreviewScreenRect` reports no cover, so a card passing over the middle never nudges the
camera. The camera only judges it once it has landed by the queue.
- Same day, at the user's request: the fly-in now starts **exactly at the hovered card**, its middle and its on-screen
  size (`CardInParent` measures the card's screen corners in the preview's space). The old peek spot above the
  card is no longer used. The card seems to lift out of the hand and fly to the slot. `PreviewFlyStartScale` (0.6)
  is only a fallback if the card can't be measured.
