# Card rules matched to the printed cards (2026-11-29)

The game audit found three cards whose printed text didn't match the rules. All three now agree.

| Card | Printed card | Rule before | Rule now |
|---|---|---|---|
| **The Hermit** | Was The Moon's text by mistake | +2 Capacity for 2 rounds | Unchanged: the team **redrew the card** with the right text ("Temporarily increases Capacity by 2 for 2 rounds") |
| **Death** | Execute below **10** Vessel | Executed below 5 | **Executes below 10** (`DeathEffect.ExecuteBelowVessel = 10`) |
| **The High Priestess** | Draw a card **when your turn ends** | Drew immediately | **Draws at the end of the turn**, with the normal draw, so the player draws 2 |

## How

- **Death:** the constant went from 5 to 10. The check is unchanged: the attack must break DEF, and the target
  must have had less than 10 Vessel when the attack resolved.
- **High Priestess:** `HighPriestessEffect` now calls `CardPlayContext.DrawCardAtTurnEnd()`, which adds one to
  `Match._extraDrawsAtTurnEnd`. `FinishTurn` draws `CardsDrawnPerTurn` plus that, then clears it. It is also
  cleared at the start of every turn and on snapshot restore, so it never carries over. The old
  `DrawCardForCurrent` was removed (nothing else used it). Two copies played in one turn draw 3.
  The hand-size penalty (over 7 cards = +1 Corruption) is checked after both draws, as before.
- Card descriptions in `CardCatalog` were updated to match the printed text.
- **Hermit art:** the new file was saved over `hermit.png` (same GUID, still linked). It had the same 1,352
  near-transparent pixels on the lantern hand's outline as the previous export, so it was flattened to opaque RGB
  again, and its pixels-per-unit was set back to 36 like the other cards (the new import reset it to 100).
  The printed text has a typo, "Temporar**l**ly", for the artist to fix.

## Tests

- Death: `Death_TargetAtFiveVessel_IsNotExecuted` became `Death_TargetAtTenVessel_IsNotExecuted`, plus a new
  `Death_TargetAtNineVessel_IsExecuted`.
- High Priestess: `HighPriestess_DrawsACardImmediately` became `HighPriestess_DrawsTwoWhenTheTurnEnds`, plus
  `HighPriestess_ExtraDrawDoesNotCarryToTheNextTurn`.
- `ElementComboTests.Nocturne_NotAttacking_WithoutAPick_IsRejected`: the expected hand size went from 5 to 4.
- **All 556 EditMode tests pass** (run outside Unity with `dotnet test`).

## Balance (1,500 SmartBot matches per player count)

| Card | Lift at 2p, before → after | 4p | 6p |
|---|---|---|---|
| Death | +4.4 → +6.3 | +9.2 → +9.2 | +8.6 → +9.1 |
| The High Priestess | +9.8 → +9.4 | +11.8 → +11.8 | +13.0 → +13.1 |

Small shifts; nothing stalls, match length unchanged.

## Online

The host runs the rules, so no command or snapshot format changed. Host and client should be on the same build.

## Hermit showed a blank card (fixed)

Saving the new Hermit art re-imported it with a **new sprite ID** (`Hermit-1_0` → `Hermit_0`), so
`CardArtLibrary` still pointed at the old sprite and the card drew blank (the purple fallback). The library's
Hermit `Front` now points at the new sprite (fileID `4184532986871271341`). The re-import had also changed its
settings, so they were matched to the other cards again: mipmaps on, Trilinear filter, aniso 4, Full Rect mesh,
default max size 1024. **Lesson for art swaps:** overwrite the PNG on disk while keeping its `.meta`; re-adding it
through Unity can create a new sprite ID even when the GUID stays the same.
