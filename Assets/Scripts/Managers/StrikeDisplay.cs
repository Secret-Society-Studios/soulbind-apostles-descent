using SoulBind.Core;
using UnityEngine;

namespace SoulBind.Managers
{
    /// <summary>
    /// While a Strike plays out card by card, what the screen shows. The rules resolved the whole Strike
    /// at once, so the HUD reads staged Vessel, DEF, Souls and Corruption while eliminations,
    /// banners and the end screen wait.
    /// </summary>
    public static class StrikeDisplay
    {
        private const int IdSlots = GameConstants.MaxPlayers + 1; // ids start at 1

        private static readonly int[] Shown = new int[IdSlots];
        private static readonly int[] Souls = new int[IdSlots];
        private static readonly int[] Corruption = new int[IdSlots];
        private static readonly int[] Defense = new int[IdSlots];

        /// <summary>True while a Strike is playing out on screen.</summary>
        public static bool Active { get; private set; }

        // Clean on every Play, even with domain reload turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Active = false;

        /// <summary>Seeds the HUD before the first card lands.</summary>
        public static void Hold(ApostleState apostle, int vessel, int souls, int corruption)
        {
            Shown[apostle.Id] = vessel;
            Souls[apostle.Id] = souls;
            Corruption[apostle.Id] = corruption;
            Defense[apostle.Id] = apostle.Defense;
            Active = true;
        }

        public static void HoldHit(StrikeHit hit)
        {
            Defense[hit.TargetId] += hit.Attack - hit.Damage;
            Souls[hit.TargetId] += hit.SoulsStolen;
        }

        public static void Deal(int apostleId, int damage, int absorbed)
        {
            Shown[apostleId] -= damage;
            Defense[apostleId] -= absorbed;
        }

        public static int TransferSouls(int attackerId, int targetId, int amount)
        {
            int gained = Mathf.Min(amount, GameConstants.SoulsToAwaken - Souls[attackerId]);
            Souls[attackerId] += gained;
            Souls[targetId] -= amount;
            return gained;
        }

        /// <summary>The screen has caught up with the rules.</summary>
        public static void End() => Active = false;

        /// <summary>The Vessel to show: the real one, or what the cards so far have left.</summary>
        public static int ShownVessel(ApostleState apostle) =>
            Active ? Mathf.Max(apostle.Vessel, Shown[apostle.Id]) : apostle.Vessel;

        public static int ShownSouls(ApostleState apostle) => Active ? Souls[apostle.Id] : apostle.Souls;
        public static int ShownCorruption(ApostleState apostle) => Active ? Corruption[apostle.Id] : apostle.Corruption;
        public static int ShownDefense(ApostleState apostle) => Active ? Defense[apostle.Id] : apostle.Defense;
    }
}
