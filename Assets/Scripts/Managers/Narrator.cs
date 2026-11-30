using System.Collections.Generic;
using UnityEngine;

namespace SoulBind.Managers
{
    /// <summary>
    /// Speaks one line at a time, by the priorities and cooldowns in Docs/08-narrator-lines.csv.
    /// A line said while another plays waits its turn, most important first, and is dropped if it
    /// waits too long. Only the biggest lines cut in. It has its own volume in Settings.
    /// </summary>
    public static class Narrator
    {
        private const string VoiceKey = "narratorVoice";
        private const int InterruptPriority = 5; // this or higher cuts in over anything less important
        private const int MaxWaiting = 3;
        private const float WaitSeconds = 6f;    // a line this old has missed its moment

        private struct Rule
        {
            public readonly int Priority;
            public readonly float Cooldown;

            public Rule(int priority, float cooldown = 0f)
            {
                Priority = priority;
                Cooldown = cooldown;
            }
        }

        private struct Waiting
        {
            public NarratorLine Line;
            public AudioClip Clip;
            public float Time;
        }

        // A switch rather than an array, so a new line can never shift the rules of another.
        private static Rule RuleFor(NarratorLine line)
        {
            switch (line)
            {
                // Title and lobby.
                case NarratorLine.WelcomeSoulBind: case NarratorLine.WelcomeApostle: case NarratorLine.DeathCurrency:
                case NarratorLine.ChooseSeat: case NarratorLine.ContractAwaits:
                    return new Rule(1);
                case NarratorLine.WaitingForApostles: return new Rule(1, 20f);
                case NarratorLine.SealedBegin: return new Rule(2);

                // Setup.
                case NarratorLine.ChooseGround: case NarratorLine.BoardSet: return new Rule(2);
                case NarratorLine.DescentBegins: return new Rule(3);
                case NarratorLine.SoulsCurrency: return new Rule(1);

                // Turns and Phases.
                case NarratorLine.YourTurn: case NarratorLine.NewPhase: case NarratorLine.WeakestLeads:
                case NarratorLine.TurnLost: case NarratorLine.TurnTaken:
                case NarratorLine.PhaseTwo: case NarratorLine.PhaseThree: case NarratorLine.FinalPhase:
                    return new Rule(3);
                case NarratorLine.ChooseDirection: return new Rule(2);
                case NarratorLine.OthersWaiting: return new Rule(5);

                // Cards.
                case NarratorLine.TimeStandsStill: case NarratorLine.Judgement: case NarratorLine.CardCast:
                    return new Rule(4);
                case NarratorLine.WheelTurns: case NarratorLine.Hierophant: case NarratorLine.Temperance:
                case NarratorLine.HighPriestess:
                    return new Rule(3);
                case NarratorLine.NewCard: return new Rule(1, 25f);
                case NarratorLine.HandFull: return new Rule(2, 20f);
                case NarratorLine.DeckThin: return new Rule(3, 999f); // once per match
                case NarratorLine.DeckSpent: return new Rule(4);

                // A Soul stolen.
                case NarratorLine.SoulTaken: return new Rule(2, 4f);

                // Combos.
                case NarratorLine.ComboRadiance: case NarratorLine.ComboCeleste:
                case NarratorLine.ComboCrimson: case NarratorLine.ComboNocturne:
                    return new Rule(3);

                // Tiles.
                case NarratorLine.Healed: case NarratorLine.Purified: case NarratorLine.SoulClaimed:
                    return new Rule(2, 4f);
                case NarratorLine.TilesReturn: return new Rule(2);
                case NarratorLine.PositionsTraded: case NarratorLine.NewGround: case NarratorLine.SeaBurns:
                    return new Rule(3);

                // Corruption.
                case NarratorLine.CorruptionSpreads: case NarratorLine.TooManyCards: return new Rule(2, 10f);
                case NarratorLine.CorruptionDeepens: return new Rule(2, 10f);
                case NarratorLine.Corrupted: case NarratorLine.Consumed: case NarratorLine.NoSouls: return new Rule(4);
                case NarratorLine.DarknessTakes: return new Rule(4);
                case NarratorLine.SoulsHeld: return new Rule(2, 6f);

                // Combat.
                case NarratorLine.FirstBlood: return new Rule(4);
                case NarratorLine.SteelMeetsFlesh: return new Rule(2, 8f);
                case NarratorLine.CrushingBlow: return new Rule(3, 8f);
                case NarratorLine.ShieldRises: return new Rule(2, 10f);
                case NarratorLine.ShieldShatters: return new Rule(3, 6f);
                case NarratorLine.VesselFailing: return new Rule(4, 30f);
                case NarratorLine.OneMoreBlow: return new Rule(5, 30f);
                case NarratorLine.StillStands: return new Rule(3, 20f);
                case NarratorLine.AwakenedStrikes: return new Rule(4, 10f);

                // Souls and Awakening.
                case NarratorLine.SoulsNearly: case NarratorLine.SoulsOverflow: return new Rule(3, 30f);
                case NarratorLine.Awakened: case NarratorLine.ContractFulfilled: case NarratorLine.StopThem:
                case NarratorLine.Ascension: case NarratorLine.AnotherAwakens:
                    return new Rule(5);

                // Deaths and the result finish before anything else.
                case NarratorLine.ApostleFallen: case NarratorLine.VesselBroken: case NarratorLine.LastStands:
                case NarratorLine.ContractComplete: case NarratorLine.HexAccepts: case NarratorLine.ContractYours:
                case NarratorLine.SoulForfeit:
                    return new Rule(6);

                // Timer warning and player Corruption.
                case NarratorLine.TimeLow: case NarratorLine.YouAreCorrupted: return new Rule(5);
            }

            // The Arcana lines, one per card.
            if (line >= NarratorLine.CardFool && line <= NarratorLine.CardWorld)
                return new Rule(4);
            return new Rule(2);
        }

