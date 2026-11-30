using System.Collections.Generic;
using SoulBind.Core;
using UnityEngine;

namespace SoulBind.Managers
{
    /// <summary>
    /// Works out what the narrator should say by comparing the match with the last look, so it hears the
    /// same things online as offline. What happens to one Apostle is only said to that player.
    /// MatchController creates it at runtime. Display only.
    /// </summary>
    public sealed class MatchNarration : MonoBehaviour
    {
        private const int Elements = 4; // Radiance, Celeste, Crimson, Nocturne
        private const int IdSlots = GameConstants.MaxPlayers + 1; // ids start at 1

        private readonly int[] _corruption = new int[IdSlots];
        private readonly int[] _souls = new int[IdSlots];
        private readonly bool[] _eliminated = new bool[IdSlots];
        private readonly bool[] _combo = new bool[Elements];
        private readonly int[] _vessel = new int[IdSlots];
        private readonly int[] _defense = new int[IdSlots];

        private MatchController _controller;
        private Match _seen;
        private int _cardPlays;
        private int _specials;
        private int _turnKey;
        private int _lastCountdownSecond;
        private bool _saidLowTime;
        private int _awakenedId;
        private int _timeStopId;
        private bool _awaitingPhase;
        private bool _over;
        private bool _firstBlood;   // someone has already been hit this match
        private readonly int[] _handSize = new int[IdSlots]; // each Apostle's hand at the last look, so a change of viewer says nothing
        private int _deck;          // cards left in the draw pile at the last look

        // Souls from which "your souls are nearly enough" is said, five short of Awakening.
        private const int NearlyAwakenSouls = GameConstants.SoulsToAwaken - 5;
        // Vessel the viewer falls to when "your vessel is failing" and "one more blow" are said.
        private const int FailingVessel = 15;
        private const int LastBlowVessel = 5;
        // A hit this big is a crushing blow rather than steel meeting flesh.
        private const int CrushingDamage = 10;
        // The draw pile size from which "the deck runs thin" is said.
        private const int ThinDeck = 10;

        /// <summary>Creates it under parent, listening to controller's match.</summary>
        public static MatchNarration Create(Transform parent, MatchController controller)
        {
            var go = new GameObject("MatchNarration");
            go.transform.SetParent(parent, false);
            MatchNarration narration = go.AddComponent<MatchNarration>();
            narration._controller = controller;
            return narration;
        }

        /// <summary>What a tile did for the player here. Corruption is noticed in Update.</summary>
        public static void TileUsed(MatchEffectKind kind)
        {
            if (kind == MatchEffectKind.HealTile)
                Narrator.Say(NarratorLine.Healed);
            else if (kind == MatchEffectKind.PurifyTile)
                Narrator.Say(NarratorLine.Purified);
            else if (kind == MatchEffectKind.SoulTile)
                Narrator.Say(NarratorLine.SoulClaimed);
        }

        private void Update()
        {
            Match match = _controller.CurrentMatch;
            if (match == null)
                return;
            if (match != _seen)
            {
                Remember(match);
                Narrator.Say(NarratorLine.BoardSet);
                Narrator.Say(NarratorLine.DescentBegins);
                Narrator.Say(NarratorLine.SoulsCurrency); // quiet, so it only plays if nothing else waits
                return;
            }

            int viewer = _controller.ViewerId;
            int key = TurnTimer.GetTurnKey(match);
            bool newTurn = key != _turnKey;
            if (newTurn)
            {
                Narrator.CancelTurnCallouts();
                GameAudio.StopCountdown();
                _lastCountdownSecond = 6;
                _saidLowTime = false;
            }
            NewCards(match);
            NewCombos(match);
            WatchDeck(match);
            if (StrikeDisplay.Active)
                return; // what the Strike did is said once its last card has landed
            _turnKey = key;
            Phases(match, viewer);
            Apostles(match, viewer);
            Awakening(match, viewer);
            Ending(match, viewer);

            if (newTurn && key > 0 && match.CurrentApostle.Id == viewer)
                Narrator.Say(NarratorLine.YourTurn);
            PlayTimerCues();
        }

