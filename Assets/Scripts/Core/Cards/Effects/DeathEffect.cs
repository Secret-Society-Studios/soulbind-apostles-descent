namespace SoulBind.Core
{
    /// <summary>
    /// Death: "Execute an opponent your attack leaves below 10 Vessel."
    /// Only as part of an attack: if the attack breaks DEF and leaves the target with less than
    /// 10 Vessel, the target is eliminated (an execute, like League of Legends' Elder Dragon).
    /// It was 5; raised to 10 to match the printed card (2026-11-29). Until 2026-12-01 the Vessel was
    /// checked before the hit, so the damage itself could not bring a target into range.
    /// </summary>
    public sealed class DeathEffect : CardEffect
    {
        public const int ExecuteBelowVessel = 10;

        // Arms an execute: the target dies if the attack leaves its Vessel below 10.
        public override void OnPlayed(CardPlayContext context)
        {
            if (context.IsAttacking)
                context.ArmExecute(ExecuteBelowVessel);
        }
    }
}
