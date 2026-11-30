# Special tile spawn

## What it does

At the start of every Phase, all old special tiles are cleared and a fresh set is placed.

- **Soul tiles** go away from Apostles. Each one keeps at least 3 steps from every living Apostle, if a tile allows it. Farther tiles are likelier (weight is distance squared). If no tile is 3 steps away, the farthest tile is used.
- **Heal tiles** are partly placed near Apostles with low Vessel (40% or less). The lower the Vessel, the likelier it is.
- **Purify tiles** are partly placed near Apostles with Corruption 5 or more. The chance reaches its top at Corruption 10.
- The rest of Heal and Purify tiles are placed on random free tiles ("base fill").

Every Phase still ends up with 3 Heal, 3 Purify and 3 Soul tiles (fewer only if the board has no room).
Tile effects are unchanged: Heal +5, Purify -1, Soul +3. Souls still cap at 20.

## Files

- `Assets/Scripts/Core/SpecialTileSpawnConfig.cs`: every tunable number (plain class, `Default`).
- `Assets/Scripts/Core/SpecialTileSpawner.cs`: `Plan(...)`, a pure function that returns a list of `SpawnedTile` (tile, type, target seat; seat 0 = base tile). Also `MixSeed`.
- `Assets/Scripts/Core/SpecialTiles.cs`: `Respawn(...)` (clears and places the planned set) and the `Respawned` event.
- `Assets/Scripts/Core/Match.cs`: calls the spawner in `BeginNextPhase` and holds `SpawnConfig` (settable, defaults to `SpecialTileSpawnConfig.Default`) and the last-targets set.
- `Assets/Tests/EditMode/SpecialTileSpawnerTests.cs`: tests.
- `Assets/Scripts/Editor/SpecialTileSpawnSimMenu.cs`: the CSV tuning tool.

## Tunables (defaults)

| Field | Default | Meaning |
|---|---|---|
| baseHeal / baseSoul / basePurify | 3 / 3 / 3 | Tiles of each type per Phase |
| soulMinDistance | 3 | Soul tiles stay this far from living Apostles |
| soulDistanceWeightPower | 2 | Weight = distance to nearest Apostle to this power |
| healLowVesselThreshold | 0.40 | Vessel share at or below which an Apostle can be targeted |
| healChanceMin / healChanceMax | 0.25 / 0.85 | Chance at the threshold / at 0 Vessel |
| healNearMin / healNearMax | 2 / 4 | Distance range for a targeted Heal tile |
| purifyCorruptionThreshold | 5 | Corruption at which targeting starts |
| purifyChanceMin / purifyChanceMax | 0.25 / 0.90 | Chance at Corruption 5 / at 10 and up |
| purifyNearMin / purifyNearMax | 2 / 4 | Distance range for a targeted Purify tile |
| maxTargetedHealPerPhase | 2 | Most targeted Heal tiles in one Phase |
| maxTargetedPurifyPerPhase | 2 | Most targeted Purify tiles in one Phase |
| repeatPenalty | 0.5 | Chance multiplier for an Apostle targeted last Phase |

## How targeting works

1. Candidates are interior tiles with no living Apostle, not the Ascension tile, not blocked.
2. Soul tiles are picked first, then targeted Heal, then targeted Purify, then base fill.
3. Needy Apostles are sorted by seat and shuffled with the seeded random, so seat order gives no edge when the cap is hit.
4. Each needy Apostle rolls once. On success a tile at distance 2 to 4 is chosen, preferring tiles where that Apostle is strictly the closest living Apostle. If none is in range, that Apostle is skipped (no retry).
5. An Apostle can get both a Heal and a Purify tile.
6. Targeted tiles count toward the base number. The targeted count is capped at the base count, and base fill only adds the remainder. So the total per type stays 3.

## Decisions and why

- **3 per type kept** (the brief said 1). The user chose to keep 3, so the board stays as rich as before.
- **Full clear each Phase.** Unused tiles do not survive. This makes the layout match the current needs. The old `Replenish` method stays (its tests stay) but Match no longer calls it.
- **First placement unchanged.** `CreateRandom` still places the first set, so the tutorial and seeds do not shift.
- **Plain class, not a ScriptableObject.** Core can't reference Unity.
- **Seed.** At each Phase start the match draws one int from its own random and mixes it with the Phase number (`MixSeed`, a fixed integer hash). That seeds a fresh `System.Random` for the spawner. The same seed, Phase and state always give the same output. No UnityEngine.Random, no DateTime, no object hash codes.
- **Host only.** The host runs the real Match and picks the tiles. Clients get the tiles through the normal snapshot (it already carries special tiles), so there is no protocol change. The "who was targeted last Phase" set lives in Match on the host and is not in snapshots. After a snapshot restore on a client it is empty, which does not matter because clients never spawn.
- **Brief vs repo.** Soul tile stays +3 (not +2). There is no 19-Soul cap (cap stays 20). There is no Make/IsAllowed/Apply command layer, so the spawn runs inside `BeginNextPhase`. No rule or card changes.
- **Event.** `SpecialTiles.Respawned` fires after a respawn, like `Triggered`, so sound and effects can hook in later. Views already diff snapshots, so nothing else is needed.

## Tuning with the CSV tool

Menu `SoulBind > Simulate Special Tile Spawns (CSV)` plays bot matches (2 to 6 players), plans tiles at 1,000 Phase starts, and writes `Logs/special-tile-spawns-<time>.csv`. Columns: `phase, tileType, distanceToNearestApostle, targetSeat, targetVessel, targetCorruption`.

- Soul rows: check `distanceToNearestApostle` is mostly 3 or more.
- Heal/Purify rows with `targetSeat` above 0: check how often they happen and how low the target's Vessel or how high its Corruption is.
- Change numbers in `SpecialTileSpawnConfig`, rerun, compare.

## Side effects

- Each Phase start now draws one extra number from the match's random. Later random choices (Ascension tie-breaks, card picks) shift compared with older builds, but all existing tests, including the tutorial match test, still pass (589 outside Unity).
- The CSV tool records what the Match really placed, by listening to `Respawned`.
