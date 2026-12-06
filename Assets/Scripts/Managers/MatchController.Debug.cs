#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.Entities;
using SoulBind.UI;
using UnityEngine;

namespace SoulBind.Managers
{
    /// <summary>One button in the debug panel: a label and what it does. Run returns a short log line.</summary>
    public sealed class DebugAction
    {
        public readonly string Label;
        public readonly Func<string> Run;

        public DebugAction(string label, Func<string> run)
        {
            Label = label;
            Run = run;
        }
    }

    /// <summary>
    /// Everything the debug scene's panel (DebugToolsView) can do to the match. These bypass the rules
    /// on purpose, so the file only exists in the Editor and development builds. Every method works on
    /// the viewer's own Apostle and returns a one-line result for the panel's log.
    /// </summary>
    public sealed partial class MatchController
    {
        private bool _debugAwakenedLook;
        private List<DebugAction> _debugAnimations;
        private List<DebugAction> _debugSounds;

        /// <summary>True when the debug tools may change the match (offline, running, not over).</summary>
        public bool DebugCanEdit => CurrentMatch != null && !IsOnline && !CurrentMatch.IsOver;

        private ApostleState DebugViewer()
        {
            if (CurrentMatch == null)
                return null;
            foreach (ApostleState apostle in CurrentMatch.Battlefield.Apostles)
            {
                if (apostle.Id == ViewerId)
                    return apostle;
            }
            return null;
        }

        // The match changed behind the rules' back: let the rules re-check the end, and views refresh.
        private void DebugRefresh()
        {
            CurrentMatch.RefreshGameState();
            AfterMatchChange();
        }

        // ---------- Cards ----------

        public string DebugGiveCard(ArcanaId card)
        {
            if (!DebugCanEdit)
                return "Cards: needs an offline match in progress.";
            CurrentMatch.DebugGiveCard(ViewerId, card);
            DebugRefresh();
            return $"Gave {CardCatalog.Get(card).Name} to A{ViewerId}.";
        }

        public string DebugFillHand(ArcanaId card)
        {
            if (!DebugCanEdit)
                return "Cards: needs an offline match in progress.";
            int added = 0;
            while (CurrentMatch.GetHand(ViewerId).Count < GameConstants.MaxHandSize)
            {
                CurrentMatch.DebugGiveCard(ViewerId, card);
                added++;
            }
            DebugRefresh();
            return $"Filled the hand with {added} x {CardCatalog.Get(card).Name}.";
        }

        public string DebugClearHand()
        {
            if (!DebugCanEdit)
                return "Cards: needs an offline match in progress.";
            CurrentMatch.DebugClearHand(ViewerId);
            DebugRefresh();
            return "Hand cleared (cards went to the discard pile).";
        }

        public string DebugDrawOne()
        {
            if (!DebugCanEdit)
                return "Cards: needs an offline match in progress.";
            bool drew = CurrentMatch.DebugDrawCard(ViewerId);
            DebugRefresh();
            return drew ? "Drew 1 card." : "The draw pile is empty.";
        }

        // ---------- Stats ----------

        public string DebugChangeVessel(int delta)
        {
            ApostleState a = DebugViewer();
            if (a == null || !DebugCanEdit)
                return "Stats: needs an offline match in progress.";
            if (delta > 0)
                a.Heal(delta);
            else if (delta < 0)
                a.TakeDamage(Mathf.Min(-delta, Mathf.Max(0, a.Vessel - 1))); // never kills, so the piece stays testable
            DebugRefresh();
            return $"Vessel is {a.Vessel}.";
        }

        public string DebugSetVesselFull()
        {
            ApostleState a = DebugViewer();
            if (a == null || !DebugCanEdit)
                return "Stats: needs an offline match in progress.";
            a.Heal(GameConstants.MaxVessel);
            DebugRefresh();
            return $"Vessel is {a.Vessel}.";
        }

        public string DebugSetSouls(int target)
        {
            ApostleState a = DebugViewer();
            if (a == null || !DebugCanEdit)
                return "Stats: needs an offline match in progress.";
            if (target > a.Souls)
                a.AddSouls(target - a.Souls);
            else if (target < a.Souls)
                a.LoseSouls(a.Souls - target);
            DebugRefresh();
            // A Corrupted Apostle is Soullocked and cannot gain Souls, so the number can differ from the ask.
            return $"Souls are {a.Souls}.";
        }

