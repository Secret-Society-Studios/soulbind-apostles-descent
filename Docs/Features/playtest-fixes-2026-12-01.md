# Playtest fixes (2026-12-01)

Four small changes the user asked for in one message. The fifth item, a custom profile photo, is in
[profile-portraits.md](profile-portraits.md).

## Soul tiles are orange

Soul tiles were tinted purple, which looked too much like Corruption (purple HP fill) and Purify.
They are now orange, `(1, 0.55, 0.15)` at the same alpha as before (0.35).

| Where | Change |
|---|---|
| `SampleScene.unity` (BoardView `soulTileColor`) | The value the game actually uses |
| `BoardView.cs` | The script's default, to match |
| `HelpPopup.cs` (`SoulColor`) | The help popup's tile picture, to match |

The colour-vision modes still swap in their own colours (`BoardView.AccessibleColor`).

**Note:** the scene file was edited on disk. If `SampleScene` is open in the Editor, reload it before you save
the scene, or the save puts the purple back.

## End Turn shows whose turn it is

On an opponent's timed turn, the End Turn button said "Opponent's turn". It now says the player's name, for
example "Apostle 3's turn". Names longer than 12 characters are cut to 11 and get a "." so they fit (the label
also auto-sizes down to 16 px). The countdown in the last seconds still shows: "Apostle 3's turn (5)".
Where: `ActionBar` (`ShortName`, `MaxLabelName`).

## Name plates: no seat number; compact plates show Souls

- **The seat-number diamond beside the HP bar is gone** from both the full and the compact plates. The user
  found it unnecessary. It was added so colour-blind players could match a plate to the turn queue, so
  Apostles are now told apart by colour again. `BuildSeatDiamond` was deleted, and the `plateSeatDiamond` skin slot
  is no longer used.
- **Compact plates show the Apostle's Souls** in bright gold with a dark outline, left of the thin HP bar where
  the diamond was. A plate you can't read in full still shows how close that Apostle is to Awakening (20).
  The overlap separation reserves 38 units on that side (`CompactSoulsRoom`); full plates reserve nothing there
  now.

Where: `NamePlates` (`CompactSouls`, `CompactSoulsWidth`).

## Outlines on the HP bars' Vessel and shield numbers

The Vessel numbers had a uGUI `Outline`, but that component does nothing on TextMeshPro text, so the numbers
never had an outline. They now use `TextOutline` (8 dark copies, 1.5 px):

- the Vessel number on name plates (`NamePlates.BuildHpWell`)
- the Vessel number on your HUD art's heart and on its compact bar (`ApostleHudArt`)
- the shield number on every bar's shield segment (`ApostleHealthDisplay.CreateShield`). This reverses the
  "no outline on the bar's number" choice from 2026-11-30 in [shield-on-bar.md](shield-on-bar.md), at the user's
  request.

The outline colour is the dark blue-black `ApostleHealthDisplay.BarTextOutline`. The heart's number keeps its
dark maroon.

## Earlier the same day

- **The Quit button is back on phones** (it was removed for UX-33). See [audit-3-low-fixes.md](audit-3-low-fixes.md).
- **The ping label moved to the bottom-left and got smaller.** See [online-latency.md](online-latency.md).
- **Online bots always play on Hard** (`SmartBot`). The Setup difficulty is for offline matches only. This is
  unchanged; it was only confirmed.

## Status

Everything compiles outside Unity. Not yet seen in Play mode. Check:
- the orange against the board and the Heal tile's red
- that a long name fits on the End Turn button
- the compact Souls number size and its spacing from the bar
- the outline thickness on a phone

## HUD Vessel number showed as a dark blob

The white HP number on your HUD heart turned into a dark smudge after it got its outline (`TextOutline`).
The 8 dark outline copies were drawn on top of the number instead of behind it.

The cause was in `TextOutline.Reorder`. When a sibling is inserted ahead of the label, Reorder moves the
copies back in front of the label, and it used the label's index from before any copy moved. Moving a
copy that already sits before the label shifts the label down by one, so each copy landed just after the
label, on top of it. The HUD inserts `SevereGlow` ahead of the HP label right after the label is built, so
this happened every match.

Fix: Reorder reads the label's index again for every copy and puts the copy at `labelIndex - 1` when it is
already in front. That fixes every outlined label, not just the HUD heart.

## How to Play opened under the match Menu

Opening How to Play from the in-match Menu showed the Menu box on top of the help pages. Both used
`UiKit.OnTop` with the default sorting order 500, so the tie went to the Menu. How to Play now uses 505:
above the Menu (500), still below Settings (510) and the leave confirmation (520). Where: `HelpPopup.Create`.
