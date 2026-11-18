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
    /// The play queue, bottom-left. Queued cards stack upward with their real artwork and stats.
    /// Cards whose element combo is active glow and carry a COMBO tag. Under the list sit the four
    /// element counters, the total ATK and its target. ActionBar handles executing the stack.
    /// </summary>
    public sealed class PlayQueue : MonoBehaviour
    {
        // Sizes in canvas pixels (the canvas is 1920 x 1080). Phones draw it at PhoneScale.
        private const float Width = 350f;
        private const float Left = 30f;
        private const float Bottom = 280f;        // keep the footer and its drop guide clear of the hand
        private const float Pad = 14f;
        private const float HeaderHeight = 26f;
        private const float CardWidth = 200f;
        private const float RowHeight = 280f;
        private const float StackStep = 52f;
        private const float MaxStackHeight = 480f;
        private const float ChipHeight = 26f;
        private const float TotalHeight = 30f;
        private const float Scale = 0.95f;
        private const float PhoneScale = 0.88f;
        private const int MaxRows = 8;             // more cards than this are not listed

        private static readonly string[] ElementNames = { "RADIANCE", "CELESTE", "CRIMSON", "NOCTURNE" };
        private static readonly Color RowColor = UiKit.Inset;
        private static readonly Color RowEdge = UiKit.Line;
        private static readonly Color SubText = UiKit.Soft;
        private static readonly Color TargetBlue = new Color(0.44f, 0.63f, 1f, 1f);

        private sealed class Row
        {
            public RectTransform Rect;
            public Image Background;
            public Image Edge;
            public Image ElementIcon;
            public CardBody Card;
            public TMP_Text Number;
            public TMP_Text Name;
            public TMP_Text Stats;
            public GameObject ComboTag;
            public Image ComboTagImage;
            public Button Back;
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
        private TMP_Text _title;
        private TMP_Text _total;
        private TMP_Text _target;
        private RectTransform _dropGuide;
        private MaskableGraphic _dropArrow;
        private Match _shownMatch;
        private int _shownOwner;
        private int _shownCount;
        private bool _shownEngaged;
        private BoardView.ColorVisionMode _shownPalette;

        // Creates the play queue panel on the HUD.
        public static PlayQueue Create(RectTransform hudRoot, MatchController controller)
        {
            var go = new GameObject("PlayQueue", typeof(RectTransform));
            go.layer = hudRoot.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(hudRoot, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(Left, Bottom);
            float scale = Application.isMobilePlatform ? Scale * PhoneScale : Scale;
            rect.localScale = Vector3.one * scale;

            PlayQueue queue = go.AddComponent<PlayQueue>();
            queue._controller = controller;
            queue._root = rect;
            queue.Build(rect);
            controller.StateChanged += queue.Refresh;
            queue.Refresh();
            return queue;
        }

        private void OnDestroy()
        {
            if (_controller != null)
                _controller.StateChanged -= Refresh;
        }

        // ---------- Building ----------

        // Builds the panel, the queued card rows, the element chips and the button.
        private void Build(RectTransform root)
        {
            Image panel = AddImage(root.gameObject);
            GothicTheme.StylePanel(panel, true);
            panel.enabled = false;
            Transform panelFrame = root.Find("ThemeFrame");
            if (panelFrame != null) panelFrame.gameObject.SetActive(false);

            _title = NewText("Title", root, "PLAY QUEUE", 16f, FontStyles.Bold);
            _title.color = GothicTheme.Gold;
            _title.characterSpacing = 4f;

            for (int i = 0; i < _rows.Length; i++)
                _rows[i] = BuildRow(root, i);

            _summary = UiKit.Box(root, "StackTotals", UiKit.Panel, UiKit.GoldLine, 10f);
            _summary.GetComponent<Image>().raycastTarget = false;

            for (int e = 0; e < _chips.Length; e++)
                _chips[e] = BuildChip(root, e);

            _total = NewText("Total", root, "", 18f, FontStyles.Normal);
            _total.color = SubText;
            _target = NewText("Target", root, "", 18f, FontStyles.Bold);
            _target.alignment = TextAlignmentOptions.Right;
            _target.color = TargetBlue;
            _dropGuide = NewRect("CardDropGuide", root);
            Sprite arrow = UiSkin.Current != null ? UiSkin.Current.MenuBackButton : null;
            if (arrow != null)
            {
                RectTransform icon = NewRect("Arrow", _dropGuide);
                Place(icon, 0f, 18f, 106f, 80f);
                Image image = AddImage(icon.gameObject);
                image.sprite = arrow;
                image.preserveAspect = true;
                _dropArrow = image;
            }
            else
            {
                _dropArrow = _dropGuide.gameObject.AddComponent<QueueGuideArrow>();
                _dropArrow.raycastTarget = false;
                var outline = _dropGuide.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.08f, 0.04f, 0.02f, 0.95f);
                outline.effectDistance = new Vector2(4f, 4f);
            }
            TMP_Text label = NewText("DropLabel", _dropGuide, "QUEUE CARD", 22f, FontStyles.Bold);
            label.alignment = TextAlignmentOptions.Center;
            label.color = arrow != null ? UiKit.GoldBright : UiKit.PlayText;
            Place(label.rectTransform, arrow != null ? 106f : 85f, 33f, 142f, 50f);
            _dropGuide.gameObject.SetActive(false);
        }

        internal bool ContainsDrop(Vector2 point)
        {
            if (!_root.gameObject.activeInHierarchy)
                return false;
            Canvas canvas = _root.GetComponentInParent<Canvas>().rootCanvas;
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.RectangleContainsScreenPoint(_root, point, camera)
                || (_dropGuide.gameObject.activeSelf
                    && RectTransformUtility.RectangleContainsScreenPoint(_dropGuide, point, camera));
        }

        internal void ShowDropGuide(bool dragging, bool overQueue = false)
        {
            _dropGuide.gameObject.SetActive(dragging);
            _dropArrow.color = overQueue ? Color.white
                : _dropArrow is Image ? new Color(1f, 1f, 1f, 0.8f) : UiKit.GoldBright;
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
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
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
            row.Back.onClick.AddListener(() => _controller.ReturnQueuedCard(slot));

            // The step sits above the name, like a small card header.
            RectTransform badge = NewRect("Badge", row.Rect);
            Place(badge, 76f, 14f, inner - 90f, 22f);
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
            Place(row.Stats.rectTransform, 18f, 84f, inner - 36f, 24f);
            row.Stats.color = SubText;
            // Use the same full card renderer as the hand, over the missing-art fallback.
            row.Card = CardBody.Create(row.Rect, row.Rect.childCount);

            // COMBO tag on the right edge, only on cards whose combo is active.
            RectTransform tag = NewRect("ComboTag", row.Rect);
            tag.anchorMin = tag.anchorMax = new Vector2(1f, 1f);
            tag.pivot = new Vector2(1f, 1f);
            tag.anchoredPosition = new Vector2(-6f, -6f);
            tag.sizeDelta = new Vector2(70f, 20f);
            row.ComboTagImage = AddImage(tag.gameObject);
            TMP_Text tagText = NewText("Text", tag, "COMBO", 12f, FontStyles.Bold);
            Stretch(tagText.rectTransform);
            tagText.alignment = TextAlignmentOptions.Center;
            row.ComboTag = tag.gameObject;
            return row;
        }

        public void DropRow(int from, PointerEventData data)
        {
            if (!_controller.IsLocalTurn) return;
            for (int i = _rows.Length - 1; i >= 0; i--)
                if (_rows[i].Rect.gameObject.activeInHierarchy &&
                    RectTransformUtility.RectangleContainsScreenPoint(_rows[i].Rect, data.position, data.pressEventCamera))
                {
                    _controller.ReorderQueuedCard(from, i);
                    return;
                }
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
            chip.Label = NewText("Label", chip.Rect, "", 11f, FontStyles.Bold);
            Stretch(chip.Label.rectTransform);
            chip.Label.alignment = TextAlignmentOptions.Center;
            chip.Label.color = new Color(0.07f, 0.05f, 0.10f, 1f);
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
            if (_shownPalette != BoardView.ColorVision)
                Refresh();
        }

        // Reads the turn in progress after every change.
        private void Refresh()
        {
            _shownPalette = BoardView.ColorVision;
            Match match = _controller != null ? _controller.CurrentMatch : null;
            bool visible = match != null && !match.IsOver && match.CurrentApostle != null;
            _root.gameObject.SetActive(visible);
            if (!visible)
            {
                _shownMatch = null;
                return;
            }

            bool yours = match.CurrentApostle.Id == _controller.ViewerId;
            bool engaged = match.Engagement == EngagementState.Engaged;
            var cards = match.AttackCards;
            int owner = match.CurrentApostle.Id;
            if (yours && _shownMatch == match && owner == _shownOwner)
            {
                int previous = engaged && !_shownEngaged ? 0 : _shownCount;
                for (int note = previous; note < cards.Count; note++)
                    GameAudio.PlayCardStackNote(note);
            }
            _shownMatch = match;
            _shownOwner = owner;
            _shownCount = cards.Count;
            _shownEngaged = engaged;
            int shown = Mathf.Min(cards.Count, MaxRows);
            float inner = Width - 2f * Pad;
            float y = Pad;

            int capacity = 0;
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
                CardDefinition card = CardCatalog.Get(cards[i]);
                capacity += card.Cap;
                attack += CardAttack.Of(cards[i]);
                defense += card.Defense;
                ShowRow(row, i, card, CardAttack.Of(cards[i]), match.IsComboTriggered(card.Element));
                row.Back.interactable = yours && _controller.IsLocalTurn;
                Place(row.Rect, Pad + (inner - CardWidth) / 2f + (i % 2 == 0 ? -8f : 8f),
                    y + (shown - 1 - i) * step, CardWidth, RowHeight);
                row.Rect.localRotation = Quaternion.Euler(0f, 0f, i % 2 == 0 ? 4f : -4f);
            }
            _total.gameObject.SetActive(shown > 0);
            _target.gameObject.SetActive(shown > 0 && engaged);
            if (shown > 0)
            {
                y += (shown - 1) * step + RowHeight + 24f;
                _total.text = $"<color=#E75A60>ATK {(engaged ? match.PendingAttack : attack)}</color>  <color=#6DB8D2>DEF {defense}</color>  <color=#EBC65F>CAP {capacity}</color>";
                _target.text = engaged ? "on " + PlayerNames.Get(match.EngagedTargetId) : "";
                Place(_total.rectTransform, Pad, y, inner, TotalHeight);
                Place(_target.rectTransform, Pad, y + TotalHeight, inner, TotalHeight);
                y += TotalHeight + (engaged ? TotalHeight : 0f) + 6f;
            }

            // The bottom pivot keeps the footer and drop guide fixed as the card area grows above them.
            _title.text = yours ? "PLAY QUEUE" : PlayerNames.Get(match.CurrentApostle.Id).ToUpperInvariant();
            Place(_title.rectTransform, Pad, y, inner, HeaderHeight);
            Place(_dropGuide, Width + 8f, y - 38f, 248f, 116f);

            float summaryTop = y + HeaderHeight + 12f;
            y = summaryTop + 4f;
            y = ShowChips(match, y, inner);
            Place(_summary, Pad - 4f, summaryTop - 4f, inner + 8f, y - summaryTop);
            y += 8f;

            _root.sizeDelta = new Vector2(Width, y + Pad);
        }

        // Fills a row with a queued card's number, name and attack.
        private static void ShowRow(Row row, int index, CardDefinition card, int attack, bool combo)
        {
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

        // The four element counters in a row; a triggered combo is bright with a white ring.
        private float ShowChips(Match match, float y, float inner)
        {
            float gap = 4f;
            float width = (inner - gap * (_chips.Length - 1)) / _chips.Length;
            for (int e = 0; e < _chips.Length; e++)
            {
                Chip chip = _chips[e];
                var element = (SoulBind.Core.Element)e;
                bool active = match.IsComboTriggered(element);
                int played = Mathf.Min(match.GetElementsPlayedThisTurn(element), ElementCombo.CardsNeeded);
                chip.Label.text = $"{chip.Prefix}{played}/{ElementCombo.CardsNeeded}";
                Color color = BoardView.ElementIndicatorColor(element);
                color.a = active ? 1f : 0.55f;
                chip.Background.color = color;
                chip.Ring.enabled = active;
                Place(chip.Rect, Pad + e * (width + gap), y, width, ChipHeight);
            }
            return y + ChipHeight + 10f;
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
            tmp.fontSize = size;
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
            var ghostGroup = _ghost.gameObject.AddComponent<CanvasGroup>();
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
            ClearDrag();
            Queue.DropRow(Slot, data);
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
