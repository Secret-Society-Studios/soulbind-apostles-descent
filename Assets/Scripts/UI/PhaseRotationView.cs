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
    internal sealed class PhaseRotationView : MonoBehaviour
    {
        private const float PanelWidth = 790f;
        private const float PanelHeight = 590f;
        private const float RingRadius = 152f;
        private const float PortraitSize = 72f;
        private static readonly Vector2 RingCenter = new Vector2(395f, 334f);

        private sealed class Seat
        {
            public RectTransform Root;
            public Image Portrait;
            public Image Border;
            public TMP_Text Initial;
            public TMP_Text Name;
            public Vector2 Position;
        }

        private readonly List<int> _order = new List<int>(GameConstants.MaxPlayers);
        private readonly Seat[] _seats = new Seat[GameConstants.MaxPlayers];
        private readonly Image[,] _edges = new Image[GameConstants.MaxPlayers, 4];
        private MatchController _controller;
        private Match _match;
        private RectTransform _backdrop;
        private RectTransform _panel;
        private TMP_Text _heading;
        private TMP_Text _status;
        private TMP_Text _countdown;
        private RectTransform _clockwise;
        private RectTransform _counterclockwise;
        private int _chooser;
        private int _phase;
        private int _startIndex;
        private int _litCount;
        private int _shownSeconds = -1;
        private TurnDirection _direction;
        private float _revealStarted;
        private float _revealDuration;
        private Rect _lastSafeArea;
        private Rect _lastBackdropRect;

        internal bool IsRevealing { get; private set; }

        internal static PhaseRotationView Create(Canvas canvas, MatchController controller)
        {
            RectTransform root = Kit.Stretch(Kit.CreateRect("Phase Rotation", canvas.transform));
            Kit.OnTop(root.gameObject, 160);
            PhaseRotationView view = root.gameObject.AddComponent<PhaseRotationView>();
            view._controller = controller;
            view.Build(root);
            controller.StateChanged += view.Refresh;
            view.Refresh();
            return view;
        }

        private void Build(RectTransform root)
        {
            _backdrop = Kit.Stretch(Kit.CreateRect("Backdrop", root));
            _backdrop.gameObject.AddComponent<Image>().color = new Color32(12, 8, 14, 203);
            _panel = Kit.Box(_backdrop, "Turn Order", Kit.Panel, Kit.GoldLine, 18f, 2f);
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            _heading = Kit.Label(_panel, "Phase", "", 36f, Kit.Display, Kit.GoldBright);
            Kit.At(_heading.rectTransform, 45f, 24f, 700f, 52f);
            _status = Kit.Label(_panel, "Chooser", "", 23f, Kit.InterSemiBold, Kit.Text);
            Kit.At(_status.rectTransform, 45f, 77f, 700f, 46f);
            _countdown = Kit.Label(_panel, "Time Remaining", "", 19f, Kit.InterBold, Kit.Gold);
            Kit.At(_countdown.rectTransform, 665f, 30f, 85f, 38f);

            for (int i = 0; i < _seats.Length; i++)
                for (int segment = 0; segment < 4; segment++)
                    _edges[i, segment] = MakeLine(_panel, "Turn Path");

            for (int i = 0; i < _seats.Length; i++)
            {
                var seat = new Seat();
                seat.Root = Kit.CreateRect("Apostle Seat", _panel);
                RectTransform disc = Kit.Circle(seat.Root, "Portrait Frame", PortraitSize, Kit.Inset, Kit.GoldLine, 3f);
                Kit.At(disc, 44f, 0f, PortraitSize, PortraitSize);
                seat.Border = disc.Find("Border").GetComponent<Image>();
                RectTransform mask = Kit.Stretch(Kit.CreateRect("Portrait Mask", disc), 6f);
                mask.gameObject.AddComponent<ApostlePortraitMask>().raycastTarget = false;
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                seat.Portrait = Kit.Stretch(Kit.CreateRect("Portrait", mask)).gameObject.AddComponent<Image>();
                seat.Portrait.raycastTarget = false;
                seat.Portrait.preserveAspect = true;
                seat.Initial = Kit.Label(disc, "Apostle Number", "", 30f, Kit.InterBold, Kit.GoldBright);
                Kit.Stretch(seat.Initial.rectTransform);
                seat.Name = Kit.Label(seat.Root, "Name", "", 19f, Kit.InterSemiBold, Kit.Text);
                seat.Name.textWrappingMode = TextWrappingModes.NoWrap;
                seat.Name.overflowMode = TextOverflowModes.Ellipsis;
                Kit.At(seat.Name.rectTransform, 0f, PortraitSize, 160f, 28f);
                _seats[i] = seat;
            }
            _clockwise = BuildChoice("Clockwise Arrow", TurnDirection.Forward);
            _counterclockwise = BuildChoice("Counterclockwise Arrow", TurnDirection.Backward);
            ShowChoices(false);
            _backdrop.gameObject.SetActive(false);
        }

        private RectTransform BuildChoice(string name, TurnDirection direction)
        {
            RectTransform rect = Kit.CreateRect(name, _panel);
            rect.anchorMin = rect.anchorMax = Vector2.up;

            var arrow = rect.gameObject.AddComponent<QueueGuideArrow>();
            arrow.color = Kit.GoldBright;
            arrow.raycastTarget = true;
            var glow = rect.gameObject.AddComponent<Outline>();
            glow.effectColor = new Color32(235, 144, 41, 110);
            glow.effectDistance = new Vector2(4f, -4f);

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = arrow;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.9f, 0.86f, 0.75f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.7f, 0.65f, 0.53f);
            colors.fadeDuration = MotionStyle.ReduceMotion ? 0f : 0.1f;
            button.colors = colors;
            UiSounds.ButtonSound.Attach(button);
            button.onClick.AddListener(() => _controller.BeginNextPhase(direction));
            return rect;
        }

        private void PlaceChoice(RectTransform arrow, int neighbor, float side)
        {
            Vector2 origin = _seats[0].Position;
            Vector2 target = _order.Count == 2
                ? TwoSeatBend(origin, _seats[neighbor].Position, side)
                : _seats[neighbor].Position;
            Vector2 edge = target - origin;
            Vector2 heading = edge.normalized;
            Vector2 outward = new Vector2(heading.y, -heading.x) * side;
            // Use the gap between portrait rims and keep the arrows outside the turn path.
            float width = Mathf.Clamp(edge.magnitude - PortraitSize - 10f, 80f, 142f);
            float height = Mathf.Max(44f, width * (56f / 142f));
            float offset = _order.Count == 3 ? 74f : 59f;
            Vector2 position = origin + edge * 0.52f + outward * offset;
            arrow.anchoredPosition = new Vector2(position.x, -position.y);
            arrow.sizeDelta = new Vector2(width, height);
            arrow.localRotation = Quaternion.Euler(0f, 0f, 180f - Mathf.Atan2(edge.y, edge.x) * Mathf.Rad2Deg);
        }

        private static Vector2 TwoSeatBend(Vector2 a, Vector2 b, float side) =>
            (a + b) / 2f + Vector2.right * (side * RingRadius * 0.68f);

        private void Refresh()
        {
            Match match = _controller.CurrentMatch;
            if (_match != match || match == null || match.IsOver)
            {
                _match = match;
                _chooser = 0;
                IsRevealing = false;
            }
            if (match == null || match.IsOver)
            {
                _backdrop.gameObject.SetActive(false);
                return;
            }

            if (match.IsAwaitingPhaseStart)
            {
                int chooser = match.GetNextPhaseChooserId();
                if (!IsRevealing && (_chooser != chooser || _phase != match.Turns.Phase))
                {
                    _chooser = chooser;
                    _phase = match.Turns.Phase;
                    BuildOrder(match, chooser);
                }
                return;
            }
            if (_chooser == 0)
                return;

            int oldChooser = _chooser;
            _chooser = 0;
            if (match.Turns.Phase == _phase)
                return;

            // Use the confirmed match state so timeout, bots and remote choices all animate identically.
            _direction = match.Turns.Direction;
            _startIndex = Mathf.Max(0, _order.IndexOf(match.CurrentApostle?.Id ?? oldChooser));
            _revealStarted = Time.unscaledTime;
            _revealDuration = GraphicsQuality.AnimateUi ? MotionStyle.Seconds(0.75f) : 0.35f;
            _litCount = -1;
            IsRevealing = true;
            _heading.text = $"Phase {match.Turns.Phase}";
            _status.text = string.Empty;
            ShowChoices(false);
        }

        private void BuildOrder(Match match, int chooser)
        {
            _heading.text = $"Phase {_phase} complete";
            ShowChoices(_controller.IsLocalPhaseChooser);
            match.Turns.GetLivingSeatOrder(match.Battlefield.Apostles, _order);
            int first = _order.IndexOf(chooser);
            // Rotate the diagram to put the chooser at the top while preserving the seat order.
            for (int i = 0; i < first; i++)
            {
                int id = _order[0];
                _order.RemoveAt(0);
                _order.Add(id);
            }

            for (int i = 0; i < _seats.Length; i++)
            {
                Seat seat = _seats[i];
                bool active = i < _order.Count;
                seat.Root.gameObject.SetActive(active);
                if (!active)
                    continue;
                int id = _order[i];
                float angle = i * Mathf.PI * 2f / _order.Count;
                seat.Position = RingCenter + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * RingRadius;
                Kit.At(seat.Root, seat.Position.x - 80f, seat.Position.y - PortraitSize / 2f, 160f, 100f);
                float nameWidth = i == 0 ? 116f : 160f;
                Kit.At(seat.Name.rectTransform, (160f - nameWidth) / 2f, PortraitSize, nameWidth, 28f);
                seat.Name.text = id == _controller.ViewerId ? "You" : PlayerNames.Get(id);
                seat.Border.color = i == 0 ? Kit.GoldBright : BoardView.PlayerIndicatorColor(id);
                UiSkin skin = UiSkin.Current;
                Sprite portrait = skin != null ? skin.GetApostlePortrait(ApostleColors.GetPaletteIndex(id)) : null;
                AvatarSkin avatar = AvatarSkin.Current;
                seat.Portrait.sprite = portrait != null ? portrait : avatar != null && avatar.HasFrames ? avatar.Idle[0] : null;
                seat.Portrait.color = portrait != null ? Color.white : ApostleColors.Get(id);
                seat.Portrait.enabled = seat.Portrait.sprite != null;
                seat.Initial.gameObject.SetActive(!seat.Portrait.enabled);
                seat.Initial.text = id.ToString();
            }
            PlaceChoice(_clockwise, 1, 1f);
            PlaceChoice(_counterclockwise, _order.Count - 1, -1f);
            PaintEdges(0);
        }

        private void Update()
        {
            bool choosing = _chooser != 0 && !StrikeDisplay.Active && !MatchCutscene.Active;
            bool canChoose = choosing && _controller.IsLocalPhaseChooser;
            _backdrop.gameObject.SetActive((choosing || IsRevealing) && !_controller.IsMenuOpen);
            if (_backdrop.gameObject.activeSelf)
                FitPanel();
            if (_clockwise.gameObject.activeSelf != canChoose)
                ShowChoices(canChoose);
            int seconds = choosing && _controller.IsTurnTimerRunning
                ? Mathf.CeilToInt(_controller.TurnSecondsLeft) : -1;
            if (_shownSeconds != seconds)
            {
                _shownSeconds = seconds;
                if (seconds < 0)
                    _countdown.text = string.Empty;
                else
                    _countdown.SetText("{0}s", seconds);
            }
            if (!IsRevealing)
                return;

            float elapsed = Time.unscaledTime - _revealStarted;
            float progress = Mathf.Clamp01(elapsed / _revealDuration);
            int lit = GraphicsQuality.AnimateUi
                ? Mathf.Min(_order.Count, 1 + Mathf.FloorToInt(progress * _order.Count * 1.45f))
                : _order.Count;
            if (lit != _litCount)
            {
                _litCount = lit;
                PaintEdges(lit);
            }
            if (progress >= 1f)
            {
                IsRevealing = false;
                _backdrop.gameObject.SetActive(false);
                _controller.RefreshAfterPhaseRotation();
            }
        }

        private void FitPanel()
        {
            Rect safe = Screen.safeArea;
            Rect viewport = _backdrop.rect;
            if (safe == _lastSafeArea && viewport == _lastBackdropRect)
                return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_backdrop, safe.min, null, out Vector2 min)
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(_backdrop, safe.max, null, out Vector2 max))
                return;
            _lastSafeArea = safe;
            _lastBackdropRect = viewport;
            Vector2 available = max - min - Vector2.one * 32f;
            float scale = Mathf.Clamp(Mathf.Min(available.x / PanelWidth, available.y / PanelHeight), 0.1f, 1f);
            _panel.localScale = Vector3.one * scale;
            _panel.anchoredPosition = (min + max) / 2f - viewport.center;
        }

        private void ShowChoices(bool canChoose)
        {
            _clockwise.gameObject.SetActive(canChoose);
            _counterclockwise.gameObject.SetActive(canChoose);
            if (_chooser != 0)
                _status.text = canChoose ? "You have the lowest Vessel. Choose a direction."
                    : $"Waiting for {PlayerNames.Get(_chooser)} to choose a direction";
        }

        private void PaintEdges(int lit)
        {
            int count = _order.Count;
            bool backwards = _direction == TurnDirection.Backward;
            for (int i = 0; i < _seats.Length; i++)
            {
                bool visible = i < count;
                for (int part = 0; part < 4; part++)
                    _edges[i, part].enabled = visible && (part == 0 || (part == 1 && count == 2) || (part >= 2 && lit > 0));
                if (!visible)
                    continue;
                int next = (i + 1) % count;
                Vector2 a = _seats[i].Position;
                Vector2 b = _seats[next].Position;
                Vector2 middle = count == 2 ? TwoSeatBend(a, b, i == 0 ? 1f : -1f) : (a + b) / 2f;
                Vector2 start = a + (middle - a).normalized * (PortraitSize / 2f + 9f);
                Vector2 end = b + (middle - b).normalized * (PortraitSize / 2f + 9f);
                int step = backwards ? (_startIndex - next + count) % count : (i - _startIndex + count) % count;
                int seatStep = backwards ? (_startIndex - i + count) % count : (i - _startIndex + count) % count;
                if (lit > 0)
                    _seats[i].Border.color = seatStep < lit ? Kit.GoldBright : BoardView.PlayerIndicatorColor(_order[i]);
                Color tint = step < lit ? Kit.GoldBright : Kit.GoldLine;
                SetLine(_edges[i, 0], start, count == 2 ? middle : end, tint, 3f);
                if (count == 2)
                    SetLine(_edges[i, 1], middle, end, tint, 3f);
                if (lit > 0)
                {
                    Vector2 tail = backwards ? end : start;
                    SetArrowhead(_edges[i, 2], _edges[i, 3], middle, (middle - tail).normalized, tint);
                }
            }
        }

        private static Image MakeLine(Transform parent, string name)
        {
            Image line = Kit.CreateRect(name, parent).gameObject.AddComponent<Image>();
            line.raycastTarget = false;
            return line;
        }

        private static void SetLine(Image image, Vector2 from, Vector2 to, Color color, float width)
        {
            Vector2 difference = to - from;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(from.x, -from.y);
            rect.sizeDelta = new Vector2(difference.magnitude, width);
            rect.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(difference.y, difference.x) * Mathf.Rad2Deg);
            image.color = color;
        }

        private static void SetArrowhead(Image left, Image right, Vector2 tip, Vector2 direction, Color color)
        {
            Vector2 basePoint = tip - direction * 13f;
            Vector2 side = new Vector2(-direction.y, direction.x) * 7f;
            SetLine(left, basePoint + side, tip, color, 3f);
            SetLine(right, basePoint - side, tip, color, 3f);
        }

        private void OnDestroy()
        {
            if (_controller != null)
                _controller.StateChanged -= Refresh;
        }
    }
}
