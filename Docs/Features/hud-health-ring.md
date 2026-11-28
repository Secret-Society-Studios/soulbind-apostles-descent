# HUD health ring thickness

## What it does

The radial Vessel (HP) ring around the HUD portrait (`ApostleHealthRing` in
`Assets/Scripts/UI/ApostleHudArt.cs`) is thinner. The portrait circle grows to meet the ring's inner edge.

## Decisions

- **Thickness went from 8 to 5 (being tested).** The thick ring outweighed the small pixel-art portrait
  inside it. A thinner ring gives the portrait more room and balances the panel.
- **The portrait follows the ring.** The portrait circle's size is the ring's width minus twice its
  thickness, centred on the ring, so no stone shows between them. `ApostlePortraitSync` checks the
  thickness each frame and resizes the circle when it changes. The severe glow behind the portrait
  is resized with it (1.35 times the circle).

## Trying other values

The thickness is a field on the `ApostleHealthRing` component (range 2 to 10). In Play mode, select
`ApostleHudArt > FullStats > RadialHP` under an Apostle's HUD panel and drag **Thickness** in the
Inspector. The ring and the portrait update live. Changes made in Play mode are lost when you stop, so
change the default in `ApostleHealthRing` once you've picked a value.
