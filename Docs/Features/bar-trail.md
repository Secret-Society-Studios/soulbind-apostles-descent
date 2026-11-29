# Health / Souls bar trail and damage pop

Status: built 2026-11-29, not compiled or played yet. Needs a check in Play mode.

## What it does

- **Hit:** the HP fill snaps down at once. A white segment shows the lost part, holds, then drains to the new value.
  A second hit while it is draining keeps the white's current top and only restarts the hold (classic fighting-game bar).
- **Damage pop:** a "-N" label pops out of the bar at the end of the fill (1.6x scale to 1x with an overshoot),
  drifts up, fades. Stacked hits drift a little sideways so they fan out.
- **Heal:** the reverse. White shows the new value at once, the colour fill catches up. "+N" pop in green.
- **Souls:** same lead / catch-up when Souls rise ("+N" in gold), same white drain when Souls fall (stolen). No pop on loss.
- **Ring (expanded HUD):** the white drain trail is drawn as an arc between the new health end and the trailing end.
  Heals need no arc there (the ring already shows the new value).

## Files

- `Assets/Scripts/UI/BarTrail.cs` (new): the component. `BarTrail.Attach(host, fill, fillImage, popParent, gainPopColor, popOnLoss)`,
  `Set(normalized, amount)`, `Snap(normalized, amount)`, event `Changed(colour, white)`.
- `ApostleHudArt.cs`: compact HP bar and compact Souls bar use it; `ApostleHealthRing.SetTrail` draws the arc.
- `ApostlePanelView.cs`: fallback Vessel and Souls bars (used when there is no HUD art).
- `NamePlates.cs`: the fallback Vessel bar on a plate (removed again when the plate has HUD art).

## How it works

The views call `trail.Set(value, amount)` instead of writing the fill themselves. BarTrail drives the colour fill
(stretched anchor, Filled image, or fixed-width rect, whichever the bar is) and a white `Trail` image placed just under it.
The first `Set`, a hidden bar, or `GraphicsQuality.AnimateUi == false` only snaps: no trail, no pop.
Timing uses `Time.unscaledTime`, so hit-stop does not slow it. Hiding the bar snaps to rest and hides pops.
The shield (blue) layer sits above the fill and so also above the trail; a trail under a shield is covered.

## Timings (constants at the top of BarTrail)

| What | Value |
|---|---|
| Loss hold / drain | 0.35 s / 0.4 s (ease-out) |
| Gain hold / catch-up | 0.12 s / 0.4 s |
| Pop punch / life | 0.2 s ease-out-back from 1.6x / 0.7 s |
| Pop rise / sideways spread | 36 / 14 canvas px |
| Pop text | 22 px desktop, 28 px phone (canvas px, corrected for the HUD scale) |

Colours: loss `UiKit.HitFlash`, heal `BarTrail.HealPopColor` (= `UiKit.ReadyText`), souls `BarTrail.SoulPopColor` (= `UiKit.GoldBright`).

## Limits

- Pops are skipped when the bar's pop parent is hidden, so the expanded (ring only) HUD has the ring trail but no pop.
- The pop amount is the change in the shown number, so Corruption damage ticks show as normal damage.
- Name plates with HUD art show only the HUD art's trail; the nameplate Souls badge is a number with no bar.
- If a skin replaces a fill with a pivot other than the left edge, the fixed-width Souls trail would be misplaced.
