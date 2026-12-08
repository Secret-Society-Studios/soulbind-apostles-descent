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
        // Impact pitch starts one semitone higher and climbs with each damaging card.
        private const float CrunchChainSeconds = 1.5f; // a new Strike within this of the last hit continues the chain
        private const int HitMaxSemitones = 7;
        private static readonly float[] TierCrunchVolume = { 0.6f, 0.85f, 1f };
        private int _hitChain;          // damaging hits in a row so far
        private float _lastHitTime = -100f; // real time of the last damaging hit
        private const int MediumDamage = 3;
        private const int LargeDamage = 8;
        private const float StrikeStallSeconds = 20f; // input is locked, so stalled playback must recover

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
        // A special card's moment (Sun, Moon, Emperor, World) plays out before that card's swing or effect.
        private bool _inPrelude;
        private ArcanaId _preludeCard;
        // The prelude is a cutscene: it slides in, the moment plays inside it, then it slides out.
        private enum CutsceneStage { Entering, Moment, Leaving, After }
        private CutsceneStage _preludeStage;
        private bool _worldMomentStarted; // The World's wave may start (the cutscene is in)
        // The same cutscene around a special card played outside a Strike.
        private enum LegendaryStage { None, Entering, Moment, Leaving, After }
        // After the Sun's or Moon's cutscene: a short pause, then the card's own effects (heal, purify, curse...)
        // play on the board, then a beat to see them before the attack. The user asked for that breathing room.
        private const float AfterCutscenePause = 0.45f;  // user-tuned: 0.35, then 0.6, then a little faster
        private const float AfterCutsceneEffects = 0.95f; // user-tuned: 0.8, then 1.2, then a little faster
        private float _afterLeft;
        private bool _afterEffectsShown;
        private bool _stepEffectShown; // this step's effect already played after its cutscene (skip it on impact)
        private bool _legendaryWorldHeld; // The World played on its own: its wave waits for the cutscene
        private static bool HasAfterBeat(ArcanaId card) =>
            card == ArcanaId.Sun || card == ArcanaId.Moon || card == ArcanaId.Emperor;
        private LegendaryStage _legendaryStage;
        private ArcanaId _legendaryCard;
        private Vector3 _legendaryCenter;
        private float _legendarySeconds;
        private const float MaxLegendarySeconds = 8f; // safety: the screen can never stay letterboxed

        // The time-stop wave waits for the cutscene of the World card that is about to play.
        private bool IsWorldWaveHeld =>
            (StrikeDisplay.Active && !_worldMomentStarted && _engagedCards.Contains(ArcanaId.World))
            || _legendaryWorldHeld;

        // Effects wait while a special card's cutscene (or its pause after) is on screen.
        private bool HoldEffectsForCutscene => MatchCutscene.Active || _legendaryStage != LegendaryStage.None;

        /// <summary>The next card waits until the last card's swing or effect has played.</summary>
        public bool IsFinishingStrikeCard => StrikeDisplay.Active && _stepsLanded > _stepNext && _stepNext < _stepCount;

        /// <summary>A card of the play queue reached the pile. TableHandsView calls this.</summary>
        public void NoteCardLanded()
        {
            if (StrikeDisplay.Active)
            {
                _stepsLanded++;
                RefreshStrikeDeadline();
            }
        }

        // A long queue can take more than this to play, as long as cards or cutscenes keep advancing.
        private void RefreshStrikeDeadline() => _strikeDeadline = Time.unscaledTime + StrikeStallSeconds;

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
            _inPrelude = false;
            _worldMomentStarted = false;
            RefreshStrikeDeadline();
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
                int corruption = _statsTaken ? _lastCorruption[i] : apostle.Corruption;
                // A queued cleanse can unlock the attacker in time to steal. Show that unlocked
                // state during the transfer, before revealing the Strike's final Corruption.
                if (i == _lungeIndex && totalStolen > 0)
                    corruption = Mathf.Min(corruption, GameConstants.CorruptionThreshold - 1);
                StrikeDisplay.Hold(apostle, _statsTaken ? _lastVessel[i] : apostle.Vessel, souls, corruption);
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
            // Checked before _stepMoment, which would otherwise end this card while its moment plays.
            if (_inPrelude)
            {
                if (!UpdatePrelude())
                    return;
                _inPrelude = false;
                PlayStepCard();
                return;
            }
            // A cutscene of a card played outside this Strike finishes first.
            if (MatchCutscene.Active)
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
                // The special moment is a cutscene that plays before the card's swing: the bars and the camera
                // come in, the moment plays, they leave, and only then the attack.
                if (_cinematic != null && CardCinematic.HasMoment(card))
                {
                    _inPrelude = true;
                    _preludeCard = card;
                    _preludeStage = CutsceneStage.Entering;
                    RefreshStrikeDeadline();
                    if (_cutscene != null)
                        _cutscene.Begin(card, CurrentMatch.Battlefield.Apostles[_lungeIndex].Id, _discTargets[_lungeIndex]);
                    return;
                }
            }

            PlayStepCard();
        }

        // Moves the prelude cutscene on. True once it has fully left and the swing can start.
        private bool UpdatePrelude()
        {
            switch (_preludeStage)
            {
                case CutsceneStage.Entering:
                    if (_cutscene != null && !_cutscene.IsIn)
                        return false;
                    // The cutscene is in: the moment starts now (the World's wave is released from its hold).
                    if (_preludeCard == ArcanaId.World)
                        _worldMomentStarted = true;
                    if (_cinematic != null)
                    {
                        _cinematic.Play(_preludeCard, _discTargets[_lungeIndex]);
                        _stepMoment = true;
                    }
                    _preludeStage = CutsceneStage.Moment;
                    RefreshStrikeDeadline();
                    return false; // the moment's own state shows from the next frame
                case CutsceneStage.Moment:
                    if (!PreludeDone(_preludeCard))
                        return false;
                    if (_cutscene != null)
                        _cutscene.End();
                    _preludeStage = CutsceneStage.Leaving;
                    RefreshStrikeDeadline();
                    return false;
                case CutsceneStage.Leaving:
                    if (_cutscene != null && !_cutscene.IsOut)
                        return false;
                    if (!HasAfterBeat(_preludeCard))
                        return true;
                    _preludeStage = CutsceneStage.After;
                    RefreshStrikeDeadline();
                    _afterLeft = MotionStyle.Seconds(AfterCutscenePause);
                    _afterEffectsShown = false;
                    return false;
                default:
                    // A pause, then the card's effect on the board, then a beat to see it, then the attack.
                    _afterLeft -= Time.unscaledDeltaTime;
                    if (_afterLeft > 0f)
                        return false;
                    if (_afterEffectsShown)
                        return true;
                    PlayNewEffects(1);
                    _stepEffectShown = true;
                    _afterEffectsShown = true;
                    _afterLeft = MotionStyle.Seconds(AfterCutsceneEffects);
                    return false;
            }
        }

        // ---------- Special cards played outside a Strike ----------

        // Starts the cutscene around a special card played on its own. False when this card, or the
        // screen right now, should show the plain moment instead.
        private bool BeginLegendaryCutscene(ArcanaId card, int casterId, Vector3 center)
        {
            if (_cutscene == null || _cinematic == null || !CardCinematic.HasMoment(card)
                || MatchCutscene.Active || StrikeDisplay.Active || CurrentMatch == null || CurrentMatch.IsOver)
                return false;
            _legendaryCard = card;
            _legendaryCenter = center;
            _legendarySeconds = 0f;
            _legendaryStage = LegendaryStage.Entering;
            _legendaryWorldHeld = card == ArcanaId.World; // the freeze wave waits until the bars are in
            _cutscene.Begin(card, casterId, center);
            return true;
        }

        // Ticked every frame from Update: in, moment, out. Any odd state or a timeout switches it off.
        private void UpdateLegendaryCutscene()
        {
            if (_legendaryStage == LegendaryStage.None)
                return;
            _legendarySeconds += Time.unscaledDeltaTime;
            if (_cutscene == null || _cinematic == null || CurrentMatch == null || _legendarySeconds > MaxLegendarySeconds)
            {
                if (_cutscene != null)
                    _cutscene.ForceOff();
                if (_cinematic != null)
                    _cinematic.Cancel();
                _legendaryStage = LegendaryStage.None;
                _legendaryWorldHeld = false;
                return;
            }
            switch (_legendaryStage)
            {
                case LegendaryStage.Entering:
                    if (!_cutscene.IsIn || CardsPlaying)
                        return;
                    if (_legendaryCard == ArcanaId.World)
                        _legendaryWorldHeld = false; // the freeze wave starts now, inside the cutscene
                    _cinematic.Play(_legendaryCard, _legendaryCenter);
                    _legendaryStage = LegendaryStage.Moment;
                    return;
                case LegendaryStage.Moment:
                    if (!PreludeDone(_legendaryCard))
                        return;
                    _cutscene.End();
                    _legendaryStage = LegendaryStage.Leaving;
                    return;
                case LegendaryStage.Leaving:
                    if (!_cutscene.IsOut)
                        return;
                    // The Sun and Moon get a pause; their effects play once it ends (HoldEffectsForCutscene lifts).
                    _afterLeft = MotionStyle.Seconds(AfterCutscenePause);
                    _legendaryStage = HasAfterBeat(_legendaryCard) ? LegendaryStage.After : LegendaryStage.None;
                    return;
                default:
                    _afterLeft -= Time.unscaledDeltaTime;
                    if (_afterLeft <= 0f)
                        _legendaryStage = LegendaryStage.None;
                    return;
            }
        }

        // The moment is over once its effect has started and finished. The cinematic waits for the card to
        // settle on the pile before it starts, and the time-stop wave for the next frame (its Hold lifts once
        // _strikeWorldLanded is set), so "not playing yet" must not count as done.
        private bool PreludeDone(ArcanaId card)
        {
            bool momentDone = _cinematic == null || !_cinematic.IsPlaying;
            return momentDone && (card != ArcanaId.World || _timeStop == null || _timeStop.IsSettled);
        }

        // The current card's swing, or for a card with no ATK its effect beat.
        private void PlayStepCard()
        {
            if (!StepHasAttack(_stepNext))
            {
                // A card with no ATK has no swing, but its effect still comes out in its turn
                // (unless it already played after the card's cutscene).
                if (!_stepEffectShown)
                    PlayNewEffects(1);
                _effectBeatLeft = MotionStyle.Seconds(EffectBeat);
                return;
            }

            StartSwing();
        }

        // The attacker lunges with the current card; Impact lands it partway through.
        private void StartSwing()
        {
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
            _stepEffectShown = false;
            _stepNext++;
            RefreshStrikeDeadline();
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
                if (dealtDamage)
                {
                    int semitones = Mathf.Min(++_hitChain, HitMaxSemitones);
                    GameAudio.PlaySfxSemitones(impact, semitones);
                    GameAudio.PlaySfxSemitones(sounds.HitCrunch, semitones, TierCrunchVolume[cardTier]);
                    _lastHitTime = Time.unscaledTime;
                }
                else
                {
                    GameAudio.PlaySfx(impact, 0.55f);
                    _hitChain = 0; // a blocked hit breaks the chain
                }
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
            if (!_stepEffectShown)
                PlayNewEffects(1);
            StateChanged?.Invoke(); // the Vessel bars drop
        }

        // The last card has landed: the screen catches up with the rules.
        private void FinishStrike()
        {
            // However the Strike ended (last card, timeout, match gone), the cutscene must not stay up.
            // (A cutscene of a card played outside the Strike is not ours to cut.)
            if (_inPrelude)
            {
                if (_cutscene != null)
                    _cutscene.ForceOff();
                if (_cinematic != null)
                    _cinematic.Cancel();
            }
            _inPrelude = false;
            _worldMomentStarted = false;
            _stepEffectShown = false;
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
