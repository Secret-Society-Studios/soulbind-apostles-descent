# Result card (end of match), 2026-11-30

## What it does

The end screen is now the "You Win Card" design (Ascension win and Last Apostle standing). The same card
covers every ending: you won, someone else won, or no survivors. Built with the Unity uGUI skill's rules.
Not yet seen in game. The ascension cinematic (design canvas "You Win Card", artboard "Ascension sequence")
will play before it later.

| Part | Content |
|---|---|
| Card | 580 x 636 on the 1280x720 frame: bronze, dark gap, gold, then the panel face; gold corner brackets |
| Medallion | 96 px disc on the top edge, gold ring and glow; pixel glyph drawn by `PixelGlyph`: hex with arrow (Ascension), crossed blades (last standing), dim skull (no survivors) |
| Title | "YOU ASCENDED" / "VICTORY" in gold with a bronze drop shadow; "{Name} Ascends!" / "{Name} Wins!" in white; "NO SURVIVORS" |
| Subtitle | the existing sentences, plus "You were defeated." when you lost |
| Winner row | portrait in a seat-coloured ring with the seat badge, name, "Ascended in Phase V" or "Outlasted N Apostles", Souls |
| Tiles | ROUNDS, PHASE (Roman), VESSEL (winner's), CARDS (cards you played; "-" when not recorded) |
| Standings | winner first, then the living by Vessel then Souls, then the eliminated; "ASCENDED"/"WINNER", "OUT", or "{v} HP {s} SOULS"; your row says "(you)"; the winner's row is gold |
| Profile strip | "+1 WIN" (green) or "LOSS" (muted red), "STREAK n", "BEST RUN m"; hidden for the tutorial and pass-and-play |
| Buttons | Play Again (gold), View Board, Main Menu; re-centred when one is hidden by the existing rules |

## Files

- `Assets/Scripts/UI/MatchOverlay.ResultCard.cs` (new): the whole card, `PixelGlyph`, `PlayEndCardIntro`.
- `Assets/Scripts/UI/MatchOverlay.cs` (now `partial`): `Build()` calls `BuildResultCard`; `ShowEndScreen`
  fills it; the old monospace `BuildSummary` table is gone.
- `Assets/Scripts/Managers/MatchController.Profile.cs`: `MatchCountsForProfile`, `MyCardsPlayed`.

## Decisions

- **CARDS instead of FELLED:** kills aren't tracked. Standings say "OUT" without the round for the same reason.
- **Portrait ring in the winner's seat colour**, not fixed red, so it fits every seat.
- **Title shadow is a second label**, because a uGUI `Shadow` does nothing on TMP text.
- **Profile numbers include this match:** `SaveProfileIfOver` runs before the card appears (at least 1.2 s).
- "You win" wording applies whenever the viewer wins, offline or online (the old `BotsPlayOthers` check went with Pass & Play on 2026-11-30).

## Hook for the cinematic

`PlayEndCardIntro()` runs the card's entrance (0.35 s fade and 24 px rise). `EndCardCinematicDelay` (0 now)
is where the ascension sequence will run first; the dim end screen waits for it.

## Later

- Private colours `WinGreen`, `LossRed`, `MedalGlowColor`, `DimMedal` in the new file should move to `UiKit`.
- `MedalArt(MedalKind)` returns null: add UiSkin slots for drawn medallions there.
- Check in Play: the stack with 6 players, the portrait mask, long names on a phone.