        private void PlayTimerCues()
        {
            if (!_controller.IsTurnTimerRunning || !_controller.CanPlayTimerCues
                || (!_controller.IsLocalTurn && !_controller.IsLocalPhaseChooser))
                return;
            int seconds = Mathf.CeilToInt(_controller.TurnSecondsLeft);
            if (seconds <= 0)
                return;
            if (seconds <= 10 && !_saidLowTime)
            {
                _saidLowTime = true;
                Narrator.SayEither(NarratorLine.TimeLow, NarratorLine.OthersWaiting);
            }
            if (seconds < _lastCountdownSecond)
            {
                _lastCountdownSecond = seconds;
                GameAudio.PlayCountdown(seconds);
                // A felt tick for the last seconds, for when the sound is off. Haptics.Pulse checks Enabled.
                if (seconds <= 5)
                    Haptics.Pulse(seconds == 5 ? 30 : 20);
            }
        }

        private void OnDestroy()
        {
            Narrator.CancelTurnCallouts();
            GameAudio.StopCountdown();
        }

        // A new match: its starting state, with nothing to announce.
        private void Remember(Match match)
        {
            _seen = match;
            _cardPlays = match.CardPlayCount;
            _specials = match.Battlefield.Specials.Active.Count;
            _turnKey = TurnTimer.NoTurn;
            _awakenedId = match.Ascension.AwakenedId;
            _timeStopId = match.TimeStopOwnerId;
            _awaitingPhase = match.IsAwaitingPhaseStart;
            _over = match.IsOver;
            _firstBlood = false;
            _deck = match.Deck.DrawCount;
            for (int i = 0; i < match.Battlefield.Apostles.Count; i++)
                _handSize[match.Battlefield.Apostles[i].Id] = match.GetHand(match.Battlefield.Apostles[i].Id).Count;
            System.Array.Clear(_combo, 0, Elements);
            IReadOnlyList<ApostleState> apostles = match.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count; i++)
            {
                ApostleState apostle = apostles[i];
                _corruption[apostle.Id] = apostle.Corruption;
                _souls[apostle.Id] = apostle.Souls;
                _eliminated[apostle.Id] = apostle.IsEliminated;
                _vessel[apostle.Id] = apostle.Vessel;
                _defense[apostle.Id] = apostle.Defense;
            }
        }

        // One reaction per state update. The latest resolved card takes precedence in a batch.
        private void NewCards(Match match)
        {
            if (match.CardPlayCount > _cardPlays)
                SayCard(match.LastPlayedCard);
            _cardPlays = match.CardPlayCount;
        }

        // Every Arcana has its own line. A card with no recording in the chosen voice falls back to
        // "the card is cast" inside Narrator.ReactToCard.
        private static void SayCard(ArcanaId card)
        {
            NarratorLine line = card switch
            {
                ArcanaId.Fool => NarratorLine.CardFool,
                ArcanaId.Magician => NarratorLine.CardMagician,
                ArcanaId.HighPriestess => NarratorLine.CardHighPriestess,
                ArcanaId.Empress => NarratorLine.CardEmpress,
                ArcanaId.Emperor => NarratorLine.CardEmperor,
                ArcanaId.Hierophant => NarratorLine.CardHierophant,
                ArcanaId.Lovers => NarratorLine.CardLovers,
                ArcanaId.Chariot => NarratorLine.CardChariot,
                ArcanaId.Strength => NarratorLine.CardStrength,
                ArcanaId.Hermit => NarratorLine.CardHermit,
                ArcanaId.WheelOfFortune => NarratorLine.CardWheel,
                ArcanaId.Justice => NarratorLine.CardJustice,
                ArcanaId.HangedMan => NarratorLine.CardHangedMan,
                ArcanaId.Death => NarratorLine.CardDeath,
                ArcanaId.Temperance => NarratorLine.CardTemperance,
                ArcanaId.Devil => NarratorLine.CardDevil,
                ArcanaId.Tower => NarratorLine.CardTower,
                ArcanaId.Star => NarratorLine.CardStar,
                ArcanaId.Moon => NarratorLine.CardMoon,
                ArcanaId.Sun => NarratorLine.CardSun,
                ArcanaId.Judgement => NarratorLine.CardJudgement,
                ArcanaId.World => NarratorLine.CardWorld,
                _ => NarratorLine.CardCast
            };
            Narrator.ReactToCard(line);
        }

        private void NewCombos(Match match)
        {
            for (int i = 0; i < Elements; i++)
            {
                var element = (SoulBind.Core.Element)i;
                bool triggered = match.IsComboTriggered(element);
                if (triggered && !_combo[i])
                    Narrator.Say(ComboLine(element));
                _combo[i] = triggered;
            }
        }

