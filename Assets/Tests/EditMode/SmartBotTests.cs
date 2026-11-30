using System;
using System.Collections.Generic;
using NUnit.Framework;
using SoulBind.Core;

namespace SoulBind.Tests.EditMode
{
    /// <summary>
    /// SmartBot tries plays on a copy of the match: the real match must not change while it thinks,
    /// and every action it picks must be one the rules allow.
    /// </summary>
    public class SmartBotTests
    {
        private static Match NewMatch(int players, int seed)
        {
            HexBoard board = StandardBoard.Create();
            return Match.Create(players, board, SpawnPlanner.PickSpread(board, players), new Random(seed));
        }

        // Thinking must leave the real match exactly as it was.
        [Test]
        public void Decide_DoesNotChangeTheMatch()
        {
            Match match = NewMatch(4, 3);
            var bot = new SmartBot();
            for (int i = 0; i < 40 && !match.IsOver; i++)
            {
                byte[] before = match.CaptureSnapshot(0).ToBytes();
                BotAction action = bot.Decide(match);
                byte[] after = match.CaptureSnapshot(0).ToBytes();
                CollectionAssert.AreEqual(before, after, $"Deciding '{action}' changed the match");
                if (!SimpleBot.Apply(match, action) && match.CurrentApostle != null)
                    match.EndTurn();
            }
        }

        // Every action it picks on a free turn is one the rules accept.
        [Test]
        public void Decide_PicksLegalActions()
        {
            Match match = NewMatch(2, 11);
            var bot = new SmartBot();
            int refused = 0;
            for (int i = 0; i < 200 && !match.IsOver; i++)
            {
                BotAction action = bot.Decide(match);
                if (SimpleBot.Apply(match, action))
                    continue;
                refused++;
                if (match.CurrentApostle != null)
                    match.EndTurn();
            }
            Assert.AreEqual(0, refused);
        }

        // A short batch with SmartBot plays every match and fills in cards and combos.
        [Test]
        public void BalanceRun_WithSmartBot_PlaysEveryMatch()
        {
            BalanceReport report = BalanceSimulator.Run(2, 2, 5, new SmartBot());

            Assert.AreEqual(2, report.Matches);
            Assert.AreEqual("SmartBot", report.BotName);
            Assert.AreEqual(ElementCombo.ElementCount, report.Combos.Count);
            int plays = 0;
            foreach (CardStat stat in report.Cards)
                plays += stat.Plays;
            Assert.Greater(plays, 0);
        }

        // ---- Queueing before the attack ----

        // Both Apostles get this hand (plus Fools to draw), so it does not matter who plays first.
        private static Match MatchWithHand(params ArcanaId[] hand)
        {
            var stack = new List<ArcanaId>();
            foreach (ArcanaId card in hand)
            {
                stack.Add(card);
                stack.Add(card);
            }
            for (int i = 0; i < 12; i++)
                stack.Add(ArcanaId.Fool);

            HexBoard board = StandardBoard.Create();
            return Match.Create(2, board, SpawnPlanner.PickSpread(board, 2), new Random(1),
                Deck.CreateStacked(stack, new Random(2)));
        }

        // Puts the other Apostle on a free tile next to the current one and returns it.
        private static ApostleState OpponentNextToCurrent(Match match)
        {
            IReadOnlyList<ApostleState> apostles = match.Battlefield.Apostles;
            ApostleState opponent = apostles[0] == match.CurrentApostle ? apostles[1] : apostles[0];
            IReadOnlyList<HexCoord> neighbors = match.Battlefield.Board.GetNeighborsOnBoard(match.CurrentApostle.Position);
            for (int i = 0; i < neighbors.Count; i++)
            {
                if (!match.Battlefield.IsOccupied(neighbors[i]))
                {
                    opponent.MoveTo(neighbors[i]);
                    return opponent;
                }
            }
            throw new InvalidOperationException("No free tile next to the current Apostle.");
        }

