using System;
using System.Collections.Generic;
using NUnit.Framework;
using SoulBind.Core;

namespace SoulBind.Tests.EditMode
{
    /// <summary>Where special tiles spawn at the start of a Phase: Soul tiles away, Heal and Purify near need.</summary>
    public class SpecialTileSpawnerTests
    {
        private const int Runs = 10000;
        private static readonly SpecialTileSpawnConfig Config = SpecialTileSpawnConfig.Default;

        // A hexagon of tiles with the given radius around (0, 0). Its edge ring is radius, the rest is interior.
        private static HexBoard Hexagon(int radius)
        {
            var tiles = new List<HexCoord>();
            for (int q = -radius; q <= radius; q++)
            {
                for (int r = -radius; r <= radius; r++)
                {
                    if (Math.Abs(q + r) <= radius)
                        tiles.Add(new HexCoord(q, r));
                }
            }
            return new HexBoard(tiles);
        }

        private static ApostleState Apostle(int id, HexCoord at, int vessel = 50, int corruption = 0)
        {
            var a = new ApostleState(id, at, 5);
            a.TakeDamage(GameConstants.MaxVessel - vessel);
            a.AddCorruption(corruption);
            return a;
        }

        private static List<SpawnedTile> Plan(HexBoard board, IReadOnlyList<ApostleState> apostles, int seed,
            IReadOnlyCollection<int> previous = null, SpecialTileSpawnConfig config = null,
            Func<HexCoord, bool> blocked = null, bool hasAscension = false, HexCoord ascension = default) =>
            SpecialTileSpawner.Plan(board, apostles, hasAscension, ascension, blocked, previous, config ?? Config, seed);

        private static int Count(List<SpawnedTile> tiles, SpecialTileType type)
        {
            int n = 0;
            foreach (SpawnedTile t in tiles)
            {
                if (t.Type == type)
                    n++;
            }
            return n;
        }

        // Two Apostles on the standard board, far apart, with the given Vessel and Corruption.
        private static ApostleState[] Pair(int vessel1, int vessel2, int corruption1 = 0, int corruption2 = 0)
        {
            return new[]
            {
                Apostle(1, new HexCoord(0, 6), vessel1, corruption1),
                Apostle(2, new HexCoord(8, 6), vessel2, corruption2)
            };
        }

