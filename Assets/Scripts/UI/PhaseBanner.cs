using SoulBind.Core;
using SoulBind.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// The "phase start" announcement: a round medallion with the Phase as a Roman numeral above a
    /// ribbon that reads "Capacity N". It plays when the Phase being played differs from the last one
    /// announced, which covers Phase I (first turn after the starting tiles) and every later Phase
    /// (after the direction is chosen). Display only: it never changes the match.
    /// MatchOverlay creates it, and holds its own "Your turn" banner while this one is up.
    /// Art slots: UiSkin PhaseMedallion, PhaseRibbon and PhaseRibbonTail. Empty slots use drawn shapes.
    /// </summary>
    public sealed class PhaseBanner : MonoBehaviour
    {
        // Designed times in seconds at normal animation speed (MotionStyle scales them).
        private const float MedallionIn = 0.35f;
        private const float RibbonDelay = 0.15f;
        private const float RibbonIn = 0.3f;
        private const float TextDelay = 0.4f;
        private const float TextIn = 0.3f;
        private const float Hold = 1.8f;
        private const float FadeOut = 0.4f;
        private const float ShownUntil = TextDelay + TextIn + Hold;
        private const float Total = ShownUntil + FadeOut;

        // The band is the common banner's own size and place (MatchOverlay: 531.25 x 106.25, top edge 116 below
        // the screen top), so a Phase reads as one more announcement in the usual spot. It is also the
        // announcement art's 5:1 shape.
        private const float BandWidth = 531.25f;
        private const float BandHeight = 106.25f;
        private const float CommonBannerTop = 116f;
        private const float TailWidth = 84f;
        private const float TailHeight = 68f;
        // Smaller than the band is tall, so it fits in the strip above the banner without covering much of it.
        private const float MedallionSize = 84f;
        // The root's centre is the band's centre; the medallion's bottom sits 4 px above the band's top.
        private const float RibbonY = 0f;
        private const float MedallionY = BandHeight / 2f + 4f + MedallionSize / 2f;
        private const float DropDistance = 24f; // short: the medallion sits near the top edge of the screen

        private MatchController _controller;
        private Match _seenMatch;
        private int _lastPhase;
        private float _medallionX;     // 0, or beside the ribbon in the tutorial (the coach card is above)
        private float _medallionBaseY = MedallionY;
        private bool _active;
        private float _elapsed;

        private CanvasGroup _rootGroup;
        private RectTransform _medallion;
        private CanvasGroup _medallionGroup;
        private RectTransform _ribbon;
        private CanvasGroup _ribbonGroup;
        private TMP_Text _numeral;
        private TMP_Text _capacity;

        /// <summary>True from the moment the banner starts until it has faded out.</summary>
        public bool IsBusy => _active;

        // Creates the banner on the overlay's rect, so it sits above the board and below the modal menus.
        public static PhaseBanner Create(RectTransform parent, MatchController controller)
        {
            var go = new GameObject("PhaseBanner", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            // Top-centre, where MatchOverlay's common banner sits: the root's centre is that banner's centre.
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            // In the tutorial the coach card sits at the top, so the band starts below it and the medallion
            // moves beside the ribbon instead of above it (above, it would climb back under the card).
            bool tutorial = controller != null && controller.IsTutorial;
            float top = tutorial ? TutorialGuide.BannerTop : CommonBannerTop;
            rect.anchoredPosition = new Vector2(0f, -(top + BandHeight / 2f));
            rect.sizeDelta = new Vector2(BandWidth + TailWidth * 2f, BandHeight);

            PhaseBanner banner = go.AddComponent<PhaseBanner>();
            banner._controller = controller;
            if (tutorial)
            {
                banner._medallionX = -(BandWidth / 2f + TailWidth + MedallionSize / 2f + 6f);
                banner._medallionBaseY = RibbonY;
            }
            banner.Build(rect);
            if (controller != null)
                controller.StateChanged += banner.Refresh;
            banner.Refresh();
            return banner;
        }

        private void OnDestroy()
        {
            if (_controller != null)
                _controller.StateChanged -= Refresh;
        }

        // ---------- Noticing a new Phase ----------

        // A Phase is announced once the first turn of it can be played. Phase is read from the match, so
        // online clients (who only see snapshots) and restored matches work the same way.
        private void Refresh()
        {
            Match match = _controller != null ? _controller.CurrentMatch : null;
            if (match != _seenMatch)
            {
                // A new match: forget the old announcements and drop any banner still showing.
                _seenMatch = match;
                _lastPhase = 0;
                Hide();
            }
            if (match == null || match.IsOver)
            {
                if (match != null)
                    Hide();
                return;
            }
            // Not while tiles are being picked or the direction is being chosen; a current turn must exist.
            if (match.IsAwaitingPhaseStart || match.CurrentApostle == null || TurnTimer.GetTurnKey(match) <= 0)
                return;

            int phase = match.Turns.Phase;
            if (phase == _lastPhase)
                return;
            _lastPhase = phase;
            Show(phase);
        }

        // ---------- Showing ----------

        private void Show(int phase)
        {
            _numeral.text = ToRoman(phase);
            _capacity.text = "Capacity " + PhaseRules.GetBaseCapacity(phase);
            _elapsed = 0f;
            _active = true;
            Apply(0f);
            _rootGroup.gameObject.SetActive(true);
            SoundLibrary sounds = SoundLibrary.Current;
            GameAudio.PlaySfx(sounds != null ? sounds.PhaseStart : null);
        }

        private void Hide()
        {
            _active = false;
            if (_rootGroup != null)
            {
                _rootGroup.alpha = 0f;
                _rootGroup.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (!_active)
                return;
            _elapsed += Time.unscaledDeltaTime;
            // Convert to "seconds at normal speed" so the designed times above apply directly.
            float designed = _elapsed * Mathf.Max(0.1f, MotionStyle.Speed);
            if (designed >= Total)
            {
                Hide();
                return;
            }
            Apply(designed);
        }

        // Poses everything for a moment in the animation.
        private void Apply(float t)
        {
            float rootFade = t > ShownUntil ? 1f - MotionStyle.InOut((t - ShownUntil) / FadeOut) : 1f;
            _rootGroup.alpha = rootFade;

            // Medallion: drops in from above, 0.6 -> 1.1 -> 1, fading in.
            float m = Mathf.Clamp01(t / MedallionIn);
            float scale = m < 0.6f
                ? Mathf.Lerp(0.6f, 1.1f, MotionStyle.Out(m / 0.6f))
                : Mathf.Lerp(1.1f, 1f, MotionStyle.InOut((m - 0.6f) / 0.4f));
            _medallion.localScale = new Vector3(scale, scale, 1f);
            _medallion.anchoredPosition = new Vector2(_medallionX, _medallionBaseY + DropDistance * (1f - MotionStyle.Out(m)));
            _medallionGroup.alpha = Mathf.Clamp01(m * 1.5f);

            // Ribbon: unfurls from the centre a moment after the medallion.
            float r = Mathf.Clamp01((t - RibbonDelay) / RibbonIn);
            _ribbon.localScale = new Vector3(MotionStyle.Out(r), 1f, 1f);
            _ribbonGroup.alpha = r > 0f ? 1f : 0f;

            _capacity.alpha = Mathf.Clamp01((t - TextDelay) / TextIn);
        }

        // ---------- Roman numerals ----------

        /// <summary>1 to 3999 as a Roman numeral. Anything else falls back to plain digits.</summary>
        public static string ToRoman(int number)
        {
            if (number < 1 || number > 3999)
                return number.ToString();
            int[] values = { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 };
            string[] symbols = { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" };
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < values.Length; i++)
            {
                while (number >= values[i])
                {
                    text.Append(symbols[i]);
                    number -= values[i];
                }
            }
            return text.ToString();
        }

        // ---------- Building the UI (once) ----------

        private void Build(RectTransform root)
        {
            // Everything lives under one child, so this component keeps running while the visuals are off.
            RectTransform visual = CreateRect("Visual", root);
            Stretch(visual);
            _rootGroup = visual.gameObject.AddComponent<CanvasGroup>();
            _rootGroup.alpha = 0f;
            _rootGroup.blocksRaycasts = false;
            _rootGroup.interactable = false;

            UiSkin skin = UiSkin.Current;
            BuildRibbon(visual, skin);
            BuildMedallion(visual, skin);
            visual.gameObject.SetActive(false);
        }

        // The ribbon: two folded tails behind a straight centre band, or the painted ribbon if there is one.
        private void BuildRibbon(RectTransform visual, UiSkin skin)
        {
            _ribbon = CreateRect("Ribbon", visual);
            _ribbon.anchorMin = _ribbon.anchorMax = new Vector2(0.5f, 0.5f);
            _ribbon.pivot = new Vector2(0.5f, 0.5f);
            _ribbon.anchoredPosition = new Vector2(0f, RibbonY);
            _ribbon.sizeDelta = new Vector2(BandWidth + TailWidth * 2f - 40f, BandHeight);
            _ribbonGroup = _ribbon.gameObject.AddComponent<CanvasGroup>();
            _ribbonGroup.blocksRaycasts = false;

            Sprite whole = skin != null ? skin.PhaseRibbon : null;
            if (whole != null)
            {
                // The painted ribbon already includes its tails.
                Image art = AddImage(_ribbon, Color.white);
                art.sprite = whole;
                art.preserveAspect = true;
            }
            else
            {
                Sprite tailArt = skin != null ? skin.PhaseRibbonTail : null;
                for (int side = -1; side <= 1; side += 2)
                    BuildTail(_ribbon, side, tailArt);
                BuildBand(_ribbon, skin);
            }

            _capacity = CreateText("Capacity", _ribbon, 27.5f, FontStyles.Bold | FontStyles.UpperCase);
            Stretch(_capacity.rectTransform);
            _capacity.color = UiKit.Gold;
            _capacity.characterSpacing = 6f;
            _capacity.alpha = 0f;
        }

        // One folded tail, behind the band, a little lower, with a V notch in its outer end.
        private static void BuildTail(RectTransform ribbon, int side, Sprite art)
        {
            RectTransform tail = CreateRect(side < 0 ? "TailLeft" : "TailRight", ribbon);
            tail.anchorMin = tail.anchorMax = new Vector2(0.5f, 0.5f);
            tail.pivot = new Vector2(0.5f, 0.5f);
            // Overlaps the band's end by 20 px; the band hides that part.
            tail.anchoredPosition = new Vector2(side * (BandWidth / 2f + TailWidth / 2f - 20f), -10f);
            tail.sizeDelta = new Vector2(TailWidth, TailHeight);
            if (art != null)
            {
                Image image = AddImage(tail, Color.white);
                image.sprite = art;
                image.preserveAspect = true;
                // The art is drawn for the right-hand end; flip it for the left.
                tail.localScale = new Vector3(side, 1f, 1f);
            }
            else
            {
                PhaseTailGraphic graphic = tail.gameObject.AddComponent<PhaseTailGraphic>();
                graphic.raycastTarget = false;
                // Outer end is the notched one; the left tail mirrors the right.
                tail.localScale = new Vector3(side, 1f, 1f);
            }
        }

        // The straight centre band, in front of the tails.
        private static void BuildBand(RectTransform ribbon, UiSkin skin)
        {
            RectTransform band = CreateRect("Band", ribbon);
            band.anchorMin = band.anchorMax = new Vector2(0.5f, 0.5f);
            band.pivot = new Vector2(0.5f, 0.5f);
            band.anchoredPosition = Vector2.zero;
            band.sizeDelta = new Vector2(BandWidth, BandHeight);
            Image image = AddImage(band, UiKit.Inset);
            Sprite art = skin != null ? skin.GameBanner : null;
            if (art != null)
            {
                image.sprite = art;
                image.color = Color.white;
                return;
            }
            for (int i = 0; i < 2; i++)
            {
                RectTransform line = CreateRect(i == 0 ? "TopLine" : "BottomLine", band);
                line.anchorMin = new Vector2(0f, i == 0 ? 1f : 0f);
                line.anchorMax = new Vector2(1f, i == 0 ? 1f : 0f);
                line.pivot = new Vector2(0.5f, i == 0 ? 1f : 0f);
                line.sizeDelta = new Vector2(0f, 2f);
                line.anchoredPosition = Vector2.zero;
                AddImage(line, UiKit.GoldLine);
            }
        }

        // The medallion with the numeral on it, in front of the ribbon.
        private void BuildMedallion(RectTransform visual, UiSkin skin)
        {
            _medallion = CreateRect("Medallion", visual);
            _medallion.anchorMin = _medallion.anchorMax = new Vector2(0.5f, 0.5f);
            _medallion.pivot = new Vector2(0.5f, 0.5f);
            _medallion.anchoredPosition = new Vector2(_medallionX, _medallionBaseY);
            _medallion.sizeDelta = new Vector2(MedallionSize, MedallionSize);
            _medallionGroup = _medallion.gameObject.AddComponent<CanvasGroup>();
            _medallionGroup.blocksRaycasts = false;

            Sprite art = skin != null ? skin.PhaseMedallion : null;
            if (art != null)
            {
                Image image = AddImage(_medallion, Color.white);
                image.sprite = art;
                image.preserveAspect = true;
            }
            else
            {
                PhaseDiscGraphic disc = _medallion.gameObject.AddComponent<PhaseDiscGraphic>();
                disc.raycastTarget = false;
            }

            _numeral = CreateText("Numeral", _medallion, 38f, FontStyles.Bold);
            Stretch(_numeral.rectTransform);
            _numeral.rectTransform.offsetMin = new Vector2(8f, 0f);
            _numeral.rectTransform.offsetMax = new Vector2(-8f, 0f);
            _numeral.color = UiKit.Gold;
            _numeral.enableAutoSizing = true;   // long numerals such as XVIII still fit the disc
            _numeral.fontSizeMin = 20f;
            _numeral.fontSizeMax = 38f;
            _numeral.textWrappingMode = TextWrappingModes.NoWrap;
        }

        // ---------- Small helpers (same shapes as MatchOverlay's) ----------

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        // Never catches taps: this is only a picture.
        private static Image AddImage(RectTransform rect, Color color)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text CreateText(string name, RectTransform parent, float size, FontStyles style)
        {
            RectTransform rect = CreateRect(name, parent);
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.fontStyle = style;
            UiKit.ApplyTypography(text, true);
            text.alignment = TextAlignmentOptions.Center;
            text.color = UiKit.Text;
            text.raycastTarget = false;
            return text;
        }
    }

    /// <summary>
    /// The drawn medallion: a near-black disc, an antique-gold ring and a thin dark outline outside it.
    /// Used when UiSkin has no PhaseMedallion art.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PhaseDiscGraphic : MaskableGraphic
    {
        private const int Segments = 64;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            float outer = Mathf.Min(r.width, r.height) / 2f;
            Vector2 c = r.center;
            // Dark outline, gold ring (3 px), near-black face, then a fine inner gold line for the ornament.
            AddDisc(mesh, c, outer, UiKit.Background);
            AddDisc(mesh, c, outer - 1.5f, UiKit.Gold);
            AddDisc(mesh, c, outer - 4.5f, UiKit.Panel);
            AddDisc(mesh, c, outer - 9f, UiKit.GoldLine);
            AddDisc(mesh, c, outer - 10f, UiKit.Panel);
        }

        // A filled disc; later discs draw over earlier ones, so rings come from stacking.
        private void AddDisc(VertexHelper mesh, Vector2 center, float radius, Color tint)
        {
            Color32 colour = tint * color;
            int start = mesh.currentVertCount;
            mesh.AddVert(center, colour, Vector2.zero);
            for (int i = 0; i <= Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, colour, Vector2.zero);
                if (i > 0)
                    mesh.AddTriangle(start, start + i, start + i + 1);
            }
        }
    }

    /// <summary>
    /// A drawn ribbon tail: a dark strip with gold top and bottom edges and a V notch in its outer (right) end.
    /// The left tail is this flipped by its scale. Used when UiSkin has no PhaseRibbonTail art.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PhaseTailGraphic : MaskableGraphic
    {
        private const float Notch = 14f;
        private const float Edge = 2f;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            // Darker than the band so it reads as the folded back of the ribbon.
            Color fill = UiKit.Background * color;
            Color edge = UiKit.BronzeLine * color;

            Vector2 a = new Vector2(r.xMin, r.yMax);               // inner top
            Vector2 b = new Vector2(r.xMax, r.yMax);               // outer top
            Vector2 n = new Vector2(r.xMax - Notch, r.center.y);   // notch point
            Vector2 d = new Vector2(r.xMax, r.yMin);               // outer bottom
            Vector2 e = new Vector2(r.xMin, r.yMin);               // inner bottom
            AddTriangle(mesh, a, b, n, fill);
            AddTriangle(mesh, a, n, e, fill);
            AddTriangle(mesh, n, d, e, fill);

            // Gold-brown edges along the top and bottom, and along both sides of the notch.
            AddLine(mesh, a, b, edge);
            AddLine(mesh, e, d, edge);
            AddLine(mesh, b, n, edge);
            AddLine(mesh, n, d, edge);
        }

        private static void AddTriangle(VertexHelper mesh, Vector2 p, Vector2 q, Vector2 s, Color tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(p, tint, Vector2.zero);
            mesh.AddVert(q, tint, Vector2.zero);
            mesh.AddVert(s, tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
        }

        // A thin quad from p to q, drawn on both sides of the winding so it shows either way.
        private static void AddLine(VertexHelper mesh, Vector2 p, Vector2 q, Color tint)
        {
            Vector2 direction = (q - p).normalized;
            Vector2 side = new Vector2(-direction.y, direction.x) * (Edge / 2f);
            int start = mesh.currentVertCount;
            mesh.AddVert(p + side, tint, Vector2.zero);
            mesh.AddVert(p - side, tint, Vector2.zero);
            mesh.AddVert(q - side, tint, Vector2.zero);
            mesh.AddVert(q + side, tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
            mesh.AddTriangle(start, start + 2, start + 1);
            mesh.AddTriangle(start, start + 3, start + 2);
        }
    }
}
