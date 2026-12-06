using SoulBind.Entities;
using SoulBind.Managers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace SoulBind.UI
{
    /// <summary>
    /// The match camera, like an auto-battler's: tilted down at the board, close in, following your avatar.
    /// Swipe on the top half to pan. On touchscreens, vertical swipes pan from either half.
    /// The mouse wheel or a two-finger pinch zooms. Panning snaps back once your avatar moves, so it
    /// stays in view. Each match opens with the camera sweeping in around the board; a tap hurries it.
    /// Values can be tuned on the Main Camera during Play.
    /// </summary>
    [DefaultExecutionOrder(100)] // after MatchController moved the pieces this frame
    public sealed class MatchCamera : MonoBehaviour
    {
        private const string InvertRotationKey = "cameraInvertRotation";
        private const float DefaultDistance = 12f;

        /// <summary>Reverses rotation drags for mouse and touch, saved between sessions.</summary>
        public static bool InvertRotation
        {
            get => PlayerPrefs.GetInt(InvertRotationKey, 0) != 0;
            set
            {
                PlayerPrefs.SetInt(InvertRotationKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static bool InvertY
        {
            get => PlayerPrefs.GetInt("cameraInvertY", 0) != 0;
            set => PlayerPrefs.SetInt("cameraInvertY", value ? 1 : 0);
        }

        public static float Sensitivity
        {
            get => PlayerPrefs.GetFloat("cameraSensitivity", 1f);
            set => PlayerPrefs.SetFloat("cameraSensitivity", Mathf.Clamp(value, 0.5f, 1.5f));
        }

        /// <summary>
        /// "Show me on cards" in Settings: while you hover or grab a card in your hand, the camera moves just
        /// enough to bring your Apostle into view, so the card's effects on it can be seen. On by default.
        /// </summary>
        public static bool ShowSelfOnCards
        {
            get => PlayerPrefs.GetInt("cameraShowSelfOnCards", 1) != 0;
            set => PlayerPrefs.SetInt("cameraShowSelfOnCards", value ? 1 : 0);
        }

        /// <summary>
        /// TableHandsView calls this every frame a card in your hand is hovered or grabbed. cover is the big card
        /// preview's screen rectangle (it sits on the right side of the screen, not over the hand), or a zero rect
        /// when no preview is up, so the Apostle also counts as hidden behind it.
        /// </summary>
        public static void NoteCardFocus(Rect cover)
        {
            _cardFocusSeen = Time.unscaledTime;
            _cardCover = cover;
        }
        private static float _cardFocusSeen = -100f;
        private static Rect _cardCover;

        public static float Acceleration
        {
            get => PlayerPrefs.GetFloat("cameraAcceleration", 0f);
            set => PlayerPrefs.SetFloat("cameraAcceleration", Mathf.Clamp01(value));
        }

        [Header("View")]
        [Tooltip("Degrees away from looking straight down at the board.")]
        [SerializeField, Range(10f, 75f)] private float tilt = 48f;
        [SerializeField, Range(20f, 70f)] private float fieldOfView = 40f;
        [Tooltip("How far the camera sits from the point it looks at, in world units.")]
        [SerializeField, Min(2f)] private float distance = DefaultDistance;
        [SerializeField] private Vector2 distanceRange = new Vector2(6f, 18f);
        [Tooltip("How fast the camera catches up with your avatar (higher = snappier).")]
        [SerializeField, Min(0.5f)] private float followSharpness = 6f;

        [Header("Opening sweep")]
        [Tooltip("Seconds the camera takes to sweep in when a match starts. 0 = no sweep.")]
        [SerializeField, Min(0f)] private float introSeconds = 3.5f;
        [Tooltip("Degrees around the board the sweep starts from.")]
        [SerializeField] private float introTurn = -100f;
        [Tooltip("Degrees closer to straight down the sweep starts from. Looking lower would show past the sea.")]
        [SerializeField, Range(0f, 25f)] private float introTilt = 14f;
        [Tooltip("How many times faster the sweep finishes after a tap.")]
        [SerializeField, Min(1f)] private float introSkipSpeed = 5f;

        [Header("Swipes")]
        [Tooltip("Degrees turned per screen pixel swiped on the bottom half.")]
        [SerializeField, Min(0f)] private float turnSpeed = 0.25f;
        [Tooltip("How far you may pan from your avatar, in world units.")]
        [SerializeField, Min(0f)] private float maxPan = 6f;
        [Tooltip("World units moved per notch of the mouse wheel.")]
        [SerializeField, Min(0f)] private float zoomPerScroll = 1f;
        [Tooltip("Panning sideways goes the other way: swipe right and the camera moves right.")]
        [SerializeField] private bool invertPanX;
        [Tooltip("Turning goes the other way: swipe right and the view turns the other way round.")]
        [SerializeField] private bool invertTurnX;

        private enum Drag { None, Pending, Pan, Turn }

        private bool _recentering;
        private float _recenterTime;
        private Vector3 _recenterPosition;
        private Quaternion _recenterRotation;
        private const float RecenterSeconds = 0.55f;
        internal const float AscensionPanSeconds = 0.65f;
        private const float AscensionHoldSeconds = 0.75f;
        private Vector3 _ascensionFocus;
        private float _ascensionTime;
        private bool _showingAscension;
        private Camera _camera;
        private MatchController _controller;
        private Transform _boardCenter;
        private Vector3 _focus;       // the point on the board the camera looks at
        private Vector3 _pan;         // offset from the avatar, on the board's plane
        private float _yaw;           // degrees around the board's normal
        private Vector3 _lastTarget;
        private Drag _drag;
        private bool _dragOnTop;      // the swipe started on the top half
        private Vector2 _pressStart;
        private Vector2 _lastPointer;
        private float _introShare = 1f; // how far through the opening sweep, 0 to 1
        private bool _introHurried;   // a tap asked it to finish
        private Finger _firstFinger;
        private Finger _secondFinger;
        private int _firstTouchId;
        private int _secondTouchId;
        private double _firstTouchStarted;
        private double _secondTouchStarted;
        private bool _touchOnBoard;
        private bool _pinchActive;
        private float _pinchSpan;     // last separation that changed the zoom
        private float _draftDistanceExtra;

        /// <summary>True while a finger or the mouse is panning or turning (so a release is not a tap).</summary>
        public static bool IsDragging { get; private set; }

        /// <summary>True during the opening sweep: the match waits for it, and taps only hurry it.</summary>
        public static bool IsIntroPlaying { get; private set; }

        // Off on every Play, even with domain reload turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            IsDragging = false;
            IsIntroPlaying = false;
            _cardFocusSeen = -100f;
            _cardCover = default;
        }

        // ---------- Cutscene ----------

        // A special card's cutscene (MatchCutscene) moves the camera in on its caster, then back.
        private const float CutsceneSeconds = 0.6f; // matches MatchCutscene.InSeconds
        private const float CutsceneZoom = 0.6f; // of the current distance
        private bool _cutsceneOn;
        private float _cutsceneBlend;           // 0 = normal view, 1 = on the caster
        private Vector3 _cutsceneFocus;

        /// <summary>True once the ease toward the caster (or back) has finished.</summary>
        internal bool IsCutsceneSettled => _cutsceneOn ? _cutsceneBlend >= 1f : _cutsceneBlend <= 0f;

        private bool CutsceneEngaged => _cutsceneOn || _cutsceneBlend > 0f;

        /// <summary>Eases in on a world point, closer than usual. Swipes and keys are ignored meanwhile.</summary>
        internal void BeginCutsceneFocus(Vector3 worldPoint)
        {
            _cutsceneFocus = worldPoint;
            _cutsceneOn = true;
            ResetGestures();
            if (MatchCutscene.Instant)
                _cutsceneBlend = 1f;
        }

        /// <summary>Eases back to the follow view. The player's pan, turn and zoom were never touched.</summary>
        internal void EndCutsceneFocus()
        {
            _cutsceneOn = false;
            if (MatchCutscene.Instant)
                _cutsceneBlend = 0f;
        }

        /// <summary>Back to the follow view at once (a safety reset).</summary>
        internal void ResetCutsceneFocus()
        {
            _cutsceneOn = false;
            _cutsceneBlend = 0f;
        }

        private void StepCutscene()
        {
            float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, MotionStyle.Seconds(CutsceneSeconds));
            _cutsceneBlend = Mathf.MoveTowards(_cutsceneBlend, _cutsceneOn ? 1f : 0f,
                MatchCutscene.Instant ? 1f : Mathf.Min(step, 0.1f));
        }

        // Offsets the usual follow pose toward the caster and nearer to it, so letting go returns to the
        // exact view the player had (pan, turn and zoom are not overwritten).
        private void ApplyCutsceneFocus()
        {
            float blend = MotionStyle.InOut(_cutsceneBlend);
            Vector3 forward = _camera.transform.forward;
            float away = Vector3.Dot(_focus - _camera.transform.position, forward);
            float close = Mathf.Min(away, Mathf.Clamp(away * CutsceneZoom, distanceRange.x, distanceRange.y));
            Vector3 focus = Vector3.Lerp(_focus, _cutsceneFocus, blend);
            _camera.transform.position = focus - forward * Mathf.Lerp(away, close, blend);
        }

        /// <summary>Puts the camera on the Main Camera and starts following. Returns null with no camera.</summary>
        public static MatchCamera Create(MatchController controller)
        {
            Camera cam = Camera.main;
            if (cam == null || controller == null)
                return null;
            MatchCamera rig = cam.GetComponent<MatchCamera>();
            if (rig == null)
                rig = cam.gameObject.AddComponent<MatchCamera>();
            rig._camera = cam;
            rig._controller = controller;
            rig._boardCenter = controller.BoardView != null ? controller.BoardView.transform : null;
            rig._focus = rig.GetTarget();
            rig._lastTarget = rig._focus;
            rig.StartIntro();
            rig.Apply();
            return rig;
        }

        /// <summary>Returns to the player's seat after panning, turning or zooming.</summary>
        public void Recenter()
        {
            if (_camera == null || _controller == null)
                return;
            _recenterPosition = _camera.transform.position;
            _recenterRotation = _camera.transform.rotation;
            _recenterTime = 0f;
            _recentering = true;
            _showingAscension = false;
            _pan = Vector3.zero;
            _yaw = 0f;
            distance = Mathf.Clamp(DefaultDistance, distanceRange.x, distanceRange.y);
            ResetGestures();
            IsIntroPlaying = false;
            _introShare = 1f;
            _focus = GetTarget();
            _lastTarget = _focus;
        }

        private void OnDisable()
        {
            _recentering = false;
            _showingAscension = false;
            _cutsceneOn = false;
            _cutsceneBlend = 0f;
            ResetGestures();
            IsIntroPlaying = false;
        }

        private void Update()
        {
            if (_camera == null || _controller == null)
                return;
            if (_controller.IsPaused)
            {
                ResetGestures();
                return;
            }
            if (IsIntroPlaying)
                PlayIntro();
            else if (!_recentering && !_showingAscension && !CutsceneEngaged && !_controller.IsMenuOpen
                && !DiscardViewer.IsAnyOpen && !FixedMobileDraftView)
            {
                ReadSwipes();
                ReadKeyboard();
            }
            else if (!_showingAscension)
                ResetGestures();

            // Keep the tile under a resting finger steady while the tap is being distinguished from a swipe.
            if (Application.isMobilePlatform && _firstFinger != null && _drag == Drag.Pending)
                return;

            StepCutscene();
            Follow(Time.deltaTime);
            Apply();
            if (_cutsceneBlend > 0f)
                ApplyCutsceneFocus();
            if (_showingAscension && !IsIntroPlaying && !_recentering)
                ApplyAscensionFocus();
            if (_recentering)
            {
                // Blend the visible pose so even re-centering during the opening sweep is smooth.
                _recenterTime += Time.unscaledDeltaTime;
                float duration = MotionStyle.Seconds(RecenterSeconds);
                float blend = MotionStyle.InOut(_recenterTime / duration);
                _camera.transform.position = Vector3.Lerp(_recenterPosition, _camera.transform.position, blend);
                _camera.transform.rotation = Quaternion.Slerp(_recenterRotation, _camera.transform.rotation, blend);
                if (_recenterTime >= duration)
                    _recentering = false;
            }
        }

        // How far, as a share of the board radius, the board is lifted on a phone during the spawn pick.
        private const float DraftLiftShare = 0.18f;

        private bool FixedMobileDraftView => Application.isMobilePlatform && _controller.IsChoosingSpawns;

        internal void ShowAscension(Vector3 tile)
        {
            if (_camera == null || !isActiveAndEnabled)
                return;
            _ascensionFocus = tile;
            _ascensionTime = 0f;
            _showingAscension = true;
            ResetGestures();
            IsDragging = true; // A release during the reveal must not move an Apostle.
        }

        private void ApplyAscensionFocus()
        {
            float travel = MotionStyle.Seconds(AscensionPanSeconds);
            float returnAt = travel + MotionStyle.Seconds(AscensionHoldSeconds);
            _ascensionTime += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float blend = _ascensionTime < returnAt
                ? MotionStyle.InOut(_ascensionTime / travel)
                : 1f - MotionStyle.InOut((_ascensionTime - returnAt) / travel);
            // Offset the usual follow view so the return keeps the player's pan, rotation and zoom.
            _camera.transform.position += (_ascensionFocus - _focus) * blend;
            if (_ascensionTime >= returnAt + travel)
            {
                _showingAscension = false;
                IsDragging = false;
            }
        }

        // ---------- Opening sweep ----------

        // Starts the sweep, unless it is turned off.
        private void StartIntro()
        {
            _introHurried = false;
            IsIntroPlaying = introSeconds > 0f;
            _introShare = IsIntroPlaying ? 0f : 1f;
        }

        // Moves the sweep on. Real time, capped, so the long first frame of the scene skips nothing.
        private void PlayIntro()
        {
            Pointer pointer = Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame)
                _introHurried = true;
            float seconds = MotionStyle.Seconds(introSeconds);
            float step = Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Mathf.Max(0.01f, seconds);
            _introShare = Mathf.Clamp01(_introShare + step * (_introHurried ? introSkipSpeed : 1f));
            if (_introShare >= 1f)
                IsIntroPlaying = false;
        }

        // ---------- Following ----------

        // Your avatar. Once you are out (spectating), whoever's turn it is. Before anyone is placed,
        // the middle of the board.
        private Vector3 GetTarget()
        {
            if (_controller.IsChoosingSpawns && _boardCenter != null)
                return _boardCenter.position;
            ApostleView piece = _controller.GetPieceView(_controller.ViewerId);
            if (piece != null && piece.gameObject.activeInHierarchy)
                return piece.transform.position;
            SoulBind.Core.Match match = _controller.CurrentMatch;
            if (match != null && match.CurrentApostle != null)
            {
                ApostleView turn = _controller.GetPieceView(match.CurrentApostle.Id);
                if (turn != null && turn.gameObject.activeInHierarchy)
                    return turn.transform.position;
            }
            return _boardCenter != null ? _boardCenter.position : Vector3.zero;
        }

        // Glides toward the target, keeping any pan until the avatar moves.
        private void Follow(float delta)
        {
            Vector3 target = GetTarget();
            // Your avatar moved: the pan lets go, so the camera brings it back to the middle.
            if ((target - _lastTarget).sqrMagnitude > 0.0001f && _drag != Drag.Pan)
                _pan = Vector3.Lerp(_pan, Vector3.zero, 1f - Mathf.Exp(-followSharpness * delta));
            _lastTarget = target;

            Vector3 goal = FramedFocus();
            UpdateCardFocus();
            if (_cardFocusBlend > 0f)
            {
                // Your Apostle in the open space beside the big card preview (to its right when there is room),
                // above the hand. The pan is left alone, so letting go of the cards returns to the view you had.
                goal = Vector3.Lerp(goal, CardFocusGoal(goal), MotionStyle.InOut(_cardFocusBlend));
            }
            _focus = Vector3.Lerp(_focus, goal, 1f - Mathf.Exp(-followSharpness * delta));
        }

        // ---------- Show me on cards ----------

        // Moving between neighbouring cards leaves a gap of a frame or two with nothing hovered; this keeps
        // the view from bouncing back and forth across the hand.
        private const float CardFocusGrace = 0.3f;
        private const float CardFocusSeconds = 0.35f;
        // Where on screen (viewport) your Apostle's middle is put while shown: this high, and beside the preview.
        private const float CardFocusSpotY = 0.62f;
        private const float CardFocusMinRoom = 0.14f; // the preview's right side needs this much room, or go left
        // While you skim the hand, your Apostle should sit near the middle (the user's ask), not just anywhere
        // visible: farther than this from the centre (viewport, sideways) brings the camera back to it.
        private const float CardFocusCentreBand = 0.22f;
        // The part of the screen (viewport, 0 to 1) the hand and the lifted card do not cover.
        private const float CardFocusSafeBottom = 0.42f;
        private const float CardFocusSafeTop = 0.9f;
        private const float CardFocusSafeSide = 0.06f;
        private bool _cardFocusActive;
        private float _cardFocusBlend;

        // The camera moves only when the Apostle would otherwise be hidden: decided once as the hover starts,
        // so a view that already shows it never moves, and one that moved does not drift while you browse.
        private void UpdateCardFocus()
        {
            bool carding = ShowSelfOnCards && Time.unscaledTime - _cardFocusSeen < CardFocusGrace
                && !_controller.IsChoosingSpawns && !IsIntroPlaying && _drag != Drag.Pan && _drag != Drag.Turn;
            if (!carding)
                _cardFocusActive = false;
            // Still easing back from the last look (blend above 0): carry on showing the Apostle rather than
            // waiting to get all the way back and then swinging out again. Checking SelfInView mid-return gave
            // that bounce, because the half-returned view could still show the Apostle.
            else if (!_cardFocusActive)
                _cardFocusActive = _cardFocusBlend > 0f || !SelfInView();
            float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, MotionStyle.Seconds(CardFocusSeconds));
            _cardFocusBlend = Mathf.MoveTowards(_cardFocusBlend, _cardFocusActive ? 1f : 0f, step);
        }

        // The look-at point that puts your Apostle's middle on CardFocusSpot. The camera only slides (its turn and
        // zoom stay), and sliding moves everything on screen together, so: aim a ray from the camera through the
        // wanted spot, and slide along the board until that ray passes through the Apostle.
        private Vector3 CardFocusGoal(Vector3 fallback)
        {
            ApostleView piece = _controller.GetPieceView(_controller.ViewerId);
            if (piece == null || !piece.gameObject.activeInHierarchy)
                return fallback;
            Vector3 body = Vector3.Lerp(piece.transform.position, piece.TopPoint, 0.5f);
            Vector2 spot = CardFocusSpot();
            Vector3 eye = _camera.transform.position;
            Vector3 ray = _camera.ViewportPointToRay(new Vector3(spot.x, spot.y, 0f)).direction;
            if (Mathf.Abs(ray.z) < 0.0001f)
                return fallback;
            // The board lies in the XY plane, so the slide keeps z: find where the ray reaches the Apostle's depth.
            float along = (body.z - eye.z) / ray.z;
            Vector3 slide = body - (eye + ray * along);
            slide.z = 0f;
            return _focus + slide;
        }

        // The spot for your Apostle: the middle of the screen when the preview leaves it clear (the preview now
        // sits by the play queue), else centred in the room to the right of the preview, or to its left when the
        // right is too tight.
        private static Vector2 CardFocusSpot()
        {
            float y = Mathf.Max(CardFocusSpotY, CardFocusSafeBottom + 0.08f);
            if (_cardCover.width <= 0f || Screen.width <= 0)
                return new Vector2(0.5f, y);
            Vector2 middle = new Vector2(Screen.width * 0.5f, Screen.height * y);
            float clearance = Screen.width * 0.08f; // room for the Apostle itself either side of the middle
            if (middle.x + clearance < _cardCover.xMin || middle.x - clearance > _cardCover.xMax
                || middle.y < _cardCover.yMin || middle.y > _cardCover.yMax)
                return new Vector2(0.5f, y);
            float left = _cardCover.xMin / Screen.width;
            float right = _cardCover.xMax / Screen.width;
            float roomRight = 1f - CardFocusSafeSide - right;
            float roomLeft = left - CardFocusSafeSide;
            float x = roomRight >= CardFocusMinRoom || roomRight >= roomLeft
                ? (right + 1f - CardFocusSafeSide) * 0.5f
                : (CardFocusSafeSide + left) * 0.5f;
            return new Vector2(x, y);
        }

        // Your Apostle, feet and head, sits in the part of the screen the cards leave open.
        private bool SelfInView()
        {
            ApostleView piece = _controller.GetPieceView(_controller.ViewerId);
            if (piece == null || !piece.gameObject.activeInHierarchy)
                return true; // nothing of yours to show (out, or spectating)
            if (!InSafeArea(piece.transform.position) || !InSafeArea(piece.TopPoint))
                return false;
            // Visible but off to one side (panned away) also counts: skimming brings you back to the middle.
            Vector3 feet = _camera.WorldToViewportPoint(piece.transform.position);
            return Mathf.Abs(feet.x - 0.5f) <= CardFocusCentreBand;
        }

        private bool InSafeArea(Vector3 world)
        {
            Vector3 point = _camera.WorldToViewportPoint(world);
            if (point.z <= 0f || point.x < CardFocusSafeSide || point.x > 1f - CardFocusSafeSide
                || point.y < CardFocusSafeBottom || point.y > CardFocusSafeTop)
                return false;
            // Behind the big card preview counts as hidden too.
            Vector2 screen = _camera.ViewportToScreenPoint(point);
            return _cardCover.width <= 0f || !_cardCover.Contains(screen);
        }

        private Vector3 FramedFocus()
        {
            // Leave some room beneath the followed piece so the hand covers fewer nearby tiles.
            Vector3 down = Quaternion.AngleAxis(_yaw, Vector3.forward) * Vector3.down;
            float lower = 0.45f;
            if (_controller.IsChoosingSpawns)
            {
                // No hand exists yet during the pick (it is built with the match), so the bottom edge tiles
                // are covered by the piles on the table and the bottom HUD. On a phone, slide the board up
                // the screen a little instead of hiding anything: it needs no new state and cannot desync.
                float radius = _controller.BoardView != null ? _controller.BoardView.BoardRadius : 0f;
                lower = Application.isMobilePlatform ? radius * DraftLiftShare : 0f;
            }
            return _lastTarget + _pan + down * lower;
        }

        // The board lies in the XY plane facing -Z. Yaw turns around Z; tilt looks down from the player's side.
        private void Apply()
        {
            // 1 at the start of the sweep, down to 0 at the normal view.
            float sweep = 1f - MotionStyle.InOut(_introShare);
            float draftExtra = _controller.IsChoosingSpawns && _controller.BoardView != null
                ? Mathf.Max(0f, _controller.BoardView.BoardRadius * 3f - distance) : 0f;
            _draftDistanceExtra = FixedMobileDraftView ? draftExtra
                : Mathf.Lerp(_draftDistanceExtra, draftExtra, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
            float aspect = Mathf.Max(0.1f, _camera.aspect);
            float viewDistance = (distance + _draftDistanceExtra) * Mathf.Clamp((16f / 9f) / aspect, 1f, 1.25f);
            float away = Mathf.Lerp(viewDistance, Mathf.Max(viewDistance, distanceRange.y), sweep);
            Quaternion rotation = Quaternion.AngleAxis(_yaw + introTurn * sweep, Vector3.forward)
                                  * Quaternion.Euler(-(tilt + introTilt * sweep), 0f, 0f);
            _camera.orthographic = false;
            _camera.fieldOfView = fieldOfView;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 1000f;
            _camera.transform.rotation = rotation;
            _camera.transform.position = _focus - rotation * Vector3.forward * away;
        }

        // ---------- Swipes ----------

        private void ReadKeyboard()
        {
            Keyboard keyboard = Keyboard.current;
            if (Application.isMobilePlatform || keyboard == null)
                return;
            if (PcControls.Pressed(keyboard, PcControls.Action.Recenter))
            {
                Recenter();
                return;
            }

            float horizontal = KeyAxis(keyboard, PcControls.Action.PanLeft, PcControls.Action.PanRight);
            float vertical = KeyAxis(keyboard, PcControls.Action.PanDown, PcControls.Action.PanUp);
            float turn = KeyAxis(keyboard, PcControls.Action.TurnLeft, PcControls.Action.TurnRight);
            float zoom = KeyAxis(keyboard, PcControls.Action.ZoomIn, PcControls.Action.ZoomOut);
            float speed = (1f + 0.5f * Acceleration) * Sensitivity * Time.deltaTime;
            if (zoom != 0f)
                Zoom(zoom * 6f * speed);
            _yaw += turn * 95f * speed * ((invertTurnX ^ InvertRotation) ? -1f : 1f);
            var pan = new Vector2(horizontal * ((invertPanX ^ InvertRotation) ? -1f : 1f), vertical * (InvertY ? -1f : 1f));
            if (pan.sqrMagnitude > 0f)
                PanBy(-pan.normalized * Screen.height * 0.46f * speed);
        }

        private static int KeyAxis(Keyboard keyboard, PcControls.Action negative, PcControls.Action positive) =>
            (PcControls.Held(keyboard, positive) ? 1 : 0) - (PcControls.Held(keyboard, negative) ? 1 : 0);

        // Reads the mouse wheel and touch swipes that pan and turn the camera.
        private void ReadSwipes()
        {
            Mouse mouse = Application.isMobilePlatform ? null : Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0f && !IsOverUi())
                    Zoom(-Mathf.Sign(scroll) * zoomPerScroll);
            }

            if (ReadTouchGestures() || Application.isMobilePlatform)
                return;

            Pointer pointer = Pointer.current;
            if (pointer == null || pointer is Touchscreen)
                return;
            Vector2 point = pointer.position.ReadValue();

            if (pointer.press.wasPressedThisFrame)
            {
                // Swipes never start on cards, buttons or panels.
                BeginDrag(point, !IsOverUi());
            }
            else if (pointer.press.wasReleasedThisFrame || !pointer.press.isPressed)
            {
                _drag = Drag.None;
                IsDragging = false;
                return;
            }

            ContinueDrag(point, false);
        }

        private void BeginDrag(Vector2 point, bool onBoard)
        {
            _drag = onBoard ? Drag.Pending : Drag.None;
            _dragOnTop = point.y > Screen.height * 0.5f;
            _pressStart = point;
            _lastPointer = point;
            IsDragging = false;
        }

        private void ContinueDrag(Vector2 point, bool mobile)
        {
            if (_drag == Drag.None)
                return;
            if (_drag == Drag.Pending)
            {
                Vector2 travel = point - _pressStart;
                float threshold = DragThreshold();
                if (travel.sqrMagnitude <= threshold * threshold)
                    return;
                bool vertical = Mathf.Abs(travel.y) > Mathf.Abs(travel.x);
                _drag = _dragOnTop || (mobile && vertical) ? Drag.Pan : Drag.Turn;
                IsDragging = true;
                // Apply the part beyond the tap slop so a short swipe visibly responds.
                _lastPointer = mobile ? _pressStart + travel.normalized * threshold : point;
            }

            Vector2 moved = point - _lastPointer;
            _lastPointer = point;
            // Normalize the speed to screen height so acceleration feels similar across displays.
            float speed = moved.magnitude / Mathf.Max(1f, Screen.height) / Mathf.Max(0.001f, Time.unscaledDeltaTime);
            moved *= Sensitivity * (1f + Acceleration * Mathf.Clamp01(speed));
            if (_drag == Drag.Turn)
            {
                _yaw += ((invertTurnX ^ InvertRotation) ? -moved.x : moved.x) * turnSpeed;
                return;
            }
            if (invertPanX ^ InvertRotation)
                moved.x = -moved.x;
            if (InvertY)
                moved.y = -moved.y;
            PanBy(moved);
        }

        // Track the actual contacts so a pinch can hand off to the remaining finger without a jump.
        private bool ReadTouchGestures()
        {
            if (!EnhancedTouchSupport.enabled)
                return false;
            Touch first = default, second = default;
            foreach (Finger finger in Touch.activeFingers)
            {
                Touch touch = finger.currentTouch;
                if (!touch.valid || !touch.inProgress)
                    continue;
                if (!first.valid)
                    first = touch;
                else
                {
                    second = touch;
                    break;
                }
            }

            if (!first.valid)
            {
                if (_firstFinger != null)
                    ResetGestures();
                return false;
            }

            Finger secondFinger = second.valid ? second.finger : null;
            int secondId = second.valid ? second.touchId : 0;
            double secondStarted = second.valid ? second.startTime : 0;
            // Near-coincident touches can produce huge zoom ratios from tiny changes in position.
            float minSpan = Mathf.Max(24f, Screen.height * 0.035f);
            float span = second.valid ? Mathf.Max(minSpan, Vector2.Distance(first.screenPosition, second.screenPosition)) : 0f;
            if (first.finger != _firstFinger || first.touchId != _firstTouchId
                || first.startTime != _firstTouchStarted || secondFinger != _secondFinger
                || secondId != _secondTouchId || secondStarted != _secondTouchStarted)
            {
                bool afterPinch = _secondFinger != null;
                _firstFinger = first.finger;
                _firstTouchId = first.touchId;
                _firstTouchStarted = first.startTime;
                _secondFinger = secondFinger;
                _secondTouchId = secondId;
                _secondTouchStarted = secondStarted;
                _touchOnBoard = !_controller.IsTouchOverUi(first.startScreenPosition)
                    && (!second.valid || !_controller.IsTouchOverUi(second.startScreenPosition));
                BeginDrag(first.began && !afterPinch ? first.startScreenPosition : first.screenPosition,
                    _touchOnBoard && !second.valid);
                _pinchActive = false;
                _pinchSpan = span;
            }

            if (!_touchOnBoard)
                return true;
            if (second.valid)
                ContinuePinch(span);
            else
                ContinueDrag(first.screenPosition, true);
            return true;
        }

        private void ContinuePinch(float span)
        {
            // Ignore the jitter from a second finger resting on the screen. Require a clear
            // spread or squeeze to start zooming, then ignore small fluctuations between updates.
            float slop = _pinchActive ? Mathf.Max(2f, Screen.height * 0.003f)
                : Mathf.Max(14f, Screen.height * 0.025f);
            if (Mathf.Abs(span - _pinchSpan) < slop)
                return;
            if (!_pinchActive)
            {
                _pinchActive = true;
                IsDragging = true;
                _pinchSpan = span;
                return;
            }
            Zoom(distance * (_pinchSpan / span - 1f));
            _pinchSpan = span;
        }

        private void ResetGestures()
        {
            _drag = Drag.None;
            _firstFinger = null;
            _secondFinger = null;
            _touchOnBoard = false;
            _pinchActive = false;
            IsDragging = false;
        }

        // Moves the camera nearer (negative) or further away, within the allowed range.
        private void Zoom(float change) =>
            distance = Mathf.Clamp(distance + change, distanceRange.x, distanceRange.y);

        // The board slides with the finger: the point under it stays under it, roughly.
        private void PanBy(Vector2 moved)
        {
            float worldPerPixel = 2f * distance * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
            Quaternion turn = Quaternion.AngleAxis(_yaw, Vector3.forward);
            Vector3 right = turn * Vector3.right;
            Vector3 away = turn * Vector3.up; // up the screen, along the board
            _pan -= (right * moved.x + away * moved.y) * worldPerPixel;
            _pan = Vector3.ClampMagnitude(_pan, maxPan);
            _focus = FramedFocus(); // panning follows the finger at once
        }

        /// <summary>How far, in screen pixels, a finger may wobble and still count as a tap.</summary>
        public static float TapSlop() => DragThreshold();

        // How far a finger must move before a tap counts as a swipe, scaled by screen DPI.
        private static float DragThreshold()
        {
            float dpi = Screen.dpi > 0f ? Screen.dpi : 96f;
            float threshold = Mathf.Max(10f, dpi * 0.08f);
            return Application.isMobilePlatform ? Mathf.Min(threshold, Mathf.Max(10f, Screen.height * 0.025f)) : threshold;
        }

        // True when the pointer is over a UI element, so swipes there do not move the camera.
        private static bool IsOverUi() =>
            EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
