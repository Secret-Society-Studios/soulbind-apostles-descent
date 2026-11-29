# Turn Queue icon

## What it is

An icon for the in-game Turn Queue button (`TurnQueueView`): two people inside the circular "repeat"
arrows. Made from two icons the user supplied (2026-11-29): the two-people silhouette and the circular
arrows with a clock. The clock was erased and the people put in its place.

## Files

- `Docs/ArtBriefs/turn-queue-icon/make_icon.py`: rebuilds the icon from the two source PNGs
  (`python make_icon.py <people.png> <arrows.png>`). The sources were in the user's Downloads folder,
  not in the repo.
- `turn_queue_icon_white.png` (512x512, white on transparent): the one to import. Unity can tint it with
  the Image colour (gold `#DBB261` to match the HUD).
- `turn_queue_icon_black.png`: the same in black.
- `_preview.png`: gold on a panel, at full size and at 64 and 48 px (the in-game sizes).

## Decisions

- **White master:** a white icon can be tinted any colour in code, so one file covers normal, hover and
  disabled states.
- **Smooth, not pixel art, at 128x128:** this matches the other in-game icons (`chat_icon`, `menu_icon`,
  `re-center_icon` and the main menu icons are all smooth 128x128 PNGs on Bilinear filter). The Art Bible
  says "crisp pixel art" and "flat-coloured icons" but sets no rule for icon size, so the existing icons are
  the convention. `turn_queue_icon_*_128.png` are the 128x128 exports; the 512 files are the masters.
- **Tune:** `PEOPLE_WIDTH` (people size, 0.58 of the canvas) and `CLEAR_RADIUS` (how much of the
  middle is erased).

## Pixel-art preview of all UI icons (2026-11-29)

The user asked how the icons would look as pixel art. `Docs/ArtBriefs/pixel-icon-preview/make_preview.py`
auto-converts the six 128x128 UI icons and this one to 16 px (shown 3x) and 24 px (shown 2x), with hard
alpha and 6 colours, into `_preview_3x.png`. It is a preview only; nothing in the game changed.
Result: simple shapes (menu, settings, chat, re-center) survive; detailed ones (avatar, collection, turn
queue at 16 px) lose their inner detail and would need hand redrawing.

## Wired into the game (2026-11-29)

- The team's final icon is `Assets/Art/UI/InGame/turn_queue_icon.png` (128x128, Single, Bilinear, like
  `chat_icon.png`).
- New UiSkin slot **`gameTurnQueueIcon`** (`UiSkin.GameTurnQueueIcon`), set in `Assets/Resources/UiSkin.asset`.
- `TurnQueueView.Build`: with the icon, the button becomes a **square icon tile** (76, or 96 on phones), the
  same as Chat, Re-center and Menu beside it. With the slot empty it keeps the wide "Turn Queue" text button.
- **Limit:** the icon button no longer shows "Hide Queue" while the badges are up (the label is hidden).

## Icons overlapped the button frame (2026-11-29)

**Problem:** on the in-game icon buttons (Chat, Re-center, Menu) the icons ran over the gold frame. Icon-only
buttons used a fixed 14 px inset, but the button art is scaled to the button's height (`PixelArtFit`), and its
frame is 4 of its 16 px (about 25%), so on a 76 px button the frame is about 19 px thick.

**Fix:** `UiKit.AddButtonIcon` has a new `framed` option. It sizes the icon by anchors, leaving
`UiKit.FramedIconInset` (28%) of the button clear on each side, so the icon is about 44% of the button
(33 px on 76, 42 px on 96) and scales with it. Used by the four in-game icon buttons. The main menu's icon
buttons (Back, footer tiles) keep their own sizing and are unchanged.

**Tune:** `UiKit.FramedIconInset`. Lower makes icons bigger; below 0.25 they touch the frame again.

## Badge numbers: fixed turn order (2026-11-29)

**Asked:** the badges should show each Apostle's turn order, not count down. If you act 3rd this round, your
badge says 3 the whole round, including on your own turn. It changes only when a new round sets a new order.

**Before:** the number was the position in "remaining turns first, then finished ones", so the current
Apostle was always 1 and everyone's number shifted every turn.

**Now:**
- New Core method `TurnTracker.GetRoundOrder`: the living Apostles in this round's order, including those who
  already acted. Tests: `RoundOrder_StaysFixedThroughTheRoundAndSkipsEliminatedApostles`,
  `RoundOrder_FollowsTheNewPhaseOrder` (`Assets/Tests/EditMode/TurnTrackerTests.cs`).
- `TurnQueueView.PlaceMarker` numbers each badge with its place in that order.
- The colours are unchanged: the current turn is bright gold, finished turns are muted, upcoming are the seat
  colour. So "whose turn is it" is still shown by colour, not by being number 1.
- An eliminated Apostle is dropped from the order, so the ones after it move up one.
