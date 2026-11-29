using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.UI;
using UnityEngine;

namespace SoulBind.Managers
{
    /// <summary>
    /// Plays a Strike on screen one card at a time. The rules resolve it in one go, then each card that
    /// lands on the pile swings at the targets and shows its own damage, while StrikeDisplay holds back
    /// everything else until the last card. Display only: the result never changes.
    /// </summary>
    public sealed partial class MatchController
    {
        private const float EffectBeat = 0.36f;
        // Feedback tiers for one landing card (see HitStop and TableEffects.AddTrauma). A small hit is a
        // light nudge, a medium one adds a short freeze, a large one is the full punch.
        private const int TierSmall = 0;
        private const int TierMedium = 1;
        private const int TierLarge = 2;
        // Doubled-up pass (2026-11-29): the first version was too subtle to notice in play.
        private static readonly float[] TierTrauma = { 0.22f, 0.55f, 0.95f };
        private static readonly float[] TierHitStop = { 0f, 0.07f, 0.15f };
        private static readonly float[] TierSquash = { 0.6f, 0.9f, 1f };
        // Knockback of the target, in Apostle diameters.
        private static readonly float[] TierRecoil = { 0.10f, 0.22f, 0.38f };
        private static readonly float[] TierNumberScale = { 1f, 1.25f, 1.8f };
        private static readonly float[] TierNumberPop = { 0.25f, 0.4f, 0.7f };
        private const float LargeFlashStrength = 1f;
        // Crunch layer: the pitch climbs a semitone per damaging hit in a row (capped), so a combo rises.
        private const float CrunchChainSeconds = 1.5f; // a new Strike within this of the last hit continues the chain
        private const int CrunchMaxSemitones = 7;
        private static readonly float[] TierCrunchVolume = { 0.6f, 0.85f, 1f };
        private int _hitChain;          // damaging hits in a row so far
        private float _lastHitTime = -100f; // real time of the last damaging hit
        private const int MediumDamage = 3;
        private const int LargeDamage = 8;
        private const float MaxStrikeSeconds = 20f; // input is locked meanwhile, so it can never hang

        private readonly List<ArcanaId> _engagedCards = new List<ArcanaId>(8);
        private readonly List<int> _cardAttack = new List<int>(8);
        private readonly List<int[]> _stepDamage = new List<int[]>(GameConstants.MaxPlayers); // one per hit, then card
        private readonly List<int[]> _stepAttack = new List<int[]>(GameConstants.MaxPlayers);
        private readonly List<StrikeHit> _strikeHits = new List<StrikeHit>(GameConstants.MaxPlayers);
        private readonly List<int> _firstDamageStep = new List<int>(GameConstants.MaxPlayers);
        private int _stepCount;
        private int _stepNext;
        private int _stepsLanded;
        private bool _stepSwinging;
        private bool _stepMoment;
        private bool _strikeWorldLanded;
        private float _strikeDeadline;
        private float _effectBeatLeft;

        /// <summary>The next card waits until the last card's swing or effect has played.</summary>
        public bool IsFinishingStrikeCard => StrikeDisplay.Active && _stepsLanded > _stepNext && _stepNext < _stepCount;

        /// <summary>A card of the play queue reached the pile. TableHandsView calls this.</summary>
        public void NoteCardLanded()
        {
            if (StrikeDisplay.Active)
                _stepsLanded++;
        }

