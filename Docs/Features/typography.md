# Typography (fonts in the game)

## The two fonts

All runtime text goes through `UiKit.ApplyTypography` (Assets/Scripts/UI/UiKit.cs):

| Use | Font | UiKit names |
|---|---|---|
| Everything else: HUD, labels, numbers, card text, headings | Silkscreen (pixel) | `Inter`, `InterSemiBold`, `InterBold`, `Display` all map to Silkscreen |
| Button labels | Playfair Display SC (serif), with a dark outline | `ButtonFont` |

The `Inter*` and `Display` names are historical. They all load Silkscreen. `Inter-*.ttf` and
`Montserrat-*.ttf` are in `Assets/Resources/Fonts` but nothing loads them. The match scene has 32 references
to TMP's stock LiberationSans font, but `GothicTheme.ApplyToHud` restyles every HUD text when the match
starts, so they never show.

## The fix: no serif on name plates

`ApplyTypography` gave the serif button font to *any* text under a `Button`. The name plates above each
piece are Buttons (for targeting), so all their small stat text ("SOULLOCKED 13/50 +3") was serif and hard
to read.

- `ApplyTypography(..., allowButtonFont: false)` is a new opt-out for text that sits inside something
  clickable without being its label.
- `NamePlates.NewText` uses it, so the plates use the pixel font.

## Audit note (2026-11-28)

The audit first reported "four font families". That was wrong: in practice the game uses two, Silkscreen
and Playfair Display SC for buttons. The real problem was the button font leaking onto name plates, fixed
above. When you add text, call `ApplyTypography`, and pass `allowButtonFont: false` if the text is inside a
clickable element but isn't its label.
