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
