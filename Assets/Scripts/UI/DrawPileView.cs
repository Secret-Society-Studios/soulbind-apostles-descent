using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// The shared draw pile, lying face-down on the mat in its left corner. The stack gets
    /// thinner as cards are drawn, and the count under it says exactly how many are left.
    /// When it runs out, the rules shuffle the discard pile back in and the stack grows again.
    /// Display only: drawing is done by the rules at the end of each turn.
    /// </summary>
    public sealed class DrawPileView : MonoBehaviour
    {
        [SerializeField] private MatchController matchController;
        [Tooltip("On: the pile sits on the screen beside your hand. Off: it lies on the table by the board.")]
        [SerializeField] private bool onScreen = true;
        [Tooltip("Shows the deck and card count. When hidden, draws fly in from the left edge.")]
        [SerializeField] private bool showPile = true;
        [Tooltip("Where it sits on the screen: pixels from the middle of a 1080-pixel-high screen.")]
        [SerializeField] private Vector2 screenOffset = new Vector2(-720f, -410f);
        [Tooltip("The pile card's height on the screen, in pixels of a 1080-pixel-high screen.")]
        [SerializeField] private float screenCardHeight = 190f;
        [Tooltip("One face-down card, kept inactive. The stack is built from copies of it.")]
        [SerializeField] private RectTransform cardBackTemplate;
        [Tooltip("The copies are created under this, bottom card first.")]
        [SerializeField] private RectTransform stack;
        [Tooltip("The card-sized slot printed on the table.")]
        [SerializeField] private RectTransform slot;
        [SerializeField] private TMP_Text countText;
        [Tooltip("Shown while the draw pile is empty.")]
        [SerializeField] private TMP_Text emptyText;

        [Header("Art (optional: empty keeps the placeholder back)")]
        [SerializeField] private Sprite cardBackSprite;

        [Header("Stack")]
        [Tooltip("One card edge is drawn for every this many cards, so a full deck looks thick.")]
        [SerializeField, Range(1, 20)] private int cardsPerLayer = 6;
        [SerializeField, Range(1, 20)] private int maxLayers = 11;
        [Tooltip("How far each card edge shows below the one above it, in canvas pixels.")]
        [SerializeField] private float layerStep = 3f;
        [SerializeField] private float drawLift = 1.12f;
        [SerializeField] private float settleSpeed = 12f;

        private readonly List<RectTransform> _layers = new List<RectTransform>(20);
        private readonly Vector3[] _corners = new Vector3[4];
        private Camera _camera;
        private int _lastCount = -1;
        private RectTransform _emptySlot;

        // The card back art goes on the template first thing, so every copy made later (the stack,
        // flying cards, the opponents' hands) shows it.
        private void Awake()
        {
            if (cardBackTemplate != null)
                ApplyBackArt();
        }

        private void Start()
        {
            if (matchController == null || cardBackTemplate == null || stack == null || slot == null)
            {
                Debug.LogError("DrawPileView: assign Match Controller, Card Back Template, Stack and Slot in the Inspector.", this);
                return;
            }

            Canvas canvas = GetComponent<Canvas>();
            if (!onScreen || !ScreenPlane.IsOnOverlay(canvas))
            {
                if (ScreenPlane.IsOnOverlay(canvas))
                    transform.SetParent(null, false);
                _camera = Camera.main;
                if (canvas != null && canvas.worldCamera == null)
                    canvas.worldCamera = _camera;
                PlaceOnTable();
            }
            else
                canvas.sortingOrder = 0;

            cardBackTemplate.gameObject.SetActive(false);
            if (!showPile)
            {
                var visuals = gameObject.AddComponent<CanvasGroup>();
                visuals.alpha = 0f;
                visuals.blocksRaycasts = false;
                return;
            }
            BuildEmptySlot();
            for (int i = 0; i < maxLayers; i++)
                _layers.Add(CreateLayer(i));
            Refresh();
        }

        /// <summary>The face-down card, with the team's art if assigned. Flying drawn cards copy it.</summary>
        public RectTransform CardBackTemplate => cardBackTemplate;

        /// <summary>Where the top card is on screen, and how tall a card looks there (in screen pixels).</summary>
        public bool TryGetScreenSpot(out Vector2 center, out float cardPixelHeight)
        {
            bool found = TableSpot.TryGet(slot, _camera, _corners, out center, out cardPixelHeight);
            if (found && !showPile)
                center.x = -cardPixelHeight * 0.7f;
            return found;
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

        // The team's card back, when assigned, replaces the placeholder drawing.
        private void ApplyBackArt()
        {
            if (cardBackSprite == null)
            {
                RestylePlaceholderBack();
                return;
            }

            Image back = cardBackTemplate.GetComponent<Image>();
            if (back != null)
            {
                back.sprite = cardBackSprite;
                back.color = Color.white;
                back.preserveAspect = true;
            }
            for (int i = 0; i < cardBackTemplate.childCount; i++)
                cardBackTemplate.GetChild(i).gameObject.SetActive(false);

            // The back is a CardBody like the fronts; the image stays, clear, in case it catches taps.
            if (back != null)
                back.color = Color.clear;
            CardBody.Create(cardBackTemplate, cardBackTemplate.childCount).Show(cardBackSprite);
        }

        // The scene's placeholder back is a flat yellow box. Recolouring it with the skin colours makes the
        // stack read as a pile of dark cards with a gold edge (the layers peek out below the top one).
        private void RestylePlaceholderBack()
        {
            Image frame = cardBackTemplate.GetComponent<Image>();
            if (frame != null)
                frame.color = UiKit.GoldLine;
            Transform inner = cardBackTemplate.Find("Inner");
            if (inner != null && inner.TryGetComponent(out Image innerImage))
                innerImage.color = UiKit.Inset;
            Transform emblem = cardBackTemplate.Find("Inner/Emblem");
            if (emblem != null && emblem.TryGetComponent(out Image emblemImage))
                emblemImage.color = new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.45f);
            Transform title = cardBackTemplate.Find("Inner/Title");
            if (title != null && title.TryGetComponent(out TMP_Text titleText))
            {
                titleText.color = UiKit.Gold;
                titleText.fontSize = UiKit.HudReadable(26f);
            }
        }

        // The empty draw pile reads like the discard pile's slot: a dark card-shaped well with a gold edge,
        // a ghost card back and a label. The scene's own slot is a flat grey box with a long sentence.
        private void BuildEmptySlot()
        {
            Graphic oldFill = slot.GetComponent<Graphic>();
            if (oldFill != null)
                oldFill.enabled = false;
            Outline oldOutline = slot.GetComponent<Outline>();
            if (oldOutline != null)
                oldOutline.enabled = false;

            _emptySlot = UiKit.Stretch(UiKit.Box(slot, "Empty Draw Slot", UiKit.ChipBgSolid, Color.clear, 12f));
            _emptySlot.SetAsFirstSibling();
            _emptySlot.GetComponent<Image>().raycastTarget = false;
            UiKit.AddBorder(_emptySlot, UiKit.GoldLine, 12f, 3f);

            // A face-down card outline with a diamond, standing for the card back.
            RectTransform card = UiKit.Box(_emptySlot, "Card Back Outline", UiKit.Inset, UiKit.GoldLine, 6f, 2f);
            card.sizeDelta = new Vector2(70f, 98f);
            card.anchoredPosition = new Vector2(0f, 26f);
            card.GetComponent<Image>().raycastTarget = false;
            RectTransform diamond = UiKit.Box(card, "Diamond", Color.clear, UiKit.GoldLine, 2f, 2f);
            diamond.sizeDelta = new Vector2(26f, 26f);
            diamond.localRotation = Quaternion.Euler(0f, 0f, 45f);
            diamond.GetComponent<Image>().raycastTarget = false;

            if (emptyText == null)
                emptyText = UiKit.Label(_emptySlot, "Label", "Draw pile", UiKit.HudReadable(22f), UiKit.InterSemiBold, UiKit.Gold);
            RectTransform label = emptyText.rectTransform;
            label.SetParent(_emptySlot, false);
            label.anchorMin = label.anchorMax = label.pivot = new Vector2(0.5f, 0.5f);
            label.sizeDelta = new Vector2(176f, 60f);
            label.anchoredPosition = new Vector2(0f, -52f);
            emptyText.textWrappingMode = TextWrappingModes.Normal;
            emptyText.enableAutoSizing = true;
            emptyText.fontSizeMin = 18f;
            emptyText.fontSizeMax = UiKit.HudReadable(22f);
            emptyText.color = UiKit.Gold;
            emptyText.alignment = TextAlignmentOptions.Center;
            emptyText.raycastTarget = false;
            // Short on purpose: the shuffle explanation is in How to Play.
            emptyText.text = "Draw pile\nEmpty";
        }

        // Lies flat on the mat, in its left corner beside the board.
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
            Vector3 spot = board != null ? board.DrawPileSpot : transform.position;
            transform.position = spot + new Vector3(0f, 0f, -0.01f);
        }

        // Glued to the camera beside your hand, above the pieces, so it is always in reach.
        private void PlaceOnScreen()
        {
            float slotHeight = slot.rect.height > 0f ? slot.rect.height : 252f;
            ScreenPlane.Pin((RectTransform)transform, _camera, screenOffset, screenCardHeight / slotHeight);
            Canvas canvas = GetComponent<Canvas>();
            if (canvas != null)
                canvas.sortingOrder = 55;
        }

        // Creates one card back layer of the pile.
        private RectTransform CreateLayer(int index)
        {
            RectTransform layer = Instantiate(cardBackTemplate, stack);
            layer.name = "Card " + index;
            layer.anchorMin = new Vector2(0.5f, 0.5f);
            layer.anchorMax = new Vector2(0.5f, 0.5f);
            layer.pivot = new Vector2(0.5f, 0.5f);
            layer.sizeDelta = slot.rect.size;
            layer.gameObject.SetActive(false);
            return layer;
        }

        private void Update()
        {
            float t = 1f - Mathf.Exp(-settleSpeed * Time.unscaledDeltaTime);
            for (int i = 0; i < _layers.Count; i++)
            {
                RectTransform layer = _layers[i];
                if (layer.gameObject.activeSelf && layer.localScale.x != 1f)
                    layer.localScale = Mathf.Abs(layer.localScale.x - 1f) < 0.002f
                        ? Vector3.one
                        : Vector3.Lerp(layer.localScale, Vector3.one, t);
            }
        }

        // Shows a pile height that matches the cards left to draw.
        private void Refresh()
        {
            if (_layers.Count == 0)
                return;

            Match match = matchController.CurrentMatch;
            int count = match != null ? match.Deck.DrawCount : 0;

            // Rounded up, so even one card left still shows one card.
            int shown = Mathf.Min((count + cardsPerLayer - 1) / cardsPerLayer, _layers.Count);
            for (int i = 0; i < _layers.Count; i++)
            {
                RectTransform layer = _layers[i];
                bool active = i < shown;
                layer.gameObject.SetActive(active);
                if (active)
                {
                    // Lower cards peek out below the top one, which sits on the slot.
                    layer.anchoredPosition = new Vector2(0f, -(shown - 1 - i) * layerStep);
                }
            }

            // A card was drawn: lift the top card for a moment.
            if (_lastCount >= 0 && count < _lastCount && shown > 0)
                _layers[shown - 1].localScale = Vector3.one * drawLift;
            _lastCount = count;

            if (_emptySlot != null)
                _emptySlot.gameObject.SetActive(count == 0);
            else if (emptyText != null)
                emptyText.gameObject.SetActive(count == 0);
            if (countText != null)
                countText.text = count == 0 ? string.Empty : count.ToString();
        }
    }
}
