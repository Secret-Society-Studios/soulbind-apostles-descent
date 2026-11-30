using System;
using System.Collections.Generic;

namespace SoulBind.Core
{
    /// <summary>One tile the spawner chose. TargetSeat is the Apostle id it was placed for, or 0 for a base tile.</summary>
    public readonly struct SpawnedTile
    {
        public readonly HexCoord Tile;
        public readonly SpecialTileType Type;
        public readonly int TargetSeat;

        public SpawnedTile(HexCoord tile, SpecialTileType type, int targetSeat)
        {
            Tile = tile;
            Type = type;
            TargetSeat = targetSeat;
        }
    }

    /// <summary>
    /// Decides where the special tiles go at the start of a Phase: Soul tiles away from Apostles, Heal and
    /// Purify partly placed near the Apostles who need them. A pure function: it reads the state, changes
    /// nothing, and the same seed with the same state always gives the same answer.
    /// </summary>
    public static class SpecialTileSpawner
    {
        // Used as the distance when nobody is alive to measure from.
        private const int FarAway = 99;

        /// <summary>
        /// Mixes a number drawn from the match's random with the Phase number into a seed. A fixed integer
        /// hash, so every machine gets the same seed. Phase is mixed in so two Phases never reuse a sequence.
        /// </summary>
        public static int MixSeed(int drawn, int phase)
        {
            unchecked
            {
                uint h = (uint)drawn;
                h ^= (uint)phase * 0x9E3779B9u;
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return (int)h;
            }
        }

        /// <summary>
        /// Plans a fresh set of special tiles. Candidates are interior tiles with no living Apostle, not the
        /// Ascension tile, not blocked and not already chosen. Never throws for lack of room: it places what fits.
        /// previousTargets are the Apostle ids who got a targeted tile last Phase (may be null).
        /// </summary>
        public static List<SpawnedTile> Plan(HexBoard board, IReadOnlyList<ApostleState> apostles,
            bool hasAscensionTile, HexCoord ascensionTile, Func<HexCoord, bool> isBlocked,
            IReadOnlyCollection<int> previousTargets, SpecialTileSpawnConfig config, int seed)
        {
            if (board == null)
                throw new ArgumentNullException(nameof(board));
            if (apostles == null)
                throw new ArgumentNullException(nameof(apostles));
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            var random = new Random(seed);
            var result = new List<SpawnedTile>();

            // Living Apostles by seat id, so the order never depends on how the caller stored them.
            var living = new List<ApostleState>();
            for (int i = 0; i < apostles.Count; i++)
            {
                if (!apostles[i].IsEliminated)
                    living.Add(apostles[i]);
            }
            living.Sort((a, b) => a.Id.CompareTo(b.Id));

            var candidates = new List<HexCoord>();
            for (int i = 0; i < board.Tiles.Count; i++)
            {
                HexCoord tile = board.Tiles[i];
                if (board.IsEdge(tile))
                    continue;
                if (hasAscensionTile && tile == ascensionTile)
                    continue;
                if (isBlocked != null && isBlocked(tile))
                    continue;
                if (IsOccupied(living, tile))
                    continue;
                candidates.Add(tile);
            }
            candidates.Sort(CompareTiles);

            PlaceSouls(candidates, living, config, random, result);

            int targetedHeal = PlaceTargeted(true, candidates, living, previousTargets, config, random, result);
            int targetedPurify = PlaceTargeted(false, candidates, living, previousTargets, config, random, result);

            // Targeted tiles count toward the base number, so base fill only adds the rest.
            FillBase(SpecialTileType.Heal, config.baseHeal - targetedHeal, candidates, random, result);
            FillBase(SpecialTileType.Purify, config.basePurify - targetedPurify, candidates, random, result);
            return result;
        }

        private static int CompareTiles(HexCoord a, HexCoord b)
        {
            int q = a.Q.CompareTo(b.Q);
            return q != 0 ? q : a.R.CompareTo(b.R);
        }

        private static bool IsOccupied(List<ApostleState> living, HexCoord tile)
        {
            for (int i = 0; i < living.Count; i++)
            {
                if (living[i].Position == tile)
                    return true;
            }
            return false;
        }

        private static int NearestDistance(List<ApostleState> living, HexCoord tile)
        {
            int best = FarAway;
            for (int i = 0; i < living.Count; i++)
                best = Math.Min(best, HexCoord.Distance(living[i].Position, tile));
            return best;
        }

        private static void PlaceSouls(List<HexCoord> candidates, List<ApostleState> living,
            SpecialTileSpawnConfig config, Random random, List<SpawnedTile> result)
        {
            var weights = new List<double>();
            var pool = new List<int>();
            for (int n = 0; n < config.baseSoul && candidates.Count > 0; n++)
            {
                pool.Clear();
                weights.Clear();
                double total = 0;
                int farthest = -1;
                int farthestDistance = -1;
                int farthestTies = 0;
                for (int i = 0; i < candidates.Count; i++)
                {
                    int d = NearestDistance(living, candidates[i]);
                    if (d >= config.soulMinDistance)
                    {
                        double w = Math.Pow(d, config.soulDistanceWeightPower);
                        pool.Add(i);
                        weights.Add(w);
                        total += w;
                    }
                    // Fallback bookkeeping: farthest tile, ties broken by reservoir sampling.
                    if (d > farthestDistance)
                    {
                        farthestDistance = d;
                        farthest = i;
                        farthestTies = 1;
                    }
                    else if (d == farthestDistance)
                    {
                        farthestTies++;
                        if (random.Next(farthestTies) == 0)
                            farthest = i;
                    }
                }

                int pick = farthest;
                if (pool.Count > 0)
                {
                    double roll = random.NextDouble() * total;
                    pick = pool[pool.Count - 1];
                    for (int i = 0; i < pool.Count; i++)
                    {
                        roll -= weights[i];
                        if (roll < 0)
                        {
                            pick = pool[i];
                            break;
                        }
                    }
                }
                result.Add(new SpawnedTile(candidates[pick], SpecialTileType.Soul, 0));
                candidates.RemoveAt(pick);
            }
        }