        private static NarratorLine ComboLine(SoulBind.Core.Element element)
        {
            switch (element)
            {
                case SoulBind.Core.Element.Radiance: return NarratorLine.ComboRadiance;
                case SoulBind.Core.Element.Celeste: return NarratorLine.ComboCeleste;
                case SoulBind.Core.Element.Crimson: return NarratorLine.ComboCrimson;
                default: return NarratorLine.ComboNocturne;
            }
        }

        private void Phases(Match match, int viewer)
        {
            bool awaiting = match.IsAwaitingPhaseStart;
            if (awaiting && !_awaitingPhase)
            {
                // The Phase counter only moves when the next one starts, so the one about to begin is one on.
                int next = match.Turns.Phase + 1;
                NarratorLine phaseLine = next == 2 ? NarratorLine.PhaseTwo
                    : next == 3 ? NarratorLine.PhaseThree
                    : next == 4 ? NarratorLine.FinalPhase // Capacity stops growing here; the rules have no later step
                    : NarratorLine.NewPhase;
                // The numbered Phase lines come first; the plain "a new Phase begins" stands in until they are recorded.
                Narrator.SayFirstAvailable(phaseLine, NarratorLine.NewPhase);
                Narrator.Say(NarratorLine.WeakestLeads);
                if (match.GetNextPhaseChooserId() == viewer)
                    Narrator.Say(NarratorLine.ChooseDirection);
            }
            _awaitingPhase = awaiting;

            int specials = match.Battlefield.Specials.Active.Count;
            if (specials > _specials)
                Narrator.Say(NarratorLine.TilesReturn);
            _specials = specials;

            int timeStop = match.TimeStopOwnerId;
            if (timeStop != _timeStopId && timeStop != 0 && timeStop != viewer)
                Narrator.SayEither(NarratorLine.TurnLost, NarratorLine.TurnTaken);
            _timeStopId = timeStop;
        }

