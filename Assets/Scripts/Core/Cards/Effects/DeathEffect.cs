namespace SoulBind.Core
{
    /// <summary>
    /// Death: "Execute an opponent with less than 10 Vessel."
    /// Only as part of an attack: if the attack breaks DEF and the target had less than
    /// 10 Vessel when the attack resolved, the target is eliminated.
    /// It was 5; raised to 10 to match the printed card (2026-11-29).
    /// </summary>
    public sealed class DeathEffect : CardEffect
    {
        public const int ExecuteBelowVessel = 10;

        // Arms an execute: the target dies if the attack leaves its Vessel low enough.
        public override void OnPlayed(CardPlayContext context)
        {
            if (context.IsAttacking)
                context.ArmExecute(ExecuteBelowVessel);
        }
    }
}