        public string DebugChangeSouls(int delta)
        {
            ApostleState a = DebugViewer();
            return a == null ? "Stats: needs an offline match in progress." : DebugSetSouls(Mathf.Max(0, a.Souls + delta));
        }

        public string DebugSetCorruption(int target)
        {
            ApostleState a = DebugViewer();
            if (a == null || !DebugCanEdit)
                return "Stats: needs an offline match in progress.";
            if (target > a.Corruption)
                a.AddCorruption(target - a.Corruption);
            else if (target < a.Corruption)
                a.ReduceCorruption(a.Corruption - target);
            DebugRefresh();
            return $"Corruption is {a.Corruption}.";
        }

        public string DebugChangeCorruption(int delta)
        {
            ApostleState a = DebugViewer();
            return a == null
                ? "Stats: needs an offline match in progress."
                : DebugSetCorruption(Mathf.Clamp(a.Corruption + delta, 0, GameConstants.MaxCorruption));
        }

        public string DebugAddShield(int amount)
        {
            ApostleState a = DebugViewer();
            if (a == null || !DebugCanEdit)
                return "Stats: needs an offline match in progress.";
            a.AddShield(amount);
            DebugRefresh();
            return $"Shield is {a.Shield}.";
        }

        public string DebugRefillCapacity()
        {
            if (!DebugCanEdit)
                return "Stats: needs an offline match in progress.";
            CurrentMatch.DebugRefillCapacity();
            DebugRefresh();
            return CurrentMatch.CurrentCapacity != null ? "Capacity refilled." : "No turn is running, so there is no Capacity.";
        }

        // ---------- Animations ----------

        /// <summary>The viewer's piece, or null when it is not on the board yet.</summary>
        private ApostleView DebugPiece()
        {
            ApostleView piece = GetPieceView(ViewerId);
            return piece != null && piece.gameObject.activeInHierarchy ? piece : null;
        }

        // One FxLibrary clip on the viewer's piece, or a message saying the slot is empty.
        private string DebugPlayClip(string name, Func<FxLibrary, FrameClip> pick)
        {
            ApostleView piece = DebugPiece();
            FxLibrary fx = FxLibrary.Current;
            if (piece == null || fx == null || _frameFx == null)
                return $"{name}: no piece or FxLibrary yet.";
            FrameClip clip = pick(fx);
            if (!clip.HasFrames)
                return $"{name}: the FxLibrary slot is empty.";
            PlayOnBoard(clip, piece.transform.position, piece.transform, AvatarTint(ViewerId));
            return $"Played {name}.";
        }

        // A tall one-shot (spawn, sun, moon, clock) at its own configured height, like the real play.
        private string DebugPlayTall(string name, Func<FxLibrary, FrameClip> pick, Func<FxLibrary, float> height, int order)
        {
            ApostleView piece = DebugPiece();
            FxLibrary fx = FxLibrary.Current;
            if (piece == null || fx == null || _frameFx == null)
                return $"{name}: no piece or FxLibrary yet.";
            FrameClip clip = pick(fx);
            if (!clip.HasFrames)
                return $"{name}: the FxLibrary slot is empty.";
            _frameFx.Play(clip, piece.transform.position, height(fx), order);
            return $"Played {name}.";
        }

        private string DebugPlayArcana(ArcanaEffect effect, bool preview)
        {
            ApostleView piece = DebugPiece();
            if (piece == null)
                return "No piece on the board yet.";
            bool played = PlayArcanaOnPiece(effect, piece, preview);
            return played ? $"Played {effect}{(preview ? " (preview)" : string.Empty)}."
                          : $"{effect}: the ArcanaEffects atlas is missing.";
        }

        private string DebugAvatar(string name, Action<ApostleView> act)
        {
            ApostleView piece = DebugPiece();
            if (piece == null)
                return "No piece on the board yet.";
            act(piece);
            return $"Played {name}.";
        }

        private string DebugHit(int tier)
        {
            ApostleView piece = DebugPiece();
            if (piece == null || _effects == null)
                return "No piece on the board yet.";
            Vector3 contact = piece.transform.position;
            _effects.HitBurst(contact, piece.transform.right, tier);
            _effects.AddTrauma(tier == 0 ? 0.25f : tier == 1 ? 0.5f : 0.85f);
            if (tier == 2)
                _effects.HitFlash(1f);
            HitStop.Freeze(tier == 0 ? 0.03f : tier == 1 ? 0.06f : 0.12f);
            return $"Hit feedback tier {tier} (burst, shake{(tier == 2 ? ", flash" : string.Empty)}, freeze).";
        }

