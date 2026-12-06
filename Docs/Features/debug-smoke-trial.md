# Debug smoke trial

A temporary look trial. It runs only when the active scene is named `DebugScene`. The real match
(`SampleScene`) is unchanged. The gate is `Trials.SmokeLook` (`Assets/Scripts/UI/Trials.cs`); its
scene check is cached and cleared on every scene change (domain reload is off).

## What it does

1. **Smoke instead of the disc.** The coloured disc under the Apostle is hidden by setting its sprite
   alpha to 0 (not by disabling it, because the rings and halo read its sprite bounds). Four soft
   `MotionStyle.Glow` puffs lie flat on the tile in its place, tinted with the seat colour mixed 55%
   toward smoke grey, alpha about 0.55. Each drifts in a small circle and breathes (about 12% size,
   some opacity) out of step with the others, on unscaled time (still when UI animation is off).
   They follow colour-vision palette changes through `UpdateDiscColor`. The avatar still gets the
   opaque seat colour.
2. **One preview for hover, hold and drag.** In `TableHandsView`, the previewed card is the dragged
   card, else the hovered card. From the moment it is hovered, held or picked up until it is let go,
   it shows both the aura with its effect icon and the repeating preview animation
   (`TickCardPreview`, unchanged). The playable and over-queue condition does not apply. The aura is
   cleared on hover end, drag end, hand rebuild and `OnDisable`. The old drag-only aura code in
   `FollowPointer` is skipped in the trial.
3. **Smoke preview auras.** In the trial the single glow is replaced (it stays, at alpha 0) by five
   glow puffs that rise from the feet, sway, swell and fade out, then restart. They keep the effect's
   tint (red, green, pale blue-white, gold, purple) at a lower alpha (0.4 peak). The existing
   fade-in/out level still applies, and the effect icon and ripple rings are kept.

## Files

- `Assets/Scripts/UI/Trials.cs` (new): the gate.
- `Assets/Scripts/Entities/ApostleView.cs`: disc smoke, aura puffs.
- `Assets/Scripts/UI/TableHandsView.cs`: `SyncTrialAura`, `ClearTrialAura`, guard in `FollowPointer`.

## Making it permanent or removing it

- Permanent: make `Trials.SmokeLook` return true (or delete the gate and the `if` around each use),
  then fold the Apostle's `_discColor` handling in for good. Raise nothing: no protocol change.
- Remove: delete `Trials.cs`, the `BuildDiscSmoke`/`TickDiscSmoke`/`BuildAuraPuffs`/`ApplyAuraPuffs`
  code and fields in `ApostleView`, and the three trial helpers and the `FollowPointer` guard in
  `TableHandsView`. `_discColor` can stay or go back to `_renderer.color`.