        // A queued card stays in the queue (not resolved) and its ATK joins the attack that starts next.
        [Test]
        public void QueueCard_WaitsInTheQueue_ThenJoinsTheAttack()
        {
            Match match = MatchWithHand(ArcanaId.Magician, ArcanaId.Death, ArcanaId.Fool, ArcanaId.Fool, ArcanaId.Fool);
            ApostleState opponent = OpponentNextToCurrent(match);

            Assert.IsTrue(SimpleBot.Apply(match, BotAction.QueueCard(ArcanaId.Magician, 0)));
            Assert.AreEqual(EngagementState.Free, match.Engagement);
            CollectionAssert.AreEqual(new[] { ArcanaId.Magician }, match.AttackCards, "Still waiting, not resolved");

            Assert.IsTrue(SimpleBot.Apply(match, BotAction.PlayCard(ArcanaId.Death, opponent.Id, 0)));
            Assert.AreEqual(EngagementState.Engaged, match.Engagement);
            Assert.AreEqual(10, match.PendingAttack, "Death 7 + Magician 2 + its in-attack bonus 1");
        }

        // It is refused while Engaged, so a bot can never queue into the middle of an attack by mistake.
        [Test]
        public void QueueCard_WhileEngaged_IsRefused()
        {
            Match match = MatchWithHand(ArcanaId.Magician, ArcanaId.Death, ArcanaId.Fool, ArcanaId.Fool, ArcanaId.Fool);
            ApostleState opponent = OpponentNextToCurrent(match);
            Assert.IsTrue(SimpleBot.Apply(match, BotAction.PlayCard(ArcanaId.Death, opponent.Id, 0)));

            Assert.IsFalse(SimpleBot.Apply(match, BotAction.QueueCard(ArcanaId.Magician, 0)));
        }

        // The opponent has 4 Vessel left. A Magician alone hits for 3 (not enough); with the Hierophant
        // (0 printed ATK, +2 in an attack) stacked in, the hit is 5 and eliminates them. SimpleBot never adds
        // a card with no printed ATK to an attack, so SmartBot has to look for the stack (queued or engaging).
        [Test]
        public void SmartBot_StacksTheQueueIntoItsAttack()
        {
            Match match = MatchWithHand(ArcanaId.Magician, ArcanaId.Hierophant, ArcanaId.Fool, ArcanaId.Fool, ArcanaId.Fool);
            ApostleState me = match.CurrentApostle;
            ApostleState opponent = OpponentNextToCurrent(match);
            opponent.TakeDamage(GameConstants.StartingVessel - 4);
            Assume.That(opponent.Vessel + opponent.Defense, Is.EqualTo(4));
            var bot = new SmartBot();

            for (int i = 0; i < 30 && match.CurrentApostle == me && !match.IsOver; i++)
            {
                BotAction action = bot.Decide(match);
                Assert.IsTrue(SimpleBot.Apply(match, action), $"Refused: {action}");
            }

            Assert.IsTrue(opponent.IsEliminated, "Hierophant + Magician together (5 ATK) are lethal");
        }

        // Whole matches with SmartBots (which now queue before attacking) finish with no refused action.
        [TestCase(2, 21)]
        [TestCase(4, 22)]
        [TestCase(6, 23)]
        public void FullMatch_WithSmartBots_FinishesWithoutRefusals(int players, int seed)
        {
            Match match = NewMatch(players, seed);
            var bot = new SmartBot();
            int refused = 0;
            int queued = 0;
            Assert.DoesNotThrow(() =>
            {
                for (int i = 0; i < 6000 && !match.IsOver; i++)
                {
                    BotAction action = bot.Decide(match);
                    if (action.Kind == BotActionKind.QueueCard)
                        queued++;
                    if (SimpleBot.Apply(match, action))
                        continue;
                    refused++;
                    if (match.CurrentApostle == null)
                        break;
                    match.EndTurn();
                }
            });
            Assert.AreEqual(0, refused);
            Assert.IsTrue(match.IsOver, $"Stalled after 6000 actions ({queued} queued)");
        }

