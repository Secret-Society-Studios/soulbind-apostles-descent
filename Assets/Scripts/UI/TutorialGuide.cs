using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.Managers;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    /// <summary>
    /// The coach for the tutorial match, top-center. The tutorial is one match (see TutorialMatch)
    /// taught step by step: walk to a Soul tile, end the turn, play a combo, attack, Awaken and
    /// ascend. Only the step's own action works; anything else is refused and the coach flashes.
    /// When the player does the step, the next one shows. MatchHud creates it only in the tutorial,
    /// so it needs no setup. Display only: it reads the match and never changes it.
    /// </summary>
    public sealed class TutorialGuide : MonoBehaviour
    {
        // Sizes in canvas pixels (the canvas is 1920 x 1080).
        // Text is sized for phones: title 30, body and action 26, buttons 26 (all in card units; on phones the card
        // is drawn at UiKit.PhoneHudScale on top, so they land above 26 px on screen). The old card used 13 to 22.
        // The 1040 width keeps the card clear of the Menu / Chat / Re-center buttons at the top right.
        private const float Width = 1040f;
        private const float Top = 20f;
        private const float Pad = 18f;
        private const float TitleSize = 30f;
        private const float BodySize = 26f;
        private const float ButtonFontSize = 26f;
        private const float NextWidth = 200f;
        private const float LeaveWidth = 280f;
        private const float ButtonHeight = 64f;
        private const float ButtonGap = 16f;
        private const float HeaderTop = 10f;       // the title and both buttons share this row
        private const float BodyTop = 80f;         // 3 lines of 26
        private const float ActionTop = 184f;      // 2 lines of 26
        private const float Height = ActionTop + 64f + 12f;
        private const float LeaveConfirmSeconds = 3f;
        private const float FlashTime = 0.6f;
        // The coach card sorts above MatchOverlay (110) and every other HUD piece (up to 160), and below the
        // pause, settings and confirm menus (500 and up), so a banner never hides it but a menu still can.
        private const int SortOrder = 200;
        private const float IdleSeconds = 8f;   // on one step with no progress: start nudging
        private const float BannerGap = 10f;

        /// <summary>
        /// Where MatchOverlay's banners and the phase banner start in the tutorial: just under the coach card
        /// (its top, its height at the phone scale, and a gap), so they are never behind it.
        /// </summary>
        public static float BannerTop => Top + Height * Kit.HudScale + BannerGap;

        /// <summary>
        /// How far the card reaches down from the top of the HUD canvas, in canvas pixels, while it is up (else 0).
        /// Name plates and the hint callouts keep out of this band.
        /// </summary>
        public static float CoveredHeight { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => CoveredHeight = 0f;

        /// <summary>The Ascension objective label sits under those banners (banner height 106.25 plus a gap).</summary>
        public static float ObjectiveTop => BannerTop + 106.25f + 8f;

        private static readonly Color FlashColor = Kit.Warn;

        // What the player must do to finish a step.
        private enum Check { PressNext, ReachTarget, NextTurn, RadianceCombo, EmptyQueue, Engage, Strike, Win }

        private sealed class Step
        {
            public string Title;
            public string Text;
            public string Action;     // the one thing to do, shown bold under the explanation
            public TutorialHint Hint; // what the arrow points at
            public TutorialActions Allowed;
            public Check Done;
        }

        private static readonly Step[] Steps =
        {
            new Step
            {
                Title = "Welcome to SoulBind",
                Text = "A guided match against a bot that only watches. Follow each step; anything else stays locked " +
                       "until you reach it. Real matches have a turn timer you set in Match Setup.",
                Action = "Press Next to begin.",
                Hint = TutorialHint.None,
                Allowed = TutorialActions.None, Done = Check.PressNext
            },
            new Step
            {
                Title = "1  Move",
                Text = "Highlighted tiles show how far you can walk this turn. Each step costs " +
                       $"{GameConstants.MoveCapacityCost} Capacity.",
                Action = "Tap the purple Soul tile twice.",
                Hint = TutorialHint.SoulTile,
                Allowed = TutorialActions.Move, Done = Check.ReachTarget
            },
            new Step
            {
                Title = "2  End your turn",
                Text = $"The Soul tile gave you +{GameConstants.SoulTileAmount} Souls. Heal and Purify tiles work the same " +
                       "way. Ending your turn draws a card, then the bot plays.",
                Action = "Press End Turn.",
                Hint = TutorialHint.EndTurn,
                Allowed = TutorialActions.EndTurn, Done = Check.NextTurn
            },
            new Step
            {
                Title = "3  Combo",
                Text = "Two cards of one element in a turn trigger its combo. The Magician and The Lovers are both Radiance.",
                Action = "Drag The Magician, then The Lovers, onto the play queue.",
                Hint = TutorialHint.ComboCards,
                Allowed = TutorialActions.Cards, Done = Check.RadianceCombo
            },
            new Step
            {
                Title = "3  Combo: use the cards",
                Text = $"The play queue glows: Radiance gives +{ElementCombo.RadianceShield} DEF.",
                Action = "Press the ATK / DEF button above End Turn.",
                Hint = TutorialHint.ComboUse,
                Allowed = TutorialActions.ResolveCombo, Done = Check.EmptyQueue
            },
            new Step
            {
                Title = "4  End your turn",
                Text = "Capacity left over is lost when the turn ends, so spend it well.",
                Action = "Press End Turn.",
                Hint = TutorialHint.EndTurn,
                Allowed = TutorialActions.EndTurn, Done = Check.NextTurn
            },
            new Step
            {
                Title = "5  Attack",
                Text = "You can only attack an enemy next to you. They glow red when a card can hit them.",
                Action = "Walk next to the enemy, then drag The Chariot onto them.",
                Hint = TutorialHint.WalkToEnemy,
                Allowed = TutorialActions.Move | TutorialActions.Attack, Done = Check.Engage
            },
            new Step
            {
                Title = "5  Attack: Strike",
                Text = "More cards add more ATK. Breaking their DEF steals a Soul.",
                Action = "Drag The Magician onto them, then press Strike.",
                Hint = TutorialHint.StrikeCards,
                Allowed = TutorialActions.Attack, Done = Check.Strike
            },
            new Step
            {
                Title = "6  Ascend to win",
                Text = $"That was your {GameConstants.SoulsToAwaken}th Soul: you are Awakened and the gold Ascension tile " +
                       "has appeared. Too far? End Turn and keep walking.",
                Action = "Walk onto the gold tile.",
                Hint = TutorialHint.AscensionTile,
                Allowed = TutorialActions.Move | TutorialActions.EndTurn, Done = Check.Win
            }
        };

        private const string LeaveText = "Leave tutorial";
        private const string LeaveArmedText = "Tap again to leave";
        private const string DoneTitle = "Tutorial complete!";
        private static readonly string DoneText = "You can also win by being the last Apostle standing. Watch your Corruption: " +
                                        $"at {GameConstants.CorruptionThreshold} you lose Vessel every turn and cannot gain Souls.";
        // In the gold action line (keeps the body text short). The ? button sits next to Chat.
        private const string DoneAction = "More on Corruption, Phases and tiles: tap ? for How to Play.";

        private MatchController _controller;
        private CanvasGroup _group;
        private Image _border;
        private TMP_Text _title;
        private TMP_Text _text;
        private TMP_Text _action;
        private TutorialHints _hints;
        private float _idle;         // seconds on this step with no progress, counted on your turn only
        private int _progress;       // changes whenever the player makes progress, which resets the idle time
        private GameObject _nextButton;
        private TMP_Text _nextLabel;
        private TMP_Text _leaveLabel;
        private float _leaveArmedUntil; // unscaled time until a second tap on Leave counts
        private int _step;           // index into Steps; Steps.Length = the tutorial is complete
        private int _shownStep = -1; // -1 = nothing shown yet
        private int _stepRound;      // the round the step began in (for NextTurn)
        private bool _nudge;        // stuck for a while: the border breathes
        private float _flash;        // seconds left of the "follow the step" flash

        private bool IsComplete => _step >= Steps.Length;

        // Creates the tutorial guide box on the HUD.
        public static TutorialGuide Create(RectTransform hudRoot, MatchController controller)
        {
            RectTransform rect = Kit.Box(hudRoot, "TutorialGuide", Kit.Inset,
                Kit.Gold, 14f, 2f);
            Kit.UseFrame(rect);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -Top);
            rect.sizeDelta = new Vector2(Width, Height);
            if (Application.isMobilePlatform)
                rect.localScale = Vector3.one * Kit.PhoneHudScale;
            CoveredHeight = Top + Height * Kit.HudScale;

            TutorialGuide guide = rect.gameObject.AddComponent<TutorialGuide>();
            guide._controller = controller;
            guide.Build(rect);
            // Above the banners (MatchOverlay, 110) but under the menus; OnTop also adds the raycaster so the
            // Next and Leave buttons still take taps on this nested canvas.
            Kit.OnTop(rect.gameObject, SortOrder);
            guide._hints = TutorialHints.Create(hudRoot, controller);
            Transform border = rect.Find("Border");
            guide._border = border != null ? border.GetComponent<Image>() : null;
            controller.TutorialActionBlocked += guide.OnBlocked;
            controller.SetTutorialActions(Steps[0].Allowed);
            controller.SetTutorialMoveGoal(false, default);
            return guide;
        }

        private void OnDestroy()
        {
            // The hint layer lives beside this card, not under it, so it goes with it.
            CoveredHeight = 0f;
            if (_hints != null)
                Destroy(_hints.gameObject);
            if (_controller == null)
                return;
            _controller.TutorialActionBlocked -= OnBlocked;
            _controller.SetTutorialActions(TutorialActions.All);
            _controller.SetTutorialMoveGoal(false, default);
        }

        // ---------- Building ----------

        // Builds the title, the text and the Next button.
        private void Build(RectTransform root)
        {
            _group = root.gameObject.AddComponent<CanvasGroup>();

            // Buttons sit side by side in the title row, so the text below can use the full card width.
            float leaveX = Width - Pad - LeaveWidth;
            float nextX = leaveX - ButtonGap - NextWidth;
            float fullWidth = Width - 2f * Pad;
            _title = Kit.Label(root, "Title", "", TitleSize, Kit.Display, Kit.Title, TextAlignmentOptions.Left);
            Kit.At(_title.rectTransform, Pad, HeaderTop, nextX - Pad - 12f, ButtonHeight);
            _title.textWrappingMode = TextWrappingModes.NoWrap;
            _title.enableAutoSizing = true;
            _title.fontSizeMin = 22f;
            _title.fontSizeMax = TitleSize;
            _text = Kit.Label(root, "Text", "", BodySize, Kit.Inter, Kit.Text, TextAlignmentOptions.TopLeft);
            Kit.At(_text.rectTransform, Pad, BodyTop, fullWidth, ActionTop - BodyTop);
            _action = Kit.Label(root, "Action", "", BodySize, Kit.Inter, Kit.GoldBright, TextAlignmentOptions.TopLeft);
            _action.fontStyle = FontStyles.Bold;
            Kit.At(_action.rectTransform, Pad, ActionTop, fullWidth, Height - ActionTop - 4f);

            _nextLabel = Kit.Button(root, "Next", "Next", Kit.ButtonStyle.Primary, OnNext, ButtonFontSize, 8f);
            _nextButton = _nextLabel.transform.parent.gameObject;
            Kit.At((RectTransform)_nextButton.transform, nextX, HeaderTop, NextWidth, ButtonHeight);
            _leaveLabel = Kit.Button(root, "Leave", LeaveText, Kit.ButtonStyle.Secondary, OnLeave, ButtonFontSize, 8f);
            _leaveLabel.enableAutoSizing = true;     // "Tap again to leave" is longer than "Leave tutorial"
            _leaveLabel.fontSizeMin = 20f;
            _leaveLabel.fontSizeMax = ButtonFontSize;
            Kit.At((RectTransform)_leaveLabel.transform.parent, leaveX, HeaderTop, LeaveWidth, ButtonHeight);
            // 64 card units is 74 px on a phone; the invisible area brings both buttons to 44 dp (111 px). The two
            // areas split the 16 unit gap, so neither steals the other's taps.
            Kit.EnsureHitArea(_nextButton.GetComponent<Button>(), Kit.HudTouchMin, Kit.HudTouchMin);
            Kit.EnsureHitArea(_leaveLabel.transform.parent.GetComponent<Button>(), Kit.HudTouchMin, Kit.HudTouchMin);
        }

        // ---------- Steps ----------

        private void Update()
        {
            Match match = _controller != null ? _controller.CurrentMatch : null;
            // The last step stays on screen when the match is won, over the end-of-match screen.
            bool visible = match != null && (!match.IsOver || IsComplete || IsWinStep());
            _group.alpha = visible ? 1f : 0f;
            _group.blocksRaycasts = visible;
            if (!visible)
                return;

            if (!IsComplete && IsStepDone(match, Steps[_step].Done))
            {
                GoTo(_step + 1);
                if (IsComplete)
                    TutorialProgress.MarkDone();
            }
            if (_shownStep != _step)
                Show();
            TrackIdle(match);
            ShowFlash();
            if (_leaveArmedUntil > 0f && Time.unscaledTime > _leaveArmedUntil)
                DisarmLeave();
        }

        // Counts time on the step with no progress (your turn only), then tells the hints to nudge.
        private void TrackIdle(Match match)
        {
            ApostleState you = Find(match, _controller.ViewerId);
            int progress = _step * 100003 + match.AttackCards.Count * 1009 + match.Turns.RoundNumber * 31
                + (you != null ? you.Position.Q * 7 + you.Position.R * 3 : 0) + (int)match.Engagement * 13;
            if (progress != _progress || _shownStep != _step)
            {
                _progress = progress;
                _idle = 0f;
            }
            else if (_controller.IsLocalTurn && !_controller.IsWalking)
                _idle += Time.unscaledDeltaTime;
            _nudge = _idle >= IdleSeconds;
            if (_hints != null)
                _hints.Set(IsComplete ? TutorialHint.None : Steps[_step].Hint, _nudge);
        }

        // True on the last step, which is won by winning the match.
        private bool IsWinStep() => !IsComplete && Steps[_step].Done == Check.Win;

        // True once the player has done what the step asks.
        private bool IsStepDone(Match match, Check check)
        {
            int you = _controller.ViewerId;
            switch (check)
            {
                case Check.PressNext:
                    return false;
                case Check.ReachTarget:
                    ApostleState apostle = Find(match, you);
                    return apostle != null && !_controller.IsWalking && apostle.Position == _controller.TutorialTarget;
                case Check.NextTurn:
                    return _controller.IsLocalTurn && match.Turns.RoundNumber > _stepRound;
                case Check.RadianceCombo:
                    return match.IsComboTriggered(SoulBind.Core.Element.Radiance);
                case Check.EmptyQueue:
                    return match.AttackCards.Count == 0;
                case Check.Engage:
                    return match.Engagement != EngagementState.Free;
                case Check.Strike:
                    return match.Engagement == EngagementState.Disengaged;
                default:
                    return match.IsOver && match.WinnerId == you;
            }
        }

        // Looks up an Apostle by id, or null when it is missing.
        private static ApostleState Find(Match match, int id)
        {
            IReadOnlyList<ApostleState> apostles = match.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count; i++)
            {
                if (apostles[i].Id == id)
                    return apostles[i];
            }
            return null;
        }

        // Once the tutorial is complete, everything works again.
        private void GoTo(int step)
        {
            _step = step;
            Match match = _controller.CurrentMatch;
            _stepRound = match != null ? match.Turns.RoundNumber : 0;
            _controller.SetTutorialActions(IsComplete ? TutorialActions.All : Steps[_step].Allowed);
            SetMoveGoal(match);
        }

        // Walking steps only go toward their goal (the Soul tile, then the enemy), so the turn's
        // Capacity is never spent somewhere that leaves the player stuck.
        private void SetMoveGoal(Match match)
        {
            Check check = IsComplete ? Check.Win : Steps[_step].Done;
            if (check == Check.ReachTarget)
            {
                _controller.SetTutorialMoveGoal(true, _controller.TutorialTarget);
                return;
            }
            ApostleState enemy = match != null ? Find(match, TutorialMatch.EnemyId) : null;
            if (check == Check.Engage && enemy != null)
                _controller.SetTutorialMoveGoal(true, enemy.Position);
            else
                _controller.SetTutorialMoveGoal(false, default);
        }

        // Shows the current step, with Next only when the step waits for it.
        private void Show()
        {
            _shownStep = _step;
            bool waitsForNext = IsComplete || Steps[_step].Done == Check.PressNext;
            if (IsComplete)
            {
                _title.text = DoneTitle;
                _text.text = DoneText;
                _action.text = DoneAction;
                _nextLabel.text = "Main menu";
            }
            else
            {
                _title.text = Steps[_step].Title;
                _text.text = Steps[_step].Text;
                _action.text = Steps[_step].Action;
                _nextLabel.text = "Next";
            }
            _nextButton.SetActive(waitsForNext);
        }

        // The player tried something this step does not allow: the coach flashes red.
        private void OnBlocked() => _flash = FlashTime;

        // Flashes the border when a new step starts.
        private void ShowFlash()
        {
            if (_border == null)
                return;
            if (_flash > 0f)
                _flash -= Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_flash / FlashTime);
            // A stuck player gets a gentle gold breathing border instead of the red "wrong" flash.
            Color rest = _nudge
                ? Color.Lerp(Kit.Gold, Kit.GoldBright, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f * Mathf.Max(0.1f, MotionStyle.Speed)))
                : Kit.Gold;
            _border.color = Color.Lerp(rest, FlashColor, t);
            _title.color = Color.Lerp(Kit.Title, FlashColor, t);
        }

        // ---------- Buttons ----------

        // Next moves past a step that only explains; at the end it goes back to the menu.
        private void OnNext()
        {
            if (IsComplete)
                Leave();
            else
                GoTo(_step + 1);
        }

        // Leaving throws the whole tutorial away, and the button sits next to Next, so the first tap only arms it: the
        // label changes and a second tap within LeaveConfirmSeconds leaves. Otherwise it quietly resets.
        private void OnLeave()
        {
            if (_leaveArmedUntil > 0f && Time.unscaledTime <= _leaveArmedUntil)
            {
                Leave();
                return;
            }
            _leaveArmedUntil = Time.unscaledTime + LeaveConfirmSeconds;
            _leaveLabel.text = LeaveArmedText;
            _leaveLabel.color = Kit.Warn;
        }

        private void DisarmLeave()
        {
            _leaveArmedUntil = 0f;
            _leaveLabel.text = LeaveText;
            _leaveLabel.color = Kit.Text;
        }

        // The main menu is the first scene in the Build Settings.
        private static void Leave() => SceneManager.LoadScene(0);
    }
}
