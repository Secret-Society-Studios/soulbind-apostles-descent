using UnityEngine;

namespace SoulBind.Utility
{
    /// <summary>
    /// Which build this is, for online play and patches. Two players can only share a match when their
    /// ProtocolVersion is the same: the host turns away anyone else with a clear message, instead of
    /// letting a mismatched game fall out of step halfway through.
    /// </summary>
    public static class BuildInfo
    {
        /// <summary>
        /// Raise this by one whenever anything players send each other changes: commands, snapshots,
        /// card rules or numbers, chat ids. A patch that only changes art or menus can keep it.
        /// </summary>
        // 12 (2026-11-29): queued cards join an attack, Death executes below 10, High Priestess draws at turn end.
        // 13 (2026-11-30): the host sends SeatTakenRpc when a player leaves and a bot takes the seat.
        // 14 (2026-12-07): a queue can strike after moving into range and snapshots carry cards' support-only choices.
        public const int ProtocolVersion = 14;

        /// <summary>The version typed in Player Settings, as shown on the menus ("1.0.3").</summary>
        public static string GameVersion => Application.version;

        /// <summary>What the host tells a player whose game does not match.</summary>
        public static string MismatchMessage(int theirs) =>
            theirs < ProtocolVersion
                ? "Your game is out of date. Update it to play with this host."
                : "The host's game is out of date. Ask them to update.";
    }
}
