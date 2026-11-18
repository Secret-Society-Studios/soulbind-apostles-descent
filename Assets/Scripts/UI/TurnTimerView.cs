using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.Managers;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    /// <summary>
    /// The countdown and remaining turn order inside the match HUD's turn strip.
    /// It turns red for the last seconds and pulses at the very end. Display only: the
    /// MatchController counts down and ends the turn. MatchHud creates it, so it needs no setup.
    /// </summary>
    public sealed class TurnTimerView : MonoBehaviour
    {
        // Sizes in canvas pixels (the canvas is 1920 x 1080).
        private const float TurnIconWidth = 110f;
        private const float WarnSeconds = 10f;  // red from here down
        private const float PulseSeconds = 5f;  // and pulsing from here down

        private static readonly Color WarnColor = new Color(0.95f, 0.30f, 0.25f, 1f);

        private MatchController _controller;
        private CanvasGroup _group;
        private RectTransform _fill;
        private Image _fillImage;
        private TMP_Text _seconds;
        private TMP_Text _direction;
        private Match _directionMatch;
        private int _directionChooser;
        private float _directionClearAt;
        private int _shownSeconds = -1;  // -1 = nothing shown yet
        private readonly List<int> _remainingTurns = new List<int>(6);
        private readonly RectTransform[] _turnChips = new RectTransform[6];
        private readonly TMP_Text[] _turnNames = new TMP_Text[6];
        private readonly TMP_Text[] _turnPositions = new TMP_Text[6];
        private readonly int[] _shownOrder = new int[6];
        private int _orderViewer;
        private BoardView.ColorVisionMode _shownPalette;
        private RectTransform _orderRoot;
        private CanvasGroup _orderGroup;
        private readonly Image[] _turnIcons = new Image[6];
        private readonly Image[] _turnBorders = new Image[6];
        private readonly TMP_Text[] _turnInitials = new TMP_Text[6];
        private Sprite _facePortrait;

        // Creates the turn timer on the HUD.
        public static TurnTimerView Create(RectTransform turnPanel, MatchController controller)
        {
            RectTransform rect = Kit.At(Kit.CreateRect("TurnTimer", turnPanel), 14f, 6f, 76f, 64f);
            TurnTimerView view = rect.gameObject.AddComponent<TurnTimerView>();
            view._controller = controller;
            view.Build(rect);
            view.BuildOrder(turnPanel);
            view._direction = Kit.Label(turnPanel, "DirectionCallout", "", 19f, Kit.InterBold, Kit.GoldBright);
            Kit.At(view._direction.rectTransform, 0f, -28f, turnPanel.rect.width, 26f);
            view._direction.outlineColor = new Color32(12, 6, 11, 255);
            view._direction.outlineWidth = 0.24f;
            controller.StateChanged += view.RefreshDirection;
            view.RefreshDirection();
            return view;
        }

        // ---------- Building ----------

        // Builds the timer bar and label; hidden until a timed turn starts.
        private void Build(RectTransform root)
        {
            _group = root.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.alpha = 0f;

            _seconds = Kit.Label(root, "Seconds", "", 24f, Kit.Display, Kit.Title);
            Kit.At(_seconds.rectTransform, 0f, 8f, 76f, 34f);

            // The bar along the bottom: a dark track and a fill that shrinks from the right.
            RectTransform track = Kit.At(Kit.CreateRect("Track", root), 4f, 52f, 68f, 4f);
            Image trackImage = track.gameObject.AddComponent<Image>();
            trackImage.color = Kit.Inset;
            trackImage.raycastTarget = false;

            _fill = Kit.CreateRect("Fill", track);
            _fill.anchorMin = Vector2.zero;
            _fill.anchorMax = Vector2.one;
            _fill.pivot = new Vector2(0f, 0.5f);
            _fill.offsetMin = Vector2.zero;
            _fill.offsetMax = Vector2.zero;
            _fillImage = _fill.gameObject.AddComponent<Image>();
            _fillImage.color = Kit.Gold;
            _fillImage.raycastTarget = false;
        }

        private void BuildOrder(RectTransform turnPanel)
        {
            AvatarSkin skin = AvatarSkin.Current;
            if (skin != null && skin.HasFrames && skin.Idle[0] != null)
            {
                // Only the hood and face of the existing 32x64 sprite; no body or new character art.
                Sprite source = skin.Idle[0];
                Rect area = source.textureRect;
                Rect head = new Rect(area.x, area.y + area.height * (37f / 64f), area.width, area.height * (22f / 64f));
                _facePortrait = Sprite.Create(source.texture, head, new Vector2(0.5f, 0.5f),
                    source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                _facePortrait.name = "ApostleFacePortrait";
            }
            _orderRoot = Kit.At(Kit.CreateRect("ApostleTurnQueue", turnPanel), 350f, 6f,
                TurnIconWidth * _turnChips.Length, 64f);
            _orderGroup = _orderRoot.gameObject.AddComponent<CanvasGroup>();
            _orderGroup.blocksRaycasts = false;
            _orderGroup.interactable = false;
            _orderGroup.alpha = 0f;
            for (int i = 0; i < _turnChips.Length; i++)
            {
                RectTransform chip = Kit.At(Kit.CreateRect("Turn" + i, _orderRoot),
                    i * TurnIconWidth, 0f, TurnIconWidth, 64f);
                _turnChips[i] = chip;
                _turnPositions[i] = Kit.Label(chip, "Position", "", 13f, Kit.InterBold, Kit.Soft, TextAlignmentOptions.Left);
                Kit.At(_turnPositions[i].rectTransform, 43f, 9f, 67f, 20f);
                RectTransform portrait = Kit.Box(chip, "Portrait", Kit.Inset, Kit.Line, 8f, 2f);
                Kit.At(portrait, 0f, 13f, 36f, 36f);
                Kit.UseFrame(portrait);
                portrait.GetComponent<Image>().raycastTarget = false;
                _turnBorders[i] = portrait.Find("Border").GetComponent<Image>();
                RectTransform art = Kit.At(Kit.CreateRect("Apostle", portrait), 3f, 3f, 30f, 30f);
                _turnIcons[i] = art.gameObject.AddComponent<Image>();
                _turnIcons[i].preserveAspect = true;
                _turnIcons[i].raycastTarget = false;
                _turnInitials[i] = Kit.Label(portrait, "Initial", "", 16f, Kit.Display, Kit.Text);
                Kit.Stretch(_turnInitials[i].rectTransform);
                _turnNames[i] = Kit.Label(chip, "Name", "", 14f, Kit.InterSemiBold, Kit.Text, TextAlignmentOptions.Left);
                Kit.At(_turnNames[i].rectTransform, 43f, 29f, 65f, 22f);
                _turnNames[i].textWrappingMode = TextWrappingModes.NoWrap;
                _turnNames[i].overflowMode = TextOverflowModes.Ellipsis;
            }
        }

        // ---------- Showing ----------

        private void Update()
        {
            var match = _controller != null ? _controller.CurrentMatch : null;
            bool visible = match != null && !match.IsOver;
            bool running = _controller != null && _controller.IsTurnTimerRunning;
            if (_directionClearAt > 0f && Time.unscaledTime >= _directionClearAt)
            {
                _directionClearAt = 0f;
                _direction.text = string.Empty;
            }
            _group.alpha = visible && running ? 1f : 0f;
            _orderGroup.alpha = visible ? 1f : 0f;
            if (!visible)
                return;
            if (StrikeDisplay.Active)
                return; // Keep the acting Apostle visible until their attack finishes.
            ShowOrder();
            ShowIcons();
            _seconds.gameObject.SetActive(running);
            _fill.parent.gameObject.SetActive(running);
            if (!running)
                return;

            float left = _controller.TurnSecondsLeft;
            float limit = Mathf.Max(1f, _controller.TurnSecondsLimit);
            _fill.anchorMax = new Vector2(Mathf.Clamp01(left / limit), 1f);

            bool warn = left <= WarnSeconds;
            Color color = warn ? WarnColor : Kit.Gold;
            _fillImage.color = color;
            _seconds.color = warn ? WarnColor : Kit.Title;

            // The last seconds pulse, so the player notices without reading.
            float pulse = left <= PulseSeconds ? 1f + 0.08f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)) : 1f;
            _seconds.rectTransform.localScale = new Vector3(pulse, pulse, 1f);

            // Text only changes once a second, so the label is not rebuilt every frame.
            int whole = Mathf.CeilToInt(left);
            if (whole != _shownSeconds)
            {
                _shownSeconds = whole;
                _seconds.SetText("{0}s", whole);
            }
        }

        private void RefreshDirection()
        {
            if (StrikeDisplay.Active)
                return;
            Match match = _controller.CurrentMatch;
            if (match != _directionMatch || match == null || match.IsOver)
            {
                _directionMatch = match;
                _directionChooser = 0;
                _directionClearAt = 0f;
                _direction.text = string.Empty;
            }
            if (match == null || match.IsOver)
                return;
            if (match.IsAwaitingPhaseStart)
            {
                _directionChooser = match.GetNextPhaseChooserId();
                _directionClearAt = 0f;
                _direction.text = _controller.IsLocalPhaseChooser ? "You choose the turn direction"
                    : $"{PlayerNames.Get(_directionChooser)} is choosing the turn direction";
            }
            else if (_directionChooser != 0)
            {
                string name = _directionChooser == _controller.ViewerId ? "You" : PlayerNames.Get(_directionChooser);
                _direction.text = $"{name} chose {match.Turns.Direction}";
                _directionClearAt = Time.unscaledTime + MotionStyle.Seconds(3f);
                _directionChooser = 0;
            }
        }

        // Completed living Apostles rotate behind the remaining turns.
        private void ShowOrder()
        {
            var match = _controller.CurrentMatch;
            BoardView.ColorVisionMode palette = BoardView.ColorVision;
            if (_orderViewer != _controller.ViewerId || _shownPalette != palette)
            {
                _orderViewer = _controller.ViewerId;
                _shownPalette = palette;
                System.Array.Clear(_shownOrder, 0, _shownOrder.Length);
            }
            int remaining = match.Turns.GetDisplayTurns(match.Battlefield.Apostles, _remainingTurns);
            bool timeStopped = match.TimeStopOwnerId != 0 && match.CurrentApostle != null
                && match.TimeStopOwnerId == match.CurrentApostle.Id;
            for (int i = 0; i < _turnChips.Length; i++)
            {
                int id = i < _remainingTurns.Count ? _remainingTurns[i] : 0;
                _turnChips[i].gameObject.SetActive(id != 0);
                if (id != 0)
                {
                    string position = i >= remaining ? "DONE" : i == 0 ? "NOW" : timeStopped ? "SKIP"
                        : i == 1 ? "NEXT" : (i + 1).ToString();
                    if (_turnPositions[i].text != position)
                    {
                        _turnPositions[i].text = position;
                        _turnPositions[i].color = i == 0 && remaining > 0 ? Kit.Text : Kit.Soft;
                        _turnBorders[i].color = i == 0 && remaining > 0 ? Kit.Text : BoardView.PlayerIndicatorColor(id);
                    }
                }
                if (_shownOrder[i] == id)
                    continue;
                _shownOrder[i] = id;
                if (id == 0)
                    continue;
                _turnNames[i].text = id == _controller.ViewerId ? "You" : PlayerNames.Get(id);
                _turnBorders[i].color = i == 0 && remaining > 0 ? Kit.Text : BoardView.PlayerIndicatorColor(id);
                _turnInitials[i].text = id.ToString();
            }
        }

        private void ShowIcons()
        {
            for (int i = 0; i < _shownOrder.Length; i++)
            {
                int id = _shownOrder[i];
                if (id == 0)
                    continue;
                UiSkin uiSkin = UiSkin.Current;
                Sprite colourPortrait = uiSkin != null ? uiSkin.GetApostlePortrait(ApostleColors.GetPaletteIndex(id)) : null;
                Sprite icon = colourPortrait != null ? colourPortrait : _facePortrait;
                _turnIcons[i].enabled = icon != null;
                if (_turnIcons[i].sprite != icon)
                    _turnIcons[i].sprite = icon;
                AvatarSkin skin = AvatarSkin.Current;
                _turnIcons[i].color = colourPortrait != null ? Color.white : (skin != null ? skin.Tinted(ApostleColors.Get(id)) : ApostleColors.Get(id));
                _turnInitials[i].gameObject.SetActive(icon == null);
            }
        }

        private void OnDestroy()
        {
            if (_controller != null)
                _controller.StateChanged -= RefreshDirection;
            if (_orderRoot != null)
                Destroy(_orderRoot.gameObject);
            if (_facePortrait != null)
                Destroy(_facePortrait);
        }

    }
}
