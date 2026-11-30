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
            else if (!_recentering && !_showingAscension && !_controller.IsMenuOpen && !DiscardViewer.IsAnyOpen
                && !FixedMobileDraftView)
            {
                ReadSwipes();
                ReadKeyboard();
            }
            else if (!_showingAscension)
                ResetGestures();

            // Keep the tile under a resting finger steady while the tap is being distinguished from a swipe.
            if (Application.isMobilePlatform && _firstFinger != null && _drag == Drag.Pending)
                return;

            Follow(Time.deltaTime);
            Apply();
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
            _focus = Vector3.Lerp(_focus, goal, 1f - Mathf.Exp(-followSharpness * delta));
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
