namespace SoulBind.Core
{
    /// <summary>
    /// The High Priestess: "Draw an additional card when your turn ends."
    /// The extra card comes with the normal end-of-turn draw, so the player draws 2 (it used to be drawn
    /// right away; changed 2026-11-29 to match the printed card).
    /// </summary>
    public sealed class HighPriestessEffect : CardEffect
    {
        // Adds one card to the end-of-turn draw.
        public override void OnPlayed(CardPlayContext context)
        {
            context.DrawCardAtTurnEnd();
        }
    }
}
