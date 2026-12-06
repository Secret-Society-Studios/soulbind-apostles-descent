using System.Collections;
using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.Managers;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// The match HUD, laid out like a digital card game seen from the current player's seat:
    /// name plates above every piece, the local portrait at the top-left, the hand along the bottom,
    /// and turn controls at the top-right. Whoever's turn it is
    /// is highlighted.
    /// Display only: it reads the Match after every change, and keeps the board clear of the HUD.
    /// </summary>
    public sealed partial class MatchHud : MonoBehaviour
    {
        [SerializeField] private MatchController matchController;
        [Tooltip("The board stays below this area (the opponents' portraits).")]
        [SerializeField] private RectTransform topReservedArea;
        [Tooltip("The board stays above this area (the hand).")]
        [SerializeField] private RectTransform bottomReservedArea;
        [Tooltip("Where the opponents' portraits go, along the top.")]
        [SerializeField] private RectTransform opponentRow;
        [Tooltip("Where the local Apostle's portrait goes, in the top-left corner.")]
        [SerializeField] private RectTransform playerSlot;
        [SerializeField] private ApostlePanelView panelPrefab;
        [SerializeField] private ApostleArtLibrary apostleArt;
        [SerializeField] private TMP_Text roundText;
        [SerializeField] private TMP_Text turnText;
        [SerializeField] private TMP_Text capacityText;

        [Header("Phones")]
        [Tooltip("On phones and tablets the portraits are this much bigger (1 = same as on PC).")]
        [SerializeField, Range(1f, 2f)] private float mobilePortraitScale = 1.25f;
        [Tooltip("Tick to see the phone portrait size while testing in the Editor.")]
        [SerializeField] private bool previewMobileInEditor;
        [Tooltip("On phones the opponents' portraits start this " + "far in from the left (canvas pixels), clear of " + "rounded corners. A camera notch is added on top.")]
        [SerializeField, Range(0f, 200f)]
        private float mobileEdgeInset = 50f;
        [Tooltip("On phones every HUD piece on an edge moves in this far (canvas pixels: x from the sides, " +
                 "y from the top and bottom), on top of any camera notch, so rounded corners don't cut it off.")]
        [SerializeField] private Vector2 phoneHudMargin = new Vector2(24f, 16f);

        private readonly List<ApostlePanelView> _panels = new List<ApostlePanelView>(GameConstants.MaxPlayers);
        private readonly Vector3[] _corners = new Vector3[4]; // reused every frame, so nothing is allocated
        private Canvas _canvas;
        private ActionBar _actionBar;
        private RectTransform _statFlights;
        private NamePlates _namePlates;
        private const float TargetPortraitRowTop = 206f;
        private const float TargetPortraitScale = 0.72f;
        internal const float TargetPortraitLane = 304f;
        internal PlayQueue CardQueue { get; private set; }
        private TMP_Text _ascensionObjective;
        // Just under the turn-queue buttons (they end at y 116 on phones), above the 150 px plate lane.
        private const float ObjectiveTopY = 118f;
        private const float ObjectiveHeight = 34f;
        private float _objectiveTop = ObjectiveTopY;
        private float _appliedTop = -1f;
        private float _appliedBottom = -1f;
        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private Vector4 _appliedSafeInset;

        private void Awake()
        {
            _canvas = GetComponentInParent<Canvas>();
            CanvasScaler scaler = _canvas != null ? _canvas.rootCanvas.GetComponent<CanvasScaler>() : null;
            if (scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            LayoutPlayerInfo();
        }

        private void OnEnable()
        {
            if (matchController != null)
                matchController.StateChanged += Refresh;
        }

        private void OnDisable()
        {
            if (matchController != null)
                matchController.StateChanged -= Refresh;
        }

        private void Start()
        {
            if (matchController == null)
                Debug.LogError("MatchHud: assign the Match Controller in the Inspector.", this);
            else if (_canvas != null)
            {
                bool phone = IsPhone;
                if (phone)
                    EnlargePortraits(mobilePortraitScale);
                KeepClearOfScreenEdges(phone);
                // Banners and the end-of-match screen.
                MatchOverlay overlay = MatchOverlay.Create(_canvas.rootCanvas, matchController);
                matchController.PhaseRotation = PhaseRotationView.Create(_canvas.rootCanvas, matchController);
                // The camera follows your avatar; swipe the top half to pan, the bottom half to turn.
                if (matchController.BoardView != null && matchController.BoardView.FollowCamera)
                {
                    MatchCamera rig = MatchCamera.Create(matchController);
                    if (rig != null)
                    {
                        TMP_Text label = UiKit.Button(transform, "RecenterButton", "Re-center",
                            UiKit.ButtonStyle.Secondary, rig.Recenter, UiKit.HudReadable(phone ? 30f : 28f));
                        if (UiSkin.Current != null) UiKit.AddButtonIcon(label, UiSkin.Current.GameRecenterIcon, true, framed: true);
                        RectTransform button = (RectTransform)label.transform.parent;
                        button.anchorMin = button.anchorMax = button.pivot = Vector2.one;
                        button.anchoredPosition = new Vector2(phone ? -132f : -112f, -20f);
                        button.sizeDelta = phone ? new Vector2(96f, 96f) : new Vector2(76f, 76f);
                        UiKit.EnsureHitArea(button.GetComponent<Button>(), UiKit.HudTouchMin, UiKit.HudTouchMin);
                    }
                }
                // The dark gothic look, over what Build Match HUD made (nothing in the scene is rebuilt).
                GothicTheme.ApplyToHud(transform);
                GothicTheme.ApplyToOverlay(overlay.transform);
                GothicTheme.ApplyToTable(matchController.BoardView);
                // The island, fire sea and sky around the board (art slots in Resources/MapSkin).
                MapBackdrop.Create(matchController.BoardView);
                // Cards and element combos for the attack in progress.
                CardQueue = PlayQueue.Create((RectTransform)transform, matchController, _actionBar);
                // Left edge in line with your HUD art (the player slot holds it at its left edge), middle in
                // line with the discard pile on the other side of the screen.
                CardQueue.AlignTo(playerSlot, FindAnyObjectByType<DiscardPileView>());
                // A plate above every piece: name, Souls, Vessel, Corruption and DEF.
                // They take over from the opponents' portrait row outside a target pick.
                _namePlates = NamePlates.Create((RectTransform)transform, matchController);
                // A red pulse around the screen while your Vessel is low.
                LowHealthIndicator.Create(_canvas.rootCanvas, matchController);
                // The TURN badge on the portrait carries the turn state.
                if (turnText != null)
                    turnText.transform.parent.gameObject.SetActive(false);
                if (capacityText != null)
                    capacityText.gameObject.SetActive(false);
                // Quick chat: the Chat button left of Menu, and bubbles above each speaker's cards.
                ChatView.Create((RectTransform)transform, matchController);
                TurnQueueView.Create((RectTransform)transform, matchController, _namePlates, phone);
                // Ping and frame rate, bottom-left (your HUD art is top-left, buttons are on the right). Online only.
                if (MatchSettings.IsSet && MatchSettings.IsOnline)
                    NetStatsView.Create((RectTransform)transform, phone);
                // The practice match's step-by-step coach.
                if (matchController.IsTutorial)
                    TutorialGuide.Create((RectTransform)transform, matchController);
                if (opponentRow != null)
                {
                    UiKit.At(opponentRow, 530f, TargetPortraitRowTop, 1440f, 96f);
                    opponentRow.localScale = Vector3.one * TargetPortraitScale;
                    UiKit.OnTop(opponentRow.gameObject, 100);
                    opponentRow.gameObject.SetActive(false);
                }
                _ascensionObjective = UiKit.Label(transform, "AscensionObjective", "", UiKit.HudReadable(26f),
                    UiKit.Display, UiKit.GoldBright, TextAlignmentOptions.Center);
                // Plain gold text, as before. A dark plate and outline were tried (audit UI-06) but turned the pixel font
                // into dark smudges and covered the board; the time-stop brightness cap keeps it readable instead.
                // One line in the top strip, just under the turn-queue buttons, so it is off the board; the name
                // plates reserve the same band (ObjectiveLane). In the tutorial it goes under the coach card and banners.
                RectTransform objective = _ascensionObjective.rectTransform;
                objective.anchorMin = objective.anchorMax = objective.pivot = new Vector2(0.5f, 1f);
                _objectiveTop = matchController.IsTutorial ? TutorialGuide.ObjectiveTop : ObjectiveTopY;
                objective.anchoredPosition = new Vector2(0f, -_objectiveTop);
                objective.sizeDelta = new Vector2(1400f, ObjectiveHeight);
                _ascensionObjective.fontSize = UiKit.HudReadable(22f);
                _ascensionObjective.textWrappingMode = TextWrappingModes.NoWrap;
                _ascensionObjective.raycastTarget = false;
                // World labels stay below cards; screen controls stay above the hand and piles.
                foreach (Transform child in transform)
                    if (child != opponentRow && child.name != "PlayerHand"
                        && child.GetComponent<Canvas>() == null
                        && child.GetComponent<TableHandsView>() == null && child.GetComponent<NamePlates>() == null)
                        UiKit.OnTop(child.gameObject, child.name == "RecenterButton" ? 120 : 100);
            }
            Refresh();
        }

        private bool IsPhone => Application.isMobilePlatform || (Application.isEditor && previewMobileInEditor);

        internal void FlyStat(Vector3 worldStart, int apostleId, SpecialTileType type, int amount, int firstChip, float delay)
        {
            Camera boardCamera = Camera.main;
            if (amount <= 0 || _canvas == null || boardCamera == null || !isActiveAndEnabled)
                return;
            Vector3 screenStart = boardCamera.WorldToScreenPoint(worldStart);
            if (screenStart.z <= 0f)
                return;
            Rect safe = Screen.safeArea;
            Vector2 start = new Vector2(Mathf.Clamp(screenStart.x, safe.xMin, safe.xMax),
                Mathf.Clamp(screenStart.y, safe.yMin, safe.yMax));
            if (_statFlights == null)
            {
                _statFlights = UiKit.Stretch(UiKit.CreateRect("StatFlights", transform));
                UiKit.OnTop(_statFlights.gameObject, 106);
            }
            for (int chip = 0; chip < amount; chip++)
                StartCoroutine(FlyStatToBar(start, apostleId, type, firstChip + chip, chip - (amount - 1) * 0.5f, delay));
        }

        private IEnumerator FlyStatToBar(Vector2 start, int apostleId, SpecialTileType type, int chip, float arcOffset, float delay)
        {
            float startDelay = delay + chip * 0.085f;
            if (startDelay > 0f)
                yield return new WaitForSeconds(MotionStyle.Seconds(startDelay));
            Color tint = type == SpecialTileType.Heal ? UiKit.Vessel
                : type == SpecialTileType.Purify ? UiKit.PurifyPurple : UiKit.GoldBright;
            Sprite sprite = matchController.BoardView != null ? matchController.BoardView.SpecialArt(type) : null;
            var token = UiKit.CreateRect("StatPickup", _statFlights);
            token.sizeDelta = Vector2.one * 44f;
            var image = token.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.preserveAspect = true;
            image.sprite = sprite;
            if (sprite == null)
                UiKit.Round(image, 22f);
            Color color = sprite != null ? Color.white : tint;
            image.color = color;
            Camera uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            float duration = MotionStyle.Seconds(0.62f);
            float flash = MotionStyle.Seconds(0.22f);
            float arc = Screen.height * (0.10f + arcOffset * 0.016f);
            bool arrived = false;
            for (float elapsed = 0f; elapsed < duration + flash; elapsed += Time.deltaTime)
            {
                RectTransform target = StatTarget(apostleId, type);
                if (target == null)
                    break;
                Canvas targetCanvas = target.GetComponentInParent<Canvas>().rootCanvas;
                Camera targetCamera = targetCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : targetCanvas.worldCamera;
                Vector2 end = RectTransformUtility.WorldToScreenPoint(targetCamera, target.TransformPoint(target.rect.center));
                float t = Mathf.Clamp01(elapsed / duration);
                Vector2 point = Vector2.Lerp(start, end, MotionStyle.InOut(t))
                    + Vector2.up * (Mathf.Sin(t * Mathf.PI) * arc);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_statFlights, point, uiCamera, out Vector2 local);
                token.localPosition = local;
                float arrival = Mathf.Clamp01((elapsed - duration) / flash);
                token.localScale = Vector3.one * (t < 1f ? Mathf.Lerp(1.15f, 0.65f, t) : Mathf.Lerp(0.65f, 1.45f, arrival));
                if (t >= 1f)
                {
                    if (!arrived)
                    {
                        arrived = true;
                        image.sprite = MotionStyle.Ring;
                        GameAudio.PlayPickupNote(chip);
                    }
                    image.color = new Color(tint.r, tint.g, tint.b, 1f - arrival);
                }
                yield return null;
            }
            Destroy(token.gameObject);
        }

        private RectTransform StatTarget(int apostleId, SpecialTileType type)
        {
            if (matchController.ViewerId == apostleId)
            {
                foreach (ApostlePanelView panel in _panels)
                    if (panel.ApostleId == apostleId)
                        return panel.StatTarget(type);
            }
            return _namePlates != null ? _namePlates.StatTarget(apostleId, type) : null;
        }

        private void LateUpdate()
        {
            if (_canvas != null)
                SafeHud.Apply((RectTransform)_canvas.rootCanvas.transform,
                    IsPhone ? phoneHudMargin : Vector2.zero, ref _appliedSafeInset);
            KeepBoardClearOfHud();
        }

        // Builds the panels once the match exists, then keeps them up to date.
        private void Refresh()
        {
            Match match = matchController != null ? matchController.CurrentMatch : null;
            if (match == null)
                return;

            if (_panels.Count == 0)
                CreatePanels(match);

            bool choosingTarget = matchController.IsChoosingComboTarget && matchController.IsLocalTurn;
            if (opponentRow != null && opponentRow.gameObject.activeSelf != choosingTarget)
                opponentRow.gameObject.SetActive(choosingTarget);

            AscensionTracker ascension = match.Ascension;
            if (_ascensionObjective != null && !StrikeDisplay.Active)
            {
                bool showObjective = ascension.HasAwakened && !match.IsOver;
                _ascensionObjective.gameObject.SetActive(showObjective);
                _ascensionObjective.text = ascension.AwakenedId == matchController.ViewerId
                    ? "You are Awakened. Reach the gold tile!"
                    : PlayerNames.Get(ascension.AwakenedId) + " is Awakened. Stop their Ascension!";
                if (_namePlates != null)
                    _namePlates.ObjectiveLane = showObjective ? _objectiveTop + ObjectiveHeight : 0f;
            }
            IReadOnlyList<ApostleState> apostles = match.Battlefield.Apostles;
            int viewerId = matchController.ViewerId;
            for (int i = 0; i < apostles.Count && i < _panels.Count; i++)
            {
                ApostleState apostle = apostles[i];
                ApostlePanelView panel = _panels[i];
                bool isCurrent = apostle == match.CurrentApostle;
                bool isViewer = apostle.Id == viewerId;
                Transform home = isViewer ? playerSlot : opponentRow;
                if (panel.transform.parent != home)
                {
                    panel.transform.SetParent(home, false);
                    if (isViewer)
                    {
                        panel.UseReadableLayout();
                        Vector2 size = ApostlePanelView.ReadableSize;
                        UiKit.At((RectTransform)panel.transform, 0f, 0f, size.x, size.y);
                    }
                }
                if (!isViewer)
                    panel.transform.SetSiblingIndex(i);

                bool isPickable = matchController.CanChooseComboTarget(apostle);
                panel.gameObject.SetActive(isViewer || !choosingTarget || isPickable);
                panel.Show(apostle, isCurrent, ascension.HasAwakened && ascension.AwakenedId == apostle.Id, isPickable);
                panel.SetTargetOutline(isPickable ? matchController.ComboTargetColor : Color.clear);
                if (!panel.UsesHudArt)
                    GothicTheme.SetPortraitHighlight(panel, isCurrent);
            }
        }

        private void LayoutPlayerInfo()
        {
            _actionBar = GetComponentInChildren<ActionBar>(true);
            if (playerSlot == null)
                return;
            Vector2 size = ApostlePanelView.ReadableSize;
            UiKit.At(playerSlot, 14f, 146f, size.x, size.y);
            playerSlot.localScale = Vector3.one * (IsPhone ? 1.2f : 1f);
            HorizontalLayoutGroup row = playerSlot.GetComponent<HorizontalLayoutGroup>();
            if (row != null)
                row.enabled = false;
        }

        /// <summary>Space reserved for the right-side controls, in match design pixels.</summary>
        public float RightColumnClearance
        {
            get
            {
                if (_actionBar == null || _canvas == null || Screen.height <= 0)
                    return 0f;
                ((RectTransform)_actionBar.transform).GetWorldCorners(_corners);
                Camera camera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
                float left = RectTransformUtility.WorldToScreenPoint(camera, _corners[0]).x;
                return (Screen.width - left) / _canvas.rootCanvas.scaleFactor + 24f;
            }
        }

        // The portrait row scales inward from the top edge on small screens.
        private void EnlargePortraits(float scale)
        {
            if (scale <= 1.001f)
                return;
            ScaleFromCorner(opponentRow, new Vector2(0f, 1f), scale);
        }

        // Scales a HUD piece from one corner so it stays against the screen edge.
        private static void ScaleFromCorner(RectTransform rect, Vector2 pivot, float scale)
        {
            if (rect == null)
                return;
            // Move the pivot without moving the rect, then scale around it.
            Vector2 size = rect.rect.size;
            Vector2 shift = pivot - rect.pivot;
            rect.pivot = pivot;
            rect.anchoredPosition += new Vector2(shift.x * size.x, shift.y * size.y);
            rect.localScale = new Vector3(scale, scale, 1f);
        }

        // The opponents' row starts at the safe area's left edge
        // (right of a camera notch), plus a margin on phones for
        // the rounded corners.
        private void KeepClearOfScreenEdges(bool phone)
        {
            if (opponentRow == null || Screen.width <= 0)
                return;
            float left = Screen.safeArea.xMin / Screen.width;
            opponentRow.anchorMin = new Vector2(left, opponentRow.anchorMin.y);
            opponentRow.anchorMax = new Vector2(left, opponentRow.anchorMax.y);
            if (phone)
                opponentRow.anchoredPosition += new Vector2(mobileEdgeInset, 0f);
        }

        // Creates one panel per Apostle: yours in its slot, the others in the opponent row.
        private void CreatePanels(Match match)
        {
            if (panelPrefab == null || opponentRow == null || playerSlot == null)
            {
                Debug.LogError("MatchHud: assign the Panel Prefab, Opponent Row and Player Slot in the Inspector.", this);
                return;
            }

            foreach (ApostleState apostle in match.Battlefield.Apostles)
            {
                ApostlePanelView panel = Instantiate(panelPrefab, opponentRow);
                panel.name = $"Apostle {apostle.Id} Portrait";
                panel.Initialize(apostle.Id, ApostleColors.Get(apostle.Id));
                if (apostleArt != null)
                    panel.SetPortrait(apostleArt.GetPortrait(apostle.Id));
                GothicTheme.StylePortrait(panel); // after the portrait art, so the gold frame sits on top

                // A ring in the Apostle's colour around the portrait: the same colour as their disc and their hand
                Transform portrait = panel.transform.Find("Portrait");
                if (portrait != null && portrait.GetComponent<Graphic>() != null)
                {
                    GothicTheme.AddThemeFrame(portrait, ApostleColors.Get(apostle.Id));
                }
                if (apostle.Id != matchController.ViewerId)
                {
                    // The scaled row needs taller hit areas than its visible portrait cards.
                    RectTransform hitArea = UiKit.Stretch(UiKit.CreateRect("TargetHitArea", panel.transform));
                    hitArea.anchorMin = new Vector2(0f, 0.5f);
                    hitArea.anchorMax = new Vector2(1f, 0.5f);
                    hitArea.sizeDelta = new Vector2(0f, UiKit.HudTouchMin / TargetPortraitScale);
                    hitArea.gameObject.AddComponent<Image>().color = Color.clear;
                }
                panel.Clicked += OnPortraitClicked;
                _panels.Add(panel);
            }
        }

        // A portrait click picks an opponent for the pending effect.
        private void OnPortraitClicked(int apostleId)
        {
            if (matchController != null)
                matchController.ChooseComboTarget(apostleId);
        }

        // Tells the board how much of the screen the HUD covers at the top and bottom.
        private void KeepBoardClearOfHud()
        {
            if (matchController == null || matchController.BoardView == null || _canvas == null
                || Screen.height <= 0)
                return;

            float top = topReservedArea != null && topReservedArea.gameObject.activeInHierarchy
                ? CoveredFromTop(topReservedArea) : 0f;
            if (_telemetry != null) top = Mathf.Max(top, CoveredFromTop(_telemetry));
            float bottom = bottomReservedArea != null ? CoveredFromBottom(bottomReservedArea) : 0f;

            bool screenChanged = Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight;
            if (!screenChanged && Mathf.Approximately(top, _appliedTop) && Mathf.Approximately(bottom, _appliedBottom))
                return;

            matchController.BoardView.SetReservedTopAndBottom(top, bottom);
            _appliedTop = top;
            _appliedBottom = bottom;
            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
        }

        // How much of the screen height, from the top edge down, this area reaches.
        private float CoveredFromTop(RectTransform area)
        {
            area.GetWorldCorners(_corners); // overlay canvas: world corners are screen pixels
            return Mathf.Clamp01(1f - _corners[0].y / Screen.height);
        }

        // How much of the screen height, from the bottom edge up, this area reaches.
        private float CoveredFromBottom(RectTransform area)
        {
            area.GetWorldCorners(_corners);
            return Mathf.Clamp01(_corners[1].y / Screen.height);
        }
    }
}
