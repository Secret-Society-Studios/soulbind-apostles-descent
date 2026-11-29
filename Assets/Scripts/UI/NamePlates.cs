using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.Entities;
using SoulBind.Managers;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// A name plate floating above every Apostle's avatar, like a MOBA health bar: a Souls badge,
    /// the name, the Vessel bar, a thin Corruption bar and DEF, with any buffs in force or starting next
    /// round above it. They replace the opponents' portrait
    /// row at the top. While a combo target is being picked, a plate can be tapped to pick that Apostle.
    /// MatchHud creates it at runtime, so it needs no setup. Bars use UiSkin art when it is there.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class NamePlates : MonoBehaviour
    {
        // Sizes in canvas pixels (the canvas is 1920 x 1080). Phones draw plates at PhoneScale.
        private const float Width = 300f;
        private const float Height = 147f;
        private const float BadgeSize = 40f;
        private const float BarLeft = 54f;
        private const float BarWidth = 138f;
        private const float GapAbovePiece = 28f;  // between the top of the piece and the plate
        private const float FarOpacity = 0.07f;
        private const float PhoneScale = 1.2f;
        private const float BuffLineHeight = 32f;
        private const float TagHeight = 30f;
        private const float TagGap = 2f;          // between the plate, or the buff line, and the tag

        private static readonly Color VesselColor = UiKit.Vessel;
        private static readonly Color CorruptionColor = UiKit.Corruption;
        private static readonly Color CorruptedColor = UiKit.SevereCorruption;
        private static readonly Color SoulsColor = UiKit.Gold;
        private static readonly Color PickableColor = new Color(0.55f, 0.20f, 0.45f, 0.95f);

        private sealed class Plate
        {
            public CanvasGroup Group;
            public int ApostleId;
            public ApostleHudArt Art;
            public RectTransform Rect;
            public Image Background;
            public Image Frame;
            public Image SeatColor;
            public Button Button;
            public bool Pickable;
            public TMP_Text Name;
            public TMP_Text Souls;
            public TMP_Text Tag;
            public TMP_Text Buffs;
            public TMP_Text Vessel;
            public RectTransform VesselFill;
            public RectTransform ShieldFill;
            public Image VesselFillImage;
            public BarTrail VesselTrail;   // only on the fallback bar; the HUD art has its own trails
            public RectTransform CorruptionFill;
            public Image CorruptionFillImage;
            public RectTransform SoulLockBadge;
            public RectTransform CorruptionBadge;
            public ApostleView Piece;
            public float BuffRoom;  // height of the buff line above the plate, 0 when it is empty
        }

        private readonly List<Plate> _plates = new List<Plate>(GameConstants.MaxPlayers);
        private MatchController _controller;
        private RectTransform _root;
        private Canvas _canvas;
        private Transform _hudOwner;
        private BoardView.ColorVisionMode _shownPalette;

        internal float TurnQueueClearance { get; set; }

        public static float EnemyOpacity
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat("enemyHudOpacity", 1f), 0.2f, 1f);
            set => PlayerPrefs.SetFloat("enemyHudOpacity", Mathf.Clamp(value, 0.2f, 1f));
        }

        internal RectTransform StatTarget(int apostleId, SpecialTileType type)
        {
            foreach (Plate plate in _plates)
            {
                if (plate.ApostleId != apostleId || !plate.Rect.gameObject.activeInHierarchy)
                    continue;
                if (plate.Art != null)
                    return plate.Art.StatTarget(type);
                switch (type)
                {
                    case SpecialTileType.Heal: return plate.Vessel.rectTransform;
                    case SpecialTileType.Purify: return (RectTransform)plate.CorruptionFill.parent;
                    default: return plate.Souls.rectTransform;
                }
            }
            return null;
        }

        // Creates the name plates on the HUD.
        public static NamePlates Create(RectTransform hudRoot, MatchController controller)
        {
            var go = new GameObject("NamePlates", typeof(RectTransform));
            go.layer = hudRoot.gameObject.layer;
            var rect = (RectTransform)go.transform;
            // Screen overlays always cover the world-space hand, regardless of sorting order.
            // A separate camera canvas can sort these labels below the hand's order of 60.
            Canvas source = hudRoot.GetComponentInParent<Canvas>().rootCanvas;
            rect.SetParent(source.transform.parent, false);
            Canvas plateCanvas = go.AddComponent<Canvas>();
            plateCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            plateCanvas.worldCamera = Camera.main;
            plateCanvas.planeDistance = Camera.main != null ? Camera.main.nearClipPlane + 0.1f : 1f;
            plateCanvas.sortingLayerID = source.sortingLayerID;
            plateCanvas.sortingOrder = 50;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            CanvasScaler sourceScaler = source.GetComponent<CanvasScaler>();
            if (sourceScaler != null)
            {
                scaler.uiScaleMode = sourceScaler.uiScaleMode;
                scaler.referenceResolution = sourceScaler.referenceResolution;
                scaler.screenMatchMode = sourceScaler.screenMatchMode;
                scaler.matchWidthOrHeight = sourceScaler.matchWidthOrHeight;
                scaler.scaleFactor = sourceScaler.scaleFactor;
                scaler.referencePixelsPerUnit = sourceScaler.referencePixelsPerUnit;
            }
            go.AddComponent<GraphicRaycaster>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.SetAsFirstSibling(); // under every other HUD panel

            NamePlates plates = go.AddComponent<NamePlates>();
            plates._controller = controller;
            plates._root = rect;
            plates._canvas = plateCanvas;
            plates._hudOwner = hudRoot;
            controller.StateChanged += plates.Refresh;
            plates.Refresh();
            return plates;
        }

        private void OnDestroy()
        {
            if (_controller != null)
                _controller.StateChanged -= Refresh;
        }

        // ---------- Following the pieces ----------

        // After the pieces moved this frame (MatchController.Update), each plate sits above its piece.
        private void LateUpdate()
        {
            if (_hudOwner == null) { Destroy(gameObject); return; }
            _canvas.enabled = _hudOwner.gameObject.activeInHierarchy;
            if (!_canvas.enabled) return;
            Camera cam = Camera.main;
            if (cam == null || Screen.width <= 0 || Screen.height <= 0)
                return;

            Rect area = _root.rect;
            Rect safe = Screen.safeArea;
            BoardView board = _controller.BoardView;
            float left = area.xMin + area.width * safe.xMin / Screen.width;
            float right = area.xMin + area.width * safe.xMax / Screen.width;
            float topInset = Mathf.Max(1f - safe.yMax / Screen.height,
                board != null ? board.ReservedTopFraction : 0f);
            float bottomInset = Mathf.Max(safe.yMin / Screen.height,
                board != null ? board.ReservedBottomFraction : 0f);
            float top = area.yMax - area.height * topInset - GapAbovePiece;
            float bottom = area.yMin + area.height * bottomInset;
            float pieceGap = Mathf.Max(GapAbovePiece, TurnQueueClearance);
            float opacity = EnemyOpacity;
            ApostleView viewer = _controller.GetPieceView(_controller.ViewerId);
            float tileSize = board != null
                ? Vector3.Distance(board.GetWorldPosition(default), board.GetWorldPosition(default(HexCoord).Neighbor(0)))
                : 1f;
            tileSize = Mathf.Max(0.01f, tileSize);
            BoardView.ColorVisionMode palette = BoardView.ColorVision;
            bool recolor = palette != _shownPalette;
            _shownPalette = palette;

            for (int i = 0; i < _plates.Count; i++)
            {
                Plate plate = _plates[i];
                if (recolor)
                    ApplySeatColor(plate);
                if (plate.Piece == null)
                    plate.Piece = _controller.GetPieceView(plate.ApostleId);

                // Follow the avatar, independently of where its hand is laid out.
                bool placed = plate.Piece != null && plate.Piece.gameObject.activeInHierarchy;
                Vector3 viewport = placed ? cam.WorldToViewportPoint(plate.Piece.TopPoint) : Vector3.zero;
                bool inView = viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
                placed &= viewport.z > 0f && (inView || plate.Pickable);
                // Your own plate would sit on your Capacity bar; your panel already shows the same.
                bool yours = plate.ApostleId == _controller.ViewerId;
                bool visible = placed && !yours && IsAlive(plate.ApostleId);
                if (plate.Rect.gameObject.activeSelf != visible)
                    plate.Rect.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                float distance = viewer != null ? Vector3.Distance(viewer.transform.position, plate.Piece.transform.position) / tileSize : 0f;
                float proximity = Mathf.InverseLerp(5f, 1.25f, distance);
                plate.Group.alpha = (plate.Pickable ? 1f : Mathf.SmoothStep(FarOpacity, 1f, proximity)) * opacity;

                // The camera canvas updates its world transform before rendering. Reading that
                // transform here can lag a camera move; viewport coordinates avoid that dependency.
                Vector2 local = area.min + Vector2.Scale(area.size, new Vector2(viewport.x, viewport.y));
                // Use the current height so compact and expanded plates both clear the turn strip.
                float scale = plate.Rect.localScale.y;
                Vector2 spot = local + new Vector2(0f, pieceGap);
                float half = plate.Rect.rect.width * scale / 2f;
                float tagRoom = TagGap + plate.BuffRoom + plate.Tag.rectTransform.rect.height;
                float upper = top - (plate.Rect.rect.height + tagRoom) * scale;
                spot.x = Mathf.Clamp(spot.x, left + half, Mathf.Max(left + half, right - half));
                spot.y = Mathf.Clamp(spot.y, Mathf.Min(bottom, upper), upper);
                plate.Rect.anchoredPosition = spot;
            }
        }

        // True while the Apostle is still in a running match.
        private bool IsAlive(int apostleId)
        {
            Match match = _controller.CurrentMatch;
            if (match == null || match.IsOver)
                return false;
            IReadOnlyList<ApostleState> apostles = match.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count; i++)
            {
                if (apostles[i].Id == apostleId)
                    return !apostles[i].IsEliminated;
            }
            return false;
        }

        // ---------- Showing the numbers ----------

        // Reads every Apostle after each change.
        private void Refresh()
        {
            Match match = _controller != null ? _controller.CurrentMatch : null;
            if (match == null)
                return;
            if (_plates.Count == 0)
                Build(match);

            AscensionTracker ascension = match.Ascension;
            for (int i = 0; i < _plates.Count; i++)
            {
                Plate plate = _plates[i];
                ApostleState apostle = FindApostle(match, plate.ApostleId);
                if (apostle == null)
                    continue;

                bool isCurrent = apostle == match.CurrentApostle;
                if (plate.Art != null) plate.Art.Show(apostle);
                bool isAwakened = ascension.HasAwakened && ascension.AwakenedId == apostle.Id;
                bool isPickable = _controller.IsChoosingComboTarget && !isCurrent && !apostle.IsEliminated;
                bool isPrimaryTarget = _controller.IsLocalTurn && match.Engagement == EngagementState.Engaged
                    && match.EngagedTargetId == apostle.Id;

                plate.Souls.text = StrikeDisplay.ShownSouls(apostle).ToString();
                int vessel = SoulBind.Managers.StrikeDisplay.ShownVessel(apostle);
                int defense = StrikeDisplay.ShownDefense(apostle);
                plate.Vessel.text = $"{vessel}/{GameConstants.MaxVessel}"; // the shield number is on the bar
                ApostleHealthDisplay.GetSegments(vessel, defense, out float healthEnd, out float shieldEnd);
                if (plate.VesselTrail != null)
                    plate.VesselTrail.Set(healthEnd, vessel);
                else
                    SetFill(plate.VesselFill, plate.VesselFillImage, healthEnd);
                ApostleHealthDisplay.ShowShield(plate.ShieldFill, plate.VesselFill, healthEnd, shieldEnd, defense);
                ApostleBarStatus.Show(plate.SoulLockBadge, !apostle.IsEliminated && apostle.IsSoullocked);
                ApostleBarStatus.Show(plate.CorruptionBadge, !apostle.IsEliminated && apostle.IsCorrupted);
                SetFill(plate.CorruptionFill, plate.CorruptionFillImage, (float)apostle.Corruption / GameConstants.MaxCorruption);
                if (KeepsGameColours(plate.CorruptionFillImage))
                    plate.CorruptionFillImage.color = apostle.IsCorrupted ? CorruptedColor : CorruptionColor;

                plate.Tag.text = isPickable ? "TAP TO PICK"
                    : isPrimaryTarget ? "PRIMARY TARGET"
                    : isCurrent ? "TURN"
                    : isAwakened ? "AWAKENED"
                    : apostle.IsSoullocked ? "SOULLOCKED"
                    : string.Empty;

                // The buff line sits just above the plate; the tag moves up over it.
                plate.Buffs.text = BuffText.Format(apostle, "  ");
                plate.BuffRoom = plate.Buffs.text.Length > 0 ? BuffLineHeight : 0f;
                plate.Tag.rectTransform.anchoredPosition = new Vector2(0f, TagGap + plate.BuffRoom);

                plate.Pickable = isPickable;
                plate.Background.color = isPickable ? PickableColor : plate.Art != null ? Color.clear : GothicTheme.PanelColor;
                plate.Frame.color = isCurrent ? GothicTheme.GoldBright : GothicTheme.GoldDim;
                plate.Background.raycastTarget = true;
                plate.Button.interactable = true;
            }
        }

        private static void ApplySeatColor(Plate plate)
        {
            Color color = BoardView.PlayerIndicatorColor(plate.ApostleId);
            plate.SeatColor.color = color;
            plate.SeatColor.gameObject.SetActive(plate.Art == null || BoardView.ColorVision != BoardView.ColorVisionMode.Default);
            plate.Name.color = Color.Lerp(color, Color.white, 0.45f);
        }

        // Looks up an Apostle by id, or null when it is missing.
        private static ApostleState FindApostle(Match match, int id)
        {
            IReadOnlyList<ApostleState> apostles = match.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count; i++)
            {
                if (apostles[i].Id == id)
                    return apostles[i];
            }
            return null;
        }

        // A placeholder fill stretches to the fraction; a skinned (Filled) one uses fillAmount.
        private static void SetFill(RectTransform fill, Image image, float fraction)
        {
            fraction = Mathf.Clamp01(fraction);
            if (image != null && image.type == Image.Type.Filled)
            {
                fill.anchorMax = Vector2.one;
                image.fillAmount = fraction;
                return;
            }
            fill.anchorMax = new Vector2(fraction, 1f);
        }

        // True when bar fills should keep the game's colours instead of the skin's art.
        private static bool KeepsGameColours(Image fill)
        {
            UiSkin skin = UiSkin.Current;
            return fill.type != Image.Type.Filled || skin == null || skin.TintFills;
        }

        // A tap on a pickable plate picks that Apostle for the combo.
        private void OnPlateClicked(int apostleId)
        {
            if (!_controller.IsChoosingComboTarget)
                return;
            ApostleState current = _controller.CurrentMatch.CurrentApostle;
            if (current != null && current.Id != apostleId)
                _controller.ChooseComboTarget(apostleId);
        }

        // ---------- Building ----------

        // Builds one plate per Apostle, smaller on phones.
        private void Build(Match match)
        {
            float scale = Application.isMobilePlatform ? PhoneScale : 1f;
            foreach (ApostleState apostle in match.Battlefield.Apostles)
            {
                Plate plate = BuildPlate(apostle.Id);
                plate.Rect.localScale = Vector3.one * scale;
                _plates.Add(plate);
            }

            // Real bar art (UiSkin) goes over the drawn bars, the same as on the portraits.
            UiSkin skin = UiSkin.Current;
            if (skin == null)
                return;
            for (int i = 0; i < _plates.Count; i++)
                skin.ApplyToPortrait(_plates[i].Rect);
        }

        // Builds one plate that sits above an Apostle's piece.
        private Plate BuildPlate(int apostleId)
        {
            var plate = new Plate { ApostleId = apostleId };
            plate.Rect = NewRect("Plate " + apostleId, _root);
            plate.Rect.anchorMin = plate.Rect.anchorMax = new Vector2(0.5f, 0.5f);
            plate.Rect.pivot = new Vector2(0.5f, 0f); // bottom centre sits on the piece
            plate.Rect.sizeDelta = new Vector2(Width, Height);
            plate.Group = plate.Rect.gameObject.AddComponent<CanvasGroup>();

            plate.Background = AddImage(plate.Rect.gameObject);
            GothicTheme.StylePanel(plate.Background, false);
            plate.Frame = GothicTheme.AddThemeFrame(plate.Rect, GothicTheme.GoldDim);
            plate.Button = plate.Rect.gameObject.AddComponent<Button>();
            plate.Button.targetGraphic = plate.Background;
            plate.Button.transition = Selectable.Transition.None;
            int id = apostleId;
            plate.Button.onClick.AddListener(() => OnPlateClicked(id));

            // A colour strip on the left edge: the same colour as the Apostle's disc and hand.
            RectTransform strip = NewRect("Colour", plate.Rect);
            Place(strip, 0f, 0f, 4f, Height);
            plate.SeatColor = AddImage(strip.gameObject);

            // Souls in a gold badge on the left.
            RectTransform badge = NewRect("SoulsBadge", plate.Rect);
            Place(badge, 8f, (Height - BadgeSize) / 2f, BadgeSize, BadgeSize);
            AddImage(badge.gameObject).color = UiKit.Inset;
            GothicTheme.AddThemeFrame(badge, SoulsColor, 3f);
            plate.Souls = NewText("Souls", badge, "0", 20f, FontStyles.Bold);
            Stretch(plate.Souls.rectTransform);
            plate.Souls.alignment = TextAlignmentOptions.Center;
            plate.Souls.color = SoulsColor;
            plate.SoulLockBadge = ApostleBarStatus.Create(badge, "LOCK", UiKit.GoldBright, 36f, 14f);
            UiKit.At(plate.SoulLockBadge, 2f, BadgeSize - 6f, 36f, 14f);

            plate.Name = NewText("Name", plate.Rect, PlayerNames.Get(apostleId), 16f, FontStyles.Bold);
            Place(plate.Name.rectTransform, BarLeft, 4f, BarWidth, 20f);
            ApplySeatColor(plate);
            plate.Name.overflowMode = TextOverflowModes.Ellipsis;
            plate.Name.textWrappingMode = TextWrappingModes.NoWrap;

            // The Vessel bar, with its number on top.
            RectTransform vessel = NewBar("VesselBar", plate.Rect, BarLeft, 26f, BarWidth, 16f, VesselColor,
                out plate.VesselFill, out plate.VesselFillImage);
            plate.ShieldFill = ApostleHealthDisplay.CreateShield(plate.VesselFill);
            // The white trail and "-N" pop on the drawn bar. Removed again below when HUD art replaces this bar:
            // the art's own bars carry the same effect.
            plate.VesselTrail = BarTrail.Attach(plate.Rect.gameObject, plate.VesselFill, plate.VesselFillImage,
                vessel, BarTrail.HealPopColor, popOnLoss: true);
            plate.Vessel = NewText("Label", vessel, "", 12f, FontStyles.Bold);
            Stretch(plate.Vessel.rectTransform);
            plate.Vessel.alignment = TextAlignmentOptions.Center;
            plate.CorruptionBadge = ApostleBarStatus.Create(vessel, "CORRUPTED", ApostleBarStatus.CorruptedTint, 66f, 16f);
            plate.CorruptionBadge.anchoredPosition = new Vector2(70f, 0f);

            // A thin Corruption bar under the health bar.
            NewBar("CorruptionBar", plate.Rect, BarLeft, 46f, BarWidth, 8f, CorruptionColor,
                out plate.CorruptionFill, out plate.CorruptionFillImage);

            // A small tag above the plate: AWAKENED, SOULLOCKED, or TAP TO PICK.
            // The plate itself is scaled by PhoneScale on phones, so the size is raised to land on 26 canvas px
            // there (20 on desktop). The tag and buff line are the only plate texts left once the HUD art is on.
            float readable = Application.isMobilePlatform ? Mathf.Ceil(26f / PhoneScale) : 20f;
            plate.Tag = NewText("Tag", plate.Rect, "", readable, FontStyles.Bold);
            plate.Tag.rectTransform.anchorMin = new Vector2(0f, 1f);
            plate.Tag.rectTransform.anchorMax = new Vector2(1f, 1f);
            plate.Tag.rectTransform.pivot = new Vector2(0.5f, 0f);
            plate.Tag.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            plate.Tag.rectTransform.sizeDelta = new Vector2(0f, TagHeight);
            plate.Tag.textWrappingMode = TextWrappingModes.NoWrap;
            plate.Tag.alignment = TextAlignmentOptions.Center;
            plate.Tag.color = GothicTheme.GoldBright;

            // Buffs in force or starting next round, on one line above the plate.
            plate.Buffs = NewText("Buffs", plate.Rect, "", readable, FontStyles.Normal);
            plate.Buffs.rectTransform.anchorMin = new Vector2(0f, 1f);
            plate.Buffs.rectTransform.anchorMax = new Vector2(1f, 1f);
            plate.Buffs.rectTransform.pivot = new Vector2(0.5f, 0f);
            plate.Buffs.rectTransform.anchoredPosition = new Vector2(0f, TagGap);
            // Wider than the plate (60 each side): the larger buff text would otherwise be cut off.
            plate.Buffs.rectTransform.sizeDelta = new Vector2(120f, BuffLineHeight);
            plate.Buffs.overflowMode = TextOverflowModes.Ellipsis;
            plate.Buffs.alignment = TextAlignmentOptions.Center;
            plate.Buffs.textWrappingMode = TextWrappingModes.NoWrap;

            plate.Frame.transform.SetAsLastSibling(); // the gold edge over everything inside
            plate.Art = ApostleHudArt.Create(plate.Rect, apostleId, Width);
            if (plate.Art != null)
            {
                if (plate.VesselTrail != null)
                {
                    Destroy(plate.VesselTrail);
                    plate.VesselTrail = null;
                }
                foreach (Transform child in plate.Rect)
                    if (child != plate.Art.transform && child != plate.Tag.transform && child != plate.Buffs.transform)
                        child.gameObject.SetActive(false);
                plate.Art.AttachSeatMarker(plate.SeatColor.rectTransform);
                ApplySeatColor(plate);
            }
            return plate;
        }

        // A bar: dark back, a "Fill" child and a "ThemeFrame" child (the names UiSkin looks for).
        private static RectTransform NewBar(string name, RectTransform parent, float x, float y, float width,
            float height, Color fillColor, out RectTransform fill, out Image fillImage)
        {
            RectTransform bar = NewRect(name, parent);
            Place(bar, x, y, width, height);
            AddImage(bar.gameObject);
            fill = NewRect("Fill", bar);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            fill.pivot = new Vector2(0f, 0.5f);
            fillImage = AddImage(fill.gameObject);
            fillImage.color = fillColor;
            GothicTheme.StyleRuntimeBar(bar); // dark back, fill sheen and a faint gold "ThemeFrame"
            return bar;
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
            // The plate is a Button (for targeting), but its texts are stats, not a button label: keep the
            // pixel font instead of the serif button font.
            UiKit.ApplyTypography(tmp, name == "Name", allowButtonFont: false);
            return tmp;
        }
    }
}