        // A Strike just resolved: works out what each card shows and holds the result back.
        private void BeginStrikeSteps(IReadOnlyList<StrikeHit> hits)
        {
            _cardAttack.Clear();
            for (int i = 0; i < _engagedCards.Count; i++)
                _cardAttack.Add(CardAttack.Of(_engagedCards[i]));
            if (_cardAttack.Count == 0)
                _cardAttack.Add(1); // no card seen (joined online mid-attack): one swing shows it all

            _stepDamage.Clear();
            _stepAttack.Clear();
            _strikeHits.Clear();
            _firstDamageStep.Clear();
            int totalStolen = 0;
            for (int h = 0; h < hits.Count; h++)
            {
                StrikeHit hit = hits[h];
                int[] attack = StrikeBreakdown.SplitAttack(hit.Attack, _cardAttack);
                int[] damage = StrikeBreakdown.DamagePerCard(attack, hit.Damage);
                _stepAttack.Add(attack);
                _stepDamage.Add(damage);
                _strikeHits.Add(hit);
                _firstDamageStep.Add(System.Array.FindIndex(damage, amount => amount > 0));
                totalStolen += hit.SoulsStolen;
            }

            _stepCount = _cardAttack.Count;
            _stepNext = 0;
            _stepsLanded = 0;
            _stepSwinging = false;
            _stepMoment = false;
            _strikeWorldLanded = false;
            _effectBeatLeft = 0f;
            _strikeDeadline = Time.unscaledTime + MaxStrikeSeconds;
            // A Strike that starts too long after the last hit begins a fresh chain (cards inside one
            // Strike always continue it, however long a swing takes).
            if (Time.unscaledTime - _lastHitTime > CrunchChainSeconds)
                _hitChain = 0;

            IReadOnlyList<ApostleState> apostles = CurrentMatch.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count && i < _lastVessel.Length; i++)
            {
                ApostleState apostle = apostles[i];
                int souls = i == _lungeIndex
                    ? (_statsTaken ? _lastSouls[i] : Mathf.Max(0, apostle.Souls - totalStolen))
                    : apostle.Souls;
                StrikeDisplay.Hold(apostle, _statsTaken ? _lastVessel[i] : apostle.Vessel, souls);
            }
            for (int h = 0; h < _strikeHits.Count; h++)
                StrikeDisplay.HoldHit(_strikeHits[h]);
        }

        // Starts the next card's swing once that card has landed, or ends the Strike.
        private void AdvanceStrikeSteps()
        {
            if (!StrikeDisplay.Active)
                return;
            if (CurrentMatch == null || _lungeIndex < 0 || Time.unscaledTime > _strikeDeadline)
            {
                FinishStrike();
                return;
            }
            if (_stepSwinging)
                return;
            if (_effectBeatLeft > 0f)
            {
                _effectBeatLeft -= Time.deltaTime;
                if (_effectBeatLeft <= 0f)
                    CompleteStrikeCard();
                return;
            }
            if (_stepMoment)
            {
                CompleteStrikeCard();
                return;
            }
            if (_stepNext >= _stepCount)
            {
                FinishStrike();
                return;
            }
            if (_stepNext >= _stepsLanded && CardsPlaying)
                return;

            if (_stepNext < _engagedCards.Count)
            {
                ArcanaId card = _engagedCards[_stepNext];
                _strikeWorldLanded |= card == ArcanaId.World;
                if (_cinematic != null && CardCinematic.HasMoment(card))
                {
                    _cinematic.Play(card, _discTargets[_lungeIndex]);
                    _stepMoment = true;
                }
            }

            if (!StepHasAttack(_stepNext))
            {
                // A card with no ATK has no swing, but its effect still comes out in its turn.
                PlayNewEffects(1);
                _effectBeatLeft = MotionStyle.Seconds(EffectBeat);
                return;
            }

            _stepSwinging = true;
            _lungeWaiting = false;
            _impactDone = false;
            _lungeElapsed = 0f;
            _lungeDuration = MotionStyle.Seconds(StrikeDesignedSeconds);
            if (_lungeIndex < _views.Count)
                _lungeDuration = Mathf.Max(_lungeDuration, _views[_lungeIndex].PlayAttack(_lungeDirection));
        }

        private bool StepHasAttack(int step)
        {
            for (int h = 0; h < _stepAttack.Count; h++)
            {
                if (_stepAttack[h][step] > 0)
                    return true;
            }
            return false;
        }

        // A swing has finished.
        private void EndSwing()
        {
            _stepSwinging = false;
            _lungeWaiting = true;
            CompleteStrikeCard();
        }

