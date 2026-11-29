# Drop target cue (play queue)

> **Update (2026-11-28):** the discard pile is **no longer a drop target**. The play queue is the only place
> cards are dragged into. During a drag the pile no longer slides out or lights up, and a card dropped
> anywhere except the queue (or a red-ringed enemy, which attacks) goes back to the hand with nothing spent.
> Before, a drop anywhere else played the card (`MatchController.DropCardOnPile`, now removed). The tutorial's
> combo step now says "Drag The Magician onto the play queue". The pile's cue code
> (`DiscardPileView.SetDragging`, its `DropTargetCue`) is still in place but isn't triggered by drags any more.
> The text below describes the original two-target version.

## What it does

While the player drags a card they can play, both places it can go light up the same way: the
**play queue** and the **discard pile**.

| State | Border | Glow |
|---|---|---|
| Card being dragged | Gold, pulsing to bright gold (1.4 s) | Gold halo at the rim, pulsing between 25% and 55% |
| Pointer over this target | Steady bright gold, grows to 104% | 80% |
| Not dragging | Hidden | Hidden |

If UI animation is turned off (`GraphicsQuality.AnimateUi`), the pulse holds at its midpoint.

## Files

- `Assets/Scripts/UI/DropTargetCue.cs` (new): the shared cue. `Attach(target, radius, width)`,
  `SetState(active, over)`, and `DrawBorderAbove(sibling)`.
- `Assets/Scripts/UI/PlayQueue.cs`: a cue on the queue. `ShowDropGuide` drives it.
- `Assets/Scripts/UI/DiscardPileView.cs`: a cue on the slot. `SetDragging` drives it, and the pile slides
  out while a card is dragged.
- `Assets/Scripts/UI/TableHandsView.cs` is unchanged. Its existing `ShowDropGuide` and `SetDragging` calls
  drive both cues.

## Decisions

- **One shared component**, so the two targets read as the same kind of thing. Before, the queue had a
  faint pulsing border, and the discard pile had a glow that barely showed on its 15% strip.
- **Only cards you can play right now light the targets.** This keeps the existing rule in
  `TableHandsView` (`playable`). A card that can't be played shows no target, so players aren't invited to
  drop it somewhere it won't go.
- **The glow is the 9-sliced edge glow** (`GothicTheme.EdgeGlowSprite`, the same one the hand tray uses),
  set to an 18 px reach, so the halo is a band just outside the target's edge. A radial glow
  (`MotionStyle.Glow`) was tried first. Its bright centre was hidden behind the target, so almost nothing
  showed past the edges.
- **Only the cue's own visuals grow** when the pointer is over a target, not the target itself. Scaling the
  queue or the discard slot would move the cards and the drop areas that `ContainsDrop` and
  `ContainsScreenPoint` test.
- **On the discard pile, the border is lifted above the card stack.** The stack is a sibling drawn after
  the slot, so the cards would have covered a border on the slot. `DrawBorderAbove(stack)` moves the border
  to the slot's parent, right after the stack, on the slot's exact rectangle.
- **The discard pile slides out when a drag starts.** At rest only 15% peeks out, which is too small to aim
  at. It slides fully into view over 0.22 s, then holds still, so the drop target is steady. When the drag
  ends, it tucks back unless hovered or showing a tap preview. While cards are flying onto the pile
  (`_held > 0`), it holds where it is, as before, so their landing spot stays valid.
- **The scene's old `glow` Image on the discard pile is kept but always off,** so the scene reference
  doesn't break. The cue replaces it.

## Known limits

- For the first 0.22 s of a drag, the discard pile is still sliding, and drops are tested against where it
  is at that moment.

## Fix: attack cards stopped attacking (2026-11-29)

- **Bug:** after the discard pile stopped being a drop target, you couldn't attack with cards dropped on the
  queue.
  - The queue drop (`MatchController.DropCardOnQueue`) always played the card with **no target**, so an ATK
    card only gave its DEF and effect.
  - Attacks used to work because a drop anywhere else on the table went through `DropCardOnPile` →
    `ClickCard`, which auto-targets. Removing that path left only an exact drop on a red-ringed enemy.
- **Fix:** a drop on the queue now works like tapping the card (`ClickCard`):
  - An ATK card attacks the only enemy in reach.
  - With several enemies in reach, the card is selected so you tap a red-ringed enemy.
  - Non-attack cards, and ATK cards with no one in reach, go in the queue as before.
  - Dropping straight onto a red-ringed enemy still attacks it.
  - Drops anywhere else still return the card to the hand.
