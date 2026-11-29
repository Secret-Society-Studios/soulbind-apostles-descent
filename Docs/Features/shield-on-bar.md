# Shield number on the shield bar

## What it does

When an Apostle has a shield (DEF), its amount is written **on the blue shield segment** of the HP bar,
instead of as "+ N" after the HP text. The HP text now only shows HP (`40/50`, `Vessel 40/50`).

## Files

- `Assets/Scripts/UI/ApostleHudArt.cs`, `ApostleHealthDisplay`:
  - `CreateShield` adds a `ShieldAmount` label inside the shield segment (dark ink on the light blue).
  - `ShowShield` takes the DEF value, writes it, and hides the number when the segment is narrower than
    `ShieldLabelMinWidth` (12 px), where it couldn't be read.
  - `ShieldAmount` (the "+ N" text) was removed; `ShieldTag` replaces it for the expanded HUD.
- Callers updated: `ApostleHudArt.Show` (compact bar), `ApostlePanelView`, `NamePlates`.

## Decisions

- **Expanded HUD:** it has the health ring, not a bar, so there is no segment to write on. Its HP number shows
  the shield amount beside it, tinted shield-blue, with no "+".
- **Auto-sized text** (8 to 13 pt) so small name-plate bars still fit the number.

## Tune

`ShieldInk`, `ShieldFontSize`, `ShieldLabelMinWidth` in `ApostleHealthDisplay`.
