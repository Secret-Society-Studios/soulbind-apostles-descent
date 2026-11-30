using SoulBind.Core;
using UnityEngine;

namespace SoulBind.Managers
{
    /// <summary>
    /// The choices made in the main menu, carried into the match scene. MatchController uses them
    /// instead of its Inspector values when they are set (when the game was started from the menu).
    /// Starting the match scene directly in the Editor keeps using the Inspector values.
    /// </summary>
    public static class MatchSettings
    {
        public static bool IsSet { get; private set; }
        public static int PlayerCount { get; private set; } = 4;
        public static int LocalApostleId { get; private set; } = 1;
        public static bool ChooseSpawns { get; private set; } = true;
        public static int OnlineTurnSeconds { get; private set; } = 40;

        /// <summary>How well the bots play in an offline match. Hard is what bots always played before.</summary>
        public static BotDifficulty Difficulty { get; private set; } = BotDifficulty.Hard;

        /// <summary>Seconds per turn in an offline match; 0 means no timer.</summary>
        public static int TurnSeconds { get; private set; } = 45;

        /// <summary>True when the match is played online (the host's NetworkMatch assigns the seats).</summary>
        public static bool IsOnline { get; private set; }

        /// <summary>True for the tutorial: one guided match against a bot that only passes.</summary>
        public static bool IsTutorial { get; private set; }

        public const int TutorialPlayers = 2; // you and one bot, so the board stays easy to follow

        // Stores the menu choices for the match scene to read when it loads (Hard bots, 45 s turns).
        public static void Set(int playerCount, bool chooseSpawns) =>
            Set(playerCount, chooseSpawns, BotDifficulty.Hard, 45);

        /// <summary>The Match Setup popup's choices. Only 0 (no timer), 30, 45 and 60 seconds are allowed.</summary>
        public static void Set(int playerCount, bool chooseSpawns,
            BotDifficulty difficulty, int turnSeconds)
        {
            Difficulty = difficulty;
            TurnSeconds = turnSeconds == 0 || turnSeconds == 30 || turnSeconds == 60 ? turnSeconds : 45;
            PlayerCount = Mathf.Clamp(playerCount, 2, 6);
            LocalApostleId = 1;
            ChooseSpawns = chooseSpawns;
            IsOnline = false;
            IsTutorial = false;
            IsSet = true;
        }

        /// <summary>The tutorial: you against one bot, offline, starting from the tutorial's set-up.</summary>
        public static void SetTutorial()
        {
            Set(TutorialPlayers, false);
            IsTutorial = true;
        }

        /// <summary>
        /// An online match. On the host, playerCount is the number of seats (bots fill the ones nobody
        /// joined for). On a player who joined, it is ignored: the host sends the seat and the count.
        /// </summary>
        public static void SetOnline(int playerCount, int turnSeconds = 40)
        {
            PlayerCount = Mathf.Clamp(playerCount, 2, 6);
            LocalApostleId = 1;
            ChooseSpawns = true; // picking starting tiles online comes later
            OnlineTurnSeconds = turnSeconds == 30 || turnSeconds == 60 ? turnSeconds : 40;
            IsOnline = true;
            IsTutorial = false;
            IsSet = true;
        }

        // Cleared whenever Play Mode starts, even with domain reload turned off, so pressing Play on the
        // match scene never picks up choices left over from an earlier run.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            IsSet = false;
            Difficulty = BotDifficulty.Hard;
            TurnSeconds = 45;
            IsOnline = false;
            IsTutorial = false;
        }
    }
}
