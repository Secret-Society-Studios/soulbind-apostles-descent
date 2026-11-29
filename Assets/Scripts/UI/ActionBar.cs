using SoulBind.Core;
using SoulBind.Managers;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// End Turn sits under the top-right toolbar. The strike button also shows the queued totals.
    /// Display and input only: every button just calls MatchController.
    /// </summary>
    public sealed class ActionBar : MonoBehaviour
    {
        private const float EndTurnY = 230f;
        private const float EndTurnWarningSeconds = 10f;
        private static readonly Color EndTurnWarningColor = new Color32(176, 55, 51, 255);

        [SerializeField] private MatchController matchController;
        [SerializeField] private TMP_Text hintText;
        [SerializeField] private Button strikeButton;
        [SerializeField] private TMP_Text strikeLabel;
        [SerializeField] private Button endTurnButton;
        [SerializeField] private Button noAttackButton;
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button forwardButton;
        [SerializeField] private Button backwardButton;
        [Header("End Turn button")]
        [Tooltip("Minimum height of End Turn, in canvas pixels.")]
        [SerializeField, Range(44f, 160f)] private float endTurnHeight = 72f;
        [SerializeField, Range(16f, 60f)] private float endTurnFontSize = 30f;
        [Tooltip("End Turn's size on phones (1 = same as on PC).")]
        [SerializeField, Range(0.8f, 1.5f)] private float mobileEndTurnScale = 1f;
        [Tooltip("Tick to see the phone size while testing in the Editor.")]
        [SerializeField] private bool previewMobileInEditor;
        private TMP_Text _endTurnLabel;
        private Graphic _endTurnBackground;
        private Color? _endTurnNormalColor;
        private RectTransform _endTurnElapsed;

        // Ink dissolve on the elapsed part of the timer (see Shaders/InkDissolveUI).
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private static readonly int SpeedId = Shader.PropertyToID("_Speed");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
        // Darker than before (0.8 -> 0.92) so the inked part clearly differs from the bright, clear part.
        private static readonly Color InkColor = new Color(0.02f, 0.01f, 0.02f, 0.92f);
        private int _shownSeconds = -1;
        private string _shownBase;
        private const float InkSpeed = 0.08f;
        private Material _inkMaterial;
        private float _inkWidth = -1f;
        private float _inkHeight = -1f;
        private float _inkSpeed = -1f;

        // The material is our own instance, so Unity won't free it for us.
        private void OnDestroy()
        {
            if (_inkMaterial != null)
                Destroy(_inkMaterial);
        }

        internal RectTransform QueueButton => strikeButton != null ? (RectTransform)strikeButton.transform : null;
        internal TMP_Text QueueLabel => strikeLabel;

        private void Awake()
        {
            if (matchController == null)
                return;

            if (strikeButton != null)
                strikeButton.onClick.AddListener(ExecuteStack);
            if (endTurnButton != null)
                endTurnButton.onClick.AddListener(matchController.EndTurn);
            if (noAttackButton != null)
                noAttackButton.onClick.AddListener(matchController.PlaySelectedWithoutAttacking);
            if (cancelButton != null)
                cancelButton.onClick.AddListener(matchController.CancelSelection);
            SetVisible(forwardButton, false);
            SetVisible(backwardButton, false);

            bool phone = Application.isMobilePlatform || (Application.isEditor && previewMobileInEditor);
            float width = phone ? 420f : 380f;
            float height = phone ? 76f : 64f;
            float gap = 10f;
            float scale = phone ? mobileEndTurnScale : 1f;
            float bottomHeight = Mathf.Max(height, endTurnHeight * scale);
            float middle = bottomHeight + gap;
            float upper = middle + height + gap;
            float half = (width - gap) / 2f;
            float textSize = phone ? 27f : 24f;

            var column = GetComponent<VerticalLayoutGroup>();
            if (column != null)
                column.enabled = false;
            var endTurnArea = (RectTransform)transform;
            endTurnArea.anchorMin = endTurnArea.anchorMax = endTurnArea.pivot = Vector2.one;
            endTurnArea.anchoredPosition = new Vector2(-12f, -348f);
            endTurnArea.sizeDelta = new Vector2(width, bottomHeight);
            Place(endTurnButton, transform, 0f, EndTurnY, width, bottomHeight, Mathf.Max(textSize, endTurnFontSize * scale));
            if (endTurnButton != null)
            {
                _endTurnLabel = TextOutline.FindLabel(endTurnButton);
                _endTurnBackground = endTurnButton.targetGraphic;
                // Darken the elapsed portion behind the label while the full button still takes clicks.
                _endTurnElapsed = UiKit.Stretch(UiKit.CreateRect("ElapsedTime", endTurnButton.transform));
                _endTurnElapsed.SetAsFirstSibling();
                // RawImage, not Image: an Image with no sprite gives its quad all-zero UVs, but the ink shader
                // needs 0 to 1 across the button. A RawImage always does that (uvRect 0,0,1,1, white texture).
                var elapsedImage = _endTurnElapsed.gameObject.AddComponent<RawImage>();
                elapsedImage.raycastTarget = false;
                Shader inkShader = Resources.Load<Shader>("Shaders/InkDissolveUI");
                if (inkShader != null && inkShader.isSupported)
                {
                    // The shader draws the ragged edge, so the rect covers the whole button.
                    _inkMaterial = new Material(inkShader);
                    elapsedImage.material = _inkMaterial;
                    elapsedImage.color = InkColor;
                }
                else
                {
                    // No shader: the old plain dark rectangle that Update shrinks via anchorMin.
                    _endTurnElapsed.anchorMin = Vector2.right;
                    elapsedImage.color = new Color(0f, 0f, 0f, 0.65f);
                }
            }
            if (hintText != null)
            {
                hintText.transform.SetParent(endTurnArea, false);
                UiKit.At(hintText.rectTransform, 0f, bottomHeight + 12f - EndTurnY, width - 115f, 112f);
                hintText.raycastTarget = false;
            }

            RectTransform context = UiKit.CreateRect("ContextActions", transform.parent);
            context.anchorMin = context.anchorMax = context.pivot = new Vector2(1f, 0f);
            context.anchoredPosition = new Vector2(-42f, 158f);
            context.sizeDelta = new Vector2(width, upper);
            Place(strikeButton, context, 0f, 0f, width, bottomHeight, textSize);
            RectTransform queueButton = QueueButton;
            if (queueButton != null)
            {
                // Resizing the queue button should grow down, away from the selection controls.
                queueButton.pivot = Vector2.up;
                queueButton.anchoredPosition = Vector2.up * bottomHeight;
            }
            if (strikeLabel != null)
            {
                UiKit.At(strikeLabel.rectTransform, 14f, 8f, width - 28f, 34f);
                strikeLabel.textWrappingMode = TextWrappingModes.NoWrap;
                strikeLabel.overflowMode = TextOverflowModes.Ellipsis;
            }
            Place(noAttackButton, context, 0f, middle, half, height, textSize);
            Place(cancelButton, context, half + gap, middle, half, height, textSize);
        }

        private static void Place(Button button, Transform parent, float x, float y, float width, float height, float fontSize)
        {
            if (button == null)
                return;
            var rect = (RectTransform)button.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            TMP_Text label = TextOutline.FindLabel(button);
            if (label != null)
            {
                label.enableAutoSizing = true;
                label.fontSizeMin = 16f;
                label.fontSizeMax = fontSize;
            }
        }

        private void ExecuteStack()
        {
            Match match = matchController.CurrentMatch;
            if (match == null || !matchController.IsLocalTurn)
                return;
            // Cards staged as pre-moves are played first; Strike is pressed again once they are all in.
            if (matchController.HasPreMoves)
            {
                matchController.CommitPreMoves();
                return;
            }
            if (match.AttackCards.Count == 0)
                return;
            if (match.Engagement == EngagementState.Engaged)
                matchController.Strike();
            else
                matchController.PlayQueued();
        }

        private void OnEnable()
        {
            if (matchController != null)
                matchController.StateChanged += Refresh;
        }

        private void OnDisable()
        {
            if (matchController != null)
                matchController.StateChanged -= Refresh;
        }

        private void Start()
        {
            if (matchController == null)
                Debug.LogError("ActionBar: assign the Match Controller in the Inspector.", this);
            Refresh();
        }

        private void Update()
        {
            if (_endTurnElapsed == null)
                return;

            Match match = matchController.CurrentMatch;
            bool timed = match != null && !match.IsAwaitingPhaseStart && match.CurrentApostle != null
                && matchController.IsTurnTimerRunning;
            float left = timed ? matchController.TurnSecondsLeft : 0f;
            bool warning = timed && left <= EndTurnWarningSeconds;
            float remaining = timed ? Mathf.Clamp01(left / Mathf.Max(1f, matchController.TurnSecondsLimit)) : 1f;
            if (_inkMaterial != null)
            {
                _inkMaterial.SetFloat(ProgressId, remaining);
                // Only re-read the size when it changes; the button can be rescaled for phones.
                Rect rect = _endTurnElapsed.rect;
                if (rect.height > 0.01f
                    && (!Mathf.Approximately(rect.width, _inkWidth) || !Mathf.Approximately(rect.height, _inkHeight)))
                {
                    _inkWidth = rect.width;
                    _inkHeight = rect.height;
                    _inkMaterial.SetFloat(AspectId, rect.width / rect.height);
                }
                // Churn faster in the last seconds; a still, ragged edge when animation is off.
                float speed = !GraphicsQuality.AnimateUi ? 0f : warning ? InkSpeed * 3f : InkSpeed;
                if (!Mathf.Approximately(speed, _inkSpeed))
                {
                    _inkSpeed = speed;
                    _inkMaterial.SetFloat(SpeedId, speed);
                }
                // The ember rim: steady gold normally, a fast white-hot pulse in the warning seconds (the button
                // is red then, so gold-white keeps the contrast). Held steady when UI animation is off.
                float pulse = warning && GraphicsQuality.AnimateUi
                    ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f * 2.5f) : 0f;
                Color rim = warning ? Color.Lerp(UiKit.GoldBright, Color.white, 0.4f + 0.6f * pulse) : UiKit.Gold;
                _inkMaterial.SetColor(RimColorId, rim);
                _inkMaterial.SetFloat(RimStrengthId, warning ? 1f : 0.9f);
            }
            else
                _endTurnElapsed.anchorMin = new Vector2(remaining, 0f);
            if (_endTurnBackground != null)
            {
                // The match HUD applies its button theme in Start.
                _endTurnNormalColor ??= _endTurnBackground.color;
                _endTurnBackground.color = warning ? EndTurnWarningColor : _endTurnNormalColor.Value;
            }

            bool opponentTurn = timed && match.CurrentApostle.Id != matchController.ViewerId;
            string label = opponentTurn ? "Opponent's turn" : "End Turn";
            // A whole-seconds countdown on the label in the warning period, so the time left is a number too.
            // Rebuilt only when the second or the base text changes, so it makes no garbage per frame.
            int seconds = warning ? Mathf.Max(1, Mathf.CeilToInt(left)) : 0;
            if (_endTurnLabel != null && (seconds != _shownSeconds || label != _shownBase))
            {
                _shownSeconds = seconds;
                _shownBase = label;
                _endTurnLabel.text = seconds > 0 ? label + " (" + seconds + ")" : label;
            }
        }

        // Shows only the buttons that make sense right now, and only on the local player's turn.
        private void Refresh()
        {
            Match match = matchController != null ? matchController.CurrentMatch : null;
            bool running = match != null && !match.IsOver;
            // Buttons only work for this screen's player, on their own turn.
            bool canAct = running && !match.IsAwaitingPhaseStart && matchController.IsLocalTurn;

            bool canExecute = canAct && (match.AttackCards.Count > 0 || matchController.HasPreMoves);
            SetVisible(strikeButton, canExecute);
            // No title on the strike button: it shows only the ATK / DEF / CAP totals (PlayQueue), with the
            // element chips above it. "Play queued cards" / "Strike <name>" was removed to match the earlier look.
            if (strikeLabel != null && strikeLabel.text.Length > 0)
                strikeLabel.text = string.Empty;

            SetVisible(endTurnButton, running);
            if (endTurnButton != null)
                endTurnButton.interactable = canAct;
            SetVisible(noAttackButton, canAct && matchController.HasSelectedCard);
            SetVisible(cancelButton, canAct && (matchController.HasSelectedCard || matchController.IsChoosingComboTarget));

            if (hintText != null)
            {
                hintText.text = matchController != null ? matchController.Hint : string.Empty;
                bool contextual = match == null || running && (matchController.IsTutorial
                    || matchController.HasSelectedCard || matchController.IsChoosingComboTarget);
                bool loadingOnline = matchController != null && matchController.IsWaitingForOnlineStart;
                hintText.gameObject.SetActive(contextual && !loadingOnline && hintText.text.Length > 0);
            }
        }

        // Toggles a button only when its state changes, to avoid rebuilding the layout.
        private static void SetVisible(Button button, bool visible)
        {
            if (button != null && button.gameObject.activeSelf != visible)
                button.gameObject.SetActive(visible);
        }
    }
}
