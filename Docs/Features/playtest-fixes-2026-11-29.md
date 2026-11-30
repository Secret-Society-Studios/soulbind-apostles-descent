# Playtest fixes (2026-11-29, evening)

Five issues the user reported after playing. Built, not yet re-tested in game.

## 1. Opponents' cards in your action queue

**Cause:** `PlayQueue.Refresh` drew `match.AttackCards` on an opponent's turn whenever you had no staged
pre-moves, and the ATK/DEF summary and element chips also read the current (opponent's) turn.
**Fix** (`PlayQueue.cs`): the queue shows your real cards only on your own turn, and your staged pre-moves
on other turns. The summary and chips follow the same rule (`HideChips()` otherwise). Opponents' plays still
show as card flights, their hand view and the Strike display. Hot-seat is unchanged, because the viewer
follows the current Apostle there.

## 2. Shield value needs an outline

**Final (2026-11-30): no outline on the bar's shield number.** After seeing the outlined number in game, the
user chose a plain white number on the blue segment, with no outline (`ApostleHealthDisplay.CreateShield`). The
shield badge number on the expanded HUD's heart keeps its dark navy outline, drawn by `TextOutline.Add` (2 px).

**Why `TextOutline` on the badge, not a uGUI `Outline`:** TMP builds its own mesh and skips uGUI mesh effects,
so a uGUI `Outline` on TMP text never draws. `ShowShield` finds the bar number with `TextOutline.FindLabel`, so
it keeps working if an outline is ever added back.

## 3. Plates near your death spot looked solid online

**Cause:** `NamePlates.LateUpdate` fades each plate by distance to the viewer's piece (far plates down to
0.07). After you were eliminated, `ViewerId` still pointed at your dead piece, so plates near where you died
stayed solid while the rest faded.
**Fix:** an eliminated or missing viewer piece no longer counts; every plate then uses its normal opacity.
Also covers spectating and the match end.

## 4. Name plate HP bar arrangement

**Cause:** the new seat badge (audit 3.4) sat on the plate's top-left corner, over the left end of the HP bar.
**Fix** (`NamePlates.cs`): the badge now sits outside the plate to its left (`SeatBadgeGap` 4 px), centred
on the HP row; the on-screen clamp reserves room for it. In the compact HUD art the Souls and Corruption rows
now line up with the HP track's inner edges (3 and 225), both bars 85 wide (`StatBarWidth`).

## 5. Turn-queue numbers over cards

**Cause:** `MatchHud` lifts every HUD child to order 100 (`UiKit.OnTop`), including the turn-queue number
badges, while the hand is 60 and the piles 55. In on-screen hand mode the hand also had no order of its own
inside the HUD overlay canvas, so it sat under everything lifted.
**Fix:** the badges get their own canvas at order 52 (`TurnQueueView.BadgeSortingOrder`), and the hand on the
HUD overlay now has `overrideSorting` with order 60 (`TableHandsView`), the same as the world-space case. Cards
now always cover the numbers. The builder first only lowered the badges; the reviewer found the hand had no
explicit order in that mode, so 52 alone would still have drawn over it.

## Check in game

- An opponent's turn: your queue stays empty (or shows your staged cards).
- A plate with a shield: the number reads clearly.
- Die online next to an enemy: plates look normal afterwards.
- A plate on a phone (scale 1.2): the seat badge hangs about 43 px to the left of the plate; check it stays
  on screen near the left edge.
- Drag a card over a piece's turn number: the card is on top.
