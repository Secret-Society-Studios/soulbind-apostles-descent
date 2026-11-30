# Narrator: second recording session

## What it does

Wires the new Normal and Raspy recordings (`Assets/Audio/Narrator/normal 1`, `raspy 1`, 278 takes) into
the narrator, adds 54 new lines (45 to 98), and triggers the new moments during a match.

## How the recordings are wired

1. `Docs/Narrator Lines.pdf` is the recording script. **Struck-through lines are the recorded ones.** Each
   line has a script id (0 to 103).
2. `Docs/narrator-takes.csv` maps each file to a script id: `voice,file,line,text,check`. In each folder the
   file number is the line's position among that section's recorded lines. Normal mostly counts from 0 and
   Raspy from 1; `.1`/`.2` are extra takes; card files are named by Arcana. Rows marked GUESS or odd in the
   `check` column were not confirmed by ear. Fix a wrong match by editing its `line` cell.
3. `NarratorLibrary.TryFromScriptId` maps script ids to `NarratorLine` values (ids 0 to 14 and 21 to 42 are
   the same number; the rest are in its table).
4. **SoulBind > Rebuild Narrator Library** (`Assets/Scripts/Editor/NarratorLibraryTools.cs`) reads the CSV
   and rewrites `Resources/NarratorLibrary.asset`. For each line and voice, new takes **replace** the old
   clips; a voice with no new take **keeps** its old clips. The user chose this so unrecorded lines don't go
   silent. It logs which lines still use old clips or have none. Safe to run again.

## Files

- `Assets/Scripts/Managers/NarratorLibrary.cs`: new enum values 45 to 98 (existing numbers unchanged,
  because they are saved in the asset), `TryFromScriptId`, `LineCount`, `HasTake`.
- `Assets/Scripts/Managers/Narrator.cs`: priorities and cooldowns are a `RuleFor` switch instead of an array
  in enum order, so adding a line can't shift another line's rule. New `SayEither` (random pick between two
  lines, skipping one with no take) and `SayFirstAvailable`. A card with no take falls back to "The card
  is cast."
- `Assets/Scripts/Managers/MatchNarration.cs`: the triggers below.
- `Assets/Scripts/UI/MainMenuView.Lobby.cs`: "Waiting for Apostles", once, while the host has free seats.
- `Docs/08-narrator-lines.csv`: rows for every new line with priority and cooldown.

## Triggers

| Moment | Line(s) |
|---|---|
| Any Arcana played | its own card line (all 22); "The card is cast." if that voice has none |
| Turn skipped by The World | "Your turn is lost." or "Your turn is taken from you." |
| Turn timer 10 s | "Time is running out." or "The others are waiting. Choose." |
| Phase 2 / 3 / 4 about to start | Phase two / three / final lines (not recorded yet, so "A new Phase begins." plays) |
| Match start | adds "Souls are the only currency." (was recorded but never said) |
| First Vessel loss in the match | "First blood." |
| Viewer hit | "One more blow" (to 5 or less), "Your vessel is failing" (to 15 or less), "The Awakened strikes" (by the Awakened), "A crushing blow" (10+), else "Steel meets flesh" |
| Viewer shield gained / broken by a hit | "A shield rises…" / "The shield shatters." |
| Another Apostle hit to 5 or less, alive | "Not yet. The Apostle still stands." |
| Viewer's hand grows / reaches 7 | "A new card…" (25 s cooldown) / "Your hand is full…" |
| Draw pile to 10 / to 0 | "The deck runs thin…" (once) / "The deck is spent…" |
| Viewer Corrupted / severe / rising while Corrupted | random pair with "Corrupted.", "Darkness has taken hold…", "The corruption deepens." |
| Viewer Souls reach 15 | "Your souls are nearly enough…" |
| A second Apostle Awakens (not you) | "Another Apostle awakens. Stop them." |
| Ascension win | "The Hex accepts its master." then "Ascension." |
| Match end | "The contract is yours. Ascend." if you won, else "Your soul is forfeit.", then "The contract is complete." |

A "hit" is a Vessel drop on someone **other than the current Apostle**: Corruption damage and the shield
reset happen at the start of the Apostle's own turn, so they never count.

## Decisions

- New enum values are appended with explicit numbers. Renumbering would scramble the saved asset.
- Old card lines (Wheel, Hierophant, Temperance, Judgement, High Priestess, Time stands still) are no longer
  triggered by cards; each card now has its own line.
- Phase 4 is called the "final phase": capacity stops growing there and the rules have no later step.
- Bots and online lines in the PDF are placeholders (user, 2026-11-29); `online1.ogg` is skipped.

## Not triggered (recorded or listed, but no matching game event)

- "Positions are traded", "New ground rises from the sea", "The sea burns beneath them": the game has no
  position-swap other than The Wheel, no growing board and no sea damage.
- "Your souls overflow": Souls are capped at 20, but the lost surplus isn't visible in the match state.
- "The contract is sealed. Begin.": the match scene load clears the narrator queue, so it would be cut off.

## Known limits

- Rows marked GUESS in the CSV (elim/victory split, a few missing takes) need a listen.
- If a Corruption death passes the turn on, the next Apostle is "current", so that death can count as
  "First blood".
- The queue holds 3 waiting lines, so at the end of a busy match "The contract is complete." can be dropped.
- Until the rebuild tool is run, the new lines have no clips and card plays are silent.

## First rebuild (2026-11-29)

276 takes read (278 files minus the two skipped `online1.ogg`), no missing files or unknown ids. 83 lines got
new takes (81 per voice). Old clips only: the six old card lines (no longer triggered), `SoulTaken`, and the
four combo lines. No clip at all: `TimeLow` and `YouAreCorrupted` (never recorded; `SayEither` plays
"The others are waiting" / "Corrupted." instead) and the three Phase lines (fall back to "A new Phase
begins.").
