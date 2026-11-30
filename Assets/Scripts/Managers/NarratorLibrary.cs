using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulBind.Managers
{
    /// <summary>Every recorded narrator line. The numbers are saved in NarratorLibrary.asset.</summary>
    public enum NarratorLine
    {
        WelcomeSoulBind = 0,
        WelcomeApostle = 1,
        DeathCurrency = 2,
        ChooseSeat = 3,
        ContractAwaits = 4,
        ChooseGround = 5,
        BoardSet = 6,
        DescentBegins = 7,
        SoulsCurrency = 8,
        YourTurn = 9,
        NewPhase = 10,
        WeakestLeads = 11,
        ChooseDirection = 12,
        TurnLost = 13,
        TimeStandsStill = 14,
        WheelTurns = 15,
        Hierophant = 16,
        Temperance = 17,
        Judgement = 18,
        HighPriestess = 19,
        SoulTaken = 20,
        ComboRadiance = 21,
        ComboCeleste = 22,
        ComboCrimson = 23,
        ComboNocturne = 24,
        Healed = 25,
        Purified = 26,
        SoulClaimed = 27,
        TilesReturn = 28,
        CorruptionSpreads = 29,
        TooManyCards = 30,
        Corrupted = 31,
        Consumed = 32,
        NoSouls = 33,
        SoulsHeld = 34,
        Awakened = 35,
        ContractFulfilled = 36,
        StopThem = 37,
        Ascension = 38,
        ApostleFallen = 39,
        VesselBroken = 40,
        LastStands = 41,
        ContractComplete = 42,
        TimeLow = 43,
        YouAreCorrupted = 44,

        // Added with the second recording session. Numbers continue here and are never reused.
        SealedBegin = 45,
        WaitingForApostles = 46,
        TurnTaken = 47,
        OthersWaiting = 48,
        PhaseTwo = 49,
        PhaseThree = 50,
        FinalPhase = 51,
        FirstBlood = 52,
        NewCard = 53,
        CardCast = 54,
        HandFull = 55,
        DeckThin = 56,
        DeckSpent = 57,
        SteelMeetsFlesh = 58,
        CrushingBlow = 59,
        ShieldRises = 60,
        ShieldShatters = 61,
        VesselFailing = 62,
        OneMoreBlow = 63,
        StillStands = 64,
        PositionsTraded = 65,
        NewGround = 66,
        SeaBurns = 67,
        CorruptionDeepens = 68,
        DarknessTakes = 69,
        SoulsNearly = 70,
        SoulsOverflow = 71,
        AnotherAwakens = 72,
        AwakenedStrikes = 73,
        HexAccepts = 74,
        ContractYours = 75,
        SoulForfeit = 76,
        CardFool = 77,
        CardMagician = 78,
        CardHighPriestess = 79,
        CardEmpress = 80,
        CardEmperor = 81,
        CardHierophant = 82,
        CardLovers = 83,
        CardChariot = 84,
        CardStrength = 85,
        CardHermit = 86,
        CardWheel = 87,
        CardJustice = 88,
        CardHangedMan = 89,
        CardDeath = 90,
        CardTemperance = 91,
        CardDevil = 92,
        CardTower = 93,
        CardStar = 94,
        CardMoon = 95,
        CardSun = 96,
        CardJudgement = 97,
        CardWorld = 98
    }

    /// <summary>Which recordings play. Mixed picks from both voices. Saved on the device.</summary>
    public enum NarratorVoice
    {
        Mixed,
        Normal,
        Raspy,
        Off
    }

    /// <summary>
    /// The narrator's recordings, at Assets/Resources/NarratorLibrary.asset. Each line can have several
    /// takes per voice: one is picked at random, from both voices when the player has Mixed. A voice with
    /// no take stays quiet on that line.
    /// The files are in Assets/Audio/Narrator. The script is Docs/08-narrator-lines.csv.
    /// </summary>
    [CreateAssetMenu(menuName = "SoulBind/Narrator Library", fileName = "NarratorLibrary")]
    public sealed class NarratorLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public NarratorLine line;
            public AudioClip[] normal;
            public AudioClip[] raspy;
        }

        [SerializeField] private List<Entry> lines = new List<Entry>();

        private static NarratorLibrary _current;
        private static bool _looked;

        // Looked up again on every Play, even with domain reload turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _looked = false;
            _current = null;
        }

        /// <summary>The library at Resources/NarratorLibrary, or null (no narrator).</summary>
        public static NarratorLibrary Current
        {
            get
            {
                if (!_looked)
                {
                    _looked = true;
                    _current = Resources.Load<NarratorLibrary>("NarratorLibrary");
                }
                return _current;
            }
        }

        /// <summary>One more than the biggest NarratorLine number, for arrays indexed by line.</summary>
        public static readonly int LineCount = ComputeLineCount();

        private static int ComputeLineCount()
        {
            int max = 0;
            foreach (NarratorLine line in Enum.GetValues(typeof(NarratorLine)))
                max = Math.Max(max, (int)line);
            return max + 1;
        }

        // The numbers in the recording script (Docs/Narrator Lines.pdf) that differ from the enum number.
        // Ids 0..14 and 21..42 are the same in both, so they are not listed. The editor tool that rebuilds
        // the library and the docs both rely on this one table.
        private static readonly Dictionary<int, NarratorLine> ScriptIds = new Dictionary<int, NarratorLine>
        {
            { 43, NarratorLine.CardFool }, { 44, NarratorLine.CardMagician }, { 45, NarratorLine.CardHighPriestess },
            { 46, NarratorLine.CardEmpress }, { 47, NarratorLine.CardEmperor }, { 48, NarratorLine.CardHierophant },
            { 49, NarratorLine.CardLovers }, { 50, NarratorLine.CardChariot }, { 51, NarratorLine.CardStrength },
            { 52, NarratorLine.CardHermit }, { 53, NarratorLine.CardWheel }, { 54, NarratorLine.CardJustice },
            { 55, NarratorLine.CardHangedMan }, { 56, NarratorLine.CardDeath }, { 57, NarratorLine.CardTemperance },
            { 58, NarratorLine.CardDevil }, { 59, NarratorLine.CardTower }, { 60, NarratorLine.CardStar },
            { 61, NarratorLine.CardMoon }, { 62, NarratorLine.CardSun }, { 63, NarratorLine.CardJudgement },
            { 64, NarratorLine.CardWorld },
            { 65, NarratorLine.SealedBegin }, { 66, NarratorLine.FirstBlood }, { 67, NarratorLine.NewCard },
            { 68, NarratorLine.CardCast }, { 69, NarratorLine.HandFull }, { 70, NarratorLine.DeckThin },
            { 71, NarratorLine.DeckSpent }, { 72, NarratorLine.SteelMeetsFlesh }, { 73, NarratorLine.CrushingBlow },
            { 74, NarratorLine.ShieldRises }, { 75, NarratorLine.ShieldShatters }, { 76, NarratorLine.VesselFailing },
            { 77, NarratorLine.OneMoreBlow }, { 78, NarratorLine.StillStands }, { 79, NarratorLine.CorruptionDeepens },
            { 80, NarratorLine.DarknessTakes }, { 81, NarratorLine.SoulsNearly }, { 82, NarratorLine.SoulsOverflow },
            { 83, NarratorLine.AnotherAwakens }, { 84, NarratorLine.AwakenedStrikes }, { 85, NarratorLine.HexAccepts },
            { 89, NarratorLine.TurnTaken }, { 90, NarratorLine.PositionsTraded }, { 91, NarratorLine.NewGround },
            { 92, NarratorLine.SeaBurns }, { 93, NarratorLine.PhaseTwo }, { 94, NarratorLine.PhaseThree },
            { 95, NarratorLine.FinalPhase }, { 98, NarratorLine.ContractYours }, { 99, NarratorLine.SoulForfeit },
            { 100, NarratorLine.OthersWaiting }, { 101, NarratorLine.WaitingForApostles }
        };

        /// <summary>
        /// Maps a line number from the recording script to the NarratorLine it belongs to. False for ids
        /// that are not recorded (combo chains, bots, online) or unknown.
        /// </summary>
        public static bool TryFromScriptId(int id, out NarratorLine line)
        {
            // Same number in the script and the enum. 31 "Corrupted." is the existing Corrupted line.
            if ((id >= 0 && id <= 14) || (id >= 21 && id <= 42))
            {
                line = (NarratorLine)id;
                return true;
            }
            return ScriptIds.TryGetValue(id, out line);
        }

        /// <summary>True when this voice has at least one take of the line.</summary>
        public bool HasTake(NarratorLine line, NarratorVoice voice)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].line != line)
                    continue;
                bool normal = voice != NarratorVoice.Raspy && lines[i].normal != null && lines[i].normal.Length > 0;
                bool raspy = voice != NarratorVoice.Normal && lines[i].raspy != null && lines[i].raspy.Length > 0;
                return normal || raspy;
            }
            return false;
        }

        /// <summary>A random take of a line in this voice, or null.</summary>
        public AudioClip Pick(NarratorLine line, NarratorVoice voice)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].line != line)
                    continue;
                AudioClip[] normal = voice != NarratorVoice.Raspy ? lines[i].normal : null;
                AudioClip[] raspy = voice != NarratorVoice.Normal ? lines[i].raspy : null;
                return PickFrom(normal, raspy);
            }
            return null;
        }

        // An even choice between the voices that have a take, then a random take of that voice.
        private static AudioClip PickFrom(AudioClip[] first, AudioClip[] second)
        {
            bool hasFirst = first != null && first.Length > 0;
            bool hasSecond = second != null && second.Length > 0;
            if (!hasFirst && !hasSecond)
                return null;
            bool useFirst = hasFirst && (!hasSecond || UnityEngine.Random.value < 0.5f);
            AudioClip[] takes = useFirst ? first : second;
            return takes[UnityEngine.Random.Range(0, takes.Length)];
        }
    }
}
