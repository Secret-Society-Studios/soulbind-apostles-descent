using System;
using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// A screen showing the whole deck, one overlapping row per element (like Balatro's "Full Deck"),
    /// with a summary sidebar. Every copy is shown muted, and the copies that are in the discard pile
    /// light up. The discard pile is public information, so any player may open it: click or tap the
    /// pile on the table. Esc, the X button or a click outside the panel closes it. It stays live while
    /// open, so a card played by someone else lights up, and a reshuffle (draw pile empty) mutes
    /// everything again.
    /// DiscardPileView creates it at runtime on the HUD's screen canvas, like MatchOverlay, so it needs
    /// no setup in the scene. Display only.
    /// </summary>
    public sealed class DiscardViewer : MonoBehaviour
    {
        // ---------- Layout constants (design pixels on the HUD canvas, 1920x1080) ----------

        private const int ElementCount = 4;           // Radiance, Celeste, Crimson, Nocturne
        private const float SidebarFraction = 0.22f;  // sidebar share of the panel width
        private const float Pad = 24f;
        private const float TopReserve = 80f;         // room above the rows for the X button
        private const float RowGap = 10f;
        private const float RowInset = 6f;            // space around the cards inside a row
        private const float LiftFraction = 0.10f;     // hovered card rises by this share of its height
        private const float LabelColumn = 112f;       // element medallion + name at a row's left edge
        private const float MaxStepFraction = 0.6f;   // few cards never spread wider than this share of a card
        private const float MinStepFraction = 0.12f;  // a crowded row never overlaps more than this
        private const float SummaryRowHeight = 56f;

        private static readonly Color DimColor = UiKit.Scrim;
        private static readonly string[] ElementNames = { "RADIANCE", "CELESTE", "CRIMSON", "NOCTURNE" };

        // Darkens a card that is not in the discard pile. Black from the shared scrim, a little lighter
        // so a muted card's art and name stay readable.
        // 0.86: at 0.62 the muted cards still read almost as bright as the lit ones (user, 2026-11-29).
        private static readonly Color MutedColor = new Color(UiKit.Scrim.r, UiKit.Scrim.g, UiKit.Scrim.b, 0.86f);
        // Width of the "3/16" count at the right of each sidebar element line.
        private const float SummaryCountWidth = 104f;

        /// <summary>True while any discard viewer is open.</summary>
        public static bool IsAnyOpen { get; private set; }
        private static int _escapeFrame = -1;
        internal static bool OwnsEscape => IsAnyOpen || _escapeFrame == Time.frameCount;

        private sealed class RowUi
        {
            public RectTransform Root;
            public RectTransform Label;      // medallion + name column
            public RectTransform Strip;      // the cards live here
            public RectTransform Top;        // above every cell in the strip: holds the raised card's picture
            public readonly List<DiscardCardCell> Cells = new List<DiscardCardCell>();
        }

        private sealed class SummaryUi
        {
            public RectTransform Row;
            public TMP_Text Count;
        }

        private MatchController _controller;
        private CardView _cardPrefab;
        private Func<int> _heldCount; // cards still flying to the pile are not shown yet
        private RectTransform _panel;
        private RectTransform _sidebar;
        private RectTransform _divider;
        private RectTransform _summaryBox;
        private RectTransform _previewSlot;
        private CardView _preview;
        private TMP_Text _title;
        private TMP_Text _total;
        private readonly RowUi[] _rows = new RowUi[ElementCount];
        private readonly SummaryUi[] _summary = new SummaryUi[ElementCount];
        private readonly int[] _elementTotal = new int[ElementCount]; // copies of each element in the deck
        private readonly Dictionary<ArcanaId, int> _discarded = new Dictionary<ArcanaId, int>();
        private bool _cellsBuilt;
        private DiscardCardCell _raised;
        private Vector2 _laidOutSize = new Vector2(-1f, -1f);
        private float _cardHeight;
        private float _lift;

        public bool IsOpen => gameObject.activeSelf;

        // Reset on every Play, even with domain reload turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            IsAnyOpen = false;
            _escapeFrame = -1;
        }

        // Creates the discard popup, hidden until opened.
        public static DiscardViewer Create(Canvas canvas, MatchController controller, CardView cardPrefab,
            Func<int> heldCount)
        {
            var go = new GameObject("DiscardViewer", typeof(RectTransform));
            go.layer = canvas.gameObject.layer;
            var root = (RectTransform)go.transform;
            root.SetParent(canvas.transform, false);
            Stretch(root);
            UiKit.OnTop(go, 530); // above match dialogs, including leave confirmation

            DiscardViewer viewer = go.AddComponent<DiscardViewer>();
            viewer._controller = controller;
            viewer._cardPrefab = cardPrefab;
            viewer._heldCount = heldCount;
            viewer.Build(root);
            go.SetActive(false);
            return viewer;
        }

        // Opens the viewer on top of the HUD.
        public void Open()
        {
            transform.SetAsLastSibling(); // over the banners, the combo tracker and the buttons
            if (!gameObject.activeSelf)
            {
                SoulBind.Managers.UiSounds.PopupOpen();
                SetRaised(null);
            }
            gameObject.SetActive(true);   // OnEnable refreshes
        }

        // Hides the viewer.
        public void Close()
        {
            if (gameObject.activeSelf)
                SoulBind.Managers.UiSounds.PopupClose();
            gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            IsAnyOpen = true;
            if (_controller != null)
                _controller.StateChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            IsAnyOpen = false;
            if (_controller != null)
                _controller.StateChanged -= Refresh;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                _escapeFrame = Time.frameCount;
                Close();
                return;
            }

            // The canvas size is only final after the first frame, and the window can be resized, so
            // lay out again whenever the panel changes size.
            if (_panel != null && _panel.rect.size != _laidOutSize)
                Layout();
        }

        /// <summary>Lights up the cards in the pile as it is now. DiscardPileView also calls it as each flying card lands.</summary>
        public void Refresh()
        {
            if (_panel == null || !IsOpen)
                return;
            if (!_cellsBuilt)
            {
                BuildCells();
                _laidOutSize = new Vector2(-1f, -1f); // the new cells need placing
            }

            Match match = _controller != null ? _controller.CurrentMatch : null;
            IReadOnlyList<ArcanaId> pile = match != null ? match.Deck.DiscardPile : null;
            int total = pile != null ? pile.Count : 0;
            int held = _heldCount != null ? Mathf.Clamp(_heldCount(), 0, total) : 0;
            int count = total - held; // the held cards are the newest, at the end of the list

            // How many copies of each card are in the pile.
            _discarded.Clear();
            for (int i = 0; i < count; i++)
            {
                _discarded.TryGetValue(pile[i], out int n);
                _discarded[pile[i]] = n + 1;
            }

            // The first N copies of a card light up, the rest stay muted. Copies are identical, so which
            // ones doesn't matter, only that it stays the same between refreshes.
            int shown = 0;
            for (int e = 0; e < ElementCount; e++)
            {
                int litInRow = 0;
                List<DiscardCardCell> cells = _rows[e].Cells;
                for (int k = 0; k < cells.Count; k++)
                {
                    DiscardCardCell cell = cells[k];
                    _discarded.TryGetValue(cell.Id, out int n);
                    bool lit = cell.Copy < n;
                    cell.Overlay.enabled = !lit;
                    if (lit)
                        litInRow++;
                }
                _summary[e].Count.text = litInRow + "/" + _elementTotal[e]; // no spaces: "3 / 16" wrapped
                shown += litInRow;
            }
            _total.text = shown + " of " + CardCatalog.DeckSize + " discarded";
        }

        // Makes one cell per copy of every card in the deck, once. The deck never changes, so after this
        // the viewer only toggles which cells are lit. Rows are in catalogue order, copies side by side.
        private void BuildCells()
        {
            _cellsBuilt = true;
            var defs = new List<CardDefinition>(CardCatalog.All);
            defs.Sort((x, y) => ((int)x.Id).CompareTo((int)y.Id));
            for (int e = 0; e < ElementCount; e++)
                _elementTotal[e] = 0;
            for (int d = 0; d < defs.Count; d++)
            {
                CardDefinition def = defs[d];
                int element = (int)def.Element;
                if (element < 0 || element >= ElementCount)
                    continue;
                RowUi row = _rows[element];
                for (int copy = 0; copy < def.Count; copy++)
                {
                    DiscardCardCell cell = CreateCell();
                    cell.Rect.SetParent(row.Strip, false);
                    cell.Card.Show(def);
                    cell.Id = def.Id;
                    cell.Copy = copy;
                    row.Cells.Add(cell);
                    _elementTotal[element]++;
                }
            }
            for (int e = 0; e < ElementCount; e++)
                _rows[e].Top.SetAsLastSibling(); // the raised card's layer stays above the cells
        }

        // Sizes and places the sidebar, the rows and the cards from the panel's current size.
        private void Layout()
        {
            Vector2 size = _panel.rect.size;
            if (size.x <= 1f || size.y <= 1f)
                return; // not laid out by the canvas yet. Update tries again.
            _laidOutSize = size;

            // Sidebar.
            float sideW = size.x * SidebarFraction;
            float inner = sideW - 2f * Pad;
            UiKit.At(_sidebar, 0f, 0f, sideW, size.y);
            UiKit.At(_divider, sideW - 1f, Pad, 2f, size.y - 2f * Pad);
            UiKit.At(_title.rectTransform, Pad, Pad, inner, 56f);
            UiKit.At(_total.rectTransform, Pad, Pad + 58f, inner, 36f);
            float summaryTop = Pad + 112f;
            float summaryH = ElementCount * SummaryRowHeight + 24f;
            UiKit.At(_summaryBox, Pad, summaryTop, inner, summaryH);
            for (int e = 0; e < ElementCount; e++)
            {
                UiKit.At(_summary[e].Row, 12f, 12f + e * SummaryRowHeight, inner - 24f, SummaryRowHeight);
                UiKit.At(_summary[e].Count.rectTransform, inner - 24f - SummaryCountWidth, 0f, SummaryCountWidth,
                    SummaryRowHeight);
            }

            // Main area: four equal rows.
            float areaX = sideW + Pad;
            float areaW = size.x - areaX - Pad;
            float areaH = size.y - TopReserve - Pad;
            float rowH = (areaH - (ElementCount - 1) * RowGap) / ElementCount;

            // The card is a little shorter than the row, so a lifted card still fits inside it.
            _cardHeight = (rowH - 2f * RowInset) / (1f + LiftFraction);
            _lift = _cardHeight * LiftFraction;
            Rect prefabRect = _cardPrefab.Rect.rect;
            float aspect = prefabRect.height > 0f ? prefabRect.width / prefabRect.height : 0.7f;
            float previewTop = summaryTop + summaryH + Pad;
            float previewHeight = Mathf.Max(0f, Mathf.Min(inner / aspect, size.y - previewTop - Pad));
            float previewWidth = previewHeight * aspect;
            UiKit.At(_previewSlot, (sideW - previewWidth) * 0.5f, previewTop, previewWidth, previewHeight);
            float previewScale = previewHeight / Mathf.Max(1f, prefabRect.height);
            _preview.Rect.localScale = new Vector3(previewScale, previewScale, 1f);

            float cardW = _cardHeight * aspect;
            float stripW = areaW - LabelColumn - Pad;
            float scale = _cardHeight / Mathf.Max(1f, prefabRect.height);

            for (int e = 0; e < ElementCount; e++)
            {
                RowUi row = _rows[e];
                UiKit.At(row.Root, areaX, TopReserve + e * (rowH + RowGap), areaW, rowH);
                UiKit.At(row.Label, 0f, 0f, LabelColumn, rowH);
                UiKit.At(row.Strip, LabelColumn, 0f, stripW, rowH);

                int n = row.Cells.Count;
                // The step is how far each card sits from the one before. Spread the row over the strip,
                // but never wider than MaxStepFraction of a card (few cards stay tight), and never
                // narrower than MinStepFraction (many cards stay readable at their edges).
                float step = n > 1 ? (stripW - cardW) / (n - 1) : cardW;
                step = Mathf.Clamp(step, cardW * MinStepFraction, cardW * MaxStepFraction);
                if (n > 1 && (n - 1) * step + cardW > stripW)
                    step = Mathf.Max(1f, (stripW - cardW) / (n - 1)); // the floor must not push past the edge
                float used = n > 0 ? (n - 1) * step + cardW : 0f;
                float startX = Mathf.Max(0f, (stripW - used) * 0.5f);

                for (int k = 0; k < n; k++)
                {
                    DiscardCardCell cell = row.Cells[k];
                    // Cells sit on the row's bottom edge, left to right.
                    RectTransform rect = cell.Rect;
                    rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0f);
                    rect.anchoredPosition = new Vector2(startX + k * step, RowInset);
                    rect.sizeDelta = new Vector2(cardW, _cardHeight);
                    cell.Visual.sizeDelta = new Vector2(cardW, _cardHeight);
                    cell.CardRect.localScale = new Vector3(scale, scale, 1f);
                }
            }
            ApplyRaise();
        }

        // The raised card's picture is drawn on top of its neighbours and lifts a little. Only the picture
        // moves (into the row's Top layer); the cells that catch the pointer keep their fanned order. If the
        // whole raised cell went on top, its full width would cover the visible edges of the cards to its
        // right, and the pointer couldn't move on to them.
        private void ApplyRaise()
        {
            for (int e = 0; e < ElementCount; e++)
            {
                RowUi row = _rows[e];
                List<DiscardCardCell> cells = row.Cells;
                for (int k = 0; k < cells.Count; k++)
                {
                    DiscardCardCell cell = cells[k];
                    cell.Rect.SetAsLastSibling(); // later cards cover earlier ones, like a fanned hand
                    if (cell != _raised)
                    {
                        ReturnVisual(cell);
                        continue;
                    }
                    // Top stretches over the strip, so the cell's own position works in it unchanged.
                    if (cell.Visual.parent != row.Top)
                        cell.Visual.SetParent(row.Top, false);
                    cell.Visual.anchoredPosition = cell.Rect.anchoredPosition + new Vector2(0f, _lift);
                }
                row.Top.SetAsLastSibling();
            }
        }

        // Puts a card's picture back inside its own cell, resting.
        private static void ReturnVisual(DiscardCardCell cell)
        {
            if (cell == null)
                return;
            if (cell.Visual.parent != cell.Rect)
                cell.Visual.SetParent(cell.Rect, false);
            cell.Visual.anchoredPosition = Vector2.zero;
        }

        // Called by a cell on hover (desktop) or tap (touch). Null puts the raised card back.
        internal void SetRaised(DiscardCardCell cell)
        {
            if (_raised == cell)
                return;
            _raised = cell;
            if (cell != null)
                _preview.Show(CardCatalog.Get(cell.Id));
            _previewSlot.gameObject.SetActive(cell != null);
            ApplyRaise();
        }

        // Hover ended on this cell. Ignored if another card has been raised since.
        internal void ClearRaised(DiscardCardCell cell)
        {
            if (_raised == cell)
                SetRaised(null);
        }

        // ---------- Building ----------

        // Builds the dim layer, the panel, the sidebar and the four element rows.
        private void Build(RectTransform root)
        {
            // Darkens the table. Clicking it closes the viewer.
            RectTransform dim = CreateRect("Dim", root);
            Stretch(dim);
            dim.gameObject.AddComponent<Image>().color = DimColor;
            Button dimButton = dim.gameObject.AddComponent<Button>();
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(Close);

            // A sibling of Dim, not its child, so clicks on the panel never close it.
            _panel = UiKit.Box(root, "Panel", UiKit.Panel, UiKit.GoldLine, 12f, 2f);
            _panel.anchorMin = new Vector2(0.04f, 0.05f);
            _panel.anchorMax = new Vector2(0.96f, 0.95f);
            _panel.offsetMin = _panel.offsetMax = Vector2.zero;

            BuildSidebar();
            BuildRows();

            BuildCloseButton();
        }

        private void BuildSidebar()
        {
            _sidebar = CreateRect("Sidebar", _panel);
            _divider = CreateRect("Divider", _panel);
            Image dividerImage = _divider.gameObject.AddComponent<Image>();
            dividerImage.color = UiKit.BronzeLine;
            dividerImage.raycastTarget = false;

            _title = UiKit.Label(_sidebar, "Title", "Discard Pile", 40f, UiKit.Display, UiKit.GoldBright,
                TextAlignmentOptions.Left);
            // One line each, shrinking to fit: the pixel font is wide, and at full size the title wrapped onto
            // two lines and ran into the count below it.
            FitOneLine(_title, 24f, 40f);
            _total = UiKit.Label(_sidebar, "Total", "0 of 0 discarded", 26f, UiKit.Inter, UiKit.Soft,
                TextAlignmentOptions.Left);
            FitOneLine(_total, 16f, 26f);

            // Per element: medallion, name, count.
            _summaryBox = UiKit.Box(_sidebar, "ElementSummary", UiKit.Inset, UiKit.Line, 8f);
            for (int e = 0; e < ElementCount; e++)
            {
                var ui = new SummaryUi();
                ui.Row = CreateRect("Element" + e, _summaryBox);
                MakeMedallion(ui.Row, (SoulBind.Core.Element)e, 44f, 0f, (SummaryRowHeight - 44f) * 0.5f);
                TMP_Text name = UiKit.Label(ui.Row, "Name", ElementNames[e], 22f, UiKit.InterBold,
                    CardView.GetElementColor((SoulBind.Core.Element)e), TextAlignmentOptions.Left);
                FitOneLine(name, 14f, 22f);
                Stretch(name.rectTransform);
                // Stops before the count, so the two never overlap.
                name.rectTransform.offsetMin = new Vector2(56f, 0f);
                name.rectTransform.offsetMax = new Vector2(-(SummaryCountWidth + 8f), 0f);
                ui.Count = UiKit.Label(ui.Row, "Count", "0/0", 26f, UiKit.InterBold, UiKit.Text,
                    TextAlignmentOptions.Right);
                FitOneLine(ui.Count, 16f, 26f);
                _summary[e] = ui;
            }

            _previewSlot = CreateRect("CardPreview", _sidebar);
            CanvasGroup group = _previewSlot.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            _preview = CreateDisplayCard(_previewSlot);
            _previewSlot.gameObject.SetActive(false);
        }

        private void BuildRows()
        {
            for (int e = 0; e < ElementCount; e++)
            {
                var row = new RowUi();
                row.Root = UiKit.Box(_panel, "Row" + e, UiKit.Inset, UiKit.Line, 8f);
                row.Label = CreateRect("Label", row.Root);
                float iconSize = 56f;
                MakeMedallion(row.Label, (SoulBind.Core.Element)e, iconSize, (LabelColumn - iconSize) * 0.5f, 18f);
                TMP_Text name = UiKit.Label(row.Label, "Name", ElementNames[e], 16f, UiKit.InterBold,
                    CardView.GetElementColor((SoulBind.Core.Element)e));
                FitOneLine(name, 11f, 16f);
                UiKit.At(name.rectTransform, 0f, 18f + iconSize + 6f, LabelColumn, 24f);

                row.Strip = CreateRect("Strip", row.Root);
                row.Top = CreateRect("RaisedCard", row.Strip);
                Stretch(row.Top);
                _rows[e] = row;
            }
        }

        // The element's medallion art, or a coloured disc with its first letter when there's no art.
        // Same source as PlayQueue's combo chips (CardArtLibrary.GetElement).
        private static void MakeMedallion(RectTransform parent, SoulBind.Core.Element element, float size,
            float x, float y)
        {
            CardArtLibrary art = CardArtLibrary.Current;
            Sprite sprite = art != null ? art.GetElement(element) : null;
            if (sprite != null)
            {
                RectTransform icon = CreateRect("Medallion", parent);
                UiKit.At(icon, x, y, size, size);
                Image image = icon.gameObject.AddComponent<Image>();
                image.sprite = sprite;
                image.preserveAspect = true;
                image.raycastTarget = false;
                return;
            }
            RectTransform disc = UiKit.Circle(parent, "Medallion", size,
                CardView.GetElementColor(element), UiKit.GoldLine, 2f);
            UiKit.At(disc, x, y, size, size);
            TMP_Text letter = UiKit.Label(disc, "Initial", ElementNames[(int)element].Substring(0, 1),
                size * 0.5f, UiKit.InterBold, UiKit.PlayText);
            Stretch(letter.rectTransform);
        }

        private void BuildCloseButton()
        {
            RectTransform close = CreateRect("Close", _panel);
            close.anchorMin = close.anchorMax = close.pivot = new Vector2(1f, 1f);
            close.anchoredPosition = new Vector2(-16f, -16f);
            close.sizeDelta = new Vector2(52f, 52f);
            close.gameObject.AddComponent<Image>().color = GothicTheme.ButtonColor;
            Button closeButton = close.gameObject.AddComponent<Button>();
            closeButton.onClick.AddListener(Close);
            TMP_Text label = CreateText("Label", close, 28f, GothicTheme.GoldBright, true);
            Stretch(label.rectTransform);
            TextOutline.FindLabel(close).text = "X";
            GothicTheme.StyleButton(closeButton);
            SoulBind.Managers.UiSounds.Mute(closeButton); // Close plays its own sound
        }

        // One deck card: a cell that catches the pointer, holding a visual that lifts, holding the card.
        private DiscardCardCell CreateCell()
        {
            // Made under the (active) panel so the card's own setup runs. BuildCells
            // moves it to its row straight away.
            RectTransform cellRect = CreateRect("Cell", _panel);
            Image hit = cellRect.gameObject.AddComponent<Image>();
            hit.color = Color.clear; // invisible, but still takes hover and taps
            DiscardCardCell cell = cellRect.gameObject.AddComponent<DiscardCardCell>();
            cell.Owner = this;
            cell.Rect = cellRect;

            // The card art must not catch the pointer, or the cell below would never see it.
            cell.Visual = CreateRect("Visual", cellRect);
            CanvasGroup group = cell.Visual.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            cell.Visual.anchorMin = cell.Visual.anchorMax = cell.Visual.pivot = new Vector2(0f, 0f);
            cell.Visual.anchoredPosition = Vector2.zero;

            cell.Card = CreateDisplayCard(cell.Visual);
            RectTransform rect = cell.Card.Rect;
            cell.CardRect = rect;

            // The muting layer sits on the card itself, so it scales with it and follows its round corners.
            RectTransform shade = CreateRect("Muted", rect);
            Stretch(shade);
            cell.Overlay = shade.gameObject.AddComponent<Image>();
            cell.Overlay.color = MutedColor;
            cell.Overlay.raycastTarget = false;
            UiKit.Round(cell.Overlay, rect.rect.width * CardBody.CornerShare);
            shade.SetAsLastSibling();
            return cell;
        }

        private CardView CreateDisplayCard(RectTransform parent)
        {
            CardView card = Instantiate(_cardPrefab, parent);
            RectTransform rect = card.Rect;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.localRotation = Quaternion.identity;
            card.SetSelected(false);
            card.SetGloss(false);
            card.SetDimmed(false);
            card.gameObject.SetActive(true);
            return card;
        }

        // ---------- Helpers ----------

        // Creates a child RectTransform on the parent's layer.
        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        // Creates a centred TextMeshPro label.
        private static TMP_Text CreateText(string name, Transform parent, float size, Color color, bool title)
        {
            TextMeshProUGUI text = CreateRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            UiKit.ApplyTypography(text, title);
            return text;
        }

        // One line of text that shrinks (between min and max size) instead of wrapping or spilling out.
        private static void FitOneLine(TMP_Text text, float min, float max)
        {
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.enableAutoSizing = true;
            text.fontSizeMin = min;
            text.fontSizeMax = max;
        }

        // Stretches a rect to fill its parent.
        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }

    /// <summary>
    /// One card slot in a DiscardViewer row. Hovering it (mouse) or tapping it (touch) raises the card
    /// above its neighbours. Lives in this file because only the viewer uses it.
    /// </summary>
    internal sealed class DiscardCardCell : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerClickHandler
    {
        internal DiscardViewer Owner;
        internal RectTransform Rect;
        internal RectTransform Visual;
        internal CardView Card;
        internal RectTransform CardRect;
        internal Image Overlay;   // dark layer over the card while it is not in the discard pile
        internal ArcanaId Id;
        internal int Copy;        // which copy of the card this is (copy 0 lights first)

        private static bool IsTouch(PointerEventData eventData) =>
            eventData is ExtendedPointerEventData pointer && pointer.pointerType == UIPointerType.Touch;

        // A finger press also sends "enter", so touch is handled on tap instead.
        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!IsTouch(eventData))
                Owner.SetRaised(this);
        }

        // On touch the card stays raised after the finger lifts, until another card is tapped.
        public void OnPointerExit(PointerEventData eventData)
        {
            if (!IsTouch(eventData))
                Owner.ClearRaised(this);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (IsTouch(eventData))
                Owner.SetRaised(this);
        }
    }
}
