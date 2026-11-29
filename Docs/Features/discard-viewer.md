# Discard pile viewer (restored)

## What it does

Clicking or tapping the discard pile opens a screen listing every discarded card, newest first. The discard
pile is public information, so any player can open it. It stays live while open: cards played by anyone
show up, and a reshuffle (empty draw pile) empties it. Esc, the X button or a click outside the panel closes
it. On desktop, hovering the pile still slides it out of the screen edge.

## Files

- `Assets/Scripts/UI/DiscardViewer.cs` (+ `.meta`): restored unchanged from commit `6b6d933`, with the
  same GUID.
- `Assets/Scripts/UI/DiscardPileView.cs`:
  - `ClickPile` opens the viewer.
  - `CreateViewer` builds it on first use, on the HUD's screen canvas.
  - `HoldTop` and `ReleaseOne` refresh it as cards fly in.
- Guards, so nothing acts behind the open list:
  - `MatchController`: board taps are cancelled while `DiscardViewer.IsAnyOpen`.
  - `MatchCamera`: no swipes or camera drags while it's open.
  - `MatchOverlay`: Esc closes the list without also opening the pause menu (`DiscardViewer.OwnsEscape`).

## History and decisions

- **How it was lost:** the viewer existed in commit `6b6d933`. Before 2026-11-28 it was deleted in
  uncommitted changes, along with its hooks, and clicking the pile only slid it out for 4 seconds. The user
  noticed the full list was missing and asked for it back. It was restored from git rather than rewritten,
  so its behaviour and GUID are the same as before.
- **Click opens the list; hover still previews.** The slide-out is kept for hover (desktop) and while
  dragging a card. On touch, the tap now opens the list, because the 15% peek strip is too small to read
  cards from. If the viewer can't be created (no HUD canvas), a tap falls back to the 4 second slide-out.
- **Made on first use**, since the HUD may not exist yet when the pile starts.

## 2026-11-29: Grouped by element (Balatro-style)

### What changed

The viewer no longer shows one scrolling newest-first list. It now looks like Balatro's deck viewer:

- A large dark panel (`UiKit.Panel` with a `UiKit.GoldLine` border).
- **Left sidebar** (22% of the panel width): title "Discard Pile", a total count, a box with each
  element's medallion, name and count, and a small box with counts by rarity (Common, Epic, Legendary).
- **Main area**: four rows, one per element (Radiance, Celeste, Crimson, Nocturne). Each row has the
  element medallion and name at its left edge, then the cards of that element in an overlapping fan.
  An empty row shows faint "None discarded" text.
- Hovering a card (mouse) raises it above its neighbours and lifts it. On touch, tapping a card does the
  same, and it stays raised until another card is tapped.

Kept as before: the public API (`Create`, `Open`, `Close`, `IsOpen`, `IsAnyOpen`, `OwnsEscape`,
`Refresh`), live refresh while open, the `heldCount` rule (cards still flying in are not shown), Esc / X /
click outside to close, popup sounds, the OnTop sort order 530 and the "No cards in the discard pile."
text. `DiscardPileView` needed no change.

### Files

- `Assets/Scripts/UI/DiscardViewer.cs`: rewritten. A small `DiscardCardCell` class in the same file
  catches hover and taps per card.

### Decisions and why

- **Layout runs from the panel's real size**, not fixed numbers. The panel is 92% x 90% of the canvas, and
  the four rows share its height. Card height comes from the row height, so four rows always fit, on a
  desktop or a phone. It lays out again in `Update` if the panel size changes (the canvas size is only
  final after the first frame).
- **Overlap step:** `step = (stripWidth - cardWidth) / (n - 1)`, so the row exactly fills the strip, then
  clamped to `[cardWidth * 0.12, cardWidth * 0.6]`. The upper clamp stops a row of 2 or 3 cards from
  spreading absurdly. The lower clamp keeps a crowded row readable, but if it would push past the strip
  edge the exact fit wins, so nothing is ever clipped or scrolled. The fan is centred in the strip.
- **Sorting:** within a row, by `ArcanaId` number (catalogue order). The row keeps its look as cards come
  and go. Duplicates are identical, so order among them doesn't matter.
- **Hover moves only the visual.** Each card is a cell (catches the pointer, never moves) holding a
  visual (lifts by 10% of the card height). If the cell moved, the pointer could fall off the edge and
  flicker. The raised card is drawn last in its row, so it sits on top.
- **Touch:** a finger press also sends "enter", so touch is handled on tap (as `DiscardPileView` does).
  There is no scrolling now, so drags on cards do nothing.
- **Pooling:** card objects are created once and reused (`_cells`). On each refresh they are handed to
  rows and re-parented only if the row changed. Unused ones wait, switched off, under a hidden pool object.
- **Medallions** use `CardArtLibrary.Current.GetElement`, the same source as `PlayQueue`'s combo chips.
  With no art, a disc in the element colour (`CardView.GetElementColor`) with its first letter is drawn.
