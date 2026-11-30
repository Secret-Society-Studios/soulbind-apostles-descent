using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// The look from the SoulBind UI Screens design canvas, in one place: the colours, the two
    /// fonts (Silkscreen for main text, Playfair Display SC for buttons), rounded panels with a
    /// thin border, and the four button styles. Menus build themselves from these helpers.
    /// Positions are in design pixels on a 1280 x 720 frame (see CreateFrame), measured from the
    /// frame's top-left corner, so numbers can be copied straight from the design.
    /// </summary>
    public static class UiKit
    {
        // Keep the shared button frame around the supplied icon artwork.
        // Share of an icon-only button's size kept clear on each side by FramedIcon. The button art's frame
        // (outline, gold bevel, inner line) is 4 of its 16 px, about 25% of the height, and the art is scaled to
        // the button's height (PixelArtFit), so a fixed 14 px inset let icons run over the frame on 76-96 px buttons.
        public const float FramedIconInset = 0.28f;

        /// <summary>
        /// Adds an icon to a button. iconOnly hides the label. framed (with iconOnly) sizes the icon as a share of
        /// the button (FramedIconInset) instead of a fixed 14 px inset, so it stays inside the skin's frame at any size.
        /// </summary>
        public static void AddButtonIcon(TMP_Text label, Sprite sprite, bool iconOnly = false, bool framed = false)
        {
            if (label == null || sprite == null) return;
            var parent = (RectTransform)label.transform.parent;
            var rect = CreateRect("Icon", parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(10f, 0f);
            rect.sizeDelta = new Vector2(32f, 32f);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            if (iconOnly)
            {
                label.gameObject.SetActive(false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(14f, 14f);
                rect.offsetMax = new Vector2(-14f, -14f);
                if (framed)
                {
                    rect.anchorMin = new Vector2(FramedIconInset, FramedIconInset);
                    rect.anchorMax = new Vector2(1f - FramedIconInset, 1f - FramedIconInset);
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                }
            }
            else label.rectTransform.offsetMin = new Vector2(48f, label.rectTransform.offsetMin.y);
        }

        // ---------- Colours (from the design) ----------

        public static readonly Color Background = Hex(0x100F0D);
        public static readonly Color Panel = Hex(0x1C1B19);
        public static readonly Color Raised = Hex(0x2D2B27);
        public static readonly Color Inset = Hex(0x161513);
        // Settings switches: the off track and its knob (the on track is Gold, the on knob GoldBright).
        public static readonly Color SwitchOff = Hex(0x2A2722);
        public static readonly Color SwitchKnobOff = Hex(0x8C8272);
        // A disabled button's tint: grey with the warmth drawn out, so it reads as "off" and not just dimmer.
        public static readonly Color DisabledTint = new Color(0.5f, 0.5f, 0.5f, 1f);
        public const float DisabledAlpha = 0.4f;
        public static readonly Color Field = Hex(0x100F0E);
        public static readonly Color GoldLine = Hex(0x8A6D3B); // panel borders
        public static readonly Color BronzeLine = Hex(0x5A4628);
        public static readonly Color Line = Hex(0x6F675C);     // quiet borders and dividers; 3.1:1 on Panel so a control edge passes WCAG 1.4.11 (was 46413A, 1.7:1)
        public static readonly Color Gold = Hex(0xDBB261);
        public static readonly Color GoldBright = Hex(0xFFDB80);
        public static readonly Color Title = Hex(0xF2C766);
        public static readonly Color Link = Hex(0xF2D38A);
        public static readonly Color Text = Hex(0xF5EBD8);
        public static readonly Color Soft = Hex(0xD9C9A8);
        public static readonly Color Muted = Hex(0xB8AA92);
        public static readonly Color PlayFill = Hex(0xB8862E);
        public static readonly Color PlayText = Hex(0x1A1008);
        internal static readonly Color32 ButtonTextOutline = new Color32(12, 6, 11, 255);
        private static readonly Color ButtonLabelOutline = new Color32(30, 8, 6, 255);
        public static readonly Color ReadyFill = Hex(0x1F3A2A);
        public static readonly Color ReadyText = Hex(0x8FE0A8);
        public static readonly Color OpenFill = Hex(0x262420);
        // Connection quality in the online stats label: good, fair, poor.
        public static readonly Color PingGood = Hex(0x8FE0A8);
        public static readonly Color PingFair = Hex(0xF2C766);
        public static readonly Color PingPoor = Hex(0xFF6B5E);
        public static readonly Color Scrim = new Color(0f, 0f, 0f, 0.7f);
        public static readonly Color Vessel = new Color(0.90f, 0.40f, 0.45f);
        // Lightened from 8C4DB3 (3.1:1 on Panel) to B57FD6 (5.7:1 on Panel, 4.7:1 on Raised) so Corruption text passes 4.5:1.
        public static readonly Color Corruption = Hex(0xB57FD6);
        public static readonly Color SevereCorruption = new Color(0.85f, 0.15f, 0.30f);
        // Edge flash and body tint when a heavy Strike lands. Warmer and brighter than Vessel so it reads as a hit.
        public static readonly Color HitFlash = new Color(1f, 0.30f, 0.34f);
        // Hot white-gold for the hit slash arc and sparks (drawn additively, so they glow). Mix with GoldBright.
        public static readonly Color HitSpark = new Color(1f, 0.96f, 0.82f);

        // Opponent name plates ("gilded reliquary"): a sunken HP well with pips below it.
        public static readonly Color PlateOutline = Hex(0x0A0606);       // outer line and the well's dark border
        public static readonly Color HpTrack = Hex(0x2E0609);            // the empty part of the HP well
        public static readonly Color HpHighlight = Hex(0xFF7A88);        // 2 px lit edge on the HP fill
        public static readonly Color HpShade = Hex(0xA3182C);            // 2 px shaded edge on the HP fill
        public static readonly Color CorruptedHighlight = Hex(0xE6C2FF);
        public static readonly Color CorruptedShade = Hex(0x7A3FB8);
        public static readonly Color ShieldHighlight = Hex(0xE4F4FF);
        public static readonly Color ShieldShade = Hex(0x5A94BF);
        public static readonly Color PlateTick = new Color(0.04f, 0.024f, 0.024f, 0.55f); // a line every 10 HP
        public static readonly Color PipUnlit = Hex(0x2D2B27);
        public static readonly Color PipUnlitTop = Hex(0x3A3732);
        public static readonly Color PipCorruption = Hex(0x8E4FD6);
        public static readonly Color PipCorruptionTop = Hex(0xC57DF6);

        // Chrome tokens for the match HUD. These replace a family of slightly different near-blacks and one-off
        // glows that lived as literals in the views (Art Bible: new colours go here).
        public static readonly Color TrayDark = new Color(0.04f, 0.04f, 0.07f, 0.8f);       // hand trays
        public static readonly Color ChipBg = new Color32(22, 18, 24, 235);                  // queue panel and chips
        public static readonly Color ChipBgSolid = new Color32(22, 18, 24, 255);             // pile slots
        public static readonly Color PlateDark = new Color(0.07f, 0.06f, 0.05f, 0.85f);      // small label plates
        public static readonly Color PlateShade = new Color(0.04f, 0.03f, 0.07f, 0.55f);     // shade over a row
        public static readonly Color ChipInk = new Color(0.07f, 0.05f, 0.10f, 1f);           // dark text on a bright chip
        public static readonly Color TagPlate = new Color(0.08f, 0.06f, 0.10f, 0.92f);       // PRE-MOVE / COMBO tags
        public static readonly Color TurnGlow = new Color(1f, 0.80f, 0.42f, 1f);             // whose turn it is
        public static readonly Color DefenseGlow = new Color(0.45f, 0.70f, 1f, 1f);          // defence and shields
        public static readonly Color SwapMark = new Color(0.40f, 0.75f, 0.95f, 1f);
        public static readonly Color PurifyPurple = new Color(0.73f, 0.54f, 1f);             // Purify tile and pickups
        public static readonly Color Warn = new Color(0.95f, 0.30f, 0.25f, 1f);              // warnings and refusals
        public static readonly Color WarnDeep = new Color32(176, 55, 51, 255);              // End Turn in its last seconds
        public static readonly Color SpentDark = new Color(0.10f, 0.09f, 0.08f, 0.9f);       // used Capacity cells
        public static readonly Color InkDark = new Color(0.02f, 0.01f, 0.02f, 0.92f);        // elapsed-time ink
        public static readonly Color ShadeBlack = new Color(0f, 0f, 0f, 0.65f);
        public static readonly Color BubbleFill = new Color(0.96f, 0.92f, 0.85f, 0.97f);     // chat bubble paper
        public static readonly Color DimGrey = new Color(0.6f, 0.6f, 0.6f, 1f);              // off-turn hand tint
        public static readonly Color Pickable = new Color(0.55f, 0.20f, 0.45f, 0.95f);       // plate while choosing a target
        // A dark plate under text that sits straight on the board (the Ascension objective).
        public static readonly Color TextPlate = new Color(0.06f, 0.055f, 0.05f, 0.88f);

        // ---------- Phone HUD scale and readable text (1920 x 1080 match canvas) ----------

        /// <summary>
        /// One scale for the match HUD pieces drawn bigger on phones (tutorial card, hint callout, name plates).
        /// They used 1.1, 1.15 and 1.2, so neighbouring pieces looked unequal.
        /// </summary>
        public const float PhoneHudScale = 1.15f;
        /// <summary>The HUD scale on this device: the phone scale on phones, 1 elsewhere.</summary>
        public static float HudScale => Application.isMobilePlatform ? PhoneHudScale : 1f;

        /// <summary>
        /// Smallest font for gameplay-critical text on the 1920 x 1080 match canvas: 26 px on phones, 20 on desktop
        /// (the readable-text rule). Kit.Readable is for the 1280 menu frame; the HUD canvas is 1.5x finer, so it
        /// needs its own floor.
        /// </summary>
        public static float HudMinText => Application.isMobilePlatform ? 26f : 20f;

        /// <summary>A HUD font size raised to the HUD floor; bigger sizes stay.</summary>
        public static float HudReadable(float size) => Mathf.Max(size, HudMinText);

        /// <summary>The same floor for a label under a parent scaled by parentScale (its size is multiplied).</summary>
        public static float HudReadable(float size, float parentScale) =>
            Mathf.Max(size, Mathf.Ceil(HudMinText / Mathf.Max(0.1f, parentScale)));

        // Smallest touch target: 44 dp is 111 units on the 1920 HUD canvas and about 74 on the 1280 menu frame.
        public const float HudTouchMin = 111f;
        public const float MenuTouchMin = 74f;

        public enum ButtonStyle
        {
            Primary,   // dark fill with bright gold emphasis: the main action
            Secondary, // dark fill with a quiet border
            Ghost,     // no fill, quiet border, Inter
            Outline    // dark fill with a gold border: selected choices or supporting actions
        }

        // A colour from a 0xRRGGBB number.
        public static Color Hex(uint rgb) => new Color(
            ((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

        // ---------- Safe area ----------

        /// <summary>Insets from each screen edge to the safe area, in a rect's own units.</summary>
        public readonly struct SafeInsetValues
        {
            public readonly float Left, Right, Top, Bottom;
            public SafeInsetValues(float left, float right, float top, float bottom)
            {
                Left = left; Right = right; Top = top; Bottom = bottom;
            }
        }

        private static Rect _safeKey;
        private static int _safeW, _safeH;
        private static Vector2 _safeSize;
        private static SafeInsetValues _safeCached;
        private static bool _safeValid;

        /// <summary>
        /// How far the notch, rounded corners and gesture bars cut into the screen, converted into canvasSpace's
        /// units (a full-screen canvas root or the 1280 design frame). One cached answer replaces the maths each
        /// view repeated; it is recomputed only when the safe area, the resolution or the rect's size changes.
        /// </summary>
        public static SafeInsetValues SafeInsets(RectTransform canvasSpace)
        {
            int w = Screen.width, h = Screen.height;
            if (canvasSpace == null || w <= 0 || h <= 0)
                return default;
            Rect safe = Screen.safeArea;
            Vector2 size = canvasSpace.rect.size;
            if (_safeValid && safe == _safeKey && w == _safeW && h == _safeH && size == _safeSize)
                return _safeCached;
            float perX = size.x / w;
            float perY = size.y / h;
            _safeCached = new SafeInsetValues(
                safe.xMin * perX, (w - safe.xMax) * perX, (h - safe.yMax) * perY, safe.yMin * perY);
            _safeKey = safe; _safeW = w; _safeH = h; _safeSize = size; _safeValid = true;
            return _safeCached;
        }

        /// <summary>A child of parent stretched to the safe area: HUD and popups parented here stay clear of notches.</summary>
        public static RectTransform CreateSafeRoot(RectTransform parent)
        {
            RectTransform rect = CreateRect("SafeRoot", parent);
            SafeInsetValues inset = SafeInsets(parent);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset.Left, inset.Bottom);
            rect.offsetMax = new Vector2(-inset.Right, -inset.Top);
            return rect;
        }

        // ---------- Fonts ----------

        private static TMP_FontAsset _display;
        private static TMP_FontAsset _displayHeavy;
        private static TMP_FontAsset _inter;
        private static TMP_FontAsset _interSemiBold;
        private static TMP_FontAsset _interBold;
        private static TMP_FontAsset _buttonFont;
        private static bool _fontsLoaded;
        private static readonly Dictionary<int, Sprite> Fills = new Dictionary<int, Sprite>();
        private static readonly Dictionary<int, Sprite> Rings = new Dictionary<int, Sprite>();

        // Looked up again on every Play, even with domain reload turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _fontsLoaded = false;
            _safeValid = false;
            Fills.Clear();
            Rings.Clear();
        }

        /// <summary>Silkscreen Bold: titles and names. Null if the font is missing.</summary>
        public static TMP_FontAsset Display { get { LoadFonts(); return _display; } }
        /// <summary>Silkscreen Bold: the biggest titles.</summary>
        public static TMP_FontAsset DisplayHeavy { get { LoadFonts(); return _displayHeavy; } }
        /// <summary>Silkscreen Regular: body text. The legacy property name keeps existing views compatible.</summary>
        // NOTE: Inter, InterSemiBold and InterBold are legacy names. They all return Silkscreen (Regular or Bold),
        // not the Inter font; callers keep the old names until a rename pass.
        public static TMP_FontAsset Inter { get { LoadFonts(); return _inter; } }
        public static TMP_FontAsset InterSemiBold { get { LoadFonts(); return _interSemiBold; } }
        public static TMP_FontAsset InterBold { get { LoadFonts(); return _interBold; } }
        public static TMP_FontAsset ButtonFont { get { LoadFonts(); return _buttonFont; } }

        // The .ttf files in Resources/Fonts become TextMesh Pro fonts at runtime, so no font asset
        // has to be made by hand.
        private static void LoadFonts()
        {
            if (_fontsLoaded)
                return;
            _fontsLoaded = true;
            _inter = Make("Fonts/Silkscreen-Regular");
            _interBold = Make("Fonts/Silkscreen-Bold") ?? _inter;
            _interSemiBold = _interBold;
            _display = _interBold;
            _displayHeavy = _display;
            _buttonFont = Make("Fonts/PlayfairDisplaySC-Bold")
                ?? Make("Fonts/PlayfairDisplaySC-Regular") ?? _interSemiBold;
            AddFallbacks(_inter, _interBold, _buttonFont);
        }

        // Silkscreen and Playfair SC cover plain ASCII only, so accented names and symbols such as the middle dot,
        // arrows and the tick showed as boxes. Chain: the bundled Inter .ttf (a dynamic font asset, rasterised
        // on demand, wide Latin/Greek/Cyrillic coverage), then TMP's LiberationSans SDF from Essential Resources.
        private static void AddFallbacks(params TMP_FontAsset[] targets)
        {
            TMP_FontAsset inter = Make("Fonts/Inter-Regular");
            TMP_FontAsset liberation = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            var seen = new HashSet<TMP_FontAsset>();
            foreach (TMP_FontAsset target in targets)
            {
                if (target == null || !seen.Add(target))
                    continue;
                if (target.fallbackFontAssetTable == null)
                    target.fallbackFontAssetTable = new List<TMP_FontAsset>();
                if (inter != null && !target.fallbackFontAssetTable.Contains(inter))
                    target.fallbackFontAssetTable.Add(inter);
                if (liberation != null && !target.fallbackFontAssetTable.Contains(liberation))
                    target.fallbackFontAssetTable.Add(liberation);
            }
        }

        // Makes a TextMeshPro font from a font in Resources, or null when it is missing.
        private static TMP_FontAsset Make(string path)
        {
            Font font = Resources.Load<Font>(path);
            if (font == null)
                return null;
            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font);
            if (asset != null)
                asset.name = font.name;
            return asset;
        }

        // ---------- Readable text ----------

        /// <summary>
        /// The smallest font size for menu text, in design pixels. The readable-text rule is 26 effective px on
        /// phones and 20 on desktop on the 1920x1080 canvas, and the 1280x720 design frame is drawn 1.5x bigger
        /// than its numbers, so 17.5 and 13.5 design px come out at those sizes.
        /// </summary>
        public static float MinText => Application.isMobilePlatform ? 17.5f : 13.5f;

        /// <summary>A font size raised to the readable minimum; bigger sizes are left as they are.</summary>
        public static float Readable(float size) => Mathf.Max(size, MinText);

        // ---------- The design frame ----------

        /// <summary>
        /// A 1280 x 720 box in the middle of parent, scaled to fit whatever the screen is, so a
        /// screen can be laid out with the design's own numbers. Clicks still land correctly.
        /// </summary>
        public static RectTransform CreateFrame(RectTransform parent, string name)
        {
            RectTransform frame = CreateRect(name, parent);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
            frame.sizeDelta = new Vector2(1280f, 720f);
            frame.gameObject.AddComponent<FitToParent>();
            return frame;
        }

        // Keeps the design frame as big as possible without spilling off the screen.
        private sealed class FitToParent : MonoBehaviour
        {
            private Vector2 _lastSize;

            private void LateUpdate()
            {
                var parent = transform.parent as RectTransform;
                if (parent == null)
                    return;
                Vector2 size = parent.rect.size;
                if (size == _lastSize)
                    return;
                _lastSize = size;
                float scale = Mathf.Min(size.x / 1280f, size.y / 720f);
                transform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        // ---------- Building blocks ----------

        // Creates a child RectTransform on the parent's layer.
        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>Places rect at x, y (its top-left, in design pixels from the parent's top-left).</summary>
        public static RectTransform At(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        /// <summary>
        /// Draws this popup above every other canvas in the match (the hand, piles, name plates and
        /// HUD panels each have their own), and lets it take taps there.
        /// </summary>
        public static void OnTop(GameObject popup, int order = 500)
        {
            Canvas canvas = popup.GetComponent<Canvas>();
            if (canvas == null)
                canvas = popup.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = order;
            if (popup.GetComponent<GraphicRaycaster>() == null)
                popup.AddComponent<GraphicRaycaster>();
        }

        // Stretches a rect to fill its parent, with an optional inset.
        public static RectTransform Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            return rect;
        }

        /// <summary>A rounded panel: a fill and a thin border on top. Either colour can be clear.</summary>
        public static RectTransform Box(Transform parent, string name, Color fill, Color border,
            float radius, float borderWidth = 1f)
        {
            RectTransform rect = CreateRect(name, parent);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = RoundedFill(radius);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2f;
            image.color = fill;
            image.raycastTarget = fill.a > 0f;
            if (fill == Panel)
                UseSkinArt(image, PanelArt);
            if (border.a > 0f && borderWidth > 0f)
            {
                Image ring = AddBorder(rect, border, radius, borderWidth);
                if (fill == Panel)
                    UseFrameArt(ring);
            }
            return rect;
        }

        /// <summary>
        /// True while the main menu is up. Selects the menu button palette and frame skin.
        /// </summary>
        public static bool MenuFrames { get; set; }

        /// <summary>
        /// How many canvas pixels one pixel of the skin's frame art covers on the main menu. The menu frames are
        /// drawn small (48x16 buttons) so each art pixel shows as a crisp 3x3 block, like the logo's pixels.
        /// The match keeps 1x for now, since its buttons and panels are smaller (Docs/ArtBriefs/menu-buttons.md).
        /// </summary>
        public const float MenuPixelScale = 3f;

        // Image.pixelsPerUnitMultiplier for skin art: lower values draw the sliced borders bigger.
        private static float SkinArtMultiplier => MenuFrames ? 1f / MenuPixelScale : 1f;

        public static Sprite PanelArt => UiSkin.Current != null
            ? (MenuFrames ? UiSkin.Current.MenuPanel : UiSkin.Current.GamePanel) : null;
        public static Sprite ButtonArt => UiSkin.Current != null
            ? (MenuFrames ? UiSkin.Current.MenuButton : UiSkin.Current.GameButton) : null;
        public static Sprite FrameArt => UiSkin.Current != null
            ? (MenuFrames ? UiSkin.Current.MenuFrame : UiSkin.Current.GameFrame) : null;

        // Off on every Play, even with domain reload turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetFrames() => MenuFrames = false;

        /// <summary>Puts UiSkin's frame art on a box made by Box, in place of its thin drawn line.</summary>
        public static void UseFrame(RectTransform box)
        {
            Transform border = box.Find("Border");
            if (border != null)
                UseFrameArt(border.GetComponent<Image>());
        }

        // The frame is tinted by the border's colour. No art keeps the thin rounded line.
        private static void UseFrameArt(Image ring)
        {
            Sprite art = FrameArt;
            if (art == null || ring == null)
                return;
            ring.sprite = art;
            ring.color = Color.white;
            // Frame art may include an opaque centre; it must never cover the panel's content.
            ring.fillCenter = false;
            ring.pixelsPerUnitMultiplier = SkinArtMultiplier;
        }

        // UiSkin's art, tinted by the box's colour. Null keeps the drawn rounded box.
        private static void UseSkinArt(Image image, Sprite art)
        {
            if (art == null)
                return;
            image.sprite = art;
            image.color = Color.white;
            image.pixelsPerUnitMultiplier = SkinArtMultiplier;
        }

        /// <summary>A thin rounded border over rect (a child named Border), returned so it can be recoloured.</summary>
        public static Image AddBorder(RectTransform rect, Color color, float radius, float width)
        {
            RectTransform ring = Stretch(CreateRect("Border", rect));
            Image image = ring.gameObject.AddComponent<Image>();
            image.sprite = RoundedRing(radius, width);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2f;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A circle (a box whose corners meet), for avatars and round buttons.</summary>
        public static RectTransform Circle(Transform parent, string name, float size, Color fill, Color border,
            float borderWidth = 1f)
        {
            RectTransform rect = Box(parent, name, fill, border, size / 2f, borderWidth);
            rect.sizeDelta = new Vector2(size, size);
            return rect;
        }

        // Creates a TextMeshPro label with a font, colour and alignment.
        public static TMP_Text Label(Transform parent, string name, string text, float size, TMP_FontAsset font,
            Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            RectTransform rect = CreateRect(name, parent);
            TextMeshProUGUI tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset resolvedFont = font != null ? font : Inter;
            if (resolvedFont != null)
                tmp.font = resolvedFont;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            return tmp;
        }

        /// <summary>A button in one of the design's styles. Returns its label; the Button is on its parent.</summary>
        public static TMP_Text Button(Transform parent, string name, string text, ButtonStyle style,
            UnityAction onClick, float fontSize = 0f, float radius = 10f, bool distinguishMenuStyles = false)
        {
            RectTransform rect = Box(parent, name, Inset, Line, radius);
            Image image = rect.GetComponent<Image>();
            image.raycastTarget = true; // a ghost button is clear but still clickable
            UnityEngine.UI.Button button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            if (onClick != null)
                button.onClick.AddListener(onClick);

            float size = fontSize > 0f ? fontSize : (style == ButtonStyle.Primary ? 21f : 16f);
            TMP_Text label = Label(rect, "Label", text, size, ButtonFont, Text);
            Stretch(label.rectTransform, 4f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            StyleButton(button, style, radius, distinguishMenuStyles);
            return label;
        }

        /// <summary>
        /// Gives a button an invisible hit area of at least minWidth x minHeight (in the units of space, default the
        /// root canvas) without changing its art. The area is a child graphic that draws nothing; taps on it bubble
        /// up to the Button. Where two enlarged buttons are close, each yields half the gap so they never steal
        /// each other's taps. Use HudTouchMin on the match HUD, and MenuTouchMin (with the menu frame as space) on menus.
        /// </summary>
        public static void EnsureHitArea(UnityEngine.UI.Button button, float minWidth, float minHeight,
            RectTransform space = null)
        {
            if (button == null)
                return;
            HitAreaPad pad = button.GetComponentInChildren<HitAreaPad>(true);
            if (pad == null)
            {
                RectTransform rect = CreateRect("HitArea", button.transform);
                rect.gameObject.AddComponent<HitAreaGraphic>().raycastTarget = true;
                pad = rect.gameObject.AddComponent<HitAreaPad>();
            }
            pad.Configure(minWidth, minHeight, space);
        }

        // A graphic that draws nothing but still takes taps. It skips the mesh work, so no geometry is built.
        [RequireComponent(typeof(CanvasRenderer))]
        private sealed class HitAreaGraphic : Graphic
        {
            protected override void OnPopulateMesh(VertexHelper vh) => vh.Clear();
            public override void SetMaterialDirty() { }
            public override void SetVerticesDirty() { }
        }

        // Sizes the hit area around its button each frame, clamped by neighbouring hit areas.
        private sealed class HitAreaPad : MonoBehaviour
        {
            private static readonly List<HitAreaPad> Active = new List<HitAreaPad>();
            private static readonly Vector3[] Corners = new Vector3[4];
            private float _minW, _minH;
            private RectTransform _space;
            private RectTransform _button;
            private RectTransform _self;
            private Rect _base;       // the button's own rect in space units
            private bool _hasBase;

            [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
            private static void ResetOnPlay() => Active.Clear();

            public void Configure(float minW, float minH, RectTransform space)
            {
                _minW = minW; _minH = minH; _space = space;
                _button = transform.parent as RectTransform;
                _self = (RectTransform)transform;
                _self.anchorMin = _self.anchorMax = _self.pivot = new Vector2(0.5f, 0.5f);
                if (isActiveAndEnabled && !Active.Contains(this))
                    Active.Add(this);
            }

            private void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
            private void OnDisable() => Active.Remove(this);

            private RectTransform Space
            {
                get
                {
                    if (_space != null) return _space;
                    Canvas canvas = _button != null ? _button.GetComponentInParent<Canvas>() : null;
                    return canvas != null ? (RectTransform)canvas.rootCanvas.transform : null;
                }
            }

            // The button's rect in the measuring space's units.
            private void Measure()
            {
                _hasBase = false;
                RectTransform space = Space;
                if (_button == null || space == null)
                    return;
                _button.GetWorldCorners(Corners);
                Vector3 a = space.InverseTransformPoint(Corners[0]);
                Vector3 c = space.InverseTransformPoint(Corners[2]);
                _base = Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Max(a.x, c.x), Mathf.Max(a.y, c.y));
                _hasBase = true;
            }

            private void LateUpdate()
            {
                Measure();
                if (!_hasBase)
                    return;
                float left = Mathf.Max(0f, (_minW - _base.width) * 0.5f);
                float right = left;
                float down = Mathf.Max(0f, (_minH - _base.height) * 0.5f);
                float up = down;
                RectTransform space = Space;
                for (int i = 0; i < Active.Count; i++)
                {
                    HitAreaPad other = Active[i];
                    if (other == this || !other._hasBase || other.Space != space)
                        continue;
                    Rect o = other._base;
                    bool rowsOverlap = o.yMin < _base.yMax && o.yMax > _base.yMin;
                    bool colsOverlap = o.xMin < _base.xMax && o.xMax > _base.xMin;
                    // Each side gives up half the gap, so two enlarged neighbours meet in the middle.
                    if (rowsOverlap && o.xMin >= _base.xMax) right = Mathf.Min(right, (o.xMin - _base.xMax) * 0.5f);
                    if (rowsOverlap && o.xMax <= _base.xMin) left = Mathf.Min(left, (_base.xMin - o.xMax) * 0.5f);
                    if (colsOverlap && o.yMin >= _base.yMax) up = Mathf.Min(up, (o.yMin - _base.yMax) * 0.5f);
                    if (colsOverlap && o.yMax <= _base.yMin) down = Mathf.Min(down, (_base.yMin - o.yMax) * 0.5f);
                }
                // From space units back to the button's own units (it may be scaled, like the tutorial card).
                float sx = Mathf.Max(0.0001f, _button.lossyScale.x / Mathf.Max(0.0001f, space.lossyScale.x));
                float sy = Mathf.Max(0.0001f, _button.lossyScale.y / Mathf.Max(0.0001f, space.lossyScale.y));
                Rect r = _button.rect;
                // Anchored at the button's rect centre; unequal padding shifts the area off-centre.
                _self.sizeDelta = new Vector2(r.width + (left + right) / sx, r.height + (up + down) / sy);
                _self.anchoredPosition = new Vector2((right - left) * 0.5f / sx, (up - down) * 0.5f / sy);
            }
        }

        /// <summary>Shared fonts for runtime labels, including widgets built outside UiKit.</summary>
        /// <param name="allowButtonFont">
        /// False for text that only sits inside a clickable element without being its label (name plates,
        /// stat readouts). Otherwise any text under a Button gets the serif button font, which made the
        /// name plates' small stat text serif and hard to read.
        /// </param>
        public static void ApplyTypography(TMP_Text text, bool heading = false, bool emphasized = false,
            bool allowButtonFont = true)
        {
            if (text == null || TextOutline.IsCopy(text))
                return; // an outline copy mirrors its label, so it must not be restyled
            bool strong = emphasized || (text.fontStyle & FontStyles.Bold) != 0
                || text.font == InterSemiBold || text.font == InterBold;
            TMP_FontAsset font = allowButtonFont && text.GetComponentInParent<UnityEngine.UI.Button>(true) != null
                ? ButtonFont : (heading ? Display : (strong ? InterSemiBold : Inter));
            if (font == null)
                return;
            text.font = font;
            text.fontStyle &= ~FontStyles.Bold; // the font asset already supplies its weight
        }

        /// <summary>One control style for menu-built and scene-built buttons; layout and actions stay intact.</summary>
        public static void StyleButton(UnityEngine.UI.Button button, ButtonStyle style = ButtonStyle.Secondary,
            float radius = 10f, bool distinguishMenuStyles = false, bool useMainMenuArt = false)
        {
            Image image = button.targetGraphic as Image;
            if (image == null)
                image = button.GetComponent<Image>();
            if (image == null)
                return;
            button.targetGraphic = image;
            // One click and hover sound for every styled button; restyling finds it and adds nothing.
            SoulBind.Managers.UiSounds.ButtonSound.Attach(button);
            UiSkin skin = UiSkin.Current;
            bool primary = style == ButtonStyle.Primary || style == ButtonStyle.Outline;
            // Menu controls share the ember set; Quit alone uses the gray set.
            if (MenuFrames && !distinguishMenuStyles)
                primary = button.name != "Quit";
            Sprite baseArt = useMainMenuArt && skin != null && skin.MenuButton != null ? skin.MenuButton : ButtonArt;
            Sprite art = !primary && skin != null && skin.SecondaryButton != null
                ? skin.SecondaryButton : baseArt;
            image.sprite = art != null ? art : RoundedFill(radius);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = art != null ? SkinArtMultiplier : 2f;
            // Button art is scaled to fill the button's height exactly, so its middle rows (the studs) never
            // stretch. This replaces the fixed 3x for buttons, on the menu and in the match.
            PixelArtFit fit = image.GetComponent<PixelArtFit>();
            if (art != null)
            {
                if (fit == null)
                    fit = image.gameObject.AddComponent<PixelArtFit>();
                fit.enabled = true;
                fit.Apply();
            }
            else if (fit != null)
                fit.enabled = false;
            image.color = style == ButtonStyle.Ghost && !MenuFrames
                ? Color.clear : (art != null ? Color.white : Inset);

            Color border = style == ButtonStyle.Primary ? GoldBright
                : (style == ButtonStyle.Outline ? GoldLine : Line);
            Transform frame = button.transform.Find("Border");
            if (frame == null)
                frame = button.transform.Find("ThemeFrame");
            Image ring = frame != null ? frame.GetComponent<Image>()
                : AddBorder((RectTransform)button.transform, border, radius, 1f);
            ring.color = border;
            UseFrameArt(ring);
            // The button artwork already contains its border.
            ring.enabled = art == null;
            bool useStates = art != null && skin != null && (MenuFrames || style != ButtonStyle.Ghost);
            button.transition = useStates ? Selectable.Transition.SpriteSwap : Selectable.Transition.ColorTint;
            // A touch screen has no hover, and the highlight sticks after a tap, so touch builds never show it.
            bool touch = Application.isMobilePlatform;
            Sprite hover = skin != null && !touch ? (primary ? skin.MenuButtonHighlighted : skin.SecondaryButtonHighlighted) : null;
            Sprite pressed = skin != null ? (primary ? skin.MenuButtonPressed : skin.SecondaryButtonPressed) : null;
            button.spriteState = useStates ? new SpriteState
            {
                highlightedSprite = hover != null ? hover : art,
                selectedSprite = hover != null ? hover : art,
                pressedSprite = pressed != null ? pressed : art,
                disabledSprite = skin.SecondaryButton != null ? skin.SecondaryButton : art
            } : default;

            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = touch ? Color.white : new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = DisabledTint; // the alpha comes from DisabledLook's CanvasGroup, in both modes
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.15f;
            button.colors = colors;
            DisabledLook look = button.GetComponent<DisabledLook>();
            if (look == null)
                look = button.gameObject.AddComponent<DisabledLook>();
            look.Bind(button, image, useStates);
            foreach (TMP_Text label in button.GetComponentsInChildren<TMP_Text>(true))
            {
                if (TextOutline.IsCopy(label))
                    continue;
                ApplyTypography(label, emphasized: true);
                label.color = art != null ? Text : (style == ButtonStyle.Primary ? GoldBright : Text);
                label.characterSpacing = 0f;
            }

            // The ember art is orange, so its label gets a dark outline to read on it. A button restyled to
            // a calmer style (a selected tab turning unselected) loses the outline again.
            TMP_Text main = TextOutline.FindLabel(button);
            if (main != null)
            {
                if (style == ButtonStyle.Primary)
                    TextOutline.Add(main, ButtonLabelOutline, main.fontSize >= 28f ? 3f : 2f);
                else
                    TextOutline.Remove(main);
            }
        }

        // Fades the whole button (art and label) to DisabledAlpha while it is not interactable. SpriteSwap buttons
        // ignore the colour block, so this also tints their art grey; ColorTint buttons already get that from it.
        [RequireComponent(typeof(CanvasGroup))]
        private sealed class DisabledLook : MonoBehaviour
        {
            private UnityEngine.UI.Button _button;
            private Image _image;
            private bool _tintArt;
            private CanvasGroup _group;
            private int _state = -1; // -1 = not applied yet, 0 enabled, 1 disabled

            public void Bind(UnityEngine.UI.Button button, Image image, bool tintArt)
            {
                _button = button;
                _image = image;
                _tintArt = tintArt;
                _group = GetComponent<CanvasGroup>();
                _state = -1;
                Apply();
            }

            private void OnEnable() => Apply();
            private void Update() => Apply();

            private void Apply()
            {
                if (_button == null || _group == null)
                    return;
                int state = _button.IsInteractable() ? 0 : 1;
                if (state == _state)
                    return;
                _state = state;
                _group.alpha = state == 1 ? DisabledAlpha : 1f;
                if (_tintArt && _image != null)
                    _image.color = state == 1 ? DisabledTint : Color.white;
            }
        }

        /// <summary>A thin horizontal line.</summary>
        public static RectTransform Divider(Transform parent, float x, float y, float width)
        {
            RectTransform rect = At(CreateRect("Divider", parent), x, y, width, 1f);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = Line;
            image.raycastTarget = false;
            return rect;
        }

        // ---------- Rounded sprites (drawn once per size, white, 9-sliced) ----------

        /// <summary>Gives an image round corners. Null is ignored.</summary>
        public static void Round(Image image, float radius)
        {
            if (image == null)
                return;
            image.sprite = RoundedFill(radius);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = Detail;
        }

        // Drawn at twice the design size (Image.pixelsPerUnitMultiplier = 2) so edges stay smooth.
        private const float Detail = 2f;

        // A rounded box sprite, cached per corner radius.
        private static Sprite RoundedFill(float radius)
        {
            int key = Mathf.RoundToInt(radius * Detail);
            if (Fills.TryGetValue(key, out Sprite sprite) && sprite != null)
                return sprite;
            sprite = DrawRounded(key, 0);
            Fills[key] = sprite;
            return sprite;
        }

        // A rounded outline sprite, cached per radius and width.
        private static Sprite RoundedRing(float radius, float width)
        {
            int r = Mathf.RoundToInt(radius * Detail);
            int w = Mathf.Max(1, Mathf.RoundToInt(width * Detail));
            int key = r * 1000 + w;
            if (Rings.TryGetValue(key, out Sprite sprite) && sprite != null)
                return sprite;
            sprite = DrawRounded(r, w);
            Rings[key] = sprite;
            return sprite;
        }

        // A white rounded square: filled when ring is 0, otherwise just an edge ring pixels wide.
        // The corners are the radius; the middle row and column stretch.
        private static Sprite DrawRounded(int radius, int ring)
        {
            int corner = Mathf.Max(radius, ring + 1);
            int size = corner * 2 + 2;
            var pixels = new Color32[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Distance outside a rounded box (negative inside).
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude
                                    + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float alpha = Mathf.Clamp01(0.5f - outside);
                    if (ring > 0)
                        alpha *= Mathf.Clamp01(0.5f + outside + ring);
                    pixels[x + y * size] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = ring > 0 ? "UiRing" : "UiRounded"
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var border = new Vector4(corner, corner, corner, corner);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
        }
    }
}
