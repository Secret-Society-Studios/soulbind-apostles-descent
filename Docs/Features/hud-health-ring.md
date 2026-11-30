# HUD health ring

## What it does

The radial Vessel (HP) ring around the HUD portrait (`ApostleHealthRing` in
`Assets/Scripts/UI/ApostleHudArt.cs`). The portrait circle grows or shrinks to meet the ring's inner edge.

Drawn from the bottom up: a near-black outline band (1.5 px wider than the ring on both sides), the dark red
empty track, the HP arc, the white drain trail, then the blue shield arc.

## Decisions

- **Thickness: 8 → 5 → 8 (2026-11-29).** It was cut to 5 to give the portrait room. The user then asked for
  it thicker, because it read too thin next to the bigger shield badge and heart. Range is now 2 to 12.
- **Lighter red on the ring, with a dark outline (2026-11-29).** The ring uses `RingHealthColor`
  (232, 50, 74), close to the heart sprite's red, instead of the dark `HealthColor` (154, 0, 0), which sank
  into the dark portrait and stone. The `OutlineColor` band gives it a crisp pixel-art edge, like the black
  outlines on the HUD sprites. The compact bar keeps `HealthColor`, because only the ring was asked for.
- **The portrait follows the ring.** The portrait circle's size is the ring's width minus twice its
  thickness, centred on the ring, so no stone shows between them. `ApostlePortraitSync` checks the
  thickness each frame and resizes the circle when it changes. The severe glow behind the portrait
  is resized with it (1.35 times the circle). The thicker ring makes the portrait a little smaller.
  The inner outline overlaps the portrait's edge by 1.5 px, because the ring draws on top.

## Tune

`thickness`, `RingHealthColor`, `OutlineColor`, `TrackColor` and `OutlineWidth` in `ApostleHealthRing`.

## Trying other values

The thickness is a field on the `ApostleHealthRing` component. In Play mode, select
`ApostleHudArt > FullStats > RadialHP` under an Apostle's HUD panel and drag **Thickness** in the
Inspector. The ring and the portrait update live. Changes made in Play mode are lost when you stop, so
change the default in `ApostleHealthRing` once you've picked a value.
