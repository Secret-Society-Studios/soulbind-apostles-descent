using NUnit.Framework;
using SoulBind.Core;

namespace SoulBind.Tests.EditMode
{
    public class TurnAdviceTests
    {
        // Death costs 5 Capacity and Fool costs 0 (see CardPlayTests).
        private static readonly ArcanaId[] Pricey = { ArcanaId.Death, ArcanaId.Moon };

        [Test]
        public void NothingLeft_WhenHandTooDearAndCapacityBelowMove()
        {
            Assert.IsTrue(TurnAdvice.NothingUsefulLeft(Pricey, GameConstants.MoveCapacityCost - 1, 0));
        }

        [Test]
        public void SomethingLeft_WhenCapacityCoversAMove()
        {
            Assert.IsFalse(TurnAdvice.NothingUsefulLeft(Pricey, GameConstants.MoveCapacityCost, 0));
        }

        [Test]
        public void SomethingLeft_WhenACardIsAffordable()
        {
            Assert.IsFalse(TurnAdvice.NothingUsefulLeft(new[] { ArcanaId.Death, ArcanaId.Fool }, 0, 0));
        }

        [Test]
        public void SomethingLeft_WhenCardsAreQueued()
        {
            Assert.IsFalse(TurnAdvice.NothingUsefulLeft(Pricey, 0, 1));
        }

        [Test]
        public void NothingLeft_WithEmptyHand()
        {
            Assert.IsTrue(TurnAdvice.NothingUsefulLeft(new ArcanaId[0], 0, 0));
        }
    }
}
