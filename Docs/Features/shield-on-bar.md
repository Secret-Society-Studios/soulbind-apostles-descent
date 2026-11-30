# Shield number on the shield bar

## What it does

When an Apostle has a shield (DEF), its amount is written **on the blue shield segment** of the HP bar,
instead of as "+ N" after the HP text. The HP text now only shows HP (`40/50`, `Vessel 40/50`).

## Files

- `Assets/Scripts/UI/ApostleHudArt.cs`, `ApostleHealthDisplay`:
  - `CreateShield` adds a `ShieldAmount` label inside the shield segment (dark ink on the light blue).
  - `ShowShield` takes the DEF value, writes it, and hides the number when the segment is narrower than
    `ShieldLabelMinWidth` (12 px), where it couldn't be read.
  - `ShieldAmount` (the "+ N" text) was removed.
- Callers updated: `ApostleHudArt.Show` (compact bar), `ApostlePanelView`, `NamePlates`.
- `ApostleHudArt.CreateShieldBadge` / `ShowShieldBadge` / `Update`: the expanded HUD's shield badge (below).

## Expanded HUD: shield badge on the heart (2026-11-29)

The expanded HUD has the health ring, not a bar, so there is no segment to write on. The heart now shows
**only the Vessel number**. While a shield is up:

- a **shield badge** (`UiSkin.apostleHudDefenseIcon` = `Art/UI/HUD/defense_icon.png`) sits on the heart's
  lower-right corner with the shield amount in white on a dark outline;
- the **heart gets a shield-blue glow** behind it (`HeartShieldGlow`, the `MotionStyle.Glow` sprite tinted
  `ShieldColor`). A uGUI `Outline` was tried first and dropped: it multiplies its colour with the sprite's
  pixels, so blue on the red heart came out dark maroon;
- the portrait ring's blue shield arc (already there) matches the rim.

Badge motion (all unscaled time, driven from `ApostleHudArt.Update`):

- **Gain or grow:** pops in, scale 0 → 1.25 → 1 over `BadgePopTime` (0.3 s).
- **Chipped but still up:** a short side-to-side shake (`BadgeShakeTime`, 0.25 s).
- **Broken (shield goes from above 0 to 0):** a shatter over `BadgeBreakTime` (0.55 s). For the first 30% the
  icon shakes hard and blinks, with the number hidden. Then it swells to 1.35 and fades while `ShardCount` (6)
  square shards in the icon's grey and slate colours burst out, spin and fall under gravity. The heart's glow
  turns off at once. A new shield gained mid-break cancels it and pops in fresh (`EndBreak` resets everything).

Since `Show` gets `StrikeDisplay.ShownDefense`, the break plays on the Strike card that actually removes
the shield, not when the rules resolve the whole Strike.

### Why

- Before, it was `48 4` in one line with the 4 tinted blue (`ShieldTag`, now deleted). A reviewer (the
  user's professor) called it ugly: it read as one number and the shield digit spilled off the heart.
- Options compared in a mock-up: badge only (A), badge + blue rim (A+), shield in front with a small heart
  (B). The user picked **A+**. Patterns from Hearthstone (armor badge beside health) and Slay the Spire
  (block badge + blue HP bar).
- Replacing the heart with a shield that shows only the shield value was rejected: it hides HP exactly
  when players decide whom to attack.
- The icon keeps its own slate colours rather than being tinted to `ShieldColor`, because tinting muddies
  pixel art. The number is white with an outline so it reads over the icon's diagonal shine.

### Tune

In `ApostleHudArt`: badge size `Mathf.Max(34, fit * 2.3)` (was 22 / 1.6; the user asked for it bigger on
2026-11-29), its number at `Mathf.Max(fit, size * 0.5)`, and centre `(74, 116)` in `CreateShieldBadge`,
`BadgePopTime`, and the glow's rect (heart + 10 px each side) in `Create`. With no icon in the slot, the
badge falls back to a plain `ShieldColor` square.

### Limits

- The break blinks instead of flashing white: a vertex colour can't brighten a sprite past how it is drawn,
  so a white flash would need an additive material or a white silhouette sprite.
- The break has no sound of its own yet.
- The glow is soft, so it is less crisp than the pixel art around it. A pixel-drawn blue heart outline sprite
  in a skin slot would match the art bible better.

## Decisions (bar)

- **Auto-sized text** (8 to 13 pt) so small name-plate bars still fit the number.

## Tune (bar)

`ShieldInk`, `ShieldFontSize`, `ShieldLabelMinWidth` in `ApostleHealthDisplay`.