        private void CompleteStrikeCard()
        {
            if (_stepMoment && _cinematic != null && _cinematic.IsPlaying)
                return;
            _stepMoment = false;
            _stepNext++;
        }

        // How hard one hit lands on screen: by the damage it dealt, a broken DEF, or a knockout.
        private static int HitTier(int damage, bool brokeDefense, bool knockedOut)
        {
            if (knockedOut || damage >= LargeDamage)
                return TierLarge;
            if (brokeDefense || damage >= MediumDamage)
                return TierMedium;
            return TierSmall; // blocked, or 1 to 2 damage
        }

        // This card lands: its damage on each target, or Blocked where DEF took it.
        private void Impact()
        {
            bool last = _stepNext == _stepCount - 1;
            int cardTier = TierSmall;
            bool brokeDefense = false;
            bool dealtDamage = false;
            int stolenSouls = 0;
            int soulChips = 0;
            int attackerId = CurrentMatch.Battlefield.Apostles[_lungeIndex].Id;
            Camera camera = Camera.main;
            Vector3 screenRight = camera != null ? camera.transform.right : Vector3.right;

            for (int h = 0; h < _impactViews.Count; h++)
            {
                int view = _impactViews[h];
                int attack = _stepAttack[h][_stepNext];
                if (attack <= 0)
                    continue;

                StrikeHit hit = _strikeHits[h];
                int damage = _stepDamage[h][_stepNext];
                bool firstDamage = _firstDamageStep[h] == _stepNext;
                bool breakthrough = firstDamage && hit.Attack > hit.Damage;
                StrikeDisplay.Deal(hit.TargetId, damage, attack - damage);
                brokeDefense |= breakthrough;
                dealtDamage |= damage > 0;
                if (firstDamage && hit.SoulsStolen > 0)
                {
                    int gained = StrikeDisplay.TransferSouls(attackerId, hit.TargetId, hit.SoulsStolen);
                    stolenSouls += hit.SoulsStolen;
                    int targetIndex = IndexOfApostle(hit.TargetId);
                    if (gained > 0 && targetIndex >= 0)
                    {
                        FlyStat(targetIndex, attackerId, SpecialTileType.Soul, gained, soulChips, delay: 0.18f);
                        soulChips += gained;
                    }
                    if (_statsTaken)
                    {
                        _lastSouls[_lungeIndex] += gained;
                        if (targetIndex >= 0)
                            _lastSouls[targetIndex] -= hit.SoulsStolen;
                    }
                }
                if (view < 0)
                    continue;

                // Shown Vessel is already lowered by Deal, so 0 here means this card knocked the target out.
                bool knockedOut = damage > 0
                    && StrikeDisplay.ShownVessel(CurrentMatch.Battlefield.Apostles[view]) <= 0;
                int tier = HitTier(damage, breakthrough && damage > 0, knockedOut);
                cardTier = Mathf.Max(cardTier, tier);

                _defended[view] = StrikeDisplay.ShownDefense(CurrentMatch.Battlefield.Apostles[view]) > 0;
                bool slashPlayed = PlayArcanaOnPiece(ArcanaEffect.Slash, _views[view],
                    flip: Vector3.Dot(_lungeDirection, screenRight) < 0f);
                Vector3 above = _discTargets[view] + new Vector3(0f, 0.45f, -2f); // in front of the standing pieces
                if (damage > 0)
                {
                    _views[view].PlayDamaged(-_lungeDirection);
                    _views[view].Squash(TierSquash[tier]);
                    _views[view].Recoil(_lungeDirection, apostleDiameter * TierRecoil[tier]);
                    if (_effects != null)
                    {
                        // Mid-body of the target, so the arc and sparks burst from the chest, not the feet.
                        AvatarSkin skin = AvatarSkin.Current;
                        float body = skin != null ? skin.Height : 1.1f;
                        Vector3 up = camera != null ? camera.transform.up : Vector3.up;
                        _effects.HitBurst(_discTargets[view] + up * (body * 0.5f), _lungeDirection, tier);
                    }
                    if (CurrentMatch.Battlefield.Apostles[view].Id == ViewerId)
                        Haptics.Pulse(40); // only your own piece being hit
                    if (!slashPlayed && _effects != null)
                        _effects.Strike(_discTargets[view], _lungeDirection, apostleDiameter * 1.4f);
                    if (_numbers != null)
                        _numbers.Show(above, breakthrough ? $"<color=#A9D8FF>DEF broken</color>\n{-damage}" : (-damage).ToString(),
                            new Color(1f, 0.36f, 0.40f), instant: true,
                            fontScale: TierNumberScale[tier], pop: TierNumberPop[tier]);
                }
                else if (_numbers != null)
                {
                    _numbers.Show(above, "Blocked", new Color(0.60f, 0.79f, 1f), instant: true);
                }
            }

            SoundLibrary sounds = Sounds;
            if (sounds != null)
            {
                AudioClip impact = brokeDefense && sounds.ShieldBreak != null ? sounds.ShieldBreak : sounds.AttackHit;
                GameAudio.PlaySfx(impact, dealtDamage ? 1f : 0.55f);
                if (dealtDamage)
                {
                    // One crunch per card, however many targets it hit. First hit of a chain is unpitched.
                    GameAudio.PlaySfxSemitones(sounds.HitCrunch, Mathf.Min(_hitChain, CrunchMaxSemitones),
                        TierCrunchVolume[cardTier]);
                    _hitChain++;
                    _lastHitTime = Time.unscaledTime;
                }
                else
                    _hitChain = 0; // a blocked hit breaks the chain
            }
            if (stolenSouls > 0)
            {
                if (_numbers != null)
                {
                    Vector3 above = _discTargets[_lungeIndex] + new Vector3(0f, 0.45f, -2f);
                    above += (camera != null ? camera.transform.up : Vector3.up) * 0.65f;
                    string unit = stolenSouls == 1 ? "Soul" : "Souls";
                    _numbers.Show(above, $"{stolenSouls} {unit} stolen", new Color(1f, 0.81f, 0.33f),
                        delay: 0.18f, instant: true);
                }
                GameAudio.PlaySfx(sounds != null ? sounds.SoulGained : null, 0.65f);
            }

            if (_effects != null)
            {
                _effects.AddTrauma(TierTrauma[cardTier]);
                if (dealtDamage && cardTier == TierLarge)
                    _effects.HitFlash(LargeFlashStrength);
                if (last && stolenSouls == 0)
                    _effects.DarkPulse(0.6f);
            }
            // A short freeze on medium and large hits only. It runs on real time and skips itself while
            // paused, so the strike playback above is never held up for more than a moment.
            if (dealtDamage && TierHitStop[cardTier] > 0f)
                HitStop.Freeze(TierHitStop[cardTier]);
            PlayNewEffects(1);
            StateChanged?.Invoke(); // the Vessel bars drop
        }

        // The last card has landed: the screen catches up with the rules.
        private void FinishStrike()
        {
            StrikeDisplay.End();
            _lungeIndex = -1;
            _lungeWaiting = false;
            _stepSwinging = false;
            if (CurrentMatch == null)
                return;

            // Damage already played. Keep positive Vessel changes so healing can still get its cue.
            IReadOnlyList<ApostleState> apostles = CurrentMatch.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count && i < _lastVessel.Length; i++)
                _lastVessel[i] = Mathf.Min(_lastVessel[i], apostles[i].Vessel);

            SyncViews(); // anyone eliminated falls now
            boardView.ShowAscensionTile(CurrentMatch.Ascension.HasAwakened, CurrentMatch.Ascension.Tile);
            // Playback cleared these while input was locked. Restore walking for the remaining Capacity.
            RefreshHighlights();
            RefreshAttackMarks();
            Hint = BuildHint();
            ShowStatChanges();
            PlayNewEffects();
            StateChanged?.Invoke();
        }
    }
}