        private string DebugCinematic(ArcanaId card)
        {
            ApostleView piece = DebugPiece();
            if (piece == null || _cinematic == null)
                return "No piece on the board yet.";
            _cinematic.Play(card, piece.transform.position);
            return $"Cinematic: {card}.";
        }

        private string DebugTimeStop(bool stopped)
        {
            ApostleView piece = DebugPiece();
            if (piece == null || _timeStop == null)
                return "No piece on the board yet.";
            // The next SyncViews / state sync may set time stop back from the match state; press again if so.
            _timeStop.Set(stopped, piece.transform.position);
            return stopped ? "Time stop on (a sync may reset it)." : "Time stop off.";
        }

        private string DebugCorruptionLook(int corruption)
        {
            // Only the look: the next sync puts the real Corruption back. Use the Stats tab for the real number.
            return DebugAvatar($"Corruption look {corruption}", p => p.SetCorruption(corruption));
        }

        /// <summary>The Animations tab's buttons, built once.</summary>
        public IReadOnlyList<DebugAction> DebugAnimations
        {
            get
            {
                if (_debugAnimations != null)
                    return _debugAnimations;

                var list = new List<DebugAction>();
                // FxLibrary clips on the piece.
                list.Add(new DebugAction("Spawn fall", () => DebugPlayTall("Spawn fall", f => f.SpawnFall, f => f.SpawnFallHeight, FrameFx.OverPieces)));
                list.Add(new DebugAction("Death", () => DebugPlayClip("Death", f => f.Death)));
                list.Add(new DebugAction("Corruption aura", () => DebugPlayClip("Corruption aura", f => f.CorruptionAura)));
                list.Add(new DebugAction("Heal aura", () => DebugPlayClip("Heal aura", f => f.HealAura)));
                list.Add(new DebugAction("Purify aura", () => DebugPlayClip("Purify aura", f => f.PurifyAura)));
                list.Add(new DebugAction("Shield aura", () => DebugPlayClip("Shield aura", f => f.ShieldAura)));
                list.Add(new DebugAction("Awakened aura", () => DebugPlayClip("Awakened aura", f => f.AwakenedAura)));
                list.Add(new DebugAction("Buff effect", () => DebugPlayClip("Buff effect", f => f.BuffEffect)));
                list.Add(new DebugAction("Debuff effect", () => DebugPlayClip("Debuff effect", f => f.DebuffEffect)));
                list.Add(new DebugAction("Soul pick", () => DebugPlayClip("Soul pick", f => f.SoulPick)));
                list.Add(new DebugAction("World clock", () => DebugPlayTall("World clock", f => f.WorldClock, f => f.WorldClockHeight, FrameFx.UnderPieces)));
                list.Add(new DebugAction("Sun animation", () => DebugPlayTall("Sun animation", f => f.SunAnimation, f => f.SunAnimationHeight, FrameFx.UnderPieces)));
                list.Add(new DebugAction("Moon animation", () => DebugPlayTall("Moon animation", f => f.MoonAnimation, f => f.MoonAnimationHeight, FrameFx.UnderPieces)));
                for (int e = 0; e < ElementCombo.ElementCount; e++)
                {
                    SoulBind.Core.Element element = (SoulBind.Core.Element)e;
                    list.Add(new DebugAction($"Card element: {element}", () => DebugPlayClip($"{element} card element", f => f.GetCardElement(element))));
                }

                // The arcana effect atlas, played for real and as the hover preview.
                foreach (ArcanaEffect effect in Enum.GetValues(typeof(ArcanaEffect)))
                {
                    ArcanaEffect captured = effect;
                    list.Add(new DebugAction($"Arcana {captured}", () => DebugPlayArcana(captured, false)));
                    list.Add(new DebugAction($"Arcana {captured} (preview)", () => DebugPlayArcana(captured, true)));
                }

                // The avatar's own clips.
                list.Add(new DebugAction("Avatar attack", () => DebugAvatar("attack", p => p.PlayAttack(p.transform.right))));
                list.Add(new DebugAction("Avatar damaged", () => DebugAvatar("damaged", p => p.PlayDamaged(p.transform.right))));
                list.Add(new DebugAction("Avatar squash", () => DebugAvatar("squash", p => p.Squash(0.8f))));
                list.Add(new DebugAction("Avatar recoil", () => DebugAvatar("recoil", p => p.Recoil(-p.transform.right, 0.3f))));

                // Hit feedback tiers.
                list.Add(new DebugAction("Hit tier 0 (small)", () => DebugHit(0)));
                list.Add(new DebugAction("Hit tier 1 (medium)", () => DebugHit(1)));
                list.Add(new DebugAction("Hit tier 2 (large)", () => DebugHit(2)));

                // Card moments and the time stop.
                list.Add(new DebugAction("Cinematic: Sun", () => DebugCinematic(ArcanaId.Sun)));
                list.Add(new DebugAction("Cinematic: Moon", () => DebugCinematic(ArcanaId.Moon)));
                list.Add(new DebugAction("Cinematic: Emperor", () => DebugCinematic(ArcanaId.Emperor)));
                list.Add(new DebugAction("Time stop ON", () => DebugTimeStop(true)));
                list.Add(new DebugAction("Time stop OFF", () => DebugTimeStop(false)));

                // Looks.
                list.Add(new DebugAction("Awakened look (toggle)", () =>
                {
                    _debugAwakenedLook = !_debugAwakenedLook;
                    return DebugAvatar($"Awakened look {(_debugAwakenedLook ? "on" : "off")}", p => p.SetAwakened(_debugAwakenedLook));
                }));
                list.Add(new DebugAction("Corruption look 0", () => DebugCorruptionLook(0)));
                list.Add(new DebugAction("Corruption look 5", () => DebugCorruptionLook(GameConstants.CorruptionThreshold)));
                list.Add(new DebugAction("Corruption look 10", () => DebugCorruptionLook(GameConstants.SevereCorruptionThreshold)));

                _debugAnimations = list;
                return list;
            }
        }

