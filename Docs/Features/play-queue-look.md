# Play queue look

## What it does

The play queue (the stack of cards queued for a Strike, `PlayQueue`) sits on a backdrop drawn like the
empty discard pile slot. While a card is dragged, the queue's gold border glows to mark it as the drop
target. There is no separate arrow guide any more.

## Files

- `Assets/Scripts/UI/PlayQueue.cs`: `Build` (the backdrop and the drag border), `ShowDropGuide`,
  `ContainsDrop`, and `Refresh` (the queue's size).

## Decisions

- **The backdrop matches the discard placeholder** (`DiscardPileView.BuildEmptySlot`): fill
  `(22, 18, 24)`, 12 px corners, and a 3 px `UiKit.GoldLine` border added with `UiKit.AddBorder`. Before, it
  was its own style: fill `(24, 17, 23)` at alpha 174 (about 68% opaque), 18 px corners and a 2 px gold
  outline.
- **Less transparent:** alpha 235 (about 92% opaque), up from 174. The discard placeholder is fully opaque.
  The queue sits over the board, so it keeps a hint of see-through. Use 255 to match the placeholder exactly.
- **The card drop guide was removed.** It was the "QUEUE CARD" label with an arrow (the menu back-button
  sprite, or a drawn arrow) that appeared beside the queue while a card was dragged. Its area also counted as
  a drop target. Now only the queue itself accepts drops. The glowing gold border while dragging stays, so the
  target is still marked.
- **Base height: 352** (one 280-tall card plus 36 padding above and below, `VerticalPad`). An empty queue
  uses it too. It used to shrink to 116 when empty (the old guide's height), then jump when the first card
  went in. Then it was 308 (14 padding), and was made taller again, so the queue reads as a tall card slot.
  It grows by 52 per extra card, as before.
- **Width: 264** (was 350). The cards are 200 wide. A card tilted 4 degrees is about 219 wide, and the rows
  shift 8 either way, so 264 fits them with the 14 side padding and no wide empty margins.
- **The backdrop is always on screen during a match**, empty or not, like the discard pile's empty slot.
  Players can see where the queue is before queuing anything. It used to stay hidden until the first card
  was queued. It still hides with the rest of the queue when there's no match or the match is over.

- **Less noticeable when idle.** The always-on backdrop fades to 35% when the queue is empty and nothing
  is being dragged. It returns to full strength when cards are queued or a card is dragged, over 0.2 s. The
  higher opacity asked for earlier still applies whenever the queue is in use.
- **The drag cue** is now the shared `DropTargetCue` (see [drop-target-cue.md](drop-target-cue.md)). It
  replaced the queue's own pulsing `_dragBorder`.

- **Position: lined up with the HUD art and the discard pile.**
  - The queue's left edge lines up with the left edge of the **radial HP ring** around your portrait
    (`ApostleHudArt.RingRect`). It first lined up with the HUD art panel's edge, which sits a little further
    left than the ring. The player's panel moves into its slot on the first match update, so the queue looks
    for the ring until it's there and uses the slot's edge until then.
  - The queue's vertical middle lines up with the discard pile's middle, so the queue on the left and the
    pile on the right sit at the same height.
  - It used to sit at a fixed spot: 30 px from the left, 43% up the screen.
  - The three live in different places (the HUD canvas, the HUD root, and the camera-pinned 3D pile), so
    `PlayQueue.Align` measures where the HUD art and the pile appear on screen each frame and moves the
    queue's pivot (its left edge, halfway down) to match. That keeps them lined up on phones, with safe-area
    insets and at different HUD scales. `MatchHud` sets it up with `AlignTo(playerSlot, discardPile)`.
  - If either one is missing, the queue keeps its old spot on that axis.

## Known limits

- With the guide gone, the drop area is only the queue itself: smaller than before, because the guide
  added a 248-wide area beside it. Check that dropping cards still feels easy, especially on a phone.
