# Tile move cost and clearer reach (2026-12-01)

## The first tap shows the Capacity cost
With two-tap moves, the first tap on a tile in reach marks it. It now also shows what the walk will cost:
- The hand's Capacity bar pulses that many pips, the same pulse a dragged card uses (`TableHandsView.PreviewCapacityCost`
  = the dragged card's Cap, else `MatchController.MoveTargetCost`).
- The note over the tile still just reads "Tap again to move". A "-4 Capacity" line was tried and removed at the user's request. The pulsing pips show the cost.
- Cost = the rules' own shortest path (`Match.TryGetPath`) × `GameConstants.MoveCapacityCost` (2 per step). It is
  view-only and changes no rules.
- Marking and clearing fire `StateChanged`, so the bar starts and stops pulsing at once.

## Tiles in reach stand out more
`BoardView.SetReach` now uses at least 70% of the reach colour (`ReachMinStrength`), with the colour fully opaque,
and keeps the tile at least 85% opaque (`ReachMinAlpha`). Before, the scene's `reachStrength` 0.45 and
`gridOpacity` 0.7 made them faint. The scene values still apply when they are stronger. Colour-vision palettes
still swap the colour (`AccessibleColor`).

Files: `MatchController.cs` (`MoveTargetCost`, `TapTile`, `ClearMoveTarget`), `TableHandsView.cs`, `BoardView.cs`.
