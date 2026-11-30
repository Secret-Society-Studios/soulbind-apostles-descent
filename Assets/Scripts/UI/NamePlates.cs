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
    /// A name plate floating above every Apostle's avatar, like a MOBA health bar, in the "gilded reliquary" look:
    /// a near-black panel with a chunky gold edge, a sunken HP well (with a shield segment and a tick every
    /// 10 HP), and a row of Souls and Corruption pips. There is no name row: the seat-number diamond that hangs
    /// off the left edge says who it is (the same number shows in the turn queue). Any buffs
    /// in force or starting next round sit in a small chip above it. They replace the opponents' portrait
    /// row at the top. While a combo target is being picked, a plate can be tapped to pick that Apostle.
    /// MatchHud creates it at runtime, so it needs no setup. Every drawn piece has an optional UiSkin slot
    /// (plateFrame, plateSeatDiamond, platePip) that art can replace later.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class NamePlates : MonoBehaviour
    {
        // Sizes in canvas pixels (the canvas is 1920 x 1080). Phones draw plates at UiKit.PhoneHudScale.
        private const float Width = 300f;
        // Frame, outside in: a 2 px near-black outline just outside the plate, a 2 px gold border, a 2 px raised
        // line, and the content. The border and raised line sit inside Pad, so content starts 4 px from the edge.
        private const float Pad = 4f;
        private const float InnerWidth = Width - 2f * Pad;   // 292
        private const float RimThickness = 2f;
        private const float HpY = Pad;
        private const float HpHeight = 34f;
        private const float StatsGap = 6f;        // between the HP well and the pips row
        private const float StatsY = HpY + HpHeight + StatsGap;
        private const float StatsHeight = 18f;
        private const float Height = StatsY + StatsHeight + Pad;   // 66
        private const float IconSize = 18f;
        private const float PipWidth = 5f;
        private const float PipHeight = 14f;
        private const float PipTopHeight = 2f;    // the lit top edge of a pip
        private const float NumberWidth = 30f;    // the Souls / Corruption number boxes (two digits)
        private const int TickCount = 9;          // a line every 10 HP; up to 90 HP of bar scale
        private const float TickWidth = 2f;
        private const float BandHeight = 3f;      // the lit top edge and shaded bottom edge of a fill
        private const float GapAbovePiece = 28f;  // between the top of the piece and the plate
        private const float FarOpacity = 0.07f;
        // Plates stay this far inside the safe area on every side, so a rounded corner never cuts one.
        private const float EdgeMargin = 16f;
        // The top strip (turn strip, round/phase box) is about 150 canvas px tall. Plates never enter it.
        private const float TopLane = 150f;
        private const float GapBelowFeet = 10f;   // a flipped plate hangs this far under the piece's base
        private const float BuffLineHeight = 32f;
        private const float DiamondSide = 34f;    // the square that is turned 45 degrees
        private const float SeatBadgeSize = 48f;  // that diamond's width across (34 x 1.414), left of the plate
        private const float SeatBadgeGap = 4f;    // between the diamond and the plate
        private const float TagHeight = 30f;
        private const float TagGap = 4f;          // between the plate, or the buff line, and the tag
        private const float ChipPad = 4f;         // horizontal padding inside the buff chip's 2 px border

        
        private sealed class PipSet
        {
            public RectTransform Row;
            public Image[] Fill;
            public Image[] Top;   // the 2 px lit edge; null entries when a pip sprite is used
            public int Shown = -1;
        }

        private sealed class Plate
        {
            public CanvasGroup Group;
            public int ApostleId;
            public RectTransform Rect;
            public Image Background;
            public Image[] Border;      // the four gold edges, tinted gold-bright on the current turn
            public bool FrameArt;       // the skin's plateFrame replaces the drawn panel and border
            public Button Button;
            public bool Pickable;
            public TMP_Text Souls;
            public TMP_Text Corruption;
            public TMP_Text Tag;
            public TMP_Text Buffs;
            public RectTransform BuffChip;
            public TMP_Text Vessel;
            public RectTransform VesselFill;
            public RectTransform ShieldFill;
            public Image VesselFillImage;
            public Image FillShine;
            public Image FillShade;
            public RectTransform[] Ticks;
            public float TickCapacity = -1f;
            public BarTrail VesselTrail;
            public PipSet SoulPips;
            public PipSet CorruptionPips;
            public RectTransform SoulsIcon;
            public RectTransform CorruptionIcon;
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
                switch (type)
                {
                    case SpecialTileType.Heal: return plate.Vessel.rectTransform;
                    case SpecialTileType.Purify: return plate.CorruptionIcon;
                    default: return plate.SoulsIcon;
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
            UiKit.SafeInsetValues safe = UiKit.SafeInsets(_root);
            BoardView board = _controller.BoardView;
            float left = area.xMin + safe.Left;
            float right = area.xMax - safe.Right;
            float topInset = Mathf.Max(safe.Top / Mathf.Max(1f, area.height),
                board != null ? board.ReservedTopFraction : 0f);
            float bottomInset = Mathf.Max(safe.Bottom / Mathf.Max(1f, area.height),
                board != null ? board.ReservedBottomFraction : 0f);
            // The reserved lane is the larger of the notch, the board's reserved strip and the HUD's top strip.
            // While the tutorial coach card is up it is part of that strip too.
            float coach = TutorialGuide.CoveredHeight;
            float laneTop = Mathf.Max(area.height * topInset, TopLane, coach > 0f ? coach + 10f : 0f);
            float top = area.yMax - laneTop - EdgeMargin;
            float bottom = area.yMin + area.height * bottomInset + EdgeMargin;
            float pieceGap = Mathf.Max(GapAbovePiece, TurnQueueClearance);
            float opacity = EnemyOpacity;
            // Plates fade with distance from the viewer's own piece. An eliminated viewer's piece stays where
            // they died (or is gone), so that stale spot must not count: with no live piece, plates show at full strength.
            ApostleView viewer = _controller.GetPieceView(_controller.ViewerId);
            if (viewer != null && (!viewer.gameObject.activeInHierarchy || !IsAlive(_controller.ViewerId)))
                viewer = null;
            float tileSize = board != null
                ? Vector3.Distance(board.GetWorldPosition(default), board.GetWorldPosition(default(HexCoord).Neighbor(0)))
                : 1f;
            tileSize = Mathf.Max(0.01f, tileSize);

            for (int i = 0; i < _plates.Count; i++)
            {
                Plate plate = _plates[i];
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
                // No live viewer piece (eliminated or spectating): every plate is "near", so none is faded or
                // left half-lit by the dead piece's old position.
                float proximity = 1f;
                if (viewer != null)
                {
                    float distance = Vector3.Distance(viewer.transform.position, plate.Piece.transform.position) / tileSize;
                    proximity = Mathf.InverseLerp(5f, 1.25f, distance);
                }
                plate.Group.alpha = (plate.Pickable ? 1f : Mathf.SmoothStep(FarOpacity, 1f, proximity)) * opacity;

                // The camera canvas updates its world transform before rendering. Reading that
                // transform here can lag a camera move; viewport coordinates avoid that dependency.
                Vector2 local = area.min + Vector2.Scale(area.size, new Vector2(viewport.x, viewport.y));
                // Use the current height so compact and expanded plates both clear the turn strip.
                float scale = plate.Rect.localScale.y;
                Vector2 spot = local + new Vector2(0f, pieceGap);
                float half = plate.Rect.rect.width * scale / 2f;
                // The seat diamond hangs off the plate's left side; keep it on screen too.
                float badgeRoom = (SeatBadgeSize + SeatBadgeGap) * scale;
                float tagRoom = TagGap + plate.BuffRoom + plate.Tag.rectTransform.rect.height;
                float upper = top - (plate.Rect.rect.height + tagRoom) * scale;
                float minX = left + EdgeMargin + half + badgeRoom;
                spot.x = Mathf.Clamp(spot.x, minX, Mathf.Max(minX, right - EdgeMargin - half));
                // Too close to the top strip: hang the plate under the piece's base instead of clamping it onto the
                // piece (or into the strip). The tag and buff chip then sit between plate and piece.
                if (spot.y > upper)
                {
                    Vector3 feet = cam.WorldToViewportPoint(plate.Piece.transform.position);
                    Vector2 feetLocal = area.min + Vector2.Scale(area.size, new Vector2(feet.x, feet.y));
                    spot.y = feetLocal.y - GapBelowFeet - (plate.Rect.rect.height + tagRoom) * scale;
                }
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
                bool isAwakened = ascension.HasAwakened && ascension.AwakenedId == apostle.Id;
                bool isPickable = _controller.IsChoosingComboTarget && !isCurrent && !apostle.IsEliminated;
                bool isPrimaryTarget = _controller.IsLocalTurn && match.Engagement == EngagementState.Engaged
                    && match.EngagedTargetId == apostle.Id;
                bool corrupted = !apostle.IsEliminated && apostle.IsCorrupted;

                int souls = StrikeDisplay.ShownSouls(apostle);
                plate.Souls.text = souls.ToString();
                plate.Corruption.text = apostle.Corruption.ToString();
                SetPips(plate.SoulPips, souls, UiKit.Gold, UiKit.GoldBright);
                SetPips(plate.CorruptionPips, apostle.Corruption, UiKit.PipCorruption, UiKit.PipCorruptionTop);

                int vessel = SoulBind.Managers.StrikeDisplay.ShownVessel(apostle);
                int defense = StrikeDisplay.ShownDefense(apostle);
                plate.Vessel.text = $"{vessel}/{GameConstants.MaxVessel}"; // the shield number is on the bar
                ApostleHealthDisplay.GetSegments(vessel, defense, out float healthEnd, out float shieldEnd);
                if (plate.VesselTrail != null)
                    plate.VesselTrail.Set(healthEnd, vessel);
                else
                    plate.VesselFill.anchorMax = new Vector2(healthEnd, 1f);
                ApostleHealthDisplay.ShowShield(plate.ShieldFill, plate.VesselFill, healthEnd, shieldEnd, defense);
                PlaceTicks(plate, ApostleHealthDisplay.GetCapacity(vessel, defense));
                // Corruption turns the HP fill purple; the bands follow so the fill keeps its bevel.
                plate.VesselFillImage.color = corrupted ? ApostleBarStatus.CorruptedTint : ApostleHealthRing.RingHealthColor;
                plate.FillShine.color = corrupted ? UiKit.CorruptedHighlight : UiKit.HpHighlight;
                plate.FillShade.color = corrupted ? UiKit.CorruptedShade : UiKit.HpShade;
                ApostleBarStatus.Show(plate.SoulLockBadge, !apostle.IsEliminated && apostle.IsSoullocked);
                ApostleBarStatus.Show(plate.CorruptionBadge, corrupted);

                plate.Tag.text = isPickable ? "TAP TO PICK"
                    : isPrimaryTarget ? "PRIMARY TARGET"
                    : isCurrent ? "TURN"
                    : isAwakened ? "AWAKENED"
                    : apostle.IsSoullocked ? "SOULLOCKED"
                    : string.Empty;

                // The buff chip sits just above the plate, sized to its text; the tag moves up over it.
                plate.Buffs.text = BuffText.Format(apostle, "  ");
                bool hasBuffs = plate.Buffs.text.Length > 0;
                plate.BuffRoom = hasBuffs ? BuffLineHeight : 0f;
                if (plate.BuffChip.gameObject.activeSelf != hasBuffs)
                    plate.BuffChip.gameObject.SetActive(hasBuffs);
                if (hasBuffs)
                {
                    // Wider than the plate is allowed (60 each side): the larger buff text would otherwise be cut off.
                    float chipWidth = Mathf.Min(Width + 120f,
                        plate.Buffs.GetPreferredValues(plate.Buffs.text).x + 2f * (RimThickness + ChipPad));
                    plate.BuffChip.sizeDelta = new Vector2(chipWidth, BuffLineHeight - 2f);
                }
                plate.Tag.rectTransform.anchoredPosition = new Vector2(0f, TagGap + plate.BuffRoom);

                plate.Pickable = isPickable;
                // Drawn: panel colour, with the gold edge going bright on the current turn. Skin art is tinted instead.
                plate.Background.color = isPickable ? UiKit.Pickable
                    : plate.FrameArt ? (isCurrent ? UiKit.GoldBright : Color.white)
                    : UiKit.Panel;
                if (!plate.FrameArt)
                {
                    Color edge = isCurrent ? UiKit.GoldBright : UiKit.GoldLine;
                    for (int e = 0; e < plate.Border.Length; e++)
                        plate.Border[e].color = edge;
                }
                // Plates only take taps while a combo target is being chosen. The rest of the time they let taps
                // through, so a plate floating over the board never blocks a tile (it did on phones).
                plate.Background.raycastTarget = isPickable;
                plate.Button.interactable = isPickable;
            }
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

        // Lights the first `lit` pips and dims the rest. Skipped when nothing changed.
        private static void SetPips(PipSet pips, int lit, Color litColor, Color litTop)
        {
            if (pips.Shown == lit)
                return;
            pips.Shown = lit;
            for (int i = 0; i < pips.Fill.Length; i++)
            {
                bool on = i < lit;
                pips.Fill[i].color = on ? litColor : UiKit.PipUnlit;
                if (pips.Top[i] != null)
                    pips.Top[i].color = on ? litTop : UiKit.PipUnlitTop;
            }
        }

        // Puts a dark line at every 10 HP of the bar's scale. A shield can push the scale above max HP, so the
        // lines move with it and stay true to the fill.
        private static void PlaceTicks(Plate plate, float capacity)
        {
            if (Mathf.Approximately(plate.TickCapacity, capacity))
                return;
            plate.TickCapacity = capacity;
            for (int i = 0; i < plate.Ticks.Length; i++)
            {
                float hp = (i + 1) * 10f;
                bool show = hp < capacity;
                if (plate.Ticks[i].gameObject.activeSelf != show)
                    plate.Ticks[i].gameObject.SetActive(show);
                if (!show)
                    continue;
                float x = hp / capacity;
                plate.Ticks[i].anchorMin = new Vector2(x, 0f);
                plate.Ticks[i].anchorMax = new Vector2(x, 1f);
            }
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
            float scale = UiKit.HudScale;
            foreach (ApostleState apostle in match.Battlefield.Apostles)
            {
                Plate plate = BuildPlate(apostle.Id);
                plate.Rect.localScale = Vector3.one * scale;
                _plates.Add(plate);
            }
        }

        // Builds one plate that sits above an Apostle's piece.
        private Plate BuildPlate(int apostleId)
        {
            UiSkin skin = UiSkin.Current;
            // The plate is scaled by PhoneScale on phones, so the size is raised to land on 26 canvas px there
            // (20 on desktop). Every text on the plate uses it.
            float readable = Application.isMobilePlatform ? Mathf.Ceil(26f / UiKit.PhoneHudScale) : 20f;

            var plate = new Plate { ApostleId = apostleId };
            plate.Rect = NewRect("Plate " + apostleId, _root);
            plate.Rect.anchorMin = plate.Rect.anchorMax = new Vector2(0.5f, 0.5f);
            plate.Rect.pivot = new Vector2(0.5f, 0f); // bottom centre sits on the piece
            plate.Rect.sizeDelta = new Vector2(Width, Height);
            plate.Group = plate.Rect.gameObject.AddComponent<CanvasGroup>();

            // The panel. The skin's frame art replaces the drawn fill and edges; otherwise three 2 px lines (thin
            // 1 px lines vanish at real size): a near-black outline just outside, the gold border, and a raised
            // line just inside.
            plate.Background = AddImage(plate.Rect.gameObject);
            plate.Background.color = UiKit.Panel;
            Sprite frameArt = skin != null ? skin.PlateFrame : null;
            plate.FrameArt = frameArt != null;
            if (plate.FrameArt)
            {
                plate.Background.sprite = frameArt;
                plate.Background.type = Image.Type.Sliced;
                plate.Border = new Image[0];
            }
            else
            {
                AddRim(plate.Rect, "PlateOutline", -RimThickness, RimThickness, UiKit.PlateOutline);
                plate.Border = AddRim(plate.Rect, "PlateBorder", 0f, RimThickness, UiKit.GoldLine);
                AddRim(plate.Rect, "PlateRaised", RimThickness, RimThickness, UiKit.Raised);
            }
            plate.Button = plate.Rect.gameObject.AddComponent<Button>();
            plate.Button.targetGraphic = plate.Background;
            plate.Button.transition = Selectable.Transition.None;
            int id = apostleId;
            plate.Button.onClick.AddListener(() => OnPlateClicked(id));

            BuildHpWell(plate, skin, readable);
            BuildStatsRow(plate, skin, readable);

            // A small tag above the plate: AWAKENED, SOULLOCKED, or TAP TO PICK.
            plate.Tag = NewText("Tag", plate.Rect, "", readable, FontStyles.Bold);
            plate.Tag.rectTransform.anchorMin = new Vector2(0f, 1f);
            plate.Tag.rectTransform.anchorMax = new Vector2(1f, 1f);
            plate.Tag.rectTransform.pivot = new Vector2(0.5f, 0f);
            plate.Tag.rectTransform.anchoredPosition = new Vector2(0f, TagGap);
            plate.Tag.rectTransform.sizeDelta = new Vector2(0f, TagHeight);
            plate.Tag.textWrappingMode = TextWrappingModes.NoWrap;
            plate.Tag.alignment = TextAlignmentOptions.Center;
            plate.Tag.color = UiKit.GoldBright;

            // Buffs in force or starting next round, in a chip above the plate. Hidden while there are none.
            plate.BuffChip = NewRect("BuffChip", plate.Rect);
            plate.BuffChip.anchorMin = plate.BuffChip.anchorMax = new Vector2(0.5f, 1f);
            plate.BuffChip.pivot = new Vector2(0.5f, 0f);
            plate.BuffChip.anchoredPosition = new Vector2(0f, TagGap); // a 4 px gap above the plate
            plate.BuffChip.sizeDelta = new Vector2(120f, BuffLineHeight - 2f);
            AddImage(plate.BuffChip.gameObject).color = UiKit.Inset;
            AddRim(plate.BuffChip, "ChipBorder", 0f, RimThickness, UiKit.Gold);
            plate.Buffs = NewText("Buffs", plate.BuffChip, "", readable, FontStyles.Normal);
            UiKit.Stretch(plate.Buffs.rectTransform);
            plate.Buffs.rectTransform.offsetMin = new Vector2(RimThickness + ChipPad, 0f);
            plate.Buffs.rectTransform.offsetMax = new Vector2(-(RimThickness + ChipPad), 0f);
            plate.Buffs.overflowMode = TextOverflowModes.Ellipsis;
            plate.Buffs.alignment = TextAlignmentOptions.Center;
            plate.Buffs.textWrappingMode = TextWrappingModes.NoWrap;
            plate.Buffs.color = UiKit.GoldBright; // buff kinds keep their own colour tags on top of this
            plate.BuffChip.gameObject.SetActive(false);

            BuildSeatDiamond(plate, skin, readable);
            return plate;
        }

        // The sunken HP row: a dark-bordered well with a bronze inner rim, the fill, a shield segment after it,
        // a tick every 10 HP, the HP number, and the corrupted mark at the right end.
        private void BuildHpWell(Plate plate, UiSkin skin, float readable)
        {
            RectTransform well = NewRect("VesselWell", plate.Rect);
            Place(well, Pad, HpY, InnerWidth, HpHeight);
            AddImage(well.gameObject).color = UiKit.PlateOutline;
            RectTransform rim = NewRect("WellRim", well);
            UiKit.Stretch(rim, 2f);      // 2 px dark border
            AddImage(rim.gameObject).color = UiKit.BronzeLine;
            RectTransform track = NewRect("VesselTrack", rim);
            UiKit.Stretch(track, 2f);    // 2 px bronze rim
            AddImage(track.gameObject).color = UiKit.HpTrack;

            RectTransform fill = NewRect("Fill", track);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            fill.pivot = new Vector2(0f, 0.5f);
            plate.VesselFill = fill;
            plate.VesselFillImage = AddImage(fill.gameObject);
            plate.VesselFillImage.color = ApostleHealthRing.RingHealthColor;
            Image[] bands = AddBands(fill, UiKit.HpHighlight, UiKit.HpShade);
            plate.FillShine = bands[0];
            plate.FillShade = bands[1];

            // Created after the fill so the white damage trail slots in under it and the shield lands after it.
            plate.ShieldFill = ApostleHealthDisplay.CreateShield(fill, readable);
            Image[] shieldBands = AddBands(plate.ShieldFill, UiKit.ShieldHighlight, UiKit.ShieldShade);
            shieldBands[0].transform.SetSiblingIndex(0); // under the number, which must stay legible
            shieldBands[1].transform.SetSiblingIndex(0);
            // The white trail and "-N" pop. The host is the plate, which stays active while the plate shows.
            plate.VesselTrail = BarTrail.Attach(plate.Rect.gameObject, fill, plate.VesselFillImage, well,
                BarTrail.HealPopColor, popOnLoss: true);

            plate.Ticks = new RectTransform[TickCount];
            for (int i = 0; i < TickCount; i++)
            {
                RectTransform tick = NewRect("Tick " + (i + 1), track);
                tick.pivot = new Vector2(0.5f, 0.5f);
                tick.anchorMin = new Vector2(0.5f, 0f);
                tick.anchorMax = new Vector2(0.5f, 1f);
                tick.sizeDelta = new Vector2(TickWidth, 0f);
                tick.anchoredPosition = Vector2.zero;
                AddImage(tick.gameObject).color = UiKit.PlateTick;
                tick.gameObject.SetActive(false);
                plate.Ticks[i] = tick;
            }

            plate.Vessel = NewText("Label", well, "", readable, FontStyles.Bold);
            UiKit.Stretch(plate.Vessel.rectTransform, 2f);
            plate.Vessel.alignment = TextAlignmentOptions.Center;
            plate.Vessel.textWrappingMode = TextWrappingModes.NoWrap;
            plate.Vessel.color = Color.white;
            var outline = plate.Vessel.gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = UiKit.ButtonTextOutline;
            outline.effectDistance = new Vector2(1f, -1f);

            // The same flame mark as before ("!" without art), at the right end of the well.
            plate.CorruptionBadge = ApostleBarStatus.CreateIcon(well, skin != null ? skin.ApostleHudCorruptionIcon : null,
                "!", ApostleBarStatus.CorruptedTint, ApostleBarStatus.IconBadgeSize(readable));
            plate.CorruptionBadge.anchoredPosition = new Vector2(-3f, 0f);
            NoRaycast(plate.CorruptionBadge);
        }

        // Souls on the left (coin, 20 pips, number), Corruption on the right (flame, 10 pips, number).
        private void BuildStatsRow(Plate plate, UiSkin skin, float readable)
        {
            Sprite pipArt = skin != null ? skin.PlatePip : null;
            // Left to right: 18 icon, 3, 20 pips (119), 3, number (30) = 173 px from x 4; the right group is
            // 18 + 3 + 59 + 3 + 30 = 113 px and ends at x 296. That leaves a 6 px gap in the middle (292 inner).
            const float gap = 3f;
            float pipsWide = 0f;

            plate.SoulsIcon = AddIcon(plate.Rect, "SoulsIcon", skin != null ? skin.ApostleHudSoulIcon : null,
                Pad, StatsY, IconSize, UiKit.Gold, UiKit.GoldBright, IconSize / 2f);
            float soulPipX = Pad + IconSize + gap;
            plate.SoulPips = BuildPips(plate.Rect, "SoulPips", GameConstants.SoulsToAwaken, soulPipX, pipArt);
            float soulPipEnd = soulPipX + plate.SoulPips.Row.sizeDelta.x;
            plate.Souls = NewText("Souls", plate.Rect, "0", readable, FontStyles.Bold);
            Place(plate.Souls.rectTransform, soulPipEnd + gap, StatsY, NumberWidth, StatsHeight);
            plate.Souls.textWrappingMode = TextWrappingModes.NoWrap;
            plate.Souls.overflowMode = TextOverflowModes.Overflow;
            plate.Souls.color = UiKit.Gold;
            // The padlock (or LOCK where it fits) sits over the right end of the Souls pips.
            plate.SoulLockBadge = ApostleBarStatus.CreateSoulLock(plate.SoulPips.Row, readable,
                plate.SoulPips.Row.sizeDelta.x);
            NoRaycast(plate.SoulLockBadge);

            // The Corruption group is packed against the right edge so the two groups never overlap.
            pipsWide = (GameConstants.SevereCorruptionThreshold - 1) * (PipWidth + 1f) + PipWidth;
            float rightStart = Width - Pad - (IconSize + gap + pipsWide + gap + NumberWidth);
            plate.CorruptionIcon = AddIcon(plate.Rect, "CorruptionIcon", skin != null ? skin.ApostleHudCorruptionIcon : null,
                rightStart, StatsY, IconSize, UiKit.PipCorruption, ApostleBarStatus.CorruptedTint, 4f);
            float corruptionPipX = rightStart + IconSize + gap;
            plate.CorruptionPips = BuildPips(plate.Rect, "CorruptionPips", GameConstants.SevereCorruptionThreshold, corruptionPipX, pipArt);
            float corruptionPipEnd = corruptionPipX + plate.CorruptionPips.Row.sizeDelta.x;
            plate.Corruption = NewText("Corruption", plate.Rect, "0", readable, FontStyles.Bold);
            Place(plate.Corruption.rectTransform, corruptionPipEnd + gap, StatsY, NumberWidth, StatsHeight);
            plate.Corruption.textWrappingMode = TextWrappingModes.NoWrap;
            plate.Corruption.overflowMode = TextOverflowModes.Overflow;
            plate.Corruption.color = ApostleBarStatus.CorruptedTint;
        }

        // The seat number (1-6) in a gold diamond just outside the plate's left edge, centred on the HP row, with
        // the number upright on top. Seats were told apart by colour alone, which fails for colour-blind players; the
        // same number shows in the turn queue, so it also ties a plate to its queue badge.
        private void BuildSeatDiamond(Plate plate, UiSkin skin, float readable)
        {
            RectTransform seat = NewRect("SeatNumber", plate.Rect);
            Place(seat, -(SeatBadgeSize + SeatBadgeGap), HpY + HpHeight / 2f - SeatBadgeSize / 2f,
                SeatBadgeSize, SeatBadgeSize);
            Sprite art = skin != null ? skin.PlateSeatDiamond : null;
            if (art != null)
            {
                RectTransform picture = NewRect("Diamond", seat);
                UiKit.Stretch(picture);
                Image image = AddImage(picture.gameObject);
                image.sprite = art;
                image.preserveAspect = true;
            }
            else
            {
                // A 34 px square turned 45 degrees: 2 px dark outline, 2 px gold border, inset fill.
                RectTransform diamond = NewRect("Diamond", seat);
                diamond.anchorMin = diamond.anchorMax = diamond.pivot = new Vector2(0.5f, 0.5f);
                diamond.anchoredPosition = Vector2.zero;
                diamond.sizeDelta = new Vector2(DiamondSide, DiamondSide);
                diamond.localRotation = Quaternion.Euler(0f, 0f, 45f);
                AddImage(diamond.gameObject).color = UiKit.PlateOutline;
                RectTransform border = NewRect("DiamondBorder", diamond);
                UiKit.Stretch(border, RimThickness);
                AddImage(border.gameObject).color = UiKit.Gold;
                RectTransform fill = NewRect("DiamondFill", border);
                UiKit.Stretch(fill, RimThickness);
                AddImage(fill.gameObject).color = UiKit.Inset;
            }
            // A sibling of the diamond, not a child, so it is not turned with it.
            TMP_Text number = NewText("Number", seat, plate.ApostleId.ToString(), readable, FontStyles.Bold);
            UiKit.Stretch(number.rectTransform);
            number.alignment = TextAlignmentOptions.Center;
            number.textWrappingMode = TextWrappingModes.NoWrap;
            number.overflowMode = TextOverflowModes.Overflow;
            number.color = UiKit.Text;
        }

        // A row of pips, 5 x 14 with 1 px gaps. Each is a fill with a 2 px lit edge on top (or the skin's pip
        // sprite, tinted).
        private static PipSet BuildPips(RectTransform parent, string name, int count, float x, Sprite art)
        {
            const float width = PipWidth;
            float pitch = width + 1f;
            var set = new PipSet { Fill = new Image[count], Top = new Image[count] };
            set.Row = NewRect(name, parent);
            Place(set.Row, x, StatsY, (count - 1) * pitch + width, StatsHeight);
            for (int i = 0; i < count; i++)
            {
                RectTransform pip = NewRect("Pip " + (i + 1), set.Row);
                Place(pip, i * pitch, (StatsHeight - PipHeight) / 2f, width, PipHeight);
                set.Fill[i] = AddImage(pip.gameObject);
                set.Fill[i].color = UiKit.PipUnlit;
                if (art != null)
                {
                    set.Fill[i].sprite = art;
                    continue;
                }
                RectTransform top = NewRect("Top", pip);
                Place(top, 0f, 0f, width, PipTopHeight);
                set.Top[i] = AddImage(top.gameObject);
                set.Top[i].color = UiKit.PipUnlitTop;
            }
            return set;
        }

        // The skin's icon, or a drawn rounded stand-in when the slot is empty.
        private static RectTransform AddIcon(RectTransform parent, string name, Sprite sprite, float x, float y,
            float size, Color fallbackFill, Color fallbackBorder, float fallbackRadius)
        {
            if (sprite != null)
            {
                RectTransform icon = NewRect(name, parent);
                Place(icon, x, y, size, size);
                Image image = AddImage(icon.gameObject);
                image.sprite = sprite;
                image.preserveAspect = true;
                return icon;
            }
            RectTransform drawn = UiKit.Box(parent, name, fallbackFill, fallbackBorder, fallbackRadius);
            Place(drawn, x, y, size, size);
            NoRaycast(drawn);
            return drawn;
        }

        // The lit top edge and shaded bottom edge of a fill, as children so they follow its width.
        private static Image[] AddBands(RectTransform fill, Color highlight, Color shade)
        {
            var bands = new Image[2];
            for (int i = 0; i < 2; i++)
            {
                bool top = i == 0;
                RectTransform band = NewRect(top ? "Shine" : "Shade", fill);
                band.anchorMin = new Vector2(0f, top ? 1f : 0f);
                band.anchorMax = new Vector2(1f, top ? 1f : 0f);
                band.pivot = new Vector2(0.5f, top ? 1f : 0f);
                band.anchoredPosition = Vector2.zero;
                band.sizeDelta = new Vector2(0f, BandHeight);
                bands[i] = AddImage(band.gameObject);
                bands[i].color = top ? highlight : shade;
            }
            return bands;
        }

        // Four solid edges around a rect, instead of a sliced sprite, so a 1 px line stays crisp and needs no art.
        // A negative inset puts the line just outside the parent.
        private static Image[] AddRim(RectTransform parent, string name, float inset, float thickness, Color color)
        {
            RectTransform rim = NewRect(name, parent);
            rim.anchorMin = Vector2.zero;
            rim.anchorMax = Vector2.one;
            rim.offsetMin = new Vector2(inset, inset);
            rim.offsetMax = new Vector2(-inset, -inset);
            var edges = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                RectTransform edge = NewRect(i == 0 ? "Top" : i == 1 ? "Bottom" : i == 2 ? "Left" : "Right", rim);
                switch (i)
                {
                    case 0:
                        edge.anchorMin = new Vector2(0f, 1f); edge.anchorMax = new Vector2(1f, 1f);
                        edge.pivot = new Vector2(0.5f, 1f); edge.sizeDelta = new Vector2(0f, thickness);
                        break;
                    case 1:
                        edge.anchorMin = new Vector2(0f, 0f); edge.anchorMax = new Vector2(1f, 0f);
                        edge.pivot = new Vector2(0.5f, 0f); edge.sizeDelta = new Vector2(0f, thickness);
                        break;
                    case 2:
                        edge.anchorMin = new Vector2(0f, 0f); edge.anchorMax = new Vector2(0f, 1f);
                        edge.pivot = new Vector2(0f, 0.5f); edge.sizeDelta = new Vector2(thickness, 0f);
                        break;
                    default:
                        edge.anchorMin = new Vector2(1f, 0f); edge.anchorMax = new Vector2(1f, 1f);
                        edge.pivot = new Vector2(1f, 0.5f); edge.sizeDelta = new Vector2(thickness, 0f);
                        break;
                }
                edge.anchoredPosition = Vector2.zero;
                edges[i] = AddImage(edge.gameObject);
                edges[i].color = color;
            }
            return edges;
        }

        // UiKit.Box and the shared badges make their fills tappable; nothing inside a plate but the panel may be.
        private static void NoRaycast(RectTransform root)
        {
            if (root == null)
                return;
            foreach (Graphic graphic in root.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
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