        // ---- Smarter play: Awakening, crowding, hunting ----

        // A match where everyone holds only Fools (no ATK), so the choice is about moving, not cards.
        private static Match QuietMatch(int players)
        {
            var stack = new List<ArcanaId>();
            for (int i = 0; i < 60; i++)
                stack.Add(ArcanaId.Fool);
            HexBoard board = StandardBoard.Create();
            return Match.Create(players, board, SpawnPlanner.PickSpread(board, players), new Random(1),
                Deck.CreateStacked(stack, new Random(2)));
        }

        // Plays the bot until the acting Apostle's turn ends (or the match does).
        private static void PlayOutTurn(Match match, SmartBot bot)
        {
            int me = match.CurrentApostle.Id;
            for (int i = 0; i < 60 && !match.IsOver && match.CurrentApostle != null && match.CurrentApostle.Id == me; i++)
            {
                BotAction action = bot.Decide(match);
                Assert.IsTrue(SimpleBot.Apply(match, action), $"Refused: {action}");
            }
        }

        private static int FoesWithin(Match match, ApostleState me, int distance)
        {
            int count = 0;
            foreach (ApostleState other in match.Battlefield.Apostles)
            {
                if (other != me && !other.IsEliminated && HexCoord.Distance(me.Position, other.Position) <= distance)
                    count++;
            }
            return count;
        }

        // An Awakened bot spends its turn walking to the Ascension tile.
        [Test]
        public void SmartBot_WhenAwakened_MovesTowardTheAscensionTile()
        {
            Match match = QuietMatch(2);
            ApostleState me = match.CurrentApostle;
            me.AddSouls(GameConstants.SoulsToAwaken);
            match.RefreshGameState();
            Assume.That(match.Ascension.HasAwakened && match.Ascension.AwakenedId == me.Id);
            int before = HexCoord.Distance(me.Position, match.Ascension.Tile);

            PlayOutTurn(match, new SmartBot());

            Assert.IsTrue(match.IsOver || HexCoord.Distance(me.Position, match.Ascension.Tile) < before,
                "It should get closer to the Ascension tile");
        }

        // One Strike hits everyone next to the attacker, so the bot does not end its turn in a crowd
        // when it has nothing to attack with and can step away.
        [Test]
        public void SmartBot_WithNothingToAttackWith_LeavesACrowd()
        {
            Match match = QuietMatch(3);
            ApostleState me = match.CurrentApostle;
            var others = new List<ApostleState>();
            foreach (ApostleState a in match.Battlefield.Apostles)
            {
                if (a != me)
                    others.Add(a);
            }
            IReadOnlyList<HexCoord> neighbors = match.Battlefield.Board.GetNeighborsOnBoard(me.Position);
            int placed = 0;
            for (int i = 0; i < neighbors.Count && placed < others.Count; i++)
            {
                if (match.Battlefield.IsOccupied(neighbors[i]))
                    continue;
                others[placed++].MoveTo(neighbors[i]);
            }
            Assume.That(placed, Is.EqualTo(2));
            Assume.That(FoesWithin(match, me, 1), Is.EqualTo(2));

            PlayOutTurn(match, new SmartBot());

            Assert.Less(FoesWithin(match, me, 1), 2, "It should not stay next to both opponents");
        }