        // Places Heal (heal = true) or Purify tiles near the Apostles who need them. Returns how many were placed.
        private static int PlaceTargeted(bool heal, List<HexCoord> candidates, List<ApostleState> living,
            IReadOnlyCollection<int> previousTargets, SpecialTileSpawnConfig config, Random random,
            List<SpawnedTile> result)
        {
            int baseCount = heal ? config.baseHeal : config.basePurify;
            int cap = Math.Min(heal ? config.maxTargetedHealPerPhase : config.maxTargetedPurifyPerPhase, baseCount);
            if (cap <= 0)
                return 0;

            var needy = new List<ApostleState>();
            for (int i = 0; i < living.Count; i++)
            {
                bool needs = heal ? VesselRatio(living[i]) <= config.healLowVesselThreshold
                                  : living[i].Corruption >= config.purifyCorruptionThreshold;
                if (needs)
                    needy.Add(living[i]);
            }
            Shuffle(needy, random);

            SpecialTileType type = heal ? SpecialTileType.Heal : SpecialTileType.Purify;
            int nearMin = heal ? config.healNearMin : config.purifyNearMin;
            int nearMax = heal ? config.healNearMax : config.purifyNearMax;
            int placed = 0;
            for (int i = 0; i < needy.Count && placed < cap; i++)
            {
                ApostleState apostle = needy[i];
                double chance = heal ? HealChance(apostle, config) : PurifyChance(apostle, config);
                if (previousTargets != null && Contains(previousTargets, apostle.Id))
                    chance *= config.repeatPenalty;
                if (random.NextDouble() >= chance)
                    continue;

                int pick = PickNear(candidates, living, apostle, nearMin, nearMax, random);
                if (pick < 0)
                    continue; // nothing fits for this Apostle, and there is no retry
                result.Add(new SpawnedTile(candidates[pick], type, apostle.Id));
                candidates.RemoveAt(pick);
                placed++;
            }
            return placed;
        }

        private static double VesselRatio(ApostleState a) => (double)a.Vessel / GameConstants.MaxVessel;

        private static double HealChance(ApostleState a, SpecialTileSpawnConfig c)
        {
            double need = 1.0 - VesselRatio(a) / c.healLowVesselThreshold;
            return Lerp(c.healChanceMin, c.healChanceMax, Clamp01(need));
        }

        private static double PurifyChance(ApostleState a, SpecialTileSpawnConfig c)
        {
            double span = GameConstants.SevereCorruptionThreshold - c.purifyCorruptionThreshold;
            double need = span > 0 ? (a.Corruption - c.purifyCorruptionThreshold) / span : 1.0;
            return Lerp(c.purifyChanceMin, c.purifyChanceMax, Clamp01(need));
        }

        // Tiles in range where this Apostle is strictly the closest living one win; otherwise any tile in range.
        private static int PickNear(List<HexCoord> candidates, List<ApostleState> living, ApostleState apostle,
            int nearMin, int nearMax, Random random)
        {
            int preferredCount = 0, preferred = -1, anyCount = 0, any = -1;
            for (int i = 0; i < candidates.Count; i++)
            {
                int d = HexCoord.Distance(apostle.Position, candidates[i]);
                if (d < nearMin || d > nearMax)
                    continue;

                // Reservoir sampling keeps the pick uniform without a second list.
                anyCount++;
                if (random.Next(anyCount) == 0)
                    any = i;

                if (IsStrictlyClosest(living, apostle, candidates[i], d))
                {
                    preferredCount++;
                    if (random.Next(preferredCount) == 0)
                        preferred = i;
                }
            }
            return preferredCount > 0 ? preferred : any;
        }

        private static bool IsStrictlyClosest(List<ApostleState> living, ApostleState apostle, HexCoord tile, int distance)
        {
            for (int i = 0; i < living.Count; i++)
            {
                if (living[i] != apostle && HexCoord.Distance(living[i].Position, tile) <= distance)
                    return false;
            }
            return true;
        }

        private static void FillBase(SpecialTileType type, int missing, List<HexCoord> candidates, Random random,
            List<SpawnedTile> result)
        {
            for (int k = 0; k < missing && candidates.Count > 0; k++)
            {
                int pick = random.Next(candidates.Count);
                result.Add(new SpawnedTile(candidates[pick], type, 0));
                candidates.RemoveAt(pick);
            }
        }

        private static void Shuffle(List<ApostleState> list, Random random)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                ApostleState t = list[i];
                list[i] = list[j];
                list[j] = t;
            }
        }

        private static bool Contains(IReadOnlyCollection<int> ids, int id)
        {
            foreach (int x in ids)
            {
                if (x == id)
                    return true;
            }
            return false;
        }

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;
        private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);
    }
}
