namespace SoulBind.Core
{
    /// <summary>
    /// The numbers that steer where special tiles spawn each Phase. A plain class (not a ScriptableObject)
    /// because Core can't reference Unity. Change the defaults here, or pass a copy to the spawner.
    /// </summary>
    public sealed class SpecialTileSpawnConfig
    {
        /// <summary>How many tiles of each type are on the board after every spawn.</summary>
        public int baseHeal = GameConstants.SpecialTilesPerType;
        public int baseSoul = GameConstants.SpecialTilesPerType;
        public int basePurify = GameConstants.SpecialTilesPerType;

        /// <summary>Soul tiles keep at least this many steps from every living Apostle, if a tile allows it.</summary>
        public int soulMinDistance = 3;

        /// <summary>Soul tile weight is distance to the nearest Apostle raised to this power (farther is likelier).</summary>
        public float soulDistanceWeightPower = 2f;

        /// <summary>An Apostle at or below this share of full Vessel can get a Heal tile placed near them.</summary>
        public float healLowVesselThreshold = 0.40f;
        public float healChanceMin = 0.25f;
        public float healChanceMax = 0.85f;
        public int healNearMin = 2;
        public int healNearMax = 4;

        /// <summary>An Apostle at or above this Corruption can get a Purify tile placed near them.</summary>
        public int purifyCorruptionThreshold = GameConstants.CorruptionThreshold;
        public float purifyChanceMin = 0.25f;
        public float purifyChanceMax = 0.90f; // reached at Corruption 10 and up
        public int purifyNearMin = 2;
        public int purifyNearMax = 4;

        /// <summary>Most targeted tiles of each kind in one Phase. They count toward the base number, not on top of it.</summary>
        public int maxTargetedHealPerPhase = 2;
        public int maxTargetedPurifyPerPhase = 2;

        /// <summary>Chance is multiplied by this for an Apostle who got a targeted tile last Phase (spreads the help around).</summary>
        public float repeatPenalty = 0.5f;

        public static SpecialTileSpawnConfig Default { get; } = new SpecialTileSpawnConfig();
    }
}
