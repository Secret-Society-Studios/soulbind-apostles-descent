using System;
using SoulBind.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    // Inside the namespace, so it wins over the old SoulBind.Element in Card.cs.
    using Element = SoulBind.Core.Element;

    /// <summary>
    /// The How to Play popup, opened from main-menu Settings or the match's Menu.
    /// Six pages (Goal, Turn, Stats, Tiles, Elements, Cards): a tab strip on top, a picture box,
    /// a short caption, and Close / page dots / Next underneath. Each picture is a small animated scene
    /// (HelpPopupScenes.cs builds it, HelpPopupAnimations.cs plays it) made from the game's own art and
    /// falls back to drawn shapes, piece by piece, when a slot is empty.
    /// Built at runtime under the canvas it is opened on, once, and reused.
    /// Every number comes from GameConstants, ElementCombo and CardCatalog, so the text stays true.
    /// </summary>
    public sealed partial class HelpPopup : MonoBehaviour
    {
        // Sizes in canvas pixels (the canvas is 1920 x 1080).
        private const float BoxWidth = 1160f;
        private const float BoxHeight = 760f;
        private const float Margin = 60f;
        private const float ContentWidth = BoxWidth - 2f * Margin; // 1040
        private const float TabHeight = 56f;
        private const float PictureTop = 96f;
        private const float PictureHeight = 380f;
        private const float CaptionTop = 492f;
        private const float CaptionHeight = 130f;
        private const float FooterTop = 650f;
        private const float FooterHeight = 64f;
        private const int LitPips = 5; // how many pips the Turn picture shows as still unspent

        private static readonly string[] TabNames = { "GOAL", "TURN", "STATS", "TILES", "ELEMENTS", "CARDS" };
        private static readonly string[] ElementNames = { "RADIANCE", "CELESTE", "CRIMSON", "NOCTURNE" };

        // The board's own tile colours (BoardView's defaults), so the Tiles picture matches the map.
        private static readonly Color HealColor = new Color(0.90f, 0.40f, 0.45f);
        private static readonly Color PurifyColor = new Color(0.50f, 0.75f, 0.95f);
        private static readonly Color SoulColor = new Color(1f, 0.55f, 0.15f); // matches BoardView.soulTileColor

        private static readonly Color StoneColor = new Color(0.42f, 0.40f, 0.38f);
        private static readonly Color StoneSide = new Color(0.22f, 0.20f, 0.19f);
        private static readonly Color DimDot = new Color(UiKit.Line.r, UiKit.Line.g, UiKit.Line.b, 1f);

        private readonly Image[] _tabFills = new Image[6];
        private readonly TMP_Text[] _tabLabels = new TMP_Text[6];
        private readonly Image[] _dots = new Image[6];
        private readonly RectTransform[] _pages = new RectTransform[6];
        private readonly CanvasGroup[] _groups = new CanvasGroup[6];
        private string[] _captions;
        private TMP_Text _caption;
        private TMP_Text _nextLabel;
        private int _page;

        /// <summary>Opens the popup on this canvas (made the first time), always on the Goal page.</summary>
        public static void Open(Transform canvasRoot)
        {
            if (canvasRoot == null)
                return;
            Transform existing = canvasRoot.Find("HelpPopup");
            HelpPopup popup = existing != null ? existing.GetComponent<HelpPopup>() : Create(canvasRoot);
            // A popup just built is already active, so count it as closed.
            bool wasOpen = existing != null && existing.gameObject.activeSelf;
            if (!wasOpen)
                SoulBind.Managers.UiSounds.PopupOpen();
            popup.gameObject.SetActive(true);
            popup.transform.SetAsLastSibling();
            popup.ShowPage(0);
        }

        // Builds the popup once under the canvas.
        private static HelpPopup Create(Transform canvasRoot)
        {
            RectTransform rect = UiKit.CreateRect("HelpPopup", canvasRoot);
            UiKit.Stretch(rect);
            // Over the play queue, name plates and hand, which have their own canvases. 505, not the default 500:
            // the match Menu it opens from is also 500, and on a tie the Menu drew on top of the help pages.
            // Settings (510) and the leave confirmation (520) still go over it.
            UiKit.OnTop(rect.gameObject, 505);
            HelpPopup popup = rect.gameObject.AddComponent<HelpPopup>();
            popup.Build(rect);
            return popup;
        }

        // ---------- Pages and buttons ----------

        // Shows one page: lights its tab and dot, swaps the picture and the caption.
        private void ShowPage(int index)
        {
            _page = Mathf.Clamp(index, 0, _pages.Length - 1);
            for (int i = 0; i < _pages.Length; i++)
            {
                bool on = i == _page;
                _pages[i].gameObject.SetActive(on);
                _tabFills[i].color = on ? UiKit.Gold : UiKit.Raised;
                _tabLabels[i].color = on ? UiKit.PlayText : UiKit.Soft;
                _dots[i].color = on ? UiKit.Gold : DimDot;
            }
            _caption.text = _captions[_page];
            _nextLabel.text = _page == _pages.Length - 1 ? "DONE" : "NEXT";
            RestartAnimation(); // the page's demonstration plays from its first frame (HelpPopupAnimations.cs)
        }

        // Goes to the next page, or closes after the last one.
        private void Next()
        {
            if (_page >= _pages.Length - 1)
                Close();
            else
                ShowPage(_page + 1);
        }

        // Hides the popup. Escape is handled by MatchOverlay, which looks for this object by name.
        private void Close()
        {
            if (gameObject.activeSelf)
                SoulBind.Managers.UiSounds.PopupClose();
            gameObject.SetActive(false);
        }

        // ---------- Building ----------

        private void Build(RectTransform root)
        {
            // Dims the screen and catches every tap behind the box.
            Image dim = root.gameObject.AddComponent<Image>();
            dim.color = UiKit.Scrim;
            dim.raycastTarget = true;

            RectTransform box = UiKit.Box(root, "Box", UiKit.Panel, UiKit.GoldLine, 14f, 2f);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            box.anchoredPosition = Vector2.zero;
            box.sizeDelta = new Vector2(BoxWidth, BoxHeight);

            BuildTabs(box);

            RectTransform picture = UiKit.Box(box, "Picture", UiKit.Inset, UiKit.GoldLine, 4f, 2f);
            UiKit.At(picture, Margin, PictureTop, ContentWidth, PictureHeight);

            _captions = new[]
            {
                $"COLLECT {GameConstants.SoulsToAwaken} SOULS TO AWAKEN, THEN REACH THE ASCENSION HEX. OR BE THE LAST APOSTLE STANDING.",
                $"SPEND CAPACITY TO MOVE ({GameConstants.MoveCapacityCost} PER STEP), PLAY CARDS AND ATTACK. CAPACITY GROWS EVERY PHASE: {GameConstants.Phase1Capacity} · {GameConstants.Phase2To3Capacity} · {GameConstants.Phase4PlusCapacity}.",
                $"VESSEL IS YOUR HEALTH. SOULS WIN THE GAME. CORRUPTION HURTS: -{GameConstants.CorruptedDamage} VESSEL A TURN FROM {GameConstants.CorruptionThreshold}, -{GameConstants.SevereCorruptionDamage} FROM {GameConstants.SevereCorruptionThreshold}.",
                "STEP ON TILES TO HEAL, CLEANSE OR GAIN SOULS. THEY RETURN EVERY PHASE.",
                $"PLAY {ElementCombo.CardsNeeded} CARDS OF THE SAME ELEMENT IN ONE TURN TO TRIGGER ITS COMBO.",
                "EACH CARD HAS ITS OWN POWER. TAP A CARD IN GAME TO READ IT.",
            };

            Action<RectTransform>[] builders = { BuildGoal, BuildTurn, BuildStats, BuildTiles, BuildElements, BuildCards };
            for (int i = 0; i < builders.Length; i++)
            {
                RectTransform page = UiKit.Stretch(UiKit.CreateRect("Page" + TabNames[i], picture));
                builders[i](page);
                // One group per page, so a whole scene can fade out and in at the loop's seam (HelpPopupAnimations.cs).
                _groups[i] = page.gameObject.AddComponent<CanvasGroup>();
                _pages[i] = page;
            }

            _caption = UiKit.Label(box, "Caption", "", 26f, UiKit.Display, UiKit.Soft, TextAlignmentOptions.TopLeft);
            UiKit.At(_caption.rectTransform, Margin, CaptionTop, ContentWidth, CaptionHeight);
            _caption.enableAutoSizing = true;
            _caption.fontSizeMin = 18f;
            _caption.fontSizeMax = 26f;
            _caption.lineSpacing = 6f;

            BuildFooter(box);
        }

        // The six tabs, equal width, with a thin gold line between them.
        private void BuildTabs(RectTransform box)
        {
            float width = ContentWidth / TabNames.Length;
            for (int i = 0; i < TabNames.Length; i++)
            {
                int index = i;
                RectTransform tab = UiKit.CreateRect("Tab" + TabNames[i], box);
                UiKit.At(tab, Margin + i * width, 20f, width, TabHeight);
                Image fill = tab.gameObject.AddComponent<Image>();
                fill.raycastTarget = true;
                Button button = tab.gameObject.AddComponent<Button>();
                button.targetGraphic = fill;
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => ShowPage(index));
                _tabFills[i] = fill;

                TMP_Text label = UiKit.Label(tab, "Label", TabNames[i], 20f, UiKit.Display, UiKit.Soft);
                UiKit.Stretch(label.rectTransform, 2f);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                _tabLabels[i] = label;

                if (i > 0)
                {
                    RectTransform line = UiKit.CreateRect("Separator" + i, box);
                    UiKit.At(line, Margin + i * width - 1f, 20f, 2f, TabHeight);
                    Image lineImage = line.gameObject.AddComponent<Image>();
                    lineImage.color = UiKit.GoldLine;
                    lineImage.raycastTarget = false;
                }
            }
        }

        // Close on the left, the page dots in the middle, Next (or Done) on the right.
        private void BuildFooter(RectTransform box)
        {
            TMP_Text close = UiKit.Button(box, "Close", "CLOSE", UiKit.ButtonStyle.Secondary, Close, 24f);
            SoulBind.Managers.UiSounds.Mute(close.transform.parent.GetComponent<Button>()); // Close plays its own sound
            UiKit.At((RectTransform)close.transform.parent, Margin, FooterTop, 200f, FooterHeight);

            TMP_Text next = UiKit.Button(box, "Next", "NEXT", UiKit.ButtonStyle.Primary, Next, 24f);
            UiKit.At((RectTransform)next.transform.parent, BoxWidth - Margin - 200f, FooterTop, 200f, FooterHeight);
            _nextLabel = next;

            const float dot = 18f;
            const float gap = 16f;
            float rowWidth = _dots.Length * dot + (_dots.Length - 1) * gap;
            float left = (BoxWidth - rowWidth) / 2f;
            for (int i = 0; i < _dots.Length; i++)
            {
                RectTransform rect = UiKit.CreateRect("Dot" + (i + 1), box);
                UiKit.At(rect, left + i * (dot + gap), FooterTop + (FooterHeight - dot) / 2f, dot, dot);
                Image image = rect.gameObject.AddComponent<Image>();
                image.raycastTarget = false;
                _dots[i] = image;
            }
        }


        // The fallback mark on a tile: a plus, a four-point star, or the Souls icon. Scale 1 fits a 190 px hex.
        private static void DrawTileIcon(RectTransform page, int kind, float x, float y, float scale = 1f)
        {
            Color mark = UiKit.Text;
            if (kind == 0)
            {
                Block(page, "PlusV", mark, x, y, 22f * scale, 78f * scale);
                Block(page, "PlusH", mark, x, y, 78f * scale, 22f * scale);
            }
            else if (kind == 1)
            {
                Block(page, "StarV", mark, x, y, 12f * scale, 88f * scale);
                Block(page, "StarH", mark, x, y, 88f * scale, 12f * scale);
                Block(page, "StarCore", mark, x, y, 36f * scale, 36f * scale, 45f);
            }
            else
            {
                Sprite soul = UiSkin.Current != null ? UiSkin.Current.ApostleHudSoulIcon : null;
                Icon(page, "SoulMark", soul, mark, x, y, 84f * scale);
            }
        }

        // A card made of shapes: a dark face, a gold edge, and an optional name.
        private static RectTransform DrawnCard(RectTransform parent, string name, float x, float y, float w, float h, string label)
        {
            RectTransform card = UiKit.Box(parent, name, UiKit.Raised, UiKit.Gold, 8f, 3f);
            Put(card, x, y, w, h);
            if (!string.IsNullOrEmpty(label))
            {
                TMP_Text text = UiKit.Label(card, "Label", label, 20f, UiKit.Display, UiKit.Text);
                UiKit.Stretch(text.rectTransform, 8f);
            }
            return card;
        }

        // ---------- Drawing helpers (positions are the middle of the shape, from the page's middle, y up) ----------

        private static RectTransform Put(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        // A label, centred at x, y.
        private static TMP_Text Text(RectTransform parent, string name, string text, float size, Color color,
            float x, float y, float w, float h)
        {
            TMP_Text label = UiKit.Label(parent, name, text, size, UiKit.Display, color);
            Put(label.rectTransform, x, y, w, h);
            return label;
        }

        // A sprite that keeps its shape (pixel art must not be stretched).
        private static RectTransform Pic(RectTransform parent, string name, Sprite sprite, Color color,
            float x, float y, float w, float h)
        {
            RectTransform rect = UiKit.CreateRect(name, parent);
            Put(rect, x, y, w, h);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        // The sprite if the slot has one, otherwise a plain coloured disc.
        private static RectTransform Icon(RectTransform parent, string name, Sprite sprite, Color fallback,
            float x, float y, float size)
        {
            if (sprite != null)
                return Pic(parent, name, sprite, Color.white, x, y, size, size);
            RectTransform dot = UiKit.Circle(parent, name, size * 0.7f, fallback, Color.clear, 0f);
            Put(dot, x, y, size * 0.7f, size * 0.7f);
            return dot;
        }

        // A flat coloured rectangle, optionally turned.
        private static RectTransform Block(RectTransform parent, string name, Color color,
            float x, float y, float w, float h, float angle = 0f)
        {
            RectTransform rect = UiKit.CreateRect(name, parent);
            Put(rect, x, y, w, h);
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        // A drawn hex tile with a darker edge under it.
        private static HexShape Hex(RectTransform parent, string name, Color fill, Color side,
            float x, float y, float w, float h, float depth)
        {
            RectTransform rect = UiKit.CreateRect(name, parent);
            Put(rect, x, y, w, h);
            HexShape hex = rect.gameObject.AddComponent<HexShape>();
            hex.color = fill;
            hex.SideColor = side;
            hex.Depth = depth;
            // Pointy-top, like the board's tiles (BoardView) and the mock-up.
            hex.FlatTop = false;
            hex.raycastTarget = false;
            return hex;
        }
    }
}
