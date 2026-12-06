namespace SoulBind.Core
{
    /// <summary>
    /// The Hanged Man: "If you have the lowest Vessel, +5 ATK for 2 rounds."
    /// [Assumed] Checked when played; a tie for lowest counts. The +5 ATK is added to attacks
    /// this turn and the player's next turn (the same "2 rounds" as The Star). In an attack, the +5
    /// joins that attack at once and shows in the queue's ATK before Strike (see GetAttackPreview).
    /// </summary>
    public sealed class HangedManEffect : CardEffect
    {
        public const int Bonus = 5;
        public const int DurationTurns = 2;

        // Shown in the attack's ATK before Strike, so the +5 reads as part of this attack.
        public override int GetAttackPreview(CardPlayContext context, int sameBefore) =>
            HasLowestVessel(context) ? Bonus : 0;

        // Grants a timed attack bonus, but only to the Apostle with the lowest Vessel.
        // Match adds a bonus that starts during an attack to that attack straight away.
        public override void OnPlayed(CardPlayContext context)
        {
            if (HasLowestVessel(context))
                context.Player.AddTimedEffect(TimedEffectKind.Attack, Bonus, DurationTurns);
        }

        // True when no other living Apostle has a lower Vessel than the player.
        private static bool HasLowestVessel(CardPlayContext context)
        {
            int vessel = context.Player.Vessel;
            for (int i = 0; i < context.Apostles.Count; i++)
            {
                ApostleState other = context.Apostles[i];
                if (other != context.Player && !other.IsEliminated && other.Vessel < vessel)
                    return false;
            }
            return true;
        }
    }
}
