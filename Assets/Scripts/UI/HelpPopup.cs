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
    /// a short caption, and Close / page dots / Next underneath. Each picture is drawn from the
    /// game's own art slots and falls back to drawn shapes when a slot is empty.
    /// Built at runtime under the canvas it is opened on, once, and reused.
    /// Every number comes from GameConstants, ElementCombo and CardCatalog, so the text stays true.
    /// </summary>
    public sealed class HelpPopup : MonoBehaviour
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
        private static readonly Color SoulColor = new Color(0.68f, 0.45f, 0.90f);

        private static readonly Color StoneColor = new Color(0.42f, 0.40f, 0.38f);
        private static readonly Color StoneSide = new Color(0.22f, 0.20f, 0.19f);
        private static readonly Color DimDot = new Color(UiKit.Line.r, UiKit.Line.g, UiKit.Line.b, 1f);

        private readonly Image[] _tabFills = new Image[6];
        private readonly TMP_Text[] _tabLabels = new TMP_Text[6];
        private readonly Image[] _dots = new Image[6];
        private readonly RectTransform[] _pages = new RectTransform[6];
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
            popup.gameObject.SetActive(true);
            popup.transform.SetAsLastSibling();
            popup.ShowPage(0);
        }

        // Builds the popup once under the canvas.
        private static HelpPopup Create(Transform canvasRoot)
        {
            RectTransform rect = UiKit.CreateRect("HelpPopup", canvasRoot);
            UiKit.Stretch(rect);
            UiKit.OnTop(rect.gameObject); // over the play queue, name plates and hand, which have their own canvases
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
        private void Close() => gameObject.SetActive(false);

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

        // ---------- Page 1: Goal ----------

        private void BuildGoal(RectTransform page)
        {
            Sprite soul = UiSkin.Current != null ? UiSkin.Current.ApostleHudSoulIcon : null;
            TMP_Text number = Text(page, "Souls", $"{GameConstants.SoulsToAwaken}", 130f, UiKit.GoldBright, 50f, 120f, 340f, 150f);
            number.textWrappingMode = TextWrappingModes.NoWrap;
            Icon(page, "SoulIcon", soul, UiKit.Gold, -150f, 120f, 110f);

            // The route: Apostle on a stone hex, a dotted line, the gold Ascension hex.
            const float rowY = -60f;
            Hex(page, "StartHex", StoneColor, StoneSide, -340f, rowY, 170f, 150f, 22f);
            AvatarSkin avatar = AvatarSkin.Current;
            Sprite idle = avatar != null && avatar.Idle != null && avatar.Idle.Length > 0 ? avatar.Idle[0] : null;
            if (idle != null)
                Pic(page, "Apostle", idle, Color.white, -340f, rowY + 34f, 128f, 128f);
            else
                Block(page, "ApostleDot", UiKit.Soft, -340f, rowY + 30f, 40f, 70f);

            const int dots = 13;
            for (int i = 0; i < dots; i++)
                Block(page, "Trail" + i, UiKit.Gold, -230f + i * (460f / (dots - 1)), rowY, 12f, 12f);

            Hex(page, "AscensionHex", UiKit.Gold, UiKit.PlayFill, 340f, rowY, 170f, 150f, 22f);

            Text(page, "StartLabel", "START", 22f, UiKit.Soft, -340f, -165f, 260f, 34f);
            Text(page, "AscensionLabel", "ASCENSION HEX", 22f, UiKit.GoldBright, 340f, -165f, 300f, 34f);
        }

        // ---------- Page 2: Turn ----------

        private void BuildTurn(RectTransform page)
        {
            UiSkin skin = UiSkin.Current;
            Sprite lit = skin != null ? skin.CapacityPipLit : null;
            Sprite spent = skin != null ? skin.CapacityPipSpent : null;
            const float pip = 52f;
            const float gap = 16f;
            int count = GameConstants.Phase1Capacity;
            float left = -(count * pip + (count - 1) * gap) / 2f + pip / 2f;
            for (int i = 0; i < count; i++)
            {
                bool on = i < LitPips;
                Sprite sprite = on ? lit : spent;
                float x = left + i * (pip + gap);
                if (sprite != null)
                    Pic(page, "Pip" + i, sprite, Color.white, x, 120f, pip, pip);
                else
                    Block(page, "Pip" + i, on ? UiKit.Gold : UiKit.Raised, x, 120f, pip * 0.8f, pip * 0.8f);
            }

            // Three steps of a turn, with "+" between them.
            const float iconY = -35f;
            const float iconSize = 112f; // 7 x the 16 px sword, so the pixels stay square
            BuildChevrons(page, -300f, iconY, iconSize);

            CardArtLibrary art = CardArtLibrary.Current;
            Sprite back = art != null ? art.Back : null;
            if (back != null)
                Pic(page, "PlayIcon", back, Color.white, 0f, iconY, iconSize * 0.75f, iconSize);
            else
                DrawnCard(page, "PlayIcon", 0f, iconY, iconSize * 0.75f, iconSize, null);

            Sprite sword = EffectIcons.Get(ArcanaEffect.Slash);
            if (sword != null)
                Pic(page, "AttackIcon", sword, Color.white, 300f, iconY, iconSize, iconSize);
            else
                Block(page, "AttackIcon", UiKit.SevereCorruption, 300f, iconY, 24f, iconSize);

            Text(page, "Plus1", "+", 64f, UiKit.Gold, -150f, iconY, 70f, 90f);
            Text(page, "Plus2", "+", 64f, UiKit.Gold, 150f, iconY, 70f, 90f);
            Text(page, "MoveLabel", "MOVE", 28f, UiKit.Text, -300f, -130f, 260f, 40f);
            Text(page, "PlayLabel", "PLAY", 28f, UiKit.Text, 0f, -130f, 260f, 40f);
            Text(page, "AttackLabel", "ATTACK", 28f, UiKit.Text, 300f, -130f, 260f, 40f);
        }

        // A double chevron pointing right, drawn from four bars, in place of an arrow sprite.
        private static void BuildChevrons(RectTransform page, float cx, float cy, float size)
        {
            float arm = size * 0.5f;
            float rise = size * 0.17f;
            for (int c = 0; c < 2; c++)
            {
                float x = cx + (c - 0.5f) * size * 0.42f;
                // A tall bar turned 45 degrees each way makes the two arms of a ">".
                Block(page, "Chevron" + c + "Up", UiKit.Gold, x, cy + rise, 16f, arm, 45f);
                Block(page, "Chevron" + c + "Down", UiKit.Gold, x, cy - rise, 16f, arm, -45f);
            }
        }

        // ---------- Page 3: Stats ----------

        private void BuildStats(RectTransform page)
        {
            UiSkin skin = UiSkin.Current;
            Column(page, 0, -340f, skin != null ? skin.ApostleHudHeart : null, UiKit.Vessel,
                "VESSEL", $"{GameConstants.StartingVessel} AT START");
            Column(page, 1, 0f, skin != null ? skin.ApostleHudSoulIcon : null, UiKit.Gold,
                "SOULS", $"{GameConstants.SoulsToAwaken} TO AWAKEN");
            Column(page, 2, 340f, skin != null ? skin.ApostleHudCorruptionIcon : null, UiKit.Corruption,
                "CORRUPTION", $"{GameConstants.CorruptionThreshold} AND {GameConstants.SevereCorruptionThreshold} CHANGE YOU");
        }

        // One stat: a big icon (or a coloured dot when the slot is empty), a bold name, a soft line.
        private void Column(RectTransform page, int index, float x, Sprite icon, Color color, string name, string line)
        {
            Icon(page, "StatIcon" + index, icon, color, x, 55f, 130f);
            Text(page, "StatName" + index, name, 38f, UiKit.Text, x, -50f, 320f, 56f);
            Text(page, "StatLine" + index, line, 22f, UiKit.Soft, x, -115f, 320f, 80f);
        }

        // ---------- Page 4: Tiles ----------

        private void BuildTiles(RectTransform page)
        {
            // The sprites live on the BoardView, which may not exist (the main menu has none).
            BoardView board = FindAnyObjectByType<BoardView>();
            SpecialTileType[] types = { SpecialTileType.Heal, SpecialTileType.Purify, SpecialTileType.Soul };
            Color[] colors = { HealColor, PurifyColor, SoulColor };
            string[] names = { "HEAL", "PURIFY", "SOUL" };
            string[] lines =
            {
                $"+{GameConstants.HealTileAmount} VESSEL",
                $"-{GameConstants.PurifyTileAmount} CORRUPTION",
                $"+{GameConstants.SoulTileAmount} SOULS",
            };

            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 340f;
                Color side = new Color(colors[i].r * 0.5f, colors[i].g * 0.5f, colors[i].b * 0.5f, 1f);
                Hex(page, "Tile" + names[i], colors[i], side, x, 65f, 190f, 170f, 24f);

                Sprite art = board != null ? board.SpecialArt(types[i]) : null;
                if (art != null)
                    Pic(page, "TileArt" + names[i], art, Color.white, x, 78f, 110f, 110f);
                else
                    DrawTileIcon(page, i, x, 78f);

                Text(page, "TileName" + i, names[i], 34f, UiKit.Text, x, -55f, 320f, 50f);
                Text(page, "TileLine" + i, lines[i], 22f, UiKit.Soft, x, -105f, 320f, 40f);
            }
            Text(page, "TileReturn", "RETURN EVERY PHASE", 22f, UiKit.Gold, 0f, -160f, 600f, 36f);
        }

        // The fallback mark on a tile: a plus, a four-point star, or the Souls icon.
        private static void DrawTileIcon(RectTransform page, int kind, float x, float y)
        {
            Color mark = UiKit.Text;
            if (kind == 0)
            {
                Block(page, "PlusV", mark, x, y, 22f, 78f);
                Block(page, "PlusH", mark, x, y, 78f, 22f);
            }
            else if (kind == 1)
            {
                Block(page, "StarV", mark, x, y, 12f, 88f);
                Block(page, "StarH", mark, x, y, 88f, 12f);
                Block(page, "StarCore", mark, x, y, 36f, 36f, 45f);
            }
            else
            {
                Sprite soul = UiSkin.Current != null ? UiSkin.Current.ApostleHudSoulIcon : null;
                Icon(page, "SoulMark", soul, mark, x, y, 84f);
            }
        }

        // ---------- Page 5: Elements ----------

        private void BuildElements(RectTransform page)
        {
            string[] lines =
            {
                $"SHIELD +{ElementCombo.RadianceShield} DEF",
                $"CLEANSE -{ElementCombo.CelesteCorruptionReduction}",
                $"SHARPEN +{ElementCombo.CrimsonAttack} ATK",
                $"CURSE +{ElementCombo.NocturneCorruption}",
            };
            CardArtLibrary art = CardArtLibrary.Current;
            const float step = 250f;
            for (int i = 0; i < ElementCombo.ElementCount && i < ElementNames.Length; i++)
            {
                var element = (Element)i;
                float x = (i - 1.5f) * step;
                Color color = CardView.GetElementColor(element);
                Sprite medal = art != null ? art.GetElement(element) : null;
                if (medal != null)
                {
                    Pic(page, "Medal" + i, medal, Color.white, x, 70f, 130f, 130f);
                }
                else
                {
                    RectTransform dot = UiKit.Circle(page, "Medal" + i, 120f, color, UiKit.Gold, 3f);
                    Put(dot, x, 70f, 120f, 120f);
                }
                Text(page, "ElementName" + i, ElementNames[i], 26f, color, x, -25f, step - 10f, 44f);
                Text(page, "ElementLine" + i, lines[i], 18f, UiKit.Soft, x, -75f, step - 10f, 60f);
            }
            Text(page, "Combo", $"{ElementCombo.CardsNeeded} OF A KIND = COMBO", 30f, UiKit.GoldBright, 0f, -150f, 900f, 50f);
        }

        // ---------- Page 6: Cards ----------

        private void BuildCards(RectTransform page)
        {
            // Counted from the catalog so a new card never leaves this number stale.
            Text(page, "Count", $"{CardCatalog.All.Count} ARCANA", 76f, UiKit.GoldBright, 0f, 135f, 800f, 100f);

            CardArtLibrary art = CardArtLibrary.Current;
            Sprite back = art != null ? art.Back : null;
            // Outer cards sit a little lower and lean away from the middle, like a hand held open.
            float[] xs = { -270f, -135f, 135f, 270f };
            float[] ys = { -85f, -70f, -70f, -85f };
            float[] angles = { 16f, 8f, -8f, -16f };
            for (int i = 0; i < xs.Length; i++)
                Card(page, "Fan" + i, back, xs[i], ys[i], 130f, 182f, angles[i], null);

            Sprite fool = art != null ? art.GetFront(ArcanaId.Fool) : null;
            Card(page, "Fool", fool, 0f, -60f, 156f, 218f, 0f, CardCatalog.Get(ArcanaId.Fool).Name.ToUpperInvariant());
        }

        // One card: its art if there is some, otherwise a drawn card (with a name on it, if given).
        private static void Card(RectTransform page, string name, Sprite sprite, float x, float y, float w, float h,
            float angle, string fallbackName)
        {
            RectTransform rect;
            if (sprite != null)
                rect = Pic(page, name, sprite, Color.white, x, y, w, h);
            else
                rect = DrawnCard(page, name, x, y, w, h, fallbackName);
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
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
        private static void Icon(RectTransform parent, string name, Sprite sprite, Color fallback,
            float x, float y, float size)
        {
            if (sprite != null)
            {
                Pic(parent, name, sprite, Color.white, x, y, size, size);
                return;
            }
            RectTransform dot = UiKit.Circle(parent, name, size * 0.7f, fallback, Color.clear, 0f);
            Put(dot, x, y, size * 0.7f, size * 0.7f);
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
