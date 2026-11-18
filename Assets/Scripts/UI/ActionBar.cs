using SoulBind.Core;
using SoulBind.Managers;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// Fixed action slots beside the hand. The direction choices share the End Turn row.
    /// Display and input only: every button just calls MatchController.
    /// </summary>
    public sealed class ActionBar : MonoBehaviour
    {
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
            if (forwardButton != null)
                forwardButton.onClick.AddListener(() => matchController.BeginNextPhase(TurnDirection.Forward));
            if (backwardButton != null)
                backwardButton.onClick.AddListener(() => matchController.BeginNextPhase(TurnDirection.Backward));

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
            ((RectTransform)transform).sizeDelta = new Vector2(width, upper + height);
            Place(endTurnButton, 0f, 0f, width, bottomHeight, Mathf.Max(textSize, endTurnFontSize * scale));
            Place(forwardButton, 0f, 0f, half, bottomHeight, textSize);
            Place(backwardButton, half + gap, 0f, half, bottomHeight, textSize);
            Place(strikeButton, 0f, middle, width, height, textSize);
            Place(noAttackButton, 0f, upper, half, height, textSize);
            Place(cancelButton, half + gap, upper, half, height, textSize);
        }

        private static void Place(Button button, float x, float y, float width, float height, float fontSize)
        {
            if (button == null)
                return;
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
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
            if (match == null || !matchController.IsLocalTurn || match.AttackCards.Count == 0)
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

        // Shows only the buttons that make sense right now, and only on the local player's turn.
        private void Refresh()
        {
            Match match = matchController != null ? matchController.CurrentMatch : null;
            bool running = match != null && !match.IsOver;
            // Buttons only work for this screen's player, on their own turn.
            bool canAct = running && !match.IsAwaitingPhaseStart && matchController.IsLocalTurn;
            bool engaged = canAct && match.Engagement == EngagementState.Engaged;
            bool choosingDirection = running && matchController.IsLocalPhaseChooser;

            bool canExecute = canAct && match.AttackCards.Count > 0;
            SetVisible(strikeButton, canExecute);
            if (canExecute && strikeLabel != null)
                strikeLabel.text = engaged
                    ? $"Strike {PlayerNames.Get(match.EngagedTargetId)} · {match.PendingAttack} ATK"
                    : "Play queued cards";

            SetVisible(endTurnButton, canAct);
            SetVisible(noAttackButton, canAct && matchController.HasSelectedCard);
            SetVisible(cancelButton, canAct && (matchController.HasSelectedCard || matchController.IsChoosingComboTarget));
            SetVisible(forwardButton, choosingDirection);
            SetVisible(backwardButton, choosingDirection);

            if (hintText != null)
                hintText.text = matchController != null ? matchController.Hint : string.Empty;
        }

        // Toggles a button only when its state changes, to avoid rebuilding the layout.
        private static void SetVisible(Button button, bool visible)
        {
            if (button != null && button.gameObject.activeSelf != visible)
                button.gameObject.SetActive(visible);
        }
    }
}
