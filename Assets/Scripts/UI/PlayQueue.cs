using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.Managers;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace SoulBind.UI
{
    /// <summary>
    /// The play queue, on the left. Queued cards stack with their real artwork and stats.
    /// Cards whose element combo is active glow and carry a COMBO tag. The strike button
    /// shows the element counters and totals. ActionBar executes the stack.
    /// </summary>
    public sealed class PlayQueue : MonoBehaviour
    {
        // Sizes in canvas pixels (the canvas is 1920 x 1080). Phones draw it at PhoneScale.
        // Snug around the cards: a 200-wide card tilted 4 degrees is about 219 wide, the rows shift 8 either
        // way, plus the side padding. Was 350, which left wide empty margins.
        private const float Width = 264f;
        // Space above and below the cards, more than the side padding so the queue reads as a tall slot.
        private const float VerticalPad = 36f;
        private const float Left = 30f;
        private const float Pad = 14f;
        private const float CardWidth = 200f;
        private const float RowHeight = 280f;
        private const float StackStep = 52f;
        private const float MaxStackHeight = 480f;
        // Combo chips (element medallion + "1/2") above the strike button. Was 26 tall with 11 pt text.
        private const float ChipHeight = 44f;
        private const float ChipFontSize = 20f;
        private const float ChipAspect = 85f / 26f; // width / height of the original chip
        // A bigger strike button: taller totals row and larger numbers (was 36 tall, 22 pt).
        private const float TotalHeight = 56f;
        private const float TotalFontSize = 30f;
        private const float ButtonInset = 8f;
        private const float Scale = 0.95f;
        private const float PhoneScale = 0.88f;
        private const int MaxRows = 8;             // more cards than this are not listed
        private const float EmptyBackdropAlpha = 0.35f;
        private const float BackdropFadeSeconds = 0.2f;

        private static readonly string[] ElementNames = { "RADIANCE", "CELESTE", "CRIMSON", "NOCTURNE" };
        private static readonly Color RowColor = UiKit.Inset;
        private static readonly Color RowEdge = UiKit.Line;
        private static readonly Color SubText = UiKit.Soft;

        private sealed class Row
        {
            public RectTransform Rect;
            public Image Background;
            public Image Edge;
            public Image ElementIcon;
            public CardBody Card;
            public Vector2 RestPosition;
            public TMP_Text Number;
            public TMP_Text Name;
            public TMP_Text Stats;
            public GameObject ComboTag;
            public Image ComboTagImage;
            public Button Back;
            public GameObject PreMoveShade; // dims a staged pre-move and carries its tag
        }

        private sealed class Chip
        {
            public RectTransform Rect;
            public Image Background;
            public Image Ring;
            public TMP_Text Label;
            public string Prefix;
        }

        private readonly Row[] _rows = new Row[MaxRows];
        private readonly Chip[] _chips = new Chip[ElementCombo.ElementCount];
        private MatchController _controller;
        private RectTransform _root;
        private RectTransform _summary;
        private RectTransform _totalsBar;
        private readonly TMP_Text[] _totalOutline = new TMP_Text[8]; // dark copies behind the totals
        private static readonly Color TotalOutlineColor = new Color32(30, 8, 6, 255);
        // The panel's on-screen scale, so every label can be raised to the 26 px phone floor after scaling.
        private static float s_panelScale = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => s_panelScale = 1f;
        private TMP_Text _strikeLabel;
        private TMP_Text _total;
        private bool _hasChips;
        private RectTransform _backdrop;
        private DropTargetCue _dropCue;
        private CanvasGroup _backdropGroup;
        private bool _dragging;
        private Match _shownMatch;
        private int _shownOwner;
        private int _shownCount;
        private bool _shownEngaged;
        private BoardView.ColorVisionMode _shownPalette;
        // What the queue lines up with: its left edge with the player's HUD art, its middle with the
        // discard pile's height. Measured on screen each frame, since they live in different canvases.
        private RectTransform _alignLeft;
        private RectTransform _alignRing; // the radial HP ring inside the HUD art, once the panel is in its slot
        private DiscardPileView _alignPile;
        private readonly Vector3[] _alignCorners = new Vector3[4];

        // Creates the play queue panel on the HUD.
        public static PlayQueue Create(RectTransform hudRoot, MatchController controller, ActionBar actionBar)
        {
            var go = new GameObject("PlayQueue", typeof(RectTransform));
            go.layer = hudRoot.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(hudRoot, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.43f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(Left, 0f);
            float scale = Application.isMobilePlatform ? Scale * PhoneScale : Scale;
            rect.localScale = Vector3.one * scale;
            s_panelScale = scale;

            PlayQueue queue = go.AddComponent<PlayQueue>();
            queue._controller = controller;
            queue._root = rect;
            queue._strikeLabel = actionBar != null ? actionBar.QueueLabel : null;
            queue.Build(rect, actionBar != null ? actionBar.QueueButton : null);
            controller.StateChanged += queue.Refresh;
            queue.Refresh();
            return queue;
        }

        /// <summary>
        /// Lines the queue's left edge up with leftEdge (the player's HUD art) and its vertical middle with the
        /// discard pile. Either may be null; the queue then keeps its default spot on that axis.
        /// </summary>
        internal void AlignTo(RectTransform leftEdge, DiscardPileView pile)
        {
            _alignLeft = leftEdge;
            _alignPile = pile;
            Align();
        }

        private void Align()
        {
            if (_root == null || (_alignLeft == null && _alignPile == null))
                return;
            Vector3 position = _root.position; // the pivot: the queue's left edge, halfway down
            // Line up with the radial HP ring's left edge. The player's panel moves into the slot on the first
            // match update, so look for its HUD art until it's there; until then use the slot's edge.
            if (_alignRing == null && _alignLeft != null)
            {
                ApostleHudArt art = _alignLeft.GetComponentInChildren<ApostleHudArt>();
                _alignRing = art != null ? art.RingRect : null;
            }
            RectTransform left = _alignRing != null ? _alignRing : _alignLeft;
            if (left != null && left.gameObject.activeInHierarchy)
            {
                left.GetWorldCorners(_alignCorners); // same canvas plane as the queue
                position.x = _alignCorners[0].x;
            }
            if (_alignPile != null && _alignPile.isActiveAndEnabled
                && _alignPile.TryGetScreenSpot(out Vector2 pileCenter, out _))
            {
                Canvas canvas = _root.GetComponentInParent<Canvas>();
                Canvas root = canvas != null ? canvas.rootCanvas : null;
                Camera camera = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
                var parent = (RectTransform)_root.parent;
                if (RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, pileCenter, camera, out Vector3 world))
                    position.y = world.y;
            }
            if (_root.position != position)
                _root.position = position;
        }

        private void OnDestroy()
        {
            if (_controller != null)
                _controller.StateChanged -= Refresh;
        }

        // ---------- Building ----------

        // Builds the panel, the queued card rows, the element chips and the button.
        private void Build(RectTransform root, RectTransform strikeButton)
        {
            // Same look as the empty discard pile slot (DiscardPileView.BuildEmptySlot): dark fill, 12 px
            // corners, 3 px gold border. Slightly see-through so the board isn't fully blocked.
            _backdrop = UiKit.Stretch(UiKit.Box(root, "Queue Backdrop", UiKit.ChipBg,
                Color.clear, 12f));
            _backdrop.GetComponent<Image>().raycastTarget = false;
            UiKit.AddBorder(_backdrop, UiKit.GoldLine, 12f, 3f);
            _backdrop.SetAsFirstSibling();
            // An empty queue fades back so it doesn't compete with the board; it comes up with the first
            // queued card or when a card is dragged toward it.
            _backdropGroup = _backdrop.gameObject.AddComponent<CanvasGroup>();
            _backdropGroup.alpha = EmptyBackdropAlpha;

            for (int i = 0; i < _rows.Length; i++)
                _rows[i] = BuildRow(root, i);

            if (strikeButton != null)
                BuildSummary(root, strikeButton);

            // The "QUEUE CARD" arrow guide beside the queue was removed; the glowing border alone marks
            // the queue as the drop target while a card is dragged. It shares its look with the discard pile.
            _dropCue = DropTargetCue.Attach(root, 12f, 4f);
        }

        private void BuildSummary(RectTransform root, RectTransform strikeButton)
        {
            float width = strikeButton.rect.width - 2f * Pad;
            // Keep the queue's stat typography when mounting the summary inside a button.
            _summary = NewRect("QueueSummary", root);
            // No frame or dark box around the totals: the numbers sit straight on the button.
            _totalsBar = NewRect("StackTotals", _summary);
            Place(_totalsBar, 0f, 0f, width, TotalHeight);
            _total = NewText("Total", _totalsBar, "", TotalFontSize, FontStyles.Bold);
            // A dark outline on every glyph, labels and numbers, so they read on the orange button. Drawn as 8 dark
            // copies of the text shifted 2 px around it, behind it. Neither a uGUI Outline (TMP ignores mesh
            // effects) nor TMP's outlineWidth (the runtime pixel font's material has no outline) showed anything.
            for (int i = 0; i < _totalOutline.Length; i++)
            {
                TMP_Text copy = NewText("TotalOutline", _totalsBar, "", TotalFontSize, FontStyles.Bold);
                copy.alignment = TextAlignmentOptions.Center;
                copy.richText = false; // the copies are plain dark text; the real text carries the colours
                copy.color = TotalOutlineColor;
                Stretch(copy.rectTransform);
                float angle = i * Mathf.PI * 2f / _totalOutline.Length;
                copy.rectTransform.anchoredPosition = new Vector2(Mathf.Round(Mathf.Cos(angle) * 2f),
                    Mathf.Round(Mathf.Sin(angle) * 2f));
                copy.transform.SetAsFirstSibling();
                _totalOutline[i] = copy;
            }
            _total.color = SubText;
            _total.alignment = TextAlignmentOptions.Center;
            Stretch(_total.rectTransform);

            for (int e = 0; e < _chips.Length; e++)
                _chips[e] = BuildChip(_summary, e);

            _summary.SetParent(strikeButton, false);
            Place(_summary, Pad, ButtonInset, width, TotalHeight);
        }

        private void LayoutSummary()
        {
            if (_summary == null || !_summary.gameObject.activeInHierarchy)
                return;

            var button = (RectTransform)_summary.parent;
            float top = ButtonInset;
            if (_strikeLabel != null && _strikeLabel.isActiveAndEnabled && !string.IsNullOrWhiteSpace(_strikeLabel.text))
            {
                RectTransform label = _strikeLabel.rectTransform;
                top = Mathf.Max(top, label.rect.height - label.anchoredPosition.y + 4f);
            }
            // The chips sit above the button now (see ShowChips), so the totals always start at the top.
            float totalsTop = 0f;
            float summaryHeight = TotalHeight;
            float buttonHeight = top + summaryHeight + ButtonInset;
            if (button.rect.height == buttonHeight && _summary.anchoredPosition.y == -top
                && _totalsBar.anchoredPosition.y == -totalsTop)
                return;

            float width = button.rect.width - 2f * Pad;
            Place(_summary, Pad, top, width, summaryHeight);
            Place(_totalsBar, 0f, totalsTop, width, TotalHeight);
            button.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, buttonHeight);
        }

        internal bool ContainsDrop(Vector2 point)
        {
            if (!_root.gameObject.activeInHierarchy)
                return false;
            Canvas canvas = _root.GetComponentInParent<Canvas>().rootCanvas;
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.RectangleContainsScreenPoint(_root, point, camera);
        }

        internal void ShowDropGuide(bool dragging, bool overQueue = false)
        {
            _dragging = dragging;
            if (_dropCue != null)
                _dropCue.SetState(dragging, overQueue);
        }

        // Builds one queued card row.
        private Row BuildRow(RectTransform root, int index)
        {
            float inner = CardWidth;
            var row = new Row { Rect = NewRect("Row" + (index + 1), root) };
            row.Rect.sizeDelta = new Vector2(CardWidth, RowHeight);
            row.Background = AddImage(row.Rect.gameObject);
            UiKit.Round(row.Background, 16f);
            row.Edge = UiKit.AddBorder(row.Rect, RowEdge, 16f, 1.5f);
            var shadow = row.Rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f); // drop shadow, not chrome
            shadow.effectDistance = new Vector2(0f, -5f);

            // Tapping a row takes that card back into the hand.
            row.Background.raycastTarget = true;
            row.Back = row.Rect.gameObject.AddComponent<Button>();
            row.Back.targetGraphic = row.Background;
            row.Back.transition = Selectable.Transition.None;
            var drag = row.Rect.gameObject.AddComponent<QueueRowDrag>();
            drag.Queue = this;
            drag.Slot = index;
            int slot = index;
            row.Back.onClick.AddListener(() => _controller.ReturnQueuedCard(slot, row.Rect));

            // The step sits above the name, like a small card header.
            RectTransform badge = NewRect("Badge", row.Rect);
            Place(badge, 76f, 6f, inner - 90f, 34f);
            Image badgeImage = AddImage(badge.gameObject);
            badgeImage.color = Color.clear;
            row.Number = NewText("Number", badge, "", 14f, FontStyles.Bold);
            Stretch(row.Number.rectTransform);
            row.Number.alignment = TextAlignmentOptions.Left;
            row.Number.color = GothicTheme.GoldBright;

            RectTransform icon = NewRect("ElementIcon", row.Rect);
            Place(icon, 14f, 20f, 48f, 52f);
            row.ElementIcon = AddImage(icon.gameObject);
            row.ElementIcon.preserveAspect = true;

            float textX = 76f;
            row.Name = NewText("Name", row.Rect, "", 23f, FontStyles.Bold);
            Place(row.Name.rectTransform, textX, 38f, inner - textX - 12f, 44f);
            row.Name.color = GothicTheme.TextColor;
            row.Name.overflowMode = TextOverflowModes.Ellipsis;
            row.Name.textWrappingMode = TextWrappingModes.Normal;
            row.Stats = NewText("Stats", row.Rect, "", 12f, FontStyles.Normal);
            Place(row.Stats.rectTransform, 18f, 80f, inner - 36f, 36f);
            row.Stats.color = SubText;
            // Use the same full card renderer as the hand, over the missing-art fallback.
            row.Card = CardBody.Create(row.Rect, row.Rect.childCount);

            // COMBO tag on the right edge, only on cards whose combo is active.
            RectTransform tag = NewRect("ComboTag", row.Rect);
            tag.anchorMin = tag.anchorMax = new Vector2(1f, 1f);
            tag.pivot = new Vector2(1f, 1f);
            tag.anchoredPosition = new Vector2(-6f, -6f);
            tag.sizeDelta = new Vector2(112f, 34f);
            row.ComboTagImage = AddImage(tag.gameObject);
            TMP_Text tagText = NewText("Text", tag, "COMBO", 12f, FontStyles.Bold);
            Stretch(tagText.rectTransform);
            tagText.alignment = TextAlignmentOptions.Center;
            row.ComboTag = tag.gameObject;

            // A staged pre-move (not played yet): a dark veil over the card and a PRE-MOVE tag. A veil rather than
            // a CanvasGroup fade, because dragging a row already drives the row's CanvasGroup alpha.
            RectTransform shade = NewRect("PreMoveShade", row.Rect);
            Stretch(shade);
            Image shadeImage = AddImage(shade.gameObject);
            shadeImage.color = UiKit.PlateShade;
            UiKit.Round(shadeImage, 16f);
            RectTransform preTag = NewRect("PreMoveTag", shade);
            preTag.anchorMin = preTag.anchorMax = new Vector2(0.5f, 0.5f);
            preTag.sizeDelta = new Vector2(210f, 42f);
            AddImage(preTag.gameObject).color = UiKit.TagPlate;
            TMP_Text preText = NewText("Text", preTag, "PRE-MOVE", 16f, FontStyles.Bold);
            Stretch(preText.rectTransform);
            preText.alignment = TextAlignmentOptions.Center;
            preText.color = GothicTheme.GoldBright;
            row.PreMoveShade = shade.gameObject;
            return row;
        }

        public void DropRow(int from, PointerEventData data, RectTransform draggedRow)
        {
            // Staged pre-moves can be reordered or dragged back while an opponent plays.
            if (!_controller.IsLocalTurn && !_controller.HasPreMoves) return;
            for (int i = _rows.Length - 1; i >= 0; i--)
                if (_rows[i].Rect.gameObject.activeInHierarchy &&
                    RectTransformUtility.RectangleContainsScreenPoint(_rows[i].Rect, data.position, data.pressEventCamera))
                {
                    _controller.ReorderQueuedCard(from, i);
                    return;
                }
            _controller.TryReturnQueueCardToHand(from, draggedRow, data.position, data.pressEventCamera);
        }

        // Builds one element chip that counts toward a combo.
        private Chip BuildChip(RectTransform root, int element)
        {
            var cardElement = (SoulBind.Core.Element)element;
            CardArtLibrary art = CardArtLibrary.Current;
            Sprite medallion = art != null ? art.GetElement(cardElement) : null;
            var chip = new Chip
            {
                Rect = NewRect(ElementNames[element], root),
                Prefix = medallion != null ? "" : ElementNames[element].Substring(0, 3) + " ",
            };
            chip.Background = AddImage(chip.Rect.gameObject);
            chip.Ring = GothicTheme.AddThemeFrame(chip.Rect, Color.white, 4f);
            chip.Label = NewText("Label", chip.Rect, "", ChipFontSize, FontStyles.Bold);
            // One line always: "2/2" wrapped onto two lines when the chip grew taller but not wider.
            chip.Label.textWrappingMode = TextWrappingModes.NoWrap;
            // Shrinks only if several chips share the row and each gets narrow.
            chip.Label.enableAutoSizing = true;
            chip.Label.fontSizeMin = Mathf.Ceil(22f / s_panelScale);
            chip.Label.fontSizeMax = UiKit.HudReadable(ChipFontSize, s_panelScale);
            Stretch(chip.Label.rectTransform);
            chip.Label.alignment = TextAlignmentOptions.Center;
            chip.Label.color = UiKit.ChipInk;
            if (medallion != null)
            {
                const float inset = 4f;
                float iconSize = ChipHeight - 2f * inset;
                RectTransform icon = NewRect("ElementIcon", chip.Rect);
                Place(icon, inset, inset, iconSize, iconSize);
                Image image = AddImage(icon.gameObject);
                image.sprite = medallion;
                image.preserveAspect = true;
                chip.Label.rectTransform.offsetMin = new Vector2(inset + iconSize, 0f);
            }
            return chip;
        }

        // ---------- Showing the turn ----------

        private void LateUpdate()
        {
            float backdropTarget = _shownCount > 0 || _controller.HasPreMoves || _dragging ? 1f : EmptyBackdropAlpha;
            _backdropGroup.alpha = Mathf.MoveTowards(_backdropGroup.alpha, backdropTarget,
                Time.unscaledDeltaTime / BackdropFadeSeconds * (1f - EmptyBackdropAlpha));
            if (_shownPalette != BoardView.ColorVision)
                Refresh();
            // The HUD art and the pile can move (safe area, phone scale, the pile sliding), so keep lined up.
            Align();
            // Inspector toggles can change the label between match updates.
            LayoutSummary();
            for (int i = 0; i < _rows.Length; i++)
            {
                Row row = _rows[i];
                if (!row.Rect.gameObject.activeSelf)
                    continue;
                float bob = GraphicsQuality.AnimateUi ? Mathf.Sin(Time.unscaledTime * 1.65f + i * 0.52f) * 3f : 0f;
                row.Rect.anchoredPosition = row.RestPosition + Vector2.up * bob;
            }
        }

        // Reads the turn in progress after every change.
        private void Refresh()
        {
            _shownPalette = BoardView.ColorVision;
            Match match = _controller != null ? _controller.CurrentMatch : null;
            bool visible = match != null && !match.IsOver && match.CurrentApostle != null;
            _root.gameObject.SetActive(visible);
            if (_summary != null)
                _summary.gameObject.SetActive(visible && ((match.CurrentApostle.Id == _controller.ViewerId && match.AttackCards.Count > 0) || _controller.HasPreMoves));
            if (!visible)
            {
                _shownMatch = null;
                return;
            }

            bool yours = match.CurrentApostle.Id == _controller.ViewerId;
            bool engaged = match.Engagement == EngagementState.Engaged;
            var cards = match.AttackCards;
            // Staged pre-moves follow the real queued cards. While an opponent plays, they replace the opponent's
            // stack (which the hand animations already show), so the rows are unambiguous.
            IReadOnlyList<ArcanaId> staged = _controller.PreMoves;
            int realCount = yours ? cards.Count : 0;
            int owner = match.CurrentApostle.Id;
            if (yours && _shownMatch == match && owner == _shownOwner)
            {
                int previous = engaged && !_shownEngaged ? 0 : _shownCount;
                for (int note = previous; note < cards.Count; note++)
                    GameAudio.PlayCardStackNote(note);
            }
            _shownMatch = match;
            _shownOwner = owner;
            _shownCount = realCount;
            _shownEngaged = engaged;
            int shown = Mathf.Min(realCount + staged.Count, MaxRows);
            // Always shown during a match, like the discard pile's empty slot, so the queue's spot is known
            // before the first card goes in.
            _backdrop.gameObject.SetActive(true);
            float inner = Width - 2f * Pad;
            int attack = 0;
            int defense = 0;
            float step = shown > 1 ? Mathf.Min(StackStep, (MaxStackHeight - RowHeight) / (shown - 1)) : StackStep;
            for (int i = 0; i < _rows.Length; i++)
            {
                Row row = _rows[i];
                bool used = i < shown;
                row.Rect.gameObject.SetActive(used);
                if (!used)
                    continue;
                bool preMove = i >= realCount;
                ArcanaId id = preMove ? staged[i - realCount] : cards[i];
                CardDefinition card = CardCatalog.Get(id);
                attack += CardAttack.Of(id);
                defense += card.Defense;
                ShowRow(row, i, card, CardAttack.Of(id), !preMove && match.IsComboTriggered(card.Element), preMove);
                row.Back.interactable = preMove || (yours && _controller.IsLocalTurn);
                Place(row.Rect, Pad + (inner - CardWidth) / 2f + (i % 2 == 0 ? -8f : 8f),
                    VerticalPad + (shown - 1 - i) * step, CardWidth, RowHeight);
                row.RestPosition = row.Rect.anchoredPosition;
                row.Rect.localRotation = Quaternion.Euler(0f, 0f, i % 2 == 0 ? 4f : -4f);
            }
            if (shown > 0 && _summary != null)
            {
                // ATK and DEF only: CAP was dropped from the button (the capacity bar already shows what's spent).
                // Engaged: the pending ATK already counts the real cards, so add only the staged ones.
                int stagedAttack = 0;
                for (int i = 0; i < staged.Count; i++)
                    stagedAttack += CardAttack.Of(staged[i]);
                int shownAttack = engaged && yours ? match.PendingAttack + stagedAttack : attack;
                _total.text = $"<color=#E75A60>ATK {shownAttack}</color>  <color=#6DB8D2>DEF {defense}</color>";
                string plain = $"ATK {shownAttack}  DEF {defense}";
                for (int i = 0; i < _totalOutline.Length; i++)
                    if (_totalOutline[i] != null)
                        _totalOutline[i].text = plain;
                _hasChips = yours && ShowChips(match);
                if (!yours)
                    HideChips();
            }

            // Base height: one card plus padding, a little taller than a card. An empty queue uses it too, so
            // the box is a full-size drop target and doesn't jump when the first card goes in.
            float baseHeight = RowHeight + 2f * VerticalPad;
            float height = shown > 0 ? baseHeight + (shown - 1) * step : baseHeight;
            _root.sizeDelta = new Vector2(Width, height);
        }

        // Fills a row with a queued card's number, name and attack.
        private static void ShowRow(Row row, int index, CardDefinition card, int attack, bool combo, bool preMove)
        {
            row.PreMoveShade.SetActive(preMove);
            Color element = BoardView.ElementIndicatorColor(card.Element);
            row.Number.text = $"STEP {index + 1} · {ElementNames[(int)card.Element]}";
            row.Number.color = element;
            row.Name.text = card.Name;
            row.Stats.text = $"<color=#E75A60>ATK {attack}</color>   <color=#6DB8D2>DEF {card.Defense}</color>   <color=#EBC65F>CAP {card.Cap}</color>";
            CardArtLibrary art = CardArtLibrary.Current;
            Sprite front = art != null ? art.GetFront(card.Id) : null;
            row.Card.Show(front);
            row.Card.enabled = front != null;
            row.Number.transform.parent.gameObject.SetActive(front == null);
            row.Name.gameObject.SetActive(front == null);
            row.Stats.gameObject.SetActive(front == null);
            Sprite medallion = art != null ? art.GetElement(card.Element) : null;
            row.ElementIcon.sprite = medallion;
            row.ElementIcon.enabled = front == null && medallion != null;

            // A card whose combo is active glows in its element's colour.
            row.Background.color = front != null ? Color.clear : RowColor;
            row.Edge.enabled = front == null;
            row.Edge.color = element;
            row.ComboTag.SetActive(combo);
            row.ComboTagImage.color = element;
        }

        // The element chips count the Apostle whose turn it is. While an opponent plays, the queue shows only
        // the viewer's staged pre-moves, so the opponent's counters must not sit above the strike button.
        private void HideChips()
        {
            for (int e = 0; e < _chips.Length; e++)
                if (_chips[e] != null)
                    _chips[e].Rect.gameObject.SetActive(false);
        }

        // A counter appears once its element is played. A triggered combo gets a white ring.
        private bool ShowChips(Match match)
        {
            const float gap = 4f;
            // Keep the chip's original shape (85 x 26 at the old size), just bigger. Only shrink the width when
            // more chips are showing than fit across the button.
            int showing = 0;
            for (int e = 0; e < _chips.Length; e++)
            {
                var counted = (SoulBind.Core.Element)e;
                if (match.GetElementsPlayedThisTurn(counted) > 0 || match.IsComboTriggered(counted))
                    showing++;
            }
            float fitWidth = showing > 0 ? (_summary.rect.width - gap * (showing - 1)) / showing : 0f;
            float width = Mathf.Min(ChipHeight * ChipAspect, fitWidth);
            float x = 0f;
            for (int e = 0; e < _chips.Length; e++)
            {
                Chip chip = _chips[e];
                var element = (SoulBind.Core.Element)e;
                bool active = match.IsComboTriggered(element);
                int played = Mathf.Min(match.GetElementsPlayedThisTurn(element), ElementCombo.CardsNeeded);
                chip.Rect.gameObject.SetActive(played > 0 || active);
                if (played == 0 && !active)
                    continue;
                chip.Label.text = $"{chip.Prefix}{played}/{ElementCombo.CardsNeeded}";
                Color color = BoardView.ElementIndicatorColor(element);
                color.a = active ? 1f : 0.55f;
                chip.Background.color = color;
                chip.Ring.enabled = active;
                // Above the button, outside it, like the earlier strike button: the button holds only the totals.
                Place(chip.Rect, x, -(ChipHeight + ButtonInset + 6f), width, ChipHeight);
                x += width + gap;
            }
            return x > 0f;
        }

        // ---------- Layout helpers (positions from the top-left corner, in pixels) ----------

        // Adds an Image that does not block taps.
        private static Image AddImage(GameObject go)
        {
            var image = (Image)go.AddComponent(typeof(Image));
            image.raycastTarget = false;
            return image;
        }

        // Creates a child RectTransform on the parent's layer.
        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        // Places a rect from the top-left corner, in pixels.
        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        // Stretches a rect to fill its parent.
        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        // Creates a TextMeshPro label.
        private static TMP_Text NewText(string name, Transform parent, string text, float size, FontStyles style)
        {
            RectTransform rect = NewRect(name, parent);
            var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            // Gameplay-critical text keeps the HUD floor even though this panel is drawn smaller than the canvas.
            tmp.fontSize = UiKit.HudReadable(size, s_panelScale);
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.color = UiKit.Text;
            tmp.raycastTarget = false;
            UiKit.ApplyTypography(tmp, name == "Title");
            return tmp;
        }
    }
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class QueueGuideArrow : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            float neck = r.xMin + r.width * 0.33f;
            float top = r.center.y + r.height * 0.23f;
            float bottom = r.center.y - r.height * 0.23f;
            mesh.AddVert(new Vector2(r.xMin, r.center.y), color, Vector2.zero);
            mesh.AddVert(new Vector2(neck, r.yMax), color, Vector2.zero);
            mesh.AddVert(new Vector2(neck, r.yMin), color, Vector2.zero);
            mesh.AddVert(new Vector2(neck, top), color, Vector2.zero);
            mesh.AddVert(new Vector2(r.xMax, top), color, Vector2.zero);
            mesh.AddVert(new Vector2(r.xMax, bottom), color, Vector2.zero);
            mesh.AddVert(new Vector2(neck, bottom), color, Vector2.zero);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(3, 4, 5);
            mesh.AddTriangle(3, 5, 6);
        }
    }

    public sealed class QueueRowDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public PlayQueue Queue;
        public int Slot;
        private RectTransform _ghost;
        private CanvasGroup _group;

        public void OnBeginDrag(PointerEventData data)
        {
            data.eligibleForClick = false;
            if (!GetComponent<Button>().interactable) return;
            // Keep the original row as a drop target while its lifted copy follows the pointer.
            _ghost = Instantiate((RectTransform)transform, transform.parent);
            _ghost.name = "DraggedQueueCard";
            _ghost.SetAsLastSibling();
            _ghost.GetComponent<QueueRowDrag>().enabled = false;
            CanvasGroup ghostGroup = _ghost.GetComponent<CanvasGroup>();
            if (ghostGroup == null)
                ghostGroup = _ghost.gameObject.AddComponent<CanvasGroup>();
            ghostGroup.alpha = 1f;
            ghostGroup.blocksRaycasts = false;
            ghostGroup.interactable = false;
            _ghost.localScale *= 1.08f;
            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0.35f;
            OnDrag(data);
        }

        public void OnDrag(PointerEventData data)
        {
            if (_ghost == null) return;
            var parent = (RectTransform)_ghost.parent;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, data.position,
                    data.pressEventCamera, out Vector3 world))
            {
                _ghost.position = world;
                // Put the centre of the lifted row under the finger rather than its top-left corner.
                _ghost.position += _ghost.TransformVector(new Vector3(
                    (_ghost.pivot.x - 0.5f) * _ghost.rect.width,
                    (_ghost.pivot.y - 0.5f) * _ghost.rect.height, 0f));
            }
        }

        public void OnEndDrag(PointerEventData data)
        {
            if (_ghost == null) return;
            Queue.DropRow(Slot, data, _ghost);
            ClearDrag();
        }

        private void OnDisable() => ClearDrag();

        private void ClearDrag()
        {
            if (_group != null) _group.alpha = 1f;
            if (_ghost != null) Destroy(_ghost.gameObject);
            _ghost = null;
        }
    }
}