        private void Apostles(Match match, int viewer)
        {
            IReadOnlyList<ApostleState> apostles = match.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count; i++)
            {
                ApostleState apostle = apostles[i];
                int id = apostle.Id;
                if (id == viewer)
                {
                    SayCorruption(match, apostle, _corruption[id]);
                    SaySouls(apostle, _souls[id]);
                    SayHand(match, apostle);
                }
                SayCombat(match, apostle, viewer);
                if (apostle.IsEliminated && !_eliminated[id])
                    Narrator.Say(id == viewer ? NarratorLine.VesselBroken : NarratorLine.ApostleFallen);
                _corruption[id] = apostle.Corruption;
                _souls[id] = apostle.Souls;
                _eliminated[id] = apostle.IsEliminated;
                _vessel[id] = apostle.Vessel;
                _defense[id] = apostle.Defense;
                _handSize[id] = match.GetHand(id).Count;
            }
        }

        private static void SayCorruption(Match match, ApostleState apostle, int before)
        {
            int now = apostle.Corruption;
            if (now <= before)
                return;
            if (before < GameConstants.CorruptionThreshold && now >= GameConstants.CorruptionThreshold)
                Narrator.SayEither(NarratorLine.YouAreCorrupted, NarratorLine.Corrupted);
            else if (before < GameConstants.SevereCorruptionThreshold && now >= GameConstants.SevereCorruptionThreshold)
                Narrator.SayEither(NarratorLine.Consumed, NarratorLine.DarknessTakes);
            else if (match.GetHand(apostle.Id).Count > GameConstants.MaxHandSize)
                Narrator.Say(NarratorLine.TooManyCards);
            else if (before >= GameConstants.CorruptionThreshold)
                Narrator.SayEither(NarratorLine.CorruptionSpreads, NarratorLine.CorruptionDeepens); // "deepens" only fits someone already Corrupted
            else
                Narrator.Say(NarratorLine.CorruptionSpreads);
        }

        // Only a Strike takes Souls away.
        private static void SaySouls(ApostleState apostle, int before)
        {
            if (apostle.Souls > before)
            {
                if (before < NearlyAwakenSouls && apostle.Souls >= NearlyAwakenSouls && !apostle.HasMaxSouls)
                    Narrator.Say(NarratorLine.SoulsNearly);
                return;
            }
            if (apostle.Souls == before)
                return;
            Narrator.Say(apostle.Souls == 0 ? NarratorLine.NoSouls : NarratorLine.SoulTaken);
        }

        private void Awakening(Match match, int viewer)
        {
            int awakened = match.Ascension.AwakenedId;
            if (awakened != _awakenedId && awakened != 0 && !match.IsOver)
            {
                // A second Awakening, while another Apostle already held it, is its own line.
                if (_awakenedId != 0 && awakened != viewer)
                {
                    Narrator.Say(NarratorLine.AnotherAwakens);
                }
                else
                {
                    Narrator.Say(NarratorLine.Awakened);
                    Narrator.Say(awakened == viewer ? NarratorLine.ContractFulfilled : NarratorLine.StopThem);
                }
            }
            _awakenedId = awakened;
        }

        private void Ending(Match match, int viewer)
        {
            if (match.IsOver && !_over)
            {
                if (match.EndReason == MatchEndReason.Ascension)
                {
                    Narrator.Say(NarratorLine.HexAccepts);
                    Narrator.Say(NarratorLine.Ascension);
                }
                else if (match.EndReason == MatchEndReason.LastApostleStanding)
                    Narrator.Say(NarratorLine.LastStands);
                // What it means for this player. Eliminated players and spectators did not win, so they forfeit.
                Narrator.Say(viewer != 0 && match.WinnerId == viewer ? NarratorLine.ContractYours : NarratorLine.SoulForfeit);
                Narrator.Say(NarratorLine.ContractComplete);
            }
            _over = match.IsOver;
        }

        // The viewer's hand: a new card, or a full hand. Cards are drawn as the turn ends, so this is
        // simply "the hand grew", whoever's turn it is.
        private void SayHand(Match match, ApostleState me)
        {
            if (me.IsEliminated)
                return;
            int hand = match.GetHand(me.Id).Count;
            if (hand > _handSize[me.Id])
            {
                if (_handSize[me.Id] < GameConstants.MaxHandSize && hand >= GameConstants.MaxHandSize)
                    Narrator.Say(NarratorLine.HandFull);
                else
                    Narrator.Say(NarratorLine.NewCard);
            }
        }

        // The shared draw pile, said to everyone. It is a count, so online clients know it too.
        private void WatchDeck(Match match)
        {
            int deck = match.Deck.DrawCount;
            if (deck <= ThinDeck && _deck > ThinDeck)
                Narrator.Say(NarratorLine.DeckThin);
            if (deck == 0 && _deck > 0)
                Narrator.Say(NarratorLine.DeckSpent);
            _deck = deck;
        }

        // Blows. Vessel also falls from Corruption, but that happens on the Apostle's own turn, so a drop
        // on someone else's turn is a hit. Only the local player hears about themselves.
        private void SayCombat(Match match, ApostleState apostle, int viewer)
        {
            int id = apostle.Id;
            int before = _vessel[id];
            int now = apostle.Vessel;
            int defenseBefore = _defense[id];
            int defense = apostle.Defense;
            // CurrentApostle is null between Phases, before the first turn and after the match ends.
            int current = match.CurrentApostle != null ? match.CurrentApostle.Id : 0;
            bool theirTurn = current == id;
            bool hit = now < before && !theirTurn;

            bool firstBlood = hit && !_firstBlood;
            if (firstBlood)
            {
                _firstBlood = true;
                Narrator.Say(NarratorLine.FirstBlood);
            }

            if (id != viewer)
            {
                // Someone else is close to falling but still on their feet.
                if (hit && !apostle.IsEliminated && before > LastBlowVessel && now <= LastBlowVessel)
                    Narrator.Say(NarratorLine.StillStands);
                return;
            }
            if (apostle.IsEliminated)
                return;

            if (defense > defenseBefore)
                Narrator.Say(NarratorLine.ShieldRises);
            bool shieldHit = defense < defenseBefore && !theirTurn; // timed Defense also runs out on its own turn
            if (shieldHit && defense == 0)
                Narrator.Say(NarratorLine.ShieldShatters);

            int awakened = match.Ascension.AwakenedId;
            bool awakenedStrike = awakened != 0 && awakened != viewer && current == awakened;
            if (hit && before > LastBlowVessel && now <= LastBlowVessel)
                Narrator.Say(NarratorLine.OneMoreBlow);
            else if (hit && before > FailingVessel && now <= FailingVessel)
                Narrator.Say(NarratorLine.VesselFailing);
            else if (awakenedStrike && (hit || shieldHit))
                Narrator.Say(NarratorLine.AwakenedStrikes);
            else if (hit && !firstBlood)
                Narrator.Say(before - now >= CrushingDamage ? NarratorLine.CrushingBlow : NarratorLine.SteelMeetsFlesh);
        }
    }
}
