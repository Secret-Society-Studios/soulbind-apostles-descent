using NUnit.Framework;
using SoulBind.Core;

namespace SoulBind.Tests.EditMode
{
    public class BotDifficultyTests
    {
        private static Match NewMatch(int players, int seed)
        {
            HexBoard board = StandardBoard.Create();
            return Match.Create(players, board, SpawnPlanner.PickSpread(board, players), new System.Random(seed));
        }

        [Test]
        public void Factory_ReturnsTheRightBot()
        {
            Assert.AreEqual("SimpleBot", BotFactory.Create(BotDifficulty.Easy, 1).Name);
            Assert.AreEqual("MixedBot", BotFactory.Create(BotDifficulty.Normal, 1).Name);
            Assert.AreEqual("SmartBot", BotFactory.Create(BotDifficulty.Hard, 1).Name);
        }

        [Test]
        public void MixedBot_ShareZero_ActsLikeSimpleBot()
        {
            Match match = NewMatch(3, 5);
            Assert.AreEqual(new SimpleBot().Decide(match), new MixedBot(0.0, 9).Decide(match));
        }

        [Test]
        public void MixedBot_ShareOne_ActsLikeSmartBot()
        {
            Match match = NewMatch(3, 5);
            Assert.AreEqual(new SmartBot().Decide(match), new MixedBot(1.0, 9).Decide(match));
        }

        [Test]
        public void MixedBot_SameSeed_MakesTheSameChoices()
        {
            Assert.AreEqual(Play(21, 7, 120), Play(21, 7, 120));
        }

        // Runs a bot-only match and returns a trace of every action chosen.
        private static string Play(int matchSeed, int botSeed, int maxActions)
        {
            Match match = NewMatch(3, matchSeed);
            var bot = new MixedBot(0.5, botSeed);
            var trace = new System.Text.StringBuilder();
            for (int i = 0; i < maxActions && !match.IsOver; i++)
            {
                BotAction action = bot.Decide(match);
                trace.Append(action).Append(';');
                if (!SimpleBot.Apply(match, action) && match.CurrentApostle != null)
                    match.EndTurn();
            }
            return trace.ToString();
        }

        [Test]
        public void NormalBots_FinishSeededMatchesWithoutRefusedActions()
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                Match match = NewMatch(3, seed);
                IBot bot = BotFactory.Create(BotDifficulty.Normal, seed);
                int refused = 0;
                for (int i = 0; i < 400 && !match.IsOver; i++)
                {
                    BotAction action = bot.Decide(match);
                    if (SimpleBot.Apply(match, action))
                        continue;
                    refused++;
                    if (match.CurrentApostle != null)
                        match.EndTurn();
                }
                Assert.AreEqual(0, refused, $"seed {seed}");
            }
        }
    }
}