        // A rival is Awakened and out of reach: the bot closes in on them (or the Ascension tile)
        // instead of idling, since one hit drops them below 20 Souls.
        [Test]
        public void SmartBot_WhenARivalIsAwakened_ClosesIn()
        {
            Match match = QuietMatch(2);
            ApostleState me = match.CurrentApostle;
            ApostleState rival = match.Battlefield.Apostles[0] == me ? match.Battlefield.Apostles[1] : match.Battlefield.Apostles[0];
            foreach (HexCoord tile in match.Battlefield.Board.Tiles)
            {
                if (HexCoord.Distance(me.Position, tile) == 5 && !match.Battlefield.IsOccupied(tile))
                {
                    rival.MoveTo(tile);
                    break;
                }
            }
            Assume.That(HexCoord.Distance(me.Position, rival.Position), Is.EqualTo(5));
            rival.AddSouls(GameConstants.SoulsToAwaken);
            match.RefreshGameState();
            Assume.That(match.Ascension.AwakenedId, Is.EqualTo(rival.Id));
            int before = Math.Min(HexCoord.Distance(me.Position, rival.Position), HexCoord.Distance(me.Position, match.Ascension.Tile));

            PlayOutTurn(match, new SmartBot());

            int after = Math.Min(HexCoord.Distance(me.Position, rival.Position), HexCoord.Distance(me.Position, match.Ascension.Tile));
            Assert.Less(after, before);
        }

        // Rushing to Awaken: with a Soul tile in easy reach and 17+ Souls it should take the tile.
        [Test]
        public void SmartBot_NearAwakening_AwakensWhenItCan()
        {
            // Over many seeded 2-player matches, SmartBot should reach Awakening at least as often as a
            // match ends without it (the old bot often shied away from the 20th Soul).
            int awakened = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                Match match = NewMatch(2, seed);
                var bot = new SmartBot();
                for (int i = 0; i < 6000 && !match.IsOver; i++)
                {
                    if (match.Ascension.HasAwakened)
                    {
                        awakened++;
                        break;
                    }
                    if (!SimpleBot.Apply(match, bot.Decide(match)) && match.CurrentApostle != null)
                        match.EndTurn();
                }
            }
            Assert.GreaterOrEqual(awakened, 10, "Almost every duel should see someone Awaken");
        }

        // ---- Playbook: hit and run, cheap hits, Awakening timing ----

        // Puts the other Apostle on a free tile at exactly this distance from the current one.
        private static ApostleState OpponentAtDistance(Match match, int distance)
        {
            ApostleState me = match.CurrentApostle;
            ApostleState opponent = match.Battlefield.Apostles[0] == me ? match.Battlefield.Apostles[1] : match.Battlefield.Apostles[0];
            foreach (HexCoord tile in match.Battlefield.Board.Tiles)
            {
                if (HexCoord.Distance(me.Position, tile) == distance && !match.Battlefield.IsOccupied(tile))
                {
                    opponent.MoveTo(tile);
                    return opponent;
                }
            }
            throw new InvalidOperationException("No free tile at that distance.");
        }

        // Cards lock after a Strike but walking does not, so a bot that has struck uses the Capacity it has
        // left to step out of its victim's reach before the turn ends.
        [Test]
        public void SmartBot_AfterAStrike_WalksAwayFromTheVictim()
        {
            Match match = MatchWithHand(ArcanaId.Magician, ArcanaId.Fool, ArcanaId.Fool, ArcanaId.Fool, ArcanaId.Fool);
            ApostleState me = match.CurrentApostle;
            ApostleState opponent = OpponentNextToCurrent(match);
            int soulsBefore = opponent.Souls;

            PlayOutTurn(match, new SmartBot());

            Assume.That(opponent.Souls, Is.LessThan(soulsBefore), "The scenario expects the bot to strike");
            Assert.Greater(HexCoord.Distance(me.Position, opponent.Position), 1, "It should not stay next to the victim");
        }