        // ---------- Sounds ----------

        private static DebugAction DebugSound(string label, Func<AudioClip> pick) =>
            new DebugAction(label, () =>
            {
                AudioClip clip = pick();
                if (clip == null)
                    return $"{label}: no clip in the library.";
                GameAudio.PlaySfx(clip);
                return $"Played {label}.";
            });

        /// <summary>The Sounds tab's buttons, built once. Each picks its clip when pressed.</summary>
        public IReadOnlyList<DebugAction> DebugSounds
        {
            get
            {
                if (_debugSounds != null)
                    return _debugSounds;

                var list = new List<DebugAction>();
                void Add(string label, Func<SoundLibrary, AudioClip> pick) =>
                    list.Add(DebugSound(label, () => SoundLibrary.Current != null ? pick(SoundLibrary.Current) : null));

                Add("Move", s => s.Move);
                Add("Spawn land", s => s.SpawnLand);
                Add("Attack hit", s => s.AttackHit);
                Add("Hit crunch", s => s.HitCrunch);
                Add("Shield break", s => s.ShieldBreak);
                Add("Heal", s => s.Heal);
                Add("Purify", s => s.Purify);
                Add("Soul gained", s => s.SoulGained);
                Add("Awaken", s => s.Awaken);
                Add("Death", s => s.Death);
                Add("Card draw", s => s.CardDraw);
                Add("Card hover", s => s.CardHover);
                Add("Card play", s => s.CardPlay);
                Add("Buff", s => s.Buff);
                Add("Debuff", s => s.Debuff);
                Add("Corrupt", s => s.Corrupt);
                Add("Turn start", s => s.TurnStart);
                Add("Phase start", s => s.PhaseStart);
                Add("Victory", s => s.Victory);
                Add("Defeat", s => s.Defeat);
                Add("Button click", s => s.ButtonClick);
                Add("Button hover", s => s.ButtonHover);
                Add("Popup open", s => s.PopupOpen);
                Add("Popup close", s => s.PopupClose);
                Add("Not allowed", s => s.NotAllowed);

                void AddFx(string label, Func<FxLibrary, AudioClip> pick) =>
                    list.Add(DebugSound(label, () => FxLibrary.Current != null ? pick(FxLibrary.Current) : null));
                AddFx("Sun sound", f => f.SunSound);
                AddFx("Moon sound", f => f.MoonSound);
                AddFx("Emperor sound", f => f.EmperorSound);
                AddFx("Time stop", f => f.TimeStopSound);
                AddFx("Time resume", f => f.TimeResumeSound);

                foreach (CardDefinition card in CardCatalog.All)
                {
                    ArcanaId id = card.Id;
                    list.Add(DebugSound($"Card: {card.Name}", () => SoundLibrary.Current != null ? SoundLibrary.Current.GetCard(id) : null));
                }

                _debugSounds = list;
                return list;
            }
        }
    }
}
#endif
