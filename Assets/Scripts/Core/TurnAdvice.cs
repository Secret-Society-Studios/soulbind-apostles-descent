using System.Collections.Generic;

namespace SoulBind.Core
{
    /// <summary>
    /// Small helpers that read a turn and say what is worth doing next. Display code uses them (to
    /// highlight End Turn); they never change the match.
    /// </summary>
    public static class TurnAdvice
    {
        /// <summary>
        /// True when nothing useful is left this turn: nothing is waiting in the queue, no card in the hand
        /// can be paid for with the Capacity left, and there is too little Capacity to move.
        /// </summary>
        public static bool NothingUsefulLeft(IReadOnlyList<ArcanaId> hand, int capacityRemaining, int queuedCount)
        {
            // Queued cards still need a Strike or Play, so the turn is not finished yet.
            if (queuedCount > 0)
                return false;
            if (capacityRemaining >= GameConstants.MoveCapacityCost)
                return false;
            if (hand != null)
                for (int i = 0; i < hand.Count; i++)
                    if (CardCatalog.Get(hand[i]).Cap <= capacityRemaining)
                        return false;
            return true;
        }

        /// <summary>The same question asked of a live match, for the Apostle whose turn it is.</summary>
        public static bool NothingUsefulLeft(Match match)
        {
            if (match == null || match.IsOver || match.CurrentApostle == null || match.CurrentCapacity == null)
                return false;
            return NothingUsefulLeft(match.GetHand(match.CurrentApostle.Id), match.CurrentCapacity.Remaining,
                match.AttackCards.Count);
        }
    }
}