        // Retreating after a Strike must not ask the rules for anything they refuse, and must not
        // touch the real match while the bot is only thinking about it.
        [Test]
        public void SmartBot_WhenDisengaged_OnlyWalksOrEndsTheTurn()
        {
            Match match = MatchWithHand(ArcanaId.Magician, ArcanaId.Fool, ArcanaId.Fool, ArcanaId.Fool, ArcanaId.Fool);
            OpponentNextToCurrent(match);
            var bot = new SmartBot();
            ApostleState me = match.CurrentApostle;
            for (int i = 0; i < 30 && match.Engagement != EngagementState.Disengaged && match.CurrentApostle == me; i++)
                Assert.IsTrue(SimpleBot.Apply(match, bot.Decide(match)));
            Assume.That(match.Engagement, Is.EqualTo(EngagementState.Disengaged), "The scenario expects a Strike");

            for (int i = 0; i < 20 && match.CurrentApostle == me; i++)
            {
                byte[] before = match.CaptureSnapshot(0).ToBytes();
                BotAction action = bot.Decide(match);
                CollectionAssert.AreEqual(before, match.CaptureSnapshot(0).ToBytes(), "Thinking changed the match");
                Assert.IsTrue(action.Kind == BotActionKind.Move || action.Kind == BotActionKind.EndTurn, $"Unexpected {action}");
                Assert.IsTrue(SimpleBot.Apply(match, action), $"Refused: {action}");
            }
            Assert.AreNotEqual(me, match.CurrentApostle, "The turn should end once there is nothing left to walk to");
        }

        // A broken DEF steals exactly 1 Soul whatever the ATK, so against an undefended victim the bot strikes
        // with one card and keeps the other (and the Capacity for the walk out). SimpleBot would add the Magician too.
        [Test]
        public void SmartBot_AgainstAnUndefendedVictim_StrikesWithOneCardAndKeepsTheRest()
        {
            Match match = MatchWithHand(ArcanaId.Magician, ArcanaId.Lovers, ArcanaId.Fool, ArcanaId.Fool, ArcanaId.Fool);
            ApostleState me = match.CurrentApostle;
            ApostleState opponent = OpponentNextToCurrent(match);
            int soulsBefore = opponent.Souls;
            int vesselBefore = opponent.Vessel;

            PlayOutTurn(match, new SmartBot());

            Assume.That(opponent.Souls, Is.LessThan(soulsBefore), "The scenario expects the bot to strike");
            Assert.AreEqual(4, vesselBefore - opponent.Vessel, "The Lovers alone (4 ATK), not the Lovers and the Magician (7)");
            Assert.Contains(ArcanaId.Magician, new List<ArcanaId>(match.GetHand(me.Id)), "The Magician stays in hand");
        }

        // An Awakened bot that is in an opponent's reach protects the Awakening with the DEF it holds
        // before it walks on (one broken DEF ends it, since it has no spare Soul).
        [Test]
        public void SmartBot_WhenAwakenedAndInReach_PlaysItsDefense()
        {
            Match match = MatchWithHand(ArcanaId.Star, ArcanaId.Fool, ArcanaId.Fool, ArcanaId.Fool, ArcanaId.Fool);
            ApostleState me = match.CurrentApostle;
            OpponentAtDistance(match, 3);
            me.AddSouls(GameConstants.SoulsToAwaken);
            match.RefreshGameState();
            Assume.That(match.Ascension.AwakenedId, Is.EqualTo(me.Id));

            PlayOutTurn(match, new SmartBot());

            Assert.IsTrue(match.IsOver || me.Defense > 0, "It should hold DEF while an opponent can reach it");
        }

        // Every Apostle of a finished match either held a card at some point or never did.
        [Test]
        public void BalanceRun_HadAndNotHad_CoverEveryApostle()
        {
            BalanceReport report = BalanceSimulator.Run(3, 4, 9);
            int finished = report.Matches - report.Stalled;
            foreach (CardStat stat in report.Cards)
            {
                Assert.AreEqual(finished * report.Players, stat.Had + stat.NotHad, stat.Card.ToString());
                Assert.LessOrEqual(stat.Holders, stat.Had, stat.Card.ToString());
            }
        }
    }
}