        [Test]
        public void SameSeedAndState_GivesTheSameOutput()
        {
            HexBoard board = StandardBoard.Create();
            ApostleState[] apostles = Pair(5, 20, 7, 0);

            List<SpawnedTile> a = Plan(board, apostles, 42);
            List<SpawnedTile> b = Plan(board, apostles, 42);

            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Tile, b[i].Tile);
                Assert.AreEqual(a[i].Type, b[i].Type);
                Assert.AreEqual(a[i].TargetSeat, b[i].TargetSeat);
            }
        }

        [Test]
        public void ApostleOrderInTheList_DoesNotChangeTheOutput()
        {
            HexBoard board = StandardBoard.Create();
            ApostleState[] apostles = Pair(5, 20, 7, 0);
            ApostleState[] reversed = { apostles[1], apostles[0] };

            List<SpawnedTile> a = Plan(board, apostles, 9);
            List<SpawnedTile> b = Plan(board, reversed, 9);

            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
                Assert.AreEqual(a[i].Tile, b[i].Tile);
        }

        [Test]
        public void MixSeed_IsStable_AndDiffersByPhase()
        {
            Assert.AreEqual(SpecialTileSpawner.MixSeed(1234, 2), SpecialTileSpawner.MixSeed(1234, 2));
            Assert.AreNotEqual(SpecialTileSpawner.MixSeed(1234, 2), SpecialTileSpawner.MixSeed(1234, 3));
        }

        [Test]
        public void SoulTiles_KeepTheirDistance_WhenALegalTileExists()
        {
            HexBoard board = Hexagon(4); // interior has radius 3
            ApostleState[] apostles = { Apostle(1, new HexCoord(-3, 0)) };

            for (int seed = 0; seed < 300; seed++)
            {
                foreach (SpawnedTile t in Plan(board, apostles, seed))
                {
                    if (t.Type == SpecialTileType.Soul)
                        Assert.GreaterOrEqual(HexCoord.Distance(t.Tile, apostles[0].Position), Config.soulMinDistance);
                }
            }
        }

        [Test]
        public void SoulTiles_FallBackToTheFarthestTile_WhenNoneIsFarEnough()
        {
            HexBoard board = Hexagon(3); // interior has radius 2: nothing is 3 steps from the centre
            ApostleState[] apostles = { Apostle(1, new HexCoord(0, 0)) };

            for (int seed = 0; seed < 100; seed++)
            {
                List<SpawnedTile> plan = Plan(board, apostles, seed);
                Assert.AreEqual(3, Count(plan, SpecialTileType.Soul));
                foreach (SpawnedTile t in plan)
                {
                    if (t.Type == SpecialTileType.Soul)
                        Assert.AreEqual(2, HexCoord.Distance(t.Tile, apostles[0].Position), "The farthest interior ring");
                }
            }
        }

        [Test]
        public void NeverOnOccupiedEdgeBlockedOrAscensionTiles_AndNoDuplicates()
        {
            HexBoard board = StandardBoard.Create();
            var interior = new List<HexCoord>();
            foreach (HexCoord t in board.Tiles)
            {
                if (!board.IsEdge(t))
                    interior.Add(t);
            }

            for (int players = 2; players <= 6; players++)
            {
                for (int seed = 0; seed < 200; seed++)
                {
                    var random = new Random(seed * 7 + players);
                    var apostles = new List<ApostleState>();
                    var used = new HashSet<HexCoord>();
                    for (int i = 1; i <= players; i++)
                    {
                        HexCoord at;
                        do { at = board.Tiles[random.Next(board.TileCount)]; } while (!used.Add(at));
                        ApostleState a = Apostle(i, at, 1 + random.Next(50), random.Next(12));
                        if (random.Next(6) == 0)
                            a.TakeDamage(100); // some are eliminated and don't block anything
                        apostles.Add(a);
                    }
                    HexCoord ascension = interior[random.Next(interior.Count)];
                    var blocked = new HashSet<HexCoord>();
                    for (int i = 0; i < 10; i++)
                        blocked.Add(interior[random.Next(interior.Count)]);

                    List<SpawnedTile> plan = Plan(board, apostles, seed, null, null,
                        t => blocked.Contains(t), true, ascension);

                    var seen = new HashSet<HexCoord>();
                    foreach (SpawnedTile t in plan)
                    {
                        Assert.IsTrue(seen.Add(t.Tile), "No duplicate tile");
                        Assert.IsFalse(board.IsEdge(t.Tile), "Not on an edge");
                        Assert.IsFalse(blocked.Contains(t.Tile), "Not on a blocked tile");
                        Assert.AreNotEqual(ascension, t.Tile, "Not on the Ascension tile");
                        foreach (ApostleState a in apostles)
                            Assert.IsTrue(a.IsEliminated || a.Position != t.Tile, "Not under a living Apostle");
                    }
                    Assert.AreEqual(3, Count(plan, SpecialTileType.Soul));
                    Assert.AreEqual(3, Count(plan, SpecialTileType.Heal));
                    Assert.AreEqual(3, Count(plan, SpecialTileType.Purify));
                }
            }
        }

        // How often an Apostle got a targeted tile of this type over many seeded runs.
        private static double TargetRate(IReadOnlyList<ApostleState> apostles, int seat, SpecialTileType type,
            IReadOnlyCollection<int> previous = null)
        {
            HexBoard board = StandardBoard.Create();
            int hits = 0;
            for (int seed = 0; seed < Runs; seed++)
            {
                foreach (SpawnedTile t in Plan(board, apostles, seed, previous))
                {
                    if (t.Type == type && t.TargetSeat == seat)
                    {
                        hits++;
                        break;
                    }
                }
            }
            return (double)hits / Runs;
        }

        [Test]
        public void LowVessel_GetsFarMoreTargetedHeal_ThanAnApostleJustUnderTheLine()
        {
            // 10% Vessel: chance 0.25 + 0.6 * 0.75 = 0.70. 40% Vessel: chance 0.25.
            double veryLow = TargetRate(Pair(5, 50), 1, SpecialTileType.Heal);
            double atLine = TargetRate(Pair(20, 50), 1, SpecialTileType.Heal);

            Assert.AreEqual(0.70, veryLow, 0.05);
            Assert.AreEqual(0.25, atLine, 0.05);
            Assert.Greater(veryLow, atLine * 2);
        }

        [Test]
        public void FullVessel_OnlyGetsBaseHealTiles()
        {
            HexBoard board = StandardBoard.Create();
            ApostleState[] apostles = Pair(50, 50);
            for (int seed = 0; seed < Runs; seed++)
            {
                List<SpawnedTile> plan = Plan(board, apostles, seed);
                foreach (SpawnedTile t in plan)
                    Assert.AreEqual(0, t.TargetSeat);
                Assert.AreEqual(3, Count(plan, SpecialTileType.Heal));
            }
        }

        [Test]
        public void TargetedPurify_ScalesFromCorruption5To10()
        {
            double at5 = TargetRate(Pair(50, 50, 5), 1, SpecialTileType.Purify);
            double at7 = TargetRate(Pair(50, 50, 7), 1, SpecialTileType.Purify);
            double at10 = TargetRate(Pair(50, 50, 10), 1, SpecialTileType.Purify);
            double at4 = TargetRate(Pair(50, 50, 4), 1, SpecialTileType.Purify);

            Assert.AreEqual(0.0, at4, 0.0, "Below the threshold: only base tiles");
            Assert.AreEqual(0.25, at5, 0.05);
            Assert.AreEqual(0.51, at7, 0.05);
            Assert.AreEqual(0.90, at10, 0.05);
        }

        [Test]
        public void SwappingSeatNumbers_DoesNotChangeTheTargetingRate()
        {
            // Same two places and states; only the seat ids are swapped.
            ApostleState[] normal =
            {
                Apostle(1, new HexCoord(0, 6), 5), Apostle(2, new HexCoord(8, 6), 5)
            };
            ApostleState[] swapped =
            {
                Apostle(2, new HexCoord(0, 6), 5), Apostle(1, new HexCoord(8, 6), 5)
            };

            double leftNormal = TargetRate(normal, 1, SpecialTileType.Heal);
            double leftSwapped = TargetRate(swapped, 2, SpecialTileType.Heal);

            Assert.AreEqual(leftNormal, leftSwapped, 0.03);
        }

        [Test]
        public void RepeatPenalty_LowersBackToBackTargeting()
        {
            ApostleState[] apostles = Pair(5, 50);
            double fresh = TargetRate(apostles, 1, SpecialTileType.Heal);
            double again = TargetRate(apostles, 1, SpecialTileType.Heal, new[] { 1 });

            Assert.AreEqual(0.5, again / fresh, 0.08);
        }

        [Test]
        public void TwoPlayers_AndSixPlayers_AlwaysGetFullSets()
        {
            HexBoard board = StandardBoard.Create();
            foreach (int players in new[] { 2, 6 })
            {
                List<HexCoord> spawns = SpawnPlanner.PickSpread(board, players);
                var apostles = new List<ApostleState>();
                for (int i = 0; i < players; i++)
                    apostles.Add(Apostle(i + 1, spawns[i], 10, 8));
                for (int seed = 0; seed < 500; seed++)
                {
                    List<SpawnedTile> plan = Plan(board, apostles, seed);
                    Assert.AreEqual(9, plan.Count);
                }
            }
        }

        [Test]
        public void VeryFewCandidates_PlacesWhatFits_WithoutThrowing()
        {
            HexBoard board = Hexagon(2); // interior is 7 tiles
            ApostleState[] apostles =
            {
                Apostle(1, new HexCoord(0, 0), 5, 10), Apostle(2, new HexCoord(1, 0), 5, 10)
            };

            for (int seed = 0; seed < 200; seed++)
            {
                List<SpawnedTile> plan = Plan(board, apostles, seed);
                Assert.AreEqual(5, plan.Count, "Only five free interior tiles");
                var seen = new HashSet<HexCoord>();
                foreach (SpawnedTile t in plan)
                    Assert.IsTrue(seen.Add(t.Tile));
            }
        }

        [Test]
        public void NoCandidatesAtAll_GivesAnEmptyPlan()
        {
            HexBoard board = Hexagon(1); // only the centre is interior
            ApostleState[] apostles = { Apostle(1, new HexCoord(0, 0)) };

            Assert.AreEqual(0, Plan(board, apostles, 1).Count);
        }

        [Test]
        public void EveryoneHealthy_OnlyBaseTiles()
        {
            HexBoard board = StandardBoard.Create();
            ApostleState[] apostles = Pair(50, 45, 0, 4);
            for (int seed = 0; seed < 500; seed++)
            {
                foreach (SpawnedTile t in Plan(board, apostles, seed))
                    Assert.AreEqual(0, t.TargetSeat);
            }
        }

        [Test]
        public void EveryoneLow_RespectsTheCaps_AndTheBaseCount()
        {
            HexBoard board = StandardBoard.Create();
            var apostles = new List<ApostleState>
            {
                Apostle(1, new HexCoord(0, 6), 3, 12),
                Apostle(2, new HexCoord(4, 6), 3, 12),
                Apostle(3, new HexCoord(8, 6), 3, 12),
                Apostle(4, new HexCoord(3, 3), 3, 12)
            };

            for (int seed = 0; seed < 1000; seed++)
            {
                List<SpawnedTile> plan = Plan(board, apostles, seed);
                int healTargeted = 0, purifyTargeted = 0;
                foreach (SpawnedTile t in plan)
                {
                    if (t.TargetSeat != 0 && t.Type == SpecialTileType.Heal) healTargeted++;
                    if (t.TargetSeat != 0 && t.Type == SpecialTileType.Purify) purifyTargeted++;
                }
                Assert.LessOrEqual(healTargeted, Config.maxTargetedHealPerPhase);
                Assert.LessOrEqual(purifyTargeted, Config.maxTargetedPurifyPerPhase);
                Assert.AreEqual(3, Count(plan, SpecialTileType.Heal), "Targeted tiles count toward the base");
                Assert.AreEqual(3, Count(plan, SpecialTileType.Purify));
            }
        }

        [Test]
        public void TargetedCount_NeverExceedsTheBaseCount()
        {
            var config = new SpecialTileSpawnConfig { baseHeal = 1, maxTargetedHealPerPhase = 2, healChanceMin = 1f, healChanceMax = 1f };
            HexBoard board = StandardBoard.Create();
            ApostleState[] apostles = Pair(3, 3);

            for (int seed = 0; seed < 200; seed++)
                Assert.AreEqual(1, Count(Plan(board, apostles, seed, null, config), SpecialTileType.Heal));
        }

        [Test]
        public void MatchPhaseChange_ReplacesTheOldTiles_WithAFreshValidSet()
        {
            HexBoard board = StandardBoard.Create();
            Match match = Match.Create(3, board, SpawnPlanner.PickSpread(board, 3), new Random(11));
            var before = new Dictionary<HexCoord, SpecialTileType>(match.Battlefield.Specials.Active);
            int raised = 0;
            match.Battlefield.Specials.Respawned += _ => raised++;

            for (int i = 0; i < 40 && !match.IsAwaitingPhaseStart; i++)
                match.EndTurn();
            Assume.That(match.IsAwaitingPhaseStart);
            match.BeginNextPhase(TurnDirection.Forward);

            SpecialTiles tiles = match.Battlefield.Specials;
            Assert.AreEqual(1, raised);
            Assert.AreEqual(3, tiles.CountOf(SpecialTileType.Heal));
            Assert.AreEqual(3, tiles.CountOf(SpecialTileType.Purify));
            Assert.AreEqual(3, tiles.CountOf(SpecialTileType.Soul));
            foreach (KeyValuePair<HexCoord, SpecialTileType> pair in tiles.Active)
            {
                Assert.IsFalse(board.IsEdge(pair.Key));
                Assert.IsNull(match.Battlefield.GetApostleAt(pair.Key));
            }
            // A full clear, not a top-up: the set is a new draw (the chance of an identical one is negligible).
            bool same = before.Count == tiles.Active.Count;
            foreach (KeyValuePair<HexCoord, SpecialTileType> pair in before)
                same &= tiles.Active.TryGetValue(pair.Key, out SpecialTileType t) && t == pair.Value;
            Assert.IsFalse(same);
        }

        [Test]
        public void TargetedTile_IsPlacedWithinTheNearRange()
        {
            HexBoard board = StandardBoard.Create();
            ApostleState[] apostles = Pair(5, 50);
            for (int seed = 0; seed < 500; seed++)
            {
                foreach (SpawnedTile t in Plan(board, apostles, seed))
                {
                    if (t.TargetSeat == 1)
                    {
                        int d = HexCoord.Distance(apostles[0].Position, t.Tile);
                        Assert.That(d, Is.InRange(Config.healNearMin, Config.healNearMax));
                    }
                }
            }
        }
    }
}
