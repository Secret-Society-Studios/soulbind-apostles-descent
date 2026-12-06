namespace SoulBind.Core
{
    /// <summary>
    /// What a card does beyond its plain ATK, DEF and CAP. One small class per card.
    /// Effects only change the game through the CardPlayContext they are given,
    /// so every effect stays inside the rules Match enforces.
    /// </summary>
    public abstract class CardEffect
    {
        /// <summary>
        /// True for cards whose effect reduces the player's Corruption (Fool, Empress, Strength, Sun).
        /// Strength is doubled when it is played in the same turn as another one of these.
        /// </summary>
        public virtual bool ReducesCorruption => false;

        /// <summary>
        /// ATK the card brings to an attack on top of its printed ATK. A card with a bonus here can
        /// start an attack even when its printed ATK is 0 (The Hierophant).
        /// </summary>
        public virtual int AttackBonus => 0;

        /// <summary>
        /// ATK the effect will add once the card resolves in an attack, so the play queue can show
        /// the total before Strike. sameBefore is how many copies of this card come earlier in the attack.
        /// </summary>
        public virtual int GetAttackPreview(int phase, int sameBefore) => 0;

        /// <summary>
        /// The same, for effects that depend on the match (The Hanged Man checks the lowest Vessel).
        /// By default it is the phase-only preview above.
        /// </summary>
        public virtual int GetAttackPreview(CardPlayContext context, int sameBefore) =>
            GetAttackPreview(context.Phase, sameBefore);

        /// <summary>
        /// Called right after the card is played: its CAP is paid, it is in the discard pile,
        /// its DEF is on the shield, and engaging (if any) has happened.
        /// </summary>
        public abstract void OnPlayed(CardPlayContext context);
    }
}