        private static readonly float[] NextAllowed = new float[NarratorLibrary.LineCount];
        private static readonly List<Waiting> Queue = new List<Waiting>(MaxWaiting);
        private static int _speaking;
        private static NarratorLine _speakingLine;
        private static bool _welcomed;
        private static GameObject _host;

        // Starts clean on every Play, even with domain reload turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            System.Array.Clear(NextAllowed, 0, NextAllowed.Length);
            Queue.Clear();
            _speaking = 0;
            _welcomed = false;
            _host = null;
        }

        /// <summary>The voice this player picked.</summary>
        public static NarratorVoice Voice
        {
            get => (NarratorVoice)Mathf.Clamp(PlayerPrefs.GetInt(VoiceKey, 0), 0, (int)NarratorVoice.Off);
            private set
            {
                PlayerPrefs.SetInt(VoiceKey, (int)value);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Moves to the next voice: Mixed, Normal, Raspy, Off.</summary>
        public static void CycleVoice()
        {
            Voice = (NarratorVoice)(((int)Voice + 1) % ((int)NarratorVoice.Off + 1));
            Queue.Clear();
            if (Voice == NarratorVoice.Off)
                GameAudio.StopVoice();
        }

        /// <summary>Says a line, or queues it, unless it was said too recently.</summary>
        public static void Say(NarratorLine line)
        {
            if (Voice == NarratorVoice.Off || NarratorLibrary.Current == null)
                return;
            int index = (int)line;
            Rule rule = RuleFor(line);
            if (Time.unscaledTime < NextAllowed[index])
                return;
            AudioClip clip = NarratorLibrary.Current.Pick(line, Voice);
            if (clip == null)
                return;
            NextAllowed[index] = Time.unscaledTime + rule.Cooldown;

            if (!GameAudio.IsCountdownPlaying && !GameAudio.IsVoicePlaying && Queue.Count == 0)
            {
                Speak(line, clip);
                return;
            }
            if (!GameAudio.IsCountdownPlaying && rule.Priority >= InterruptPriority && rule.Priority > _speaking)
            {
                GameAudio.StopVoice();
                Speak(line, clip);
                return;
            }
            Enqueue(line, clip, rule.Priority);
            EnsureHost();
        }

        /// <summary>
        /// Says one of two lines at random. A line with no take in the current voice is never picked,
        /// so the other one still plays while only one of them has been recorded.
        /// </summary>
        public static void SayEither(NarratorLine first, NarratorLine second)
        {
            NarratorLibrary library = NarratorLibrary.Current;
            if (Voice == NarratorVoice.Off || library == null)
                return;
            bool hasFirst = library.HasTake(first, Voice);
            bool hasSecond = library.HasTake(second, Voice);
            if (!hasFirst && !hasSecond)
                return;
            bool useFirst = hasFirst && (!hasSecond || Random.value < 0.5f);
            Say(useFirst ? first : second);
        }

        /// <summary>
        /// Says preferred when this voice has a recording of it, otherwise fallback. For lines that are
        /// still to be recorded, so the older line keeps playing meanwhile.
        /// </summary>
        public static void SayFirstAvailable(NarratorLine preferred, NarratorLine fallback)
        {
            NarratorLibrary library = NarratorLibrary.Current;
            bool has = library != null && Voice != NarratorVoice.Off && library.HasTake(preferred, Voice);
            Say(has ? preferred : fallback);
        }

        internal static void CancelTurnCallouts()
        {
            Queue.RemoveAll(waiting => IsTurnCallout(waiting.Line));
            if (GameAudio.IsVoicePlaying && IsTurnCallout(_speakingLine))
            {
                GameAudio.StopVoice();
                _speaking = 0;
            }
        }

        internal static void ReactToCard(NarratorLine line)
        {
            NarratorLibrary library = NarratorLibrary.Current;
            if (Voice == NarratorVoice.Off || library == null)
                return;
            AudioClip clip = library.Pick(line, Voice);
            // A card without its own recording in this voice still gets the plain "the card is cast".
            if (clip == null)
            {
                line = NarratorLine.CardCast;
                clip = library.Pick(line, Voice);
            }
            if (clip == null)
                return;
            Queue.Clear();
            GameAudio.StopCountdown();
            GameAudio.StopVoice();
            Speak(line, clip);
        }

        internal static void BeginMatch()
        {
            // The narrator and its queue survive scene loads, so clear title and lobby lines here.
            Queue.Clear();
            System.Array.Clear(NextAllowed, 0, NextAllowed.Length);
            GameAudio.StopVoice();
            _speaking = 0;
        }

        private static bool IsTurnCallout(NarratorLine line) =>
            line == NarratorLine.YourTurn || line == NarratorLine.TimeLow || line == NarratorLine.ChooseDirection
            || line == NarratorLine.WeakestLeads || line == NarratorLine.NewPhase || line == NarratorLine.TurnLost
            || line == NarratorLine.OthersWaiting || line == NarratorLine.TurnTaken
            || line == NarratorLine.PhaseTwo || line == NarratorLine.PhaseThree || line == NarratorLine.FinalPhase;

        /// <summary>The greeting, once per launch.</summary>
        public static void Welcome()
        {
            if (_welcomed)
                return;
            _welcomed = true;
            NarratorLine[] greetings =
            {
                NarratorLine.WelcomeSoulBind, NarratorLine.WelcomeApostle,
                NarratorLine.ContractAwaits, NarratorLine.DeathCurrency
            };
            Say(greetings[Random.Range(0, greetings.Length)]);
        }

        /// <summary>A line straight away, for trying a voice in Settings.</summary>
        public static void Preview()
        {
            if (!GameAudio.IsCountdownPlaying && Voice != NarratorVoice.Off && NarratorLibrary.Current != null)
                Speak(NarratorLine.WelcomeApostle, NarratorLibrary.Current.Pick(NarratorLine.WelcomeApostle, Voice));
        }

        private static void Speak(NarratorLine line, AudioClip clip)
        {
            if (clip == null)
                return;
            _speaking = RuleFor(line).Priority;
            _speakingLine = line;
            GameAudio.PlayVoice(clip);
        }

        // Most important first; lines of the same importance stay in order.
        private static void Enqueue(NarratorLine line, AudioClip clip, int priority)
        {
            int place = Queue.Count;
            while (place > 0 && RuleFor(Queue[place - 1].Line).Priority < priority)
                place--;
            if (place >= MaxWaiting)
                return;
            Queue.Insert(place, new Waiting { Line = line, Clip = clip, Time = Time.unscaledTime });
            if (Queue.Count > MaxWaiting)
                Queue.RemoveAt(MaxWaiting);
        }

        private static void EnsureHost()
        {
            if (_host != null)
                return;
            _host = new GameObject("Narrator");
            Object.DontDestroyOnLoad(_host);
            _host.AddComponent<Host>();
        }

        // Starts the next waiting line when the voice falls quiet.
        private sealed class Host : MonoBehaviour
        {
            private void Update()
            {
                if (GameAudio.IsVoicePlaying || GameAudio.IsCountdownPlaying)
                    return;
                while (Queue.Count > 0)
                {
                    Waiting next = Queue[0];
                    Queue.RemoveAt(0);
                    if (Time.unscaledTime - next.Time > WaitSeconds)
                        continue;
                    Speak(next.Line, next.Clip);
                    return;
                }
                _speaking = 0;
            }
        }
    }
}
