using System;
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
    /// 10 HP), a name, and a row of Souls and Corruption pips. Buffs in force or starting next round are chips along
    /// its bottom. They replace the opponents' portrait
    /// row at the top. While a combo target is being picked, a plate can be tapped to pick that Apostle.
    /// MatchHud creates it at runtime, so it needs no setup. Every drawn piece has an optional UiSkin slot
    /// (plateFrame, platePip; plateSeatDiamond is no longer used) that art can replace later.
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
        private const float NameHeight = 32f;
        private const float EffectWidth = 136f;
        private const float HpY = Pad + NameHeight;
        private const float HpHeight = 34f;
        private const float HpLabelWidth = 72f;
        private const float DefenseLabelWidth = 52f;
        private const float HpStatusWidth = 27f;
        private const float StatsGap = 6f;        // between the HP well and the pips row
        private const float StatsY = HpY + HpHeight + StatsGap;
        private const float StatsHeight = 18f;
        private const float Height = StatsY + StatsHeight + Pad;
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
        private const float SeatBadgeGap = 4f;    // between the plate and what hangs off its sides
        private const float ChipPad = 4f;         // horizontal padding inside a buff chip's 2 px border
        private const float ChipGap = 2f;         // between the Souls row and the chip row
        private const float ChipSpacing = 4f;     // between chips
        private const float ChipGrowSpeed = 220f; // canvas px per second the chip row opens or closes
        private const float StatusIconSize = 22f; // the padlock and the star
        private const float DotSize = 6f;         // one dot per round a buff has left
        private const float DotGap = 3f;
        private const int MaxBuffChips = 6;
        private const int MaxRoundDots = 3;

        // The compact plate keeps the name above the thin HP bar and Souls on its left.
        private const float CompactBarWidth = 196f;
        private const float CompactBarHeight = 10f;
        private const float CompactPad = 4f;
        private const float CompactWidth = CompactBarWidth + 2f * CompactPad;
        private const float CompactHeight = NameHeight + CompactBarHeight + 2f * CompactPad;
        private const float CompactIconSize = StatusIconSize;
        private const float CompactSoulsWidth = 34f; // room for "20" at the plate's text size
        private const float CompactSoulsRoom = SeatBadgeGap + CompactSoulsWidth;
        private const float BlendSeconds = 0.2f;  // full <-> compact, at normal speed

        // Separating plates: a few passes of pushing apart, easing so a plate never jitters, and a leader line.
        private const int SeparationPasses = 6;
        private const float SeparationGap = 6f;   // clear space kept between two plates
        private const float SeparationEase = 14f; // per second; about 70 ms to close most of a step
        private const float LeaderMinPush = 12f;  // a plate pushed further than this gets a leader line
        private const float LeaderThickness = 2f;
        private const float LeaderAlpha = 0.6f;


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
            public TMP_Text Name;
            public TMP_Text CompactName;
            public TMP_Text PickEffect;
            public Image TargetOutline;
            public TMP_Text Souls;
            public TMP_Text Corruption;
            public TMP_Text Vessel;
            public TMP_Text Defense;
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
            public RectTransform CorruptionBadge;
            public ApostleView Piece;

            // Full and compact looks. Full holds everything above; Compact is the small bar.
            public RectTransform Full;
            public CanvasGroup FullGroup;
            public RectTransform Compact;
            public CanvasGroup CompactGroup;
            public Image[] CompactBorder;
            public RectTransform CompactFill;
            public RectTransform CompactShield;
            public Image CompactFillImage;
            public RectTransform CompactLock;
            public Image CompactStar;
            public TMP_Text CompactSouls;
            public bool CompactIconOn;
            public bool WantFull;       // set by Refresh: own, on turn, target or being picked
            public float Blend = 1f;    // 0 full, 1 compact

            // Status chips along the bottom of the full plate.
            public RectTransform ChipRow;
            public CanvasGroup ChipGroup;
            public RectTransform ChipLock;
            public Image ChipStar;
            public Chip[] Chips;
            public float ChipHeight;
            public float ChipTarget;    // room the chip row needs (0 when there is nothing to show)
            public float ChipRoom;      // the room it has now, eased toward ChipTarget

            // Layout, rewritten every frame.
            public Vector2 Natural;     // where it wants to be next to its piece
            public Vector2 Anchor;      // the piece's top point
            public float TargetY;       // after pushing apart
            public float PushY;         // the eased push actually applied
            public float Half, LeftRoom, RightRoom, Height;
            public bool HasPos;
            public RectTransform Leader;
            public Image LeaderImage;
        }

        private sealed class Chip
        {
            public RectTransform Rect;
            public Image[] Rim;
            public TMP_Text Label;
            public Image[] Dots;
        }

        private readonly List<Plate> _plates = new List<Plate>(GameConstants.MaxPlayers);
        private readonly List<Plate> _shown = new List<Plate>(GameConstants.MaxPlayers);
        private readonly List<ApostleState> _dragTargets = new List<ApostleState>(GameConstants.MaxPlayers);
        private readonly List<ActiveBuff> _buffs = new List<ActiveBuff>(8);
        private MatchController _controller;
        private RectTransform _root;
        private Canvas _canvas;
        private Transform _hudOwner;

        internal float TurnQueueClearance { get; set; }

        /// <summary>
        /// How far down from the top of the HUD canvas the Ascension objective line reaches while it shows (else 0).
        /// Plates keep out of that band so they never sit under it.
        /// </summary>
        internal float ObjectiveLane { get; set; }

        private static Sprite _star;

        // Domain reload is off: the cached sprite is dropped on a new Play session (it is also null-checked as a Unity object).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => _star = null;

        // A drawn five-point star (white, tinted by the Image), so Awakened needs no art slot.
        private static Sprite StarSprite
        {
            get
            {
                if (_star != null)
                    return _star;
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "PlateStar"
                };
                var points = new Vector2[10];
                for (int i = 0; i < 10; i++)
                {
                    float radius = i % 2 == 0 ? 0.48f : 0.20f;
                    float angle = Mathf.PI / 2f + i * Mathf.PI / 5f;
                    points[i] = new Vector2(0.5f + Mathf.Cos(angle) * radius, 0.5f + Mathf.Sin(angle) * radius);
                }
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        // Four samples per pixel keep the edge smooth without any shader.
                        int hits = 0;
                        for (int sy = 0; sy < 2; sy++)
                            for (int sx = 0; sx < 2; sx++)
                                if (InPolygon(points, (x + 0.25f + sx * 0.5f) / size, (y + 0.25f + sy * 0.5f) / size))
                                    hits++;
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(hits * 63));
                    }
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                _star = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
                return _star;
            }
        }

        private static bool InPolygon(Vector2[] polygon, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                if ((polygon[i].y > y) != (polygon[j].y > y)
                    && x < (polygon[j].x - polygon[i].x) * (y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x)
                    inside = !inside;
            }
            return inside;
        }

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
                // The thin bar is the shared stat target on a compact plate.
                if (plate.Blend > 0.5f)
                    return plate.CompactFill;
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

        // ---------- Inspecting a plate ----------

        // Tapping (or clicking) an Apostle's piece pins its plate full, so a compact plate can be read; tapping it
        // again, or another Apostle, moves or clears the pin. Pressing and holding shows it full while held.
        // Skipped while a card is selected or a combo target is picked, where a tap on a piece already means
        // "attack" or "pick". Display only: it reads the pointer and never changes the match.
        private const float HoldSeconds = 0.35f;
        private int _pinnedId;
        private int _heldId;
        private int _pressId;          // the Apostle under the press, 0 when none
        private Vector2 _pressStart;
        private float _pressTime;
        private bool _pressing;

        private void UpdateInspect()
        {
            Match match = _controller != null ? _controller.CurrentMatch : null;
            if (match == null || match.IsOver)
            {
                _pinnedId = _heldId = 0;
                _pressing = false;
                return;
            }
            if (_pinnedId != 0 && !IsAlive(_pinnedId))
                _pinnedId = 0;

            UnityEngine.InputSystem.Pointer pointer = UnityEngine.InputSystem.Pointer.current;
            bool busy = _controller.HasSelectedCard || _controller.IsChoosingComboTarget
                || UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches.Count > 1;
            if (pointer == null || busy)
            {
                _pressing = false;
                _heldId = 0;
                return;
            }

            Vector2 position = pointer.position.ReadValue();
            float slop = MatchCamera.TapSlop();
            if (pointer.press.wasPressedThisFrame)
            {
                bool overUi = UnityEngine.EventSystems.EventSystem.current != null
                    && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
                _pressId = overUi ? 0 : ApostleUnder(match, position);
                _pressStart = position;
                _pressTime = 0f;
                _pressing = _pressId != 0;
            }
            if (!_pressing)
                return;

            // A drag (panning the camera) is not an inspect.
            if ((position - _pressStart).sqrMagnitude > slop * slop || MatchCamera.IsDragging)
            {
                _pressing = false;
                _heldId = 0;
                return;
            }

            if (pointer.press.isPressed)
            {
                _pressTime += Time.unscaledDeltaTime;
                if (_pressTime >= HoldSeconds)
                    _heldId = _pressId;
                return;
            }

            // Released: a short press toggles the pin; the end of a hold just stops showing it.
            if (_pressTime < HoldSeconds)
                _pinnedId = _pinnedId == _pressId ? 0 : _pressId;
            _heldId = 0;
            _pressing = false;
        }

        // The living Apostle (not the viewer, whose plate is hidden) on the tile under a screen point, or 0.
        private int ApostleUnder(Match match, Vector2 screenPoint)
        {
            BoardView board = _controller.BoardView;
            if (board == null || !board.TryGetTileAtScreen(screenPoint, out HexCoord tile))
                return 0;
            ApostleState apostle = match.Battlefield.GetApostleAt(tile);
            return apostle != null && !apostle.IsEliminated && apostle.Id != _controller.ViewerId ? apostle.Id : 0;
        }

        // After the pieces moved this frame (MatchController.Update), each plate sits above its piece. Three steps:
        // work out where every plate wants to be and which look it wears, push overlapping plates apart, then
        // ease each plate toward its pushed spot and draw a leader line back to its piece when it was moved far.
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
            // The reserved lane is the larger of the notch, the board's reserved strip, the HUD's top strip, the
            // Ascension objective line under it (while it shows) and, in the tutorial, the coach card.
            float coach = TutorialGuide.CoveredHeight;
            float laneTop = Mathf.Max(area.height * topInset, TopLane,
                ObjectiveLane > 0f ? ObjectiveLane + 8f : 0f, coach > 0f ? coach + 10f : 0f);
            float top = area.yMax - laneTop - EdgeMargin;
            float bottom = area.yMin + area.height * bottomInset + EdgeMargin;
            float pieceGap = Mathf.Max(GapAbovePiece, TurnQueueClearance);
            float opacity = EnemyOpacity;
            float dt = Time.unscaledDeltaTime;
            bool still = MotionStyle.ReduceMotion;
            UpdateInspect();
            // Plates fade with distance from the viewer's own piece. An eliminated viewer's piece stays where
            // they died (or is gone), so that stale spot must not count: with no live piece, plates show at full strength.
            ApostleView viewer = _controller.GetPieceView(_controller.ViewerId);
            if (viewer != null && (!viewer.gameObject.activeInHierarchy || !IsAlive(_controller.ViewerId)))
                viewer = null;
            float tileSize = board != null
                ? Vector3.Distance(board.GetWorldPosition(default), board.GetWorldPosition(default(HexCoord).Neighbor(0)))
                : 1f;
            tileSize = Mathf.Max(0.01f, tileSize);

            _shown.Clear();
            Match match = _controller.CurrentMatch;
            if (_controller.IsDraggingAttackCard)
                match.GetAttackTargets(_dragTargets);
            else
                _dragTargets.Clear();
            for (int i = 0; i < _plates.Count; i++)
            {
                Plate plate = _plates[i];
                bool attackTarget = _dragTargets.Count > 0 && _dragTargets.Contains(FindApostle(match, plate.ApostleId));
                if (plate.Piece == null)
                    plate.Piece = _controller.GetPieceView(plate.ApostleId);

                // Follow the avatar, independently of where its hand is laid out.
                bool placed = plate.Piece != null && plate.Piece.gameObject.activeInHierarchy;
                Vector3 viewport = placed ? cam.WorldToViewportPoint(plate.Piece.TopPoint) : Vector3.zero;
                bool inView = viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
                bool behindCamera = viewport.z <= 0f;
                placed &= plate.Pickable || (!behindCamera && (inView || attackTarget));
                // Your own plate would sit on your Capacity bar; your panel already shows the same.
                bool yours = plate.ApostleId == _controller.ViewerId;
                bool visible = placed && !yours && IsAlive(plate.ApostleId);
                if (plate.Rect.gameObject.activeSelf != visible)
                    plate.Rect.gameObject.SetActive(visible);
                if (!visible)
                {
                    plate.HasPos = false;
                    if (plate.Leader.gameObject.activeSelf)
                        plate.Leader.gameObject.SetActive(false);
                    continue;
                }
                // No live viewer piece (eliminated or spectating): every plate is "near", so none is faded or
                // left half-lit by the dead piece's old position.
                float proximity = 1f;
                if (viewer != null)
                {
                    float distance = Vector3.Distance(viewer.transform.position, plate.Piece.transform.position) / tileSize;
                    proximity = Mathf.InverseLerp(5f, 1.25f, distance);
                }
                // A plate that carries the turn, a target or a pick must stay readable wherever it stands.
                bool strong = plate.Pickable || attackTarget || plate.WantFull
                    || (plate.ApostleId != 0 && (plate.ApostleId == _pinnedId || plate.ApostleId == _heldId));
                plate.Group.alpha = plate.Pickable || attackTarget ? 1f
                    : (strong ? 1f : Mathf.SmoothStep(FarOpacity, 1f, proximity)) * opacity;
                plate.TargetOutline.enabled = plate.Pickable || attackTarget;
                if (plate.TargetOutline.enabled)
                    plate.TargetOutline.color = plate.Pickable ? _controller.ComboTargetColor : MatchController.AttackTargetColor;

                // Full or compact, eased so the switch is a short scale and fade, never a jump.
                float blendTarget = strong ? 0f : 1f;
                if (still || !plate.HasPos || plate.Pickable || attackTarget)
                    plate.Blend = blendTarget;
                else
                    plate.Blend = Mathf.MoveTowards(plate.Blend, blendTarget, dt / MotionStyle.Seconds(BlendSeconds));
                float e = MotionStyle.InOut(plate.Blend);
                SetLook(plate, e);
                plate.ChipRoom = still || !plate.HasPos ? plate.ChipTarget
                    : Mathf.MoveTowards(plate.ChipRoom, plate.ChipTarget, dt * ChipGrowSpeed);
                plate.Full.sizeDelta = new Vector2(Width, Height + plate.ChipRoom);
                plate.ChipGroup.alpha = plate.ChipTarget > 0f ? Mathf.Clamp01(plate.ChipRoom / plate.ChipTarget) : 0f;

                // The camera canvas updates its world transform before rendering. Reading that
                // transform here can lag a camera move; viewport coordinates avoid that dependency.
                if (behindCamera)
                {
                    // Combo targets can be anywhere on the board. Use the camera-space direction to
                    // put their plate at a screen edge when the camera has turned past their piece.
                    Vector3 direction = cam.transform.InverseTransformPoint(plate.Piece.TopPoint);
                    float extent = Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
                    viewport.x = extent > 0f ? 0.5f + 0.5f * direction.x / extent : 0.5f;
                    viewport.y = extent > 0f ? 0.5f + 0.5f * direction.y / extent : 0f;
                }
                Vector2 local = area.min + Vector2.Scale(area.size, new Vector2(viewport.x, viewport.y));
                float scale = plate.Rect.localScale.y;
                // The box this plate fills right now (full and compact blended), in canvas units.
                plate.Half = Mathf.Lerp(Width, CompactWidth, e) * scale / 2f;
                // The compact Souls number hangs off the plate's left side and the status icon off its right; keep both on screen.
                plate.LeftRoom = Mathf.Lerp(0f, CompactSoulsRoom, e) * scale;
                plate.RightRoom = Mathf.Lerp(0f, plate.CompactIconOn ? CompactIconSize + SeatBadgeGap : 0f, e) * scale;
                plate.Height = Mathf.Lerp(Height + plate.ChipRoom, CompactHeight, e) * scale;
                plate.Anchor = local;

                Vector2 spot = local + new Vector2(0f, pieceGap);
                float upper = top - plate.Height;
                float minX = left + EdgeMargin + plate.Half + plate.LeftRoom;
                spot.x = Mathf.Clamp(spot.x, minX, Mathf.Max(minX, right - EdgeMargin - plate.Half - plate.RightRoom));
                // Too close to the top strip: hang the plate under the piece's base instead of clamping it onto the
                // piece (or into the strip).
                if (spot.y > upper && !behindCamera)
                {
                    Vector3 feet = cam.WorldToViewportPoint(plate.Piece.transform.position);
                    Vector2 feetLocal = area.min + Vector2.Scale(area.size, new Vector2(feet.x, feet.y));
                    spot.y = feetLocal.y - GapBelowFeet - plate.Height;
                }
                spot.y = Mathf.Clamp(spot.y, Mathf.Min(bottom, upper), upper);
                plate.Natural = spot;
                plate.TargetY = spot.y;
                _shown.Add(plate);
            }

            Separate(bottom, top);

            // Ease each plate to its pushed spot. Only the push is eased (not the follow), so a plate still tracks its
            // piece tightly while the camera moves, but never jitters when a neighbour steps in or out.
            float ease = 1f - Mathf.Exp(-SeparationEase * dt);
            for (int i = 0; i < _shown.Count; i++)
            {
                Plate plate = _shown[i];
                float wanted = plate.TargetY - plate.Natural.y;
                plate.PushY = still || !plate.HasPos ? wanted : Mathf.Lerp(plate.PushY, wanted, ease);
                plate.HasPos = true;
                float upper = top - plate.Height;
                Vector2 spot = plate.Natural;
                spot.y = Mathf.Clamp(spot.y + plate.PushY, Mathf.Min(bottom, upper), upper);
                plate.Rect.anchoredPosition = spot;
                DrawLeader(plate, spot);
            }
        }

        // Switches a plate between its full and compact look: the full panel shrinks and fades out as the compact
        // one grows and fades in. An invisible look is switched off so it costs nothing and cannot catch a tap.
        private static void SetLook(Plate plate, float e)
        {
            plate.FullGroup.alpha = 1f - e;
            plate.CompactGroup.alpha = e;
            plate.Full.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, e);
            plate.Compact.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, e);
            bool fullOn = e < 0.999f;
            bool compactOn = e > 0.001f;
            if (plate.Full.gameObject.activeSelf != fullOn)
                plate.Full.gameObject.SetActive(fullOn);
            if (plate.Compact.gameObject.activeSelf != compactOn)
                plate.Compact.gameObject.SetActive(compactOn);
        }

        // Pushes overlapping plates apart, up and down only, so a crowd of Apostles in melee stays readable. Plates
        // are sorted by their piece's screen height, then a few passes move each overlapping pair half the overlap
        // each way (the lower plate down, the upper one up), re-clamped into the safe area after every pass. Plates
        // that share no screen width never push each other.
        private void Separate(float bottom, float top)
        {
            int count = _shown.Count;
            if (count < 2)
                return;
            _shown.Sort(ByAnchorHeight);
            for (int pass = 0; pass < SeparationPasses; pass++)
            {
                bool moved = false;
                for (int a = 0; a < count; a++)
                {
                    Plate low = _shown[a];
                    for (int b = a + 1; b < count; b++)
                    {
                        Plate high = _shown[b];
                        if (low.Natural.x - low.LeftRoom >= high.Natural.x + high.Half + high.RightRoom
                            || high.Natural.x - high.LeftRoom >= low.Natural.x + low.Half + low.RightRoom)
                            continue;
                        float need = low.TargetY + low.Height + SeparationGap - high.TargetY;
                        if (need <= 0.01f)
                            continue;
                        low.TargetY -= need / 2f;
                        high.TargetY += need / 2f;
                        moved = true;
                    }
                }
                for (int a = 0; a < count; a++)
                {
                    Plate plate = _shown[a];
                    float upper = top - plate.Height;
                    plate.TargetY = Mathf.Clamp(plate.TargetY, Mathf.Min(bottom, upper), upper);
                }
                if (!moved)
                    break;
            }
        }

        private static readonly Comparison<Plate> ByAnchorHeight = (x, y) => x.Anchor.y.CompareTo(y.Anchor.y);

        // A thin gold line from the plate to its piece, only once the plate was pushed well away from its own spot.
        private static void DrawLeader(Plate plate, Vector2 spot)
        {
            float moved = Mathf.Abs(spot.y - plate.Natural.y);
            bool show = moved > LeaderMinPush;
            if (plate.Leader.gameObject.activeSelf != show)
                plate.Leader.gameObject.SetActive(show);
            if (!show)
                return;
            // From the plate edge that faces the piece, to the piece's top.
            bool above = spot.y >= plate.Anchor.y;
            Vector2 from = new Vector2(spot.x, above ? spot.y : spot.y + plate.Height);
            Vector2 d = plate.Anchor - from;
            RectTransform line = plate.Leader;
            line.anchoredPosition = from;
            line.sizeDelta = new Vector2(d.magnitude, LeaderThickness * plate.Rect.localScale.y);
            line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            Color color = UiKit.GoldLine;
            // Fades in over the next 12 units of push so a line never pops on at full strength.
            color.a = LeaderAlpha * Mathf.Clamp01((moved - LeaderMinPush) / LeaderMinPush) * plate.Group.alpha;
            plate.LeaderImage.color = color;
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
                bool isPickable = _controller.CanChooseComboTarget(apostle);
                bool isPrimaryTarget = _controller.IsLocalTurn && match.Engagement == EngagementState.Engaged
                    && match.EngagedTargetId == apostle.Id;
                int corruption = StrikeDisplay.ShownCorruption(apostle);
                bool corrupted = !apostle.IsEliminated && corruption >= GameConstants.CorruptionThreshold;

                string displayName = PlayerNames.Get(apostle.Id);
                plate.Name.text = displayName;
                plate.CompactName.text = displayName;
                Place(plate.Name.rectTransform, Pad + 4f, Pad, InnerWidth - 8f - (isPickable ? EffectWidth : 0f), NameHeight);
                plate.PickEffect.gameObject.SetActive(isPickable);
                if (isPickable)
                {
                    plate.PickEffect.text = _controller.IsChoosingNocturneTarget
                        ? $"+{ElementCombo.NocturneCorruption} Corruption"
                        : "Swap cards";
                    plate.PickEffect.color = _controller.ComboTargetColor;
                }

                int souls = StrikeDisplay.ShownSouls(apostle);
                plate.Souls.text = souls.ToString();
                plate.CompactSouls.text = plate.Souls.text;
                plate.Corruption.text = corruption.ToString();
                SetPips(plate.SoulPips, souls, UiKit.Gold, UiKit.GoldBright);
                SetPips(plate.CorruptionPips, corruption, UiKit.PipCorruption, UiKit.PipCorruptionTop);

                int vessel = SoulBind.Managers.StrikeDisplay.ShownVessel(apostle);
                int defense = StrikeDisplay.ShownDefense(apostle);
                plate.Vessel.text = $"{vessel}/{GameConstants.MaxVessel}";
                plate.Defense.text = defense > 0 ? $"+{defense}" : "";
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
                ApostleBarStatus.Show(plate.CorruptionBadge, corrupted);

                // The compact bar mirrors the full one.
                plate.CompactFill.anchorMax = new Vector2(healthEnd, 1f);
                ApostleHealthDisplay.ShowShield(plate.CompactShield, plate.CompactFill, healthEnd, shieldEnd, defense);
                plate.CompactFillImage.color = plate.VesselFillImage.color;

                bool locked = corrupted;
                LayoutChips(plate, apostle, locked, isAwakened);
                // Compact plates show one icon: the star wins over the padlock.
                plate.CompactIconOn = isAwakened || locked;
                plate.CompactStar.gameObject.SetActive(isAwakened);
                ApostleBarStatus.Show(plate.CompactLock, locked && !isAwakened);

                plate.WantFull = apostle.Id == _controller.ViewerId || isCurrent || isPickable || isPrimaryTarget;

                plate.Pickable = isPickable;
                // Drawn: panel colour, with the gold edge going bright on the current turn. Skin art is tinted instead.
                plate.Background.color = plate.FrameArt ? (isCurrent ? UiKit.GoldBright : Color.white)
                    : UiKit.Panel;
                if (!plate.FrameArt)
                {
                    Color edge = isCurrent || isPrimaryTarget ? UiKit.GoldBright : UiKit.GoldLine;
                    for (int e = 0; e < plate.Border.Length; e++)
                        plate.Border[e].color = edge;
                    for (int e = 0; e < plate.CompactBorder.Length; e++)
                        plate.CompactBorder[e].color = edge;
                }
                // Plates only take taps while a combo target is being chosen. The rest of the time they let taps
                // through, so a plate floating over the board never blocks a tile (it did on phones).
                plate.Background.raycastTarget = isPickable;
                plate.Button.interactable = isPickable;
            }
        }

        // Lays out the chips: padlock, star, then buffs left to right. A buff chip that would not fit is dropped (and
        // every later one), so the row never spills past the plate.
        private void LayoutChips(Plate plate, ApostleState apostle, bool locked, bool awakened)
        {
            float x = 0f;
            ApostleBarStatus.Show(plate.ChipLock, locked);
            if (locked)
            {
                plate.ChipLock.anchoredPosition = new Vector2(x, 0f);
                x += StatusIconSize + ChipSpacing;
            }
            plate.ChipStar.gameObject.SetActive(awakened);
            if (awakened)
            {
                plate.ChipStar.rectTransform.anchoredPosition = new Vector2(x, 0f);
                x += StatusIconSize + ChipSpacing;
            }

            ActiveBuffs.Collect(apostle, _buffs);
            int shown = 0;
            for (int i = 0; i < _buffs.Count && shown < plate.Chips.Length; i++)
            {
                ActiveBuff buff = _buffs[i];
                Chip chip = plate.Chips[shown];
                chip.Label.text = BuffText.ChipLabel(buff);
                float labelWidth = chip.Label.GetPreferredValues(chip.Label.text).x;
                int dots = Mathf.Clamp(buff.RoundsLeft, 1, MaxRoundDots);
                float edge = RimThickness + ChipPad;
                float dotsWidth = dots * (DotSize + DotGap) - DotGap;
                float width = edge + labelWidth + ChipPad + dotsWidth + edge;
                if (x + width > InnerWidth)
                    break;
                chip.Rect.gameObject.SetActive(true);
                chip.Rect.anchoredPosition = new Vector2(x, 0f);
                chip.Rect.sizeDelta = new Vector2(width, plate.ChipHeight);
                chip.Label.rectTransform.sizeDelta = new Vector2(labelWidth, 0f);
                Color color = BuffText.KindColor(buff.Kind);
                if (buff.IsUpcoming)
                    color.a = 0.65f; // not in force yet: dimmer
                chip.Label.color = color;
                for (int r = 0; r < chip.Rim.Length; r++)
                    chip.Rim[r].color = color;
                for (int d = 0; d < chip.Dots.Length; d++)
                {
                    bool on = d < dots;
                    chip.Dots[d].gameObject.SetActive(on);
                    if (!on)
                        continue;
                    chip.Dots[d].color = color;
                    chip.Dots[d].rectTransform.anchoredPosition =
                        new Vector2(edge + labelWidth + ChipPad + d * (DotSize + DotGap), 0f);
                }
                x += width + ChipSpacing;
                shown++;
            }
            for (int i = shown; i < plate.Chips.Length; i++)
                if (plate.Chips[i].Rect.gameObject.activeSelf)
                    plate.Chips[i].Rect.gameObject.SetActive(false);

            plate.ChipTarget = locked || awakened || shown > 0 ? ChipGap + plate.ChipHeight : 0f;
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
            _controller.ChooseComboTarget(apostleId);
        }

        // ---------- Building ----------

        // Builds one plate per Apostle, smaller on phones. The leader lines come first so they sit under every plate.
        private void Build(Match match)
        {
            float scale = UiKit.HudScale;
            var leaders = new List<RectTransform>(match.Battlefield.Apostles.Count);
            foreach (ApostleState apostle in match.Battlefield.Apostles)
            {
                RectTransform leader = NewRect("Leader " + apostle.Id, _root);
                leader.anchorMin = leader.anchorMax = new Vector2(0.5f, 0.5f);
                leader.pivot = new Vector2(0f, 0.5f);
                AddImage(leader.gameObject).color = UiKit.GoldLine;
                leader.gameObject.SetActive(false);
                leaders.Add(leader);
            }
            int index = 0;
            foreach (ApostleState apostle in match.Battlefield.Apostles)
            {
                Plate plate = BuildPlate(apostle.Id);
                plate.Rect.localScale = Vector3.one * scale;
                plate.Leader = leaders[index++];
                plate.LeaderImage = plate.Leader.GetComponent<Image>();
                _plates.Add(plate);
            }
        }

        // Builds one plate that sits above an Apostle's piece: a container that follows the piece, holding the full
        // panel and the compact one (only one is really visible at a time, the other is faded out).
        private Plate BuildPlate(int apostleId)
        {
            UiSkin skin = UiSkin.Current;
            // The plate is scaled by PhoneScale on phones, so the size is raised to land on 26 canvas px there
            // (20 on desktop). Every text on the plate uses it.
            float readable = Application.isMobilePlatform ? Mathf.Ceil(26f / UiKit.PhoneHudScale) : 20f;

            var plate = new Plate { ApostleId = apostleId, Blend = 1f };
            plate.Rect = NewRect("Plate " + apostleId, _root);
            plate.Rect.anchorMin = plate.Rect.anchorMax = new Vector2(0.5f, 0.5f);
            plate.Rect.pivot = new Vector2(0.5f, 0f); // bottom centre sits on the piece
            plate.Rect.sizeDelta = new Vector2(Width, Height);
            plate.Group = plate.Rect.gameObject.AddComponent<CanvasGroup>();

            BuildFull(plate, skin, readable);
            BuildCompact(plate, skin, readable);
            return plate;
        }

        // The full plate: panel, HP well, Souls and Corruption pips, and a row of status chips along its bottom.
        private void BuildFull(Plate plate, UiSkin skin, float readable)
        {
            plate.Full = NewRect("Full", plate.Rect);
            plate.Full.anchorMin = plate.Full.anchorMax = plate.Full.pivot = new Vector2(0.5f, 0f);
            plate.Full.anchoredPosition = Vector2.zero;
            plate.Full.sizeDelta = new Vector2(Width, Height);
            plate.FullGroup = plate.Full.gameObject.AddComponent<CanvasGroup>();

            // The panel. The skin's frame art replaces the drawn fill and edges; otherwise three 2 px lines (thin
            // 1 px lines vanish at real size): a near-black outline just outside, the gold border, and a raised
            // line just inside.
            plate.Background = AddImage(plate.Full.gameObject);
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
                AddRim(plate.Full, "PlateOutline", -RimThickness, RimThickness, UiKit.PlateOutline);
                plate.Border = AddRim(plate.Full, "PlateBorder", 0f, RimThickness, UiKit.GoldLine);
                AddRim(plate.Full, "PlateRaised", RimThickness, RimThickness, UiKit.Raised);
            }
            plate.Button = plate.Full.gameObject.AddComponent<Button>();
            plate.Button.targetGraphic = plate.Background;
            plate.Button.transition = Selectable.Transition.None;
            int id = plate.ApostleId;
            plate.Button.onClick.AddListener(() => OnPlateClicked(id));

            plate.Name = BuildName(plate.Full, readable);
            plate.PickEffect = NewText("PickEffect", plate.Full, "", readable, FontStyles.Bold);
            plate.PickEffect.alignment = TextAlignmentOptions.Right;
            plate.PickEffect.textWrappingMode = TextWrappingModes.NoWrap;
            plate.PickEffect.enableAutoSizing = true;
            plate.PickEffect.fontSizeMin = 11f;
            plate.PickEffect.fontSizeMax = readable;
            Place(plate.PickEffect.rectTransform, Width - Pad - 4f - EffectWidth, Pad, EffectWidth, NameHeight);
            BuildHpWell(plate, skin, readable);
            BuildStatsRow(plate, skin, readable);
            BuildChipRow(plate, readable);
            plate.TargetOutline = UiKit.AddBorder(plate.Full, Color.clear, 3f, 6f);
            plate.TargetOutline.enabled = false;
            // No seat diamond beside the HP row any more: the user found the seat number unnecessary (2026-12-01).
        }

        // The chip row sits inside the frame under the Souls row. It is only as tall as the chips need, so a plate
        // with nothing to report stays the size it always was.
        private void BuildChipRow(Plate plate, float readable)
        {
            plate.ChipHeight = Mathf.Ceil(readable) + 8f;
            plate.ChipRow = NewRect("ChipRow", plate.Full);
            plate.ChipRow.anchorMin = plate.ChipRow.anchorMax = plate.ChipRow.pivot = new Vector2(0f, 0f);
            plate.ChipRow.anchoredPosition = new Vector2(Pad, Pad);
            plate.ChipRow.sizeDelta = new Vector2(InnerWidth, plate.ChipHeight);
            plate.ChipGroup = plate.ChipRow.gameObject.AddComponent<CanvasGroup>();
            plate.ChipGroup.alpha = 0f;

            BuildStatusIcons(plate.ChipRow, readable, out plate.ChipLock, out plate.ChipStar);
            plate.Chips = new Chip[MaxBuffChips];
            for (int i = 0; i < plate.Chips.Length; i++)
                plate.Chips[i] = BuildBuffChip(plate.ChipRow, plate.ChipHeight, readable);
        }

        // The padlock (the game's existing Soullock badge) and a gold star for Awakened, centred in a square.
        private static void BuildStatusIcons(RectTransform parent, float readable, out RectTransform padlock, out Image star)
        {
            padlock = ApostleBarStatus.CreateSoulLock(parent, readable, 0f); // no room for the word: the padlock
            padlock.anchorMin = padlock.anchorMax = padlock.pivot = new Vector2(0f, 0.5f);
            padlock.anchoredPosition = Vector2.zero;
            NoRaycast(padlock);

            RectTransform art = NewRect("AwakenedStar", parent);
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(0f, 0.5f);
            art.sizeDelta = new Vector2(StatusIconSize, StatusIconSize);
            star = AddImage(art.gameObject);
            star.sprite = StarSprite;
            star.preserveAspect = true;
            star.color = UiKit.GoldBright;
            art.gameObject.SetActive(false);
        }

        // One buff chip: a dark box with a rim and text in the buff's colour, then a dot for each round left.
        private static Chip BuildBuffChip(RectTransform parent, float height, float readable)
        {
            var chip = new Chip();
            chip.Rect = NewRect("BuffChip", parent);
            chip.Rect.anchorMin = chip.Rect.anchorMax = chip.Rect.pivot = new Vector2(0f, 0.5f);
            chip.Rect.sizeDelta = new Vector2(80f, height);
            AddImage(chip.Rect.gameObject).color = UiKit.Inset;
            chip.Rim = AddRim(chip.Rect, "ChipBorder", 0f, RimThickness, UiKit.Gold);
            chip.Label = NewText("Label", chip.Rect, "", readable, FontStyles.Bold);
            chip.Label.rectTransform.anchorMin = new Vector2(0f, 0f);
            chip.Label.rectTransform.anchorMax = new Vector2(0f, 1f);
            chip.Label.rectTransform.pivot = new Vector2(0f, 0.5f);
            chip.Label.rectTransform.anchoredPosition = new Vector2(RimThickness + ChipPad, 0f);
            chip.Label.textWrappingMode = TextWrappingModes.NoWrap;
            chip.Label.overflowMode = TextOverflowModes.Overflow;
            chip.Dots = new Image[MaxRoundDots];
            for (int i = 0; i < chip.Dots.Length; i++)
            {
                RectTransform dot = UiKit.Box(chip.Rect, "Dot", Color.white, Color.clear, DotSize / 2f);
                dot.anchorMin = dot.anchorMax = dot.pivot = new Vector2(0f, 0.5f);
                dot.sizeDelta = new Vector2(DotSize, DotSize);
                chip.Dots[i] = dot.GetComponent<Image>();
                chip.Dots[i].raycastTarget = false;
            }
            chip.Rect.gameObject.SetActive(false);
            return chip;
        }

        // The compact plate: the Souls number, a thin HP bar (with its shield segment) and at most one status icon.
        private void BuildCompact(Plate plate, UiSkin skin, float readable)
        {
            plate.Compact = NewRect("Compact", plate.Rect);
            plate.Compact.anchorMin = plate.Compact.anchorMax = plate.Compact.pivot = new Vector2(0.5f, 0f);
            plate.Compact.anchoredPosition = Vector2.zero;
            plate.Compact.sizeDelta = new Vector2(CompactWidth, CompactHeight);
            plate.CompactGroup = plate.Compact.gameObject.AddComponent<CanvasGroup>();
            plate.CompactGroup.blocksRaycasts = false; // a compact plate is never a target
            AddImage(plate.Compact.gameObject).color = UiKit.Panel;
            AddRim(plate.Compact, "PlateOutline", -RimThickness, RimThickness, UiKit.PlateOutline);
            plate.CompactBorder = AddRim(plate.Compact, "PlateBorder", 0f, RimThickness, UiKit.GoldLine);

            plate.CompactName = BuildName(plate.Compact, readable);
            plate.CompactName.alignment = TextAlignmentOptions.Center;
            Place(plate.CompactName.rectTransform, CompactPad, CompactPad, CompactBarWidth, NameHeight);

            RectTransform track = NewRect("Bar", plate.Compact);
            Place(track, CompactPad, CompactPad + NameHeight, CompactBarWidth, CompactBarHeight);
            AddImage(track.gameObject).color = UiKit.HpTrack;
            RectTransform fill = NewRect("Fill", track);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            fill.pivot = new Vector2(0f, 0.5f);
            plate.CompactFill = fill;
            plate.CompactFillImage = AddImage(fill.gameObject);
            plate.CompactFillImage.color = ApostleHealthRing.RingHealthColor;
            plate.CompactShield = ApostleHealthDisplay.CreateShield(fill, showAmount: false);

            // The status icon hangs off the right edge, like the Souls number hangs off the left.
            RectTransform icon = NewRect("Status", plate.Compact);
            Place(icon, CompactWidth + SeatBadgeGap, (CompactHeight - CompactIconSize) / 2f, CompactIconSize, CompactIconSize);
            BuildStatusIcons(icon, readable, out plate.CompactLock, out plate.CompactStar);
            plate.CompactStar.rectTransform.sizeDelta = new Vector2(CompactIconSize, CompactIconSize);
            plate.CompactLock.anchorMin = plate.CompactLock.anchorMax = plate.CompactLock.pivot = new Vector2(0f, 0.5f);

            // The Apostle's Souls, in gold, left of the thin bar (where the seat number used to be), so a compact
            // plate still says how close they are to Awakening.
            plate.CompactSouls = NewText("Souls", plate.Compact, "0", readable, FontStyles.Bold);
            RectTransform souls = plate.CompactSouls.rectTransform;
            souls.anchorMin = souls.anchorMax = new Vector2(0f, 0.5f);
            souls.pivot = new Vector2(1f, 0.5f);
            souls.anchoredPosition = new Vector2(-SeatBadgeGap, 0f);
            souls.sizeDelta = new Vector2(CompactSoulsWidth, CompactHeight + 12f);
            plate.CompactSouls.alignment = TextAlignmentOptions.Right;
            plate.CompactSouls.textWrappingMode = TextWrappingModes.NoWrap;
            plate.CompactSouls.overflowMode = TextOverflowModes.Overflow;
            plate.CompactSouls.color = UiKit.GoldBright;
            TextOutline.Add(plate.CompactSouls, ApostleHealthDisplay.BarTextOutline, 1.5f);
        }

        // The numbers have fixed space on either side of the well so short fills can't crowd the labels.
        private void BuildHpWell(Plate plate, UiSkin skin, float readable)
        {
            RectTransform row = NewRect("VesselRow", plate.Full);
            Place(row, Pad, HpY, InnerWidth, HpHeight);
            AddImage(row.gameObject).color = UiKit.HpTrack;

            RectTransform well = NewRect("VesselWell", row);
            float wellWidth = InnerWidth - HpLabelWidth - DefenseLabelWidth - HpStatusWidth;
            Place(well, HpLabelWidth, 0f, wellWidth, HpHeight);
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
            plate.ShieldFill = ApostleHealthDisplay.CreateShield(fill, showAmount: false);
            AddBands(plate.ShieldFill, UiKit.ShieldHighlight, UiKit.ShieldShade);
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

            plate.Vessel = NewText("VesselAmount", row, "", readable, FontStyles.Bold);
            Place(plate.Vessel.rectTransform, 2f, 0f, HpLabelWidth - 4f, HpHeight);
            plate.Vessel.alignment = TextAlignmentOptions.Center;
            plate.Vessel.textWrappingMode = TextWrappingModes.NoWrap;
            plate.Vessel.enableAutoSizing = true;
            plate.Vessel.fontSizeMin = 16f;
            plate.Vessel.fontSizeMax = readable;
            plate.Vessel.color = Color.white;
            TextOutline.Add(plate.Vessel, ApostleHealthDisplay.BarTextOutline, 1.5f);

            plate.Defense = NewText("DefenseAmount", row, "", readable, FontStyles.Bold);
            Place(plate.Defense.rectTransform, HpLabelWidth + wellWidth + 2f, 0f, DefenseLabelWidth - 4f, HpHeight);
            plate.Defense.alignment = TextAlignmentOptions.Center;
            plate.Defense.textWrappingMode = TextWrappingModes.NoWrap;
            plate.Defense.enableAutoSizing = true;
            plate.Defense.fontSizeMin = 12f;
            plate.Defense.fontSizeMax = readable;
            plate.Defense.color = ApostleHealthDisplay.ShieldColor;
            TextOutline.Add(plate.Defense, ApostleHealthDisplay.BarTextOutline, 1.5f);

            plate.CorruptionBadge = ApostleBarStatus.CreateIcon(row, skin != null ? skin.ApostleHudCorruptionIcon : null,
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

            plate.SoulsIcon = AddIcon(plate.Full, "SoulsIcon", skin != null ? skin.ApostleHudSoulIcon : null,
                Pad, StatsY, IconSize, UiKit.Gold, UiKit.GoldBright, IconSize / 2f);
            float soulPipX = Pad + IconSize + gap;
            plate.SoulPips = BuildPips(plate.Full, "SoulPips", GameConstants.SoulsToAwaken, soulPipX, pipArt);
            float soulPipEnd = soulPipX + plate.SoulPips.Row.sizeDelta.x;
            plate.Souls = NewText("Souls", plate.Full, "0", readable, FontStyles.Bold);
            Place(plate.Souls.rectTransform, soulPipEnd + gap, StatsY, NumberWidth, StatsHeight);
            plate.Souls.textWrappingMode = TextWrappingModes.NoWrap;
            plate.Souls.overflowMode = TextOverflowModes.Overflow;
            plate.Souls.color = UiKit.Gold;

            // The Corruption group is packed against the right edge so the two groups never overlap.
            pipsWide = (GameConstants.SevereCorruptionThreshold - 1) * (PipWidth + 1f) + PipWidth;
            float rightStart = Width - Pad - (IconSize + gap + pipsWide + gap + NumberWidth);
            plate.CorruptionIcon = AddIcon(plate.Full, "CorruptionIcon", skin != null ? skin.ApostleHudCorruptionIcon : null,
                rightStart, StatsY, IconSize, UiKit.PipCorruption, ApostleBarStatus.CorruptedTint, 4f);
            float corruptionPipX = rightStart + IconSize + gap;
            plate.CorruptionPips = BuildPips(plate.Full, "CorruptionPips", GameConstants.SevereCorruptionThreshold, corruptionPipX, pipArt);
            float corruptionPipEnd = corruptionPipX + plate.CorruptionPips.Row.sizeDelta.x;
            plate.Corruption = NewText("Corruption", plate.Full, "0", readable, FontStyles.Bold);
            Place(plate.Corruption.rectTransform, corruptionPipEnd + gap, StatsY, NumberWidth, StatsHeight);
            plate.Corruption.textWrappingMode = TextWrappingModes.NoWrap;
            plate.Corruption.overflowMode = TextOverflowModes.Overflow;
            plate.Corruption.color = ApostleBarStatus.CorruptedTint;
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

        private static TMP_Text BuildName(RectTransform parent, float readable)
        {
            TMP_Text text = NewText("Name", parent, "", readable, FontStyles.Bold);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.enableAutoSizing = true;
            text.fontSizeMin = 16f;
            text.fontSizeMax = readable;
            return text;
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
