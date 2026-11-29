# Pre-move (stage cards while an opponent plays)

## What it does

While it is not your turn (a bot or another player is acting), you can drag a card from your hand onto the
play queue. It does not play: it is **staged**. The card leaves the hand fan and shows in the queue as a row
with a dark veil and a "PRE-MOVE" tag. When your turn starts the staged cards are still staged. The Strike
button is active when anything is staged; pressing it plays the staged cards in order, each exactly as if you
had dropped it on the queue yourself. You press Strike again afterwards, as normal.

- Drag a staged row to the hand (or tap it) to take it back. Drag a staged row onto another staged row to
  reorder. Dragging every card back is the way to clear them.
- An ATK card with one enemy in reach attacks it. With several, it becomes the selected card and you tap a
  target (the commit pauses, then carries on with the next card). Nocturne and Wheel of Fortune target
  prompts pause and resume the same way. Backing out of a target pick (right-click, Cancel) stops the commit;
  the rest stay staged.
- A staged card that is no longer playable when its turn comes (not enough Capacity, no longer in hand) is
  skipped with the "not allowed" sound and the commit carries on.

## Files

- `Assets/Scripts/Managers/MatchController.PreMove.cs`: all the logic. `PreMoves`, `VisibleHand`,
  `TryStagePreMove`, `TryReturnPreMove`, `TryReorderPreMove`, `CommitPreMoves`, `PrunePreMoves`,
  `UpdatePreMoveCommit`.
- `Assets/Scripts/Managers/MatchController.cs`: `GetUnplayableReason` (a stageable card counts as usable while
  it is not your turn), `ClickCard` (stages when not your turn), `CanDropCardOnEnemy` (needs your turn),
  `ReorderQueuedCard` / `ReturnQueuedCard` (staged rows first), `AfterStateChange` (prunes), `Update`
  (runs the commit), `CancelSelection` (stops a commit).
- `Assets/Scripts/UI/TableHandsView.cs`: reads `VisibleHand` instead of the match hand, so a staged card looks
  like it already left the hand.
- `Assets/Scripts/UI/PlayQueue.cs`: staged rows after the real queued cards, with the veil and tag; totals
  count them.
- `Assets/Scripts/UI/ActionBar.cs`: the Strike button shows when cards are staged, and pressing it commits.

## Decisions and why

- **Client-side only, no protocol change.** The match and the host never hear about a staged card. A staged
  card is played later with the normal commands (`PlayCard`), so there is no new command, snapshot field or
  `BuildInfo.ProtocolVersion` bump, and the host still validates everything. Rules stay in Core.
- **Not auto-played when your turn starts.** Once you are Engaged (first attack card played) you cannot move
  any more. Auto-playing would take the choice to move first away, so the commit waits for the Strike button.
- **Strike does not fire after the commit.** You may want to add more cards before striking.
- **Each card goes through `ClickCard`.** Targeting, combo prompts, tutorial gates and capacity checks stay
  in one place instead of a second copy for pre-moves.
- **The hand fan reads a filtered hand (`VisibleHand`)** instead of hiding faces. The hand view diffs hand
  vs last shown to animate draws and discards, and slot indexes depend on that list. Filtering the list at
  the source keeps all of that consistent. Duplicates are tracked by count (one staged copy hides one card).
- **A veil, not a fade, on staged rows.** Dragging a row already drives the row's CanvasGroup alpha.
- **Opponent's queue is hidden while you have cards staged.** Both would share the same rows otherwise. The
  opponent's cards still fly to the pile from the hand animations.
- **Soft Capacity limit.** Staging is refused (not-allowed sound) if the staged cards' CAP would exceed the
  phase's maximum Capacity (`Turns.CreateTurnCapacity().Maximum`). The real check happens at play time.
- **Off in the tutorial and in hot-seat.** The tutorial scripts every step. With bots off (`botsPlayOthers`
  false) several people share one screen and hands are hidden between turns, so staging would leak cards.
  Online play, host or client, always has one local human, so it is allowed.

## Online commit

A client's `Submit` returns before the host answers. The commit sends one card, then waits until that card's
copy count in the hand drops (the snapshot arrived) before sending the next. If the host refused it, the wait
ends after `PreMoveCommitTimeout` (3 s) so the commit cannot hang.

## Clearing

Staged cards are cleared when the match ends or a new match starts, when the local Apostle is eliminated,
in the tutorial or hot-seat, and any card that left the hand (stolen, swapped, discarded) is dropped on the
next state change. Cards left staged when your turn ends stay staged for your next turn.

## Tune

- `PreMoveCommitTimeout` in `MatchController.PreMove.cs` (online wait per card).
- Veil colour and tag text in `PlayQueue.BuildRow`.

## Known limits

- Nothing was run in Unity when this was written; it needs a Play mode check (offline, then online).
- Returning a staged card does not play the fly-back animation from the queue to the hand.
- The Strike button has no "play staged" label (the totals bar only); the PRE-MOVE tags show what it does.
- Reordering a staged row with a real queued row is ignored.
- The soft Capacity limit ignores timed Capacity effects (The Hermit, The Tower).

## Capacity shows the staged cost (2026-11-29)

**Asked (after testing, pre-move works):** while cards are staged, the Capacity bar should show their cost taken
off, just like playing a card on your turn.

- `MatchController.PreMoveCapacity`: the summed CAP of the staged cards.
- `TableHandsView.ShowCapacity`: off your turn, your bar shows your next turn's Capacity
  (`Match.GetCapacityPreview`) minus `PreMoveCapacity`, so the staged cost appears as spent pips and in
  "CAPACITY n/max".
- **Bug fixed on the way:** the drag pulse (pips that would be used by the card you're dragging) read the
  *current player's* Capacity, so off your turn it pulsed the wrong pips. It now pulses from what your bar shows.
- The staging limit now uses the same preview (it used the phase's base Capacity, ignoring The Hermit / The Tower),
  so the bar can't show below zero.
