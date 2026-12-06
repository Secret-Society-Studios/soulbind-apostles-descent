using System;
using NUnit.Framework;
using SoulBind.Core;

namespace SoulBind.Tests.EditMode
{
    /// <summary>The Match helpers behind the Editor's debug scene.</summary>
    public class DebugHelperTests
    {
        private static Match NewMatch()
        {
            HexBoard board = StandardBoard.Create();
            return Match.Create(2, board, SpawnPlanner.PickSpread(board, 2), new Random(1));
        }

        [Test]
        public void DebugGiveCard_AddsToThatHandOnly()
        {
            Match match = NewMatch();
            int before1 = match.GetHand(1).Count;
            int before2 = match.GetHand(2).Count;

            match.DebugGiveCard(1, ArcanaId.World);

            Assert.AreEqual(before1 + 1, match.GetHand(1).Count);
            Assert.AreEqual(ArcanaId.World, match.GetHand(1)[before1]);
            Assert.AreEqual(before2, match.GetHand(2).Count);
        }

        [Test]
        public void DebugGiveCard_IgnoresHandLimit()
        {
            Match match = NewMatch();
            for (int i = 0; i < 10; i++)
                match.DebugGiveCard(1, ArcanaId.Fool);

            Assert.Greater(match.GetHand(1).Count, GameConstants.MaxHandSize);
        }

        [Test]
        public void DebugClearHand_MovesCardsToDiscard()
        {
            Match match = NewMatch();
            int cards = match.GetHand(1).Count;
            int discard = match.Deck.DiscardCount;

            match.DebugClearHand(1);

            Assert.AreEqual(0, match.GetHand(1).Count);
            Assert.AreEqual(discard + cards, match.Deck.DiscardCount);
        }

        [Test]
        public void DebugDrawCard_TakesFromTheDeck()
        {
            Match match = NewMatch();
            int hand = match.GetHand(2).Count;
            int deck = match.Deck.DrawCount;

            Assert.IsTrue(match.DebugDrawCard(2));

            Assert.AreEqual(hand + 1, match.GetHand(2).Count);
            Assert.AreEqual(deck - 1, match.Deck.DrawCount);
        }

        [Test]
        public void DebugRefillCapacity_RestoresFullCapacity()
        {
            Match match = NewMatch();
            match.CurrentCapacity.Spend(2);
            Assert.Less(match.CurrentCapacity.Remaining, match.CurrentCapacity.Maximum);

            match.DebugRefillCapacity();

            Assert.AreEqual(match.CurrentCapacity.Maximum, match.CurrentCapacity.Remaining);
        }
    }
}