- **Rarity** is "copies in the deck" (`CardDefinition.Rarity`), display only.

### How to tune

All constants are at the top of `DiscardViewer`:

- `SidebarFraction`: sidebar share of the width.
- `RowGap`, `RowInset`, `TopReserve`, `Pad`: spacing. `TopReserve` leaves room for the X button.
- `LiftFraction`: how far a raised card rises.
- `MaxStepFraction` / `MinStepFraction`: how loose or tight a row can get.
- `LabelColumn`: width of the medallion column in each row.
- The panel size is the anchors in `Build` (0.04 to 0.96 across, 0.05 to 0.95 down).

### Known limits

- Not run in Unity yet. Needs a check in Play mode on desktop and on a phone-sized Game view.
- Rows are always four, in element order. A card whose element is outside the four is not shown.
- On a very full row the cards overlap a lot, so only the left strip of each is readable until hovered.

### Review fix: only the picture rises (2026-11-29)

The first version moved the whole hovered cell to the top of its row. Its full-width hit area then covered
the visible edges of the cards to its right, so the pointer couldn't move on to them. Now the cells keep
their fanned order and only the card's picture moves into a `RaisedCard` layer above the row
(`ApplyRaise` / `ReturnVisual`).

## 2026-11-29: Full-deck view, discarded copies light up

### What changed

The viewer now shows the whole deck, like Balatro's "Full Deck" screen. Every copy of every card is drawn,
muted by default, and the copies that are in the discard pile are shown in full colour. Rows are still one
per element, cards sorted by `ArcanaId`, copies of the same card side by side.

### Why

A list of only the discarded cards doesn't say what is left. Showing everything, with the used copies lit,
lets a player see at a glance which cards (and how many copies) have been played.

### How it works

- **Cells are built once** (`BuildCells`, on the first `Refresh`): one per `CardDefinition.Count` copy from
  `CardCatalog.All`. Refresh only flips each cell's muting layer, so there is no pooling or re-parenting now.
- **Lit rule:** for each card, count its copies in `Match.Deck.DiscardPile`. The first N copies (`Copy < N`)
  are lit, the rest stay muted. The newest `heldCount()` entries (cards still flying to the pile) are left
  out, as before.
- **Muting** is a dark `Image` ("Muted") on top of the card, using `MutedColor` (the shared `UiKit.Scrim`
  black at 62% alpha). It is a child of the card, so it scales with it and follows its rounded corners.
  `CardView.SetDimmed` is not used: its look is set on the prefab and is meant for "cannot play".
- **Sidebar:** each element shows "discarded / total" (for example "3 / 18"), and the heading line shows
  "N of 78 discarded" (`CardCatalog.DeckSize`). The rarity box and the "empty pile" text were removed: with
  the whole deck on screen, an empty pile is simply all muted.
- **Layout** is unchanged. The overlap formula already handled up to 18 cards in a row (Celeste); the
  minimum-step clamp falls back to an exact fit, so a crowded row never clips. Hover lift works on every card.

### How to tune

- `MutedColor` (top of `DiscardViewer`): raise or lower the alpha for darker or lighter muted cards.
- `MinStepFraction`: lower it to fit more cards per row, at the cost of showing less of each card.

### Known limits

- Not compiled or run yet. Needs a check in Play mode, on desktop and a phone-sized Game view.
- Crowded rows overlap heavily, so only a thin strip of each card is readable until hovered.
- `MutedColor` is defined in `DiscardViewer`, not `UiKit`, because it is only used here.
- No gold outline on lit cards; the contrast with muted ones is the only cue.

### Darker muted cards and fitted sidebar text (2026-11-29)

From the user's screenshot:
- **Muted cards were too bright:** the overlay alpha went 0.62 → **0.86** (`MutedColor`), so lit (discarded)
  copies stand out clearly.
- **Text spilled:** "DISCARD PILE" wrapped onto two lines over "N of 63 discarded", and the element counts
  ("3 / 16") wrapped. All sidebar and row labels now use `FitOneLine`: one line, auto-sized between a min and max
  size (title 24-40, total 16-26, element names 14-22, counts 16-26, row labels 11-16). Element names stop before
  the count column (`SummaryCountWidth` 104), and counts are written "3/16" without spaces.

### No shine, no ATK/DEF strips (2026-11-29)

- **Red left / blue right edges** on some cards were the `CombatCardGlow` strips: red = the card has ATK, blue =
  it has DEF (a quick hint in the hand). Cards with neither (The Fool) had none, which made the rows look
  inconsistent, and the strips were drawn above the muted layer, so unused cards still lit up at the edges.
  **Removed everywhere** at the user's request (hand, play queue and viewer): the `CombatCardGlow` class and its
  uses in `CardView` and `PlayQueue` were deleted. ATK and DEF are still printed on the card.
- **The moving shine** (the CardFaceUi gloss band) is off on discard pile cards: in the viewer and on the table's
  pile (`CardView.SetGloss(false)`, which gives the card a copy of the material with `_Sheen` 0). Every other card
  keeps it.
