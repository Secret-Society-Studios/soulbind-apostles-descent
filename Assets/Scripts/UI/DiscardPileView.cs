using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// The discard pile, lying on the mat in its right corner. Every played card lands on top of the
    /// stack, a little turned and shifted like a real pile, so the last few cards peek out underneath.
    /// It sits on a World Space canvas, so it tilts with the table under the perspective camera.
    /// It glows while a card is dragged, so the player knows where to drop it.
    /// Display only: HandView asks it whether a drop landed on it, and MatchController plays the card.
    /// </summary>
    public sealed class DiscardPileView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const float RevealSeconds = 0.22f;
        private const float TapPreviewSeconds = 4f;

        // Drop-cue tints: FX colours, kept as named fields on purpose.
        private static readonly Color AttackDropColor = new Color32(255, 51, 82, 255);
        private static readonly Color DefenseDropColor = new Color32(61, 199, 255, 255);
        private static readonly Color StatusDropColor = new Color32(198, 123, 255, 255);

        [SerializeField] private MatchController matchController;
        [Tooltip("On: the pile sits on the screen beside your hand. Off: it lies on the table by the board.")]
        [SerializeField] private bool onScreen = true;
        [SerializeField] private CardView cardPrefab;
        [Tooltip("The cards are created under this, oldest first, so the newest is drawn on top.")]
        [SerializeField] private RectTransform stack;
        [Tooltip("The card-sized slot. Drops are checked against it.")]
        [SerializeField] private RectTransform slot;
        [SerializeField] private TMP_Text countText;
        [Tooltip("Shown while the pile is empty.")]
        [SerializeField] private TMP_Text emptyText;
        [Tooltip("Shown while a card is being dragged.")]
        [SerializeField] private Image glow;

        [Header("Stack")]
        [Tooltip("Only the top cards are drawn; the ones under them can't be seen anyway.")]
        [SerializeField, Range(1, 20)] private int maxShown = 8;
        [SerializeField] private float maxTurn = 10f;
        [SerializeField] private float maxShift = 10f;
        [Tooltip("How big a newly played card starts before it settles onto the pile.")]
        [SerializeField] private float landingScale = 1.35f;
        [SerializeField] private float settleSpeed = 12f;

        [Header("On screen")]
        [Tooltip("How much of the resting pile peeks out past the right screen edge, as a share of its tilted " +
                 "width. The rest hides behind the edge; hovering or tapping slides it fully into view.")]
        [SerializeField, Range(0.1f, 1f)] private float peekVisible = 0.15f;
        [Tooltip("When revealed, how far the card's centre sits in from the right screen edge, in card units " +
                 "(the slot is 180 wide). 90 puts the top card's edge on the screen edge; the tilted cards " +
                 "under it reach a little further.")]
        [SerializeField, Range(90f, 200f)] private float revealInset = 100f;

        private readonly List<CardView> _views = new List<CardView>(20);
        private readonly Vector3[] _corners = new Vector3[4];
        private int _held;
        private CanvasGroup _visuals;
        private RectTransform _clickArea;
        private RectTransform _emptySlot;
        private Image _emptyBorder;
        private DropTargetCue _dropCue;
        private Quaternion _restingRotation;
        private bool _cameraPinned;
        private float _revealProgress;
        private float _tapPreviewUntil;
        private DiscardViewer _viewer;
        private bool _hovered;
        private bool _matchInProgress;
        private Camera _camera;
        private int _lastCount;
        private bool _dragging;

        private void Awake()
        {
            // Hide the graphics independently of the slot used for clicks, drops and card flights.
            _visuals = GetComponent<CanvasGroup>();
            if (_visuals == null)
                _visuals = gameObject.AddComponent<CanvasGroup>();
            _visuals.alpha = 0f;
            _visuals.blocksRaycasts = false;
            if (slot != null)
            {
                BuildEmptySlot();
                // Same drop cue as the play queue. Added after the empty slot so its halo sits behind it.
                _dropCue = DropTargetCue.Attach(slot, 12f, 4f);
                // The card stack is a sibling drawn after the slot, so lift the border above it or the
                // cards would cover it.
                if (stack != null)
                    _dropCue.DrawBorderAbove(stack);
            }
            if (countText != null)
            {
                countText.enableAutoSizing = false;
                countText.fontSize = UiKit.HudReadable(36f);
                RectTransform rect = countText.rectTransform;
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, 46f);
            }
            // The serialized glow is kept only so the scene reference doesn't break. DropTargetCue replaced
            // it, so it stays off.
            if (glow != null)
                glow.enabled = false;
        }

        private void BuildEmptySlot()
        {
            Graphic oldFill = slot.GetComponent<Graphic>();
            if (oldFill != null)
                oldFill.enabled = false;

            _emptySlot = UiKit.Stretch(UiKit.Box(slot, "Empty Discard Slot",
                UiKit.ChipBgSolid, Color.clear, 12f));
            _emptySlot.SetAsFirstSibling();
            _emptySlot.GetComponent<Image>().raycastTarget = false;
            _emptyBorder = UiKit.AddBorder(_emptySlot, UiKit.GoldLine, 12f, 3f);

            for (int i = 0; i < 2; i++)
            {
                RectTransform card = UiKit.Box(_emptySlot, "Card Silhouette", UiKit.Inset, UiKit.GoldLine, 6f, 2f);
                card.sizeDelta = new Vector2(35f, 49f);
                card.anchoredPosition = new Vector2(i == 0 ? -9f : 7f, i == 0 ? 32f : 22f);
                card.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 13f : -9f);
                card.GetComponent<Image>().raycastTarget = false;
            }

            if (emptyText == null)
                emptyText = UiKit.Label(_emptySlot, "Label", "Discard", UiKit.HudReadable(22f), UiKit.InterSemiBold, UiKit.Gold);
            RectTransform label = emptyText.rectTransform;
            label.SetParent(_emptySlot, false);
            label.anchorMin = label.anchorMax = label.pivot = new Vector2(0.5f, 0.5f);
            label.sizeDelta = new Vector2(176f, 38f);
            label.anchoredPosition = new Vector2(0f, -32f);
            // "Drop to play" is longer than "Discard": it shrinks to fit the slot rather than overflow it, and
            // stays at or above 20 px.
            emptyText.textWrappingMode = TextWrappingModes.NoWrap;
            emptyText.enableAutoSizing = true;
            emptyText.fontSizeMin = 20f;
            emptyText.fontSizeMax = UiKit.HudReadable(22f);
            emptyText.color = UiKit.Gold;
            emptyText.alignment = TextAlignmentOptions.Center;
            emptyText.raycastTarget = false;
            emptyText.text = "Discard";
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
            _hovered = false;
            _tapPreviewUntil = 0f;
            SetDragging(null);
        }

        private void Start()
        {
            if (matchController == null || cardPrefab == null || stack == null || slot == null)
            {
                Debug.LogError("DiscardPileView: assign Match Controller, Card Prefab, Stack and Slot in the Inspector.", this);
                return;
            }

            _camera = Camera.main;
            Canvas canvas = GetComponent<Canvas>();
            if (canvas != null && canvas.worldCamera == null)
                canvas.worldCamera = _camera;

            PlaceOnTable();
            for (int i = 0; i < maxShown; i++)
                _views.Add(CreateView());
            if (_cameraPinned && canvas != null)
                CreatePeekArea(canvas);
            Refresh();
        }

        private void CreatePeekArea(Canvas canvas)
        {
            if (canvas.GetComponent<GraphicRaycaster>() == null)
                canvas.gameObject.AddComponent<GraphicRaycaster>();
            _clickArea = UiKit.Stretch(UiKit.CreateRect("PeekDiscardPile", slot));
            // Keep the slot clickable when the visual group is transparent.
            _clickArea.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            _clickArea.gameObject.AddComponent<Image>().color = Color.clear;
            Button button = _clickArea.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(ClickPile);
        }

        // Clicking or tapping the pile opens the full list of discarded cards (DiscardViewer). Hover still
        // slides the pile out on desktop. Without a viewer, a tap slides it out for a few seconds instead.
        private void ClickPile()
        {
            if (_dragging || !_matchInProgress || matchController.IsMenuOpen)
                return;
            if (_viewer == null)
                CreateViewer();
            if (_viewer != null)
                _viewer.Open();
            else
                _tapPreviewUntil = Time.unscaledTime + TapPreviewSeconds;
        }

        // The full list of discarded cards, on the HUD's screen canvas. Made on first use, since the HUD
        // may not exist yet when the pile starts.
        private void CreateViewer()
        {
            MatchHud hud = FindAnyObjectByType<MatchHud>();
            Canvas hudCanvas = hud != null ? hud.GetComponentInParent<Canvas>() : null;
            Canvas screenCanvas = hudCanvas != null ? hudCanvas.rootCanvas : null;
            if (screenCanvas == null)
            {
                Debug.LogWarning("DiscardPileView: no screen canvas found, so the discard pile can't be opened.", this);
                return;
            }
            _viewer = DiscardViewer.Create(screenCanvas, matchController, cardPrefab, () => _held);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            // The Input System sends a pointer enter as a finger presses. A tap is handled on release.
            if (eventData is not ExtendedPointerEventData pointer || pointer.pointerType != UIPointerType.Touch)
                _hovered = true;
        }

        public void OnPointerExit(PointerEventData eventData) => _hovered = false;

        /// <summary>True if this screen point is over the pile (used when a dragged card is dropped).</summary>
        public bool ContainsScreenPoint(Vector2 screenPoint)
        {
            // A ray from the camera onto the pile's tilted rectangle.
            return slot != null && _camera != null
                && RectTransformUtility.RectangleContainsScreenPoint(slot, screenPoint, _camera);
        }

        /// <summary>
        /// Hides the top cards for now: they are still flying here. Call ReleaseOne as each one lands.
        /// </summary>
        public void HoldTop(int cards)
        {
            _held += Mathf.Max(0, cards);
            Refresh();
            if (_viewer != null)
                _viewer.Refresh();
        }

        /// <summary>A flying card has landed: show it on top of the pile.</summary>
        public void ReleaseOne()
        {
            if (_held > 0)
                _held--;
            Refresh();
            if (_viewer != null)
                _viewer.Refresh();
        }

        /// <summary>
        /// Where the pile's top card is on screen, and how tall a card looks there (in screen pixels),
        /// so a flying card can land exactly on it.
        /// </summary>
        public bool TryGetScreenSpot(out Vector2 center, out float cardPixelHeight)
        {
            return TableSpot.TryGet(slot, _camera, _corners, out center, out cardPixelHeight);
        }

        /// <summary>Shows a steady, card-specific glow while a playable card is dragged.</summary>
        public void SetDragging(ArcanaId? card, bool overPile = false)
        {
            bool dragging = card.HasValue;
            if (_dragging != dragging && emptyText != null)
                emptyText.text = dragging ? "Drop to play" : "Discard";
            _dragging = dragging;
            Color tint = dragging ? DropColor(card.Value) : UiKit.GoldLine;
            if (_emptyBorder != null)
                _emptyBorder.color = tint;
            if (_dropCue != null)
                _dropCue.SetState(dragging, overPile);
            UpdateEmptySlot();
        }

        private static Color DropColor(ArcanaId card)
        {
            if (CardAttack.Of(card) > 0)
                return AttackDropColor;
            return CardCatalog.Get(card).Defense > 0 ? DefenseDropColor : StatusDropColor;
        }

        // Lies flat on the mat, in its right corner beside the board.
        private void PlaceOnTable()
        {
            if (onScreen)
            {
                PlaceOnScreen();
                return;
            }
            BoardView board = matchController.BoardView;
            float cardHeight = board != null ? board.PileCardHeight : 2.4f;
            float slotHeight = slot.rect.height > 0f ? slot.rect.height : 252f;
            float scale = cardHeight / slotHeight;
            transform.localScale = new Vector3(scale, scale, scale);
            transform.rotation = Quaternion.identity; // facing -Z, like the board

            // A hair toward the camera so it never fights with the mat.
            Vector3 spot = board != null ? board.DiscardPileSpot : transform.position;
            transform.position = spot + new Vector3(0f, 0f, -0.01f);
        }

        // Glued to the camera beside your hand, above the pieces, so it is always in reach.
        private void PlaceOnScreen()
        {
            if (_camera != null)
            {
                // The scene's RectTransform is authored in camera-local units.
                _restingRotation = transform.localRotation;
                transform.SetParent(_camera.transform, false);
                _cameraPinned = true;
            }
            Canvas canvas = GetComponent<Canvas>();
            if (canvas != null)
                canvas.sortingOrder = 55;
        }

        // Creates one card view for the visible top of the pile.
        private CardView CreateView()
        {
            CardView view = Instantiate(cardPrefab, stack);
            RectTransform rect = view.Rect;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = slot.rect.size;
            view.SetSelected(false);
            view.SetDimmed(false);
            view.SetGloss(false); // the pile is matte: no moving shine on discarded cards
            view.gameObject.SetActive(false);
            return view;
        }

        private void Update()
        {
            if (_cameraPinned && _clickArea != null)
                UpdateReveal();

            float t = 1f - Mathf.Exp(-settleSpeed * Time.unscaledDeltaTime);
            for (int i = 0; i < _views.Count; i++)
            {
                Transform view = _views[i].transform;
                if (view.gameObject.activeSelf && view.localScale.x != 1f)
                    view.localScale = Mathf.Abs(view.localScale.x - 1f) < 0.002f
                        ? Vector3.one
                        : Vector3.Lerp(view.localScale, Vector3.one, t);
            }
        }

        private void UpdateReveal()
        {
            bool previewing = _matchInProgress && !matchController.IsMenuOpen
                && (_hovered || Time.unscaledTime < _tapPreviewUntil);
            // While a card is dragged the pile slides fully into view and then stays put, because the target
            // is constant. Freeze it while cards fly to their measured landing spot.
            if (_held == 0)
            {
                _revealProgress = Mathf.MoveTowards(_revealProgress, _dragging || previewing ? 1f : 0f,
                    Time.unscaledDeltaTime / MotionStyle.Seconds(RevealSeconds));
            }
            float revealed = MotionStyle.InOut(_revealProgress);
            PositionPreview(revealed);
            _visuals.alpha = _matchInProgress ? 1f : revealed;
            UpdateEmptySlot();
        }

        private void UpdateEmptySlot()
        {
            if (_emptySlot != null)
                _emptySlot.gameObject.SetActive(_lastCount == 0 && _visuals.alpha > 0f);
        }

        private void PositionPreview(float revealed)
        {
            Vector3 pose = transform.localPosition;
            Rect viewport = _camera.pixelRect;
            float safeRight = Mathf.Min(viewport.xMax, Screen.safeArea.xMax);
            Vector3 screenEdge = new Vector3(safeRight, viewport.center.y, pose.z);
            float edgeX = _camera.transform.InverseTransformPoint(_camera.ScreenToWorldPoint(screenEdge)).x;
            float scale = transform.localScale.x;
            Vector2 slotHalfSize = slot.rect.size * 0.5f;
            float restingHalfWidth = RotatedHalfSize(slotHalfSize, _restingRotation).x * scale;
            // Revealed: straight, with the card's centre revealInset in from the edge. This used to be worked
            // out to fit the fanned cards fully (134 units); 100 sits the pile closer to the edge.
            float revealX = edgeX - revealInset * scale;
            // Resting: only peekVisible of the tilted card shows; the rest tucks behind the edge. The slide
            // between the two is whatever it takes, so the pile always ends fully in view.
            float restX = edgeX + restingHalfWidth - 2f * restingHalfWidth * peekVisible;
            restX = Mathf.Max(restX, revealX);
            pose.x = Mathf.Lerp(restX, revealX, revealed);
            Quaternion rotation = Quaternion.Slerp(_restingRotation, Quaternion.identity, revealed);
            transform.SetLocalPositionAndRotation(pose, rotation);

            // Keep the tilted resting slot clickable as the pile slides and straightens.
            Quaternion toLocal = Quaternion.Inverse(rotation);
            Vector2 restingOffset = toLocal * Vector3.right * ((restX - pose.x) / scale);
            Vector2 extra = RotatedHalfSize(slotHalfSize, toLocal * _restingRotation) - slotHalfSize;
            _clickArea.offsetMin = Vector2.Min(Vector2.zero, restingOffset - extra);
            _clickArea.offsetMax = Vector2.Max(Vector2.zero, restingOffset + extra);
        }

        private static Vector2 RotatedHalfSize(Vector2 halfSize, Quaternion rotation)
        {
            Vector3 horizontal = rotation * (Vector3.right * halfSize.x);
            Vector3 vertical = rotation * (Vector3.up * halfSize.y);
            return new Vector2(Mathf.Abs(horizontal.x) + Mathf.Abs(vertical.x),
                Mathf.Abs(horizontal.y) + Mathf.Abs(vertical.y));
        }

        // Shows the top cards of the discard pile.
        private void Refresh()
        {
            if (_views.Count == 0)
                return;

            Match match = matchController.CurrentMatch;
            _matchInProgress = match != null && !match.IsOver && match.CurrentApostle != null;
            if (!_cameraPinned || _clickArea == null)
                _visuals.alpha = _matchInProgress ? 1f : 0f;
            IReadOnlyList<ArcanaId> pile = match != null ? match.Deck.DiscardPile : null;
            int total = pile != null ? pile.Count : 0;
            if (_held > total)
                _held = total; // the pile was shuffled back into the draw pile meanwhile
            int count = total - _held; // cards still in the air are not shown yet
            int shown = Mathf.Min(count, _views.Count);
            int first = count - shown; // pile index of the lowest card drawn

            for (int i = 0; i < _views.Count; i++)
            {
                CardView view = _views[i];
                bool active = i < shown;
                view.gameObject.SetActive(active);
                if (!active)
                    continue;

                int pileIndex = first + i;
                view.Show(CardCatalog.Get(pile[pileIndex]));

                // Each card keeps the same turn and shift for as long as it is in the pile.
                RectTransform rect = view.Rect;
                rect.anchoredPosition = new Vector2(Jitter(pileIndex, 8) * maxShift, Jitter(pileIndex, 16) * maxShift);
                rect.localRotation = Quaternion.Euler(0f, 0f, Jitter(pileIndex, 24) * maxTurn);
            }

            // A card was just played: drop it onto the pile.
            if (count > _lastCount && shown > 0)
                _views[shown - 1].transform.localScale = Vector3.one * landingScale;
            _lastCount = count;

            UpdateEmptySlot();
            if (countText != null)
                countText.text = onScreen || count == 0 ? string.Empty : count.ToString();
        }

        // A steady value from -1 to 1 for this pile position, so a card doesn't move when others land.
        private static float Jitter(int index, int shift)
        {
            uint hash = (uint)(index + 1) * 2654435761u;
            return ((hash >> shift) & 0xFF) / 127.5f - 1f;
        }
    }
}
