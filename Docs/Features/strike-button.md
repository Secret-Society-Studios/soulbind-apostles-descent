# Strike button (play queued cards)

## What it does

The button above End Turn that resolves the queued cards shows only the queue's totals, `ATK x  DEF y`
(with a dark outline), in a short bar. The element combo chips (for example a Radiance medallion with "1/2")
sit just above the button, outside it. This matches the strike button from an earlier build (screenshot
from 2026-11-24) that the user preferred.

## Files

- `Assets/Scripts/UI/ActionBar.cs`: `Refresh` keeps the button's label empty.
- `Assets/Scripts/UI/PlayQueue.cs`:
  - `LayoutSummary`: the totals bar sits at the top of the button, and the button is only as tall as the bar
    plus its insets.
  - `ShowChips`: places the chips above the button.
- `Assets/Scripts/UI/TutorialGuide.cs`: step 3 now says "Press the ATK / DEF button above End Turn"
  instead of "Press Play queued cards".

## Decisions

- **The label was removed in both states.** It said "Play queued cards", or "Strike <name>" when engaged
  with a target. The earlier look had no label. When engaged, the target is still marked on the board.
- **The chips are outside the button,** so the button stays one short bar however many elements are in
  play. Nothing on the button clips its children, so the chips show above it.

- **Bigger, and no frame around the stats.** The totals row is 56 tall (was 36) with 30 pt numbers (was
  22), so the button is 72 tall (was 52). The dark inset box with a gold outline that framed
  `ATK / DEF / CAP` is gone, and the numbers sit straight on the button. The width stays tied to the End Turn
  column (380, or 420 on phones). The button grows downward, into the empty space near the bottom of the
  screen.

- **CAP removed, outline added, bigger combo chips.**
  - At 30 pt, `ATK  DEF  CAP` no longer fit on one line and CAP wrapped to a second line. CAP was dropped:
    the capacity bar already shows what the queued cards cost.
  - The totals got a dark outline on every glyph, labels and values alike, so they read on the orange
    button. It's drawn as **8 dark copies of the text** (`_totalOutline`, colour (30, 8, 6)), shifted 2 px in
    8 directions, behind the coloured text. The copies hold the same text without colour tags.
  - Two other approaches were tried first, and neither showed anything:
    - **A uGUI `Outline` component:** TMP builds its own text mesh and ignores uGUI mesh effects.
    - **TMP's `outlineWidth`:** the fonts are TTFs made into TMP font assets at runtime for crisp pixel
      text, and their material has no outline support.

    The copy technique works with any font. Reuse it for other text that needs an outline.
  - The element combo chips keep their original shape, just bigger. They are 44 tall (was 26), with the old
    width-to-height ratio (85 x 26), so about 144 wide. They only narrow when more chips show than fit
    across the button. The label never wraps and shrinks to fit (20 pt, down to 11 pt). An earlier attempt
    made the chips taller but not wider, so "2/2" wrapped onto two lines and the chip looked wrong.

## Known limits

- With no label, the button no longer names the engaged target. If that's missed, a small target name
  could go back in the chip row.
