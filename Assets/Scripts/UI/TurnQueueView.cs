using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.Entities;
using SoulBind.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    [DefaultExecutionOrder(210)] // Follow the avatar poses and the match camera after they move.
    internal sealed class TurnQueueView : MonoBehaviour
    {
        private const float BadgeSize = 60f;
        private const float BadgeGap = 2f;
        private const int BadgeSortingOrder = 52;

        private sealed class Marker
        {
            public RectTransform Rect;
            public TMP_Text Number;
            public Image Border;
            public ApostleView Piece;
            public int Position;
        }

        private readonly List<int> _order = new List<int>(GameConstants.MaxPlayers);
        private readonly List<int> _roundOrder = new List<int>(GameConstants.MaxPlayers);
        private readonly Marker[] _markers = new Marker[GameConstants.MaxPlayers];
        private MatchController _controller;
        private NamePlates _namePlates;
        private RectTransform _button;
        private TMP_Text _buttonLabel;
        private Image _buttonFrame;
        private Image _buttonIcon;
        private Image _buttonGlow;
        private Outline _buttonRing;
        private Image _buttonBar;
        private RectTransform _badges;
        private bool _showing;

        internal static void Create(RectTransform hudRoot, MatchController controller, NamePlates namePlates, bool phone)
        {
            RectTransform root = Kit.Stretch(Kit.CreateRect("TurnQueue", hudRoot));
            TurnQueueView view = root.gameObject.AddComponent<TurnQueueView>();
            view._controller = controller;
            view._namePlates = namePlates;
            view.Build(root, phone);
        }

        private void Build(RectTransform root, bool phone)
        {
            float height = phone ? 96f : 76f;
            float right = 20f + 3f * (height + 16f);
            _buttonLabel = Kit.Button(root, "TurnQueueButton", "Turn Queue", Kit.ButtonStyle.Secondary, Toggle, phone ? 29f : 26f);
            _button = (RectTransform)_buttonLabel.transform.parent;
            _button.anchorMin = _button.anchorMax = _button.pivot = Vector2.one;
            _button.anchoredPosition = new Vector2(-right, -20f);
            // With an icon it is a square tile like Chat, Re-center and Menu beside it; without one it keeps
            // the wider button so the words fit.
            Sprite icon = UiSkin.Current != null ? UiSkin.Current.GameTurnQueueIcon : null;
            if (icon != null)
                Kit.AddButtonIcon(_buttonLabel, icon, true, framed: true);
            _button.sizeDelta = icon != null ? new Vector2(height, height) : new Vector2(phone ? 200f : 176f, height);
            Kit.OnTop(_button.gameObject, 120);
            // 96 px art, 111 px target; neighbours (Chat, Re-center) split the gaps.
            Kit.EnsureHitArea(_button.GetComponent<Button>(), Kit.HudTouchMin, Kit.HudTouchMin);
            _buttonFrame = _button.GetComponent<Image>();
            Transform iconTransform = _button.Find("Icon");
            _buttonIcon = iconTransform != null ? iconTransform.GetComponent<Image>() : null;
            RectTransform glow = Kit.Stretch(Kit.CreateRect("Glow", _button));
            glow.SetAsFirstSibling();
            _buttonGlow = glow.gameObject.AddComponent<Image>();
            _buttonGlow.sprite = MotionStyle.Glow;
            _buttonGlow.raycastTarget = false;
            // The frame art is dark, so tinting it barely shows. A gold ring and a gold bar along the bottom
            // make "queue is on" readable at a glance, even though the icon hides the words.
            _buttonRing = _button.gameObject.AddComponent<Outline>();
            _buttonRing.effectColor = Kit.GoldBright;
            _buttonRing.effectDistance = new Vector2(3f, -3f);
            _buttonRing.enabled = false;
            RectTransform bar = Kit.CreateRect("OnBar", _button);
            bar.anchorMin = new Vector2(0.18f, 0f);
            bar.anchorMax = new Vector2(0.82f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.anchoredPosition = new Vector2(0f, 6f);
            bar.sizeDelta = new Vector2(0f, 6f);
            _buttonBar = bar.gameObject.AddComponent<Image>();
            _buttonBar.color = Kit.GoldBright;
            _buttonBar.raycastTarget = false;
            _buttonBar.enabled = false;
            ApplyButtonLook();

            _badges = Kit.Stretch(Kit.CreateRect("TurnNumbers", root));
            for (int i = 0; i < _markers.Length; i++)
            {
                RectTransform badge = Kit.Circle(_badges, "Apostle" + (i + 1), BadgeSize, Kit.Field, Kit.GoldLine, 2f);
                badge.anchorMin = badge.anchorMax = new Vector2(0.5f, 0.5f);
                badge.pivot = new Vector2(0.5f, 0f);
                badge.GetComponent<Image>().raycastTarget = false;
                TMP_Text number = Kit.Label(badge, "Number", "", 48f, Kit.InterBold, Kit.Text);
                Kit.Stretch(number.rectTransform);
                _markers[i] = new Marker
                {
                    Rect = badge, Number = number, Border = badge.Find("Border").GetComponent<Image>()
                };
            }
            // The MatchHud lifts this whole root to canvas order 100, which put the numbers over the hand (60), the
            // piles (55) and the dragged card. The numbers get their own canvas just above the name plates (50)
            // and below the piles and hand, so cards always cover them; the button keeps its own order 120.
            Canvas badgeCanvas = _badges.gameObject.AddComponent<Canvas>();
            badgeCanvas.overrideSorting = true;
            badgeCanvas.sortingOrder = BadgeSortingOrder;
            _badges.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            Match match = _controller.CurrentMatch;
            bool available = match != null && !match.IsOver && !match.IsAwaitingPhaseStart
                && match.CurrentApostle != null && !_controller.IsMenuOpen;
            if (_button.gameObject.activeSelf != available)
                _button.gameObject.SetActive(available);
            if (!available)
            {
                SetShowing(false);
                return;
            }
            UpdateButtonGlow();
            if (!_showing)
                return;

            Camera camera = Camera.main;
            if (camera == null)
            {
                SetShowing(false);
                return;
            }

            int remaining = match.Turns.GetDisplayTurns(match.Battlefield.Apostles, _order);
            match.Turns.GetRoundOrder(match.Battlefield.Apostles, _roundOrder);
            Rect area = _badges.rect;
            for (int i = 0; i < _markers.Length; i++)
                PlaceMarker(_markers[i], i + 1, remaining, camera, area);
        }

        private void PlaceMarker(Marker marker, int id, int remaining, Camera camera, Rect area)
        {
            int position = _order.IndexOf(id);
            ApostleView piece = position >= 0 ? _controller.GetPieceView(id) : null;
            if (marker.Piece != piece)
            {
                if (marker.Piece != null)
                    marker.Piece.SetTurnQueueGlow(Color.clear);
                marker.Piece = piece;
            }

            bool placed = piece != null && piece.gameObject.activeInHierarchy;
            Vector3 viewport = placed ? camera.WorldToViewportPoint(piece.TopPoint) : Vector3.zero;
            bool visible = viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f
                && viewport.y >= 0f && viewport.y <= 1f;
            if (marker.Rect.gameObject.activeSelf != visible)
                marker.Rect.gameObject.SetActive(visible);
            if (!placed)
                return;

            bool current = position == 0 && remaining > 0;
            bool completed = position >= remaining;
            Color accent = current ? Kit.GoldBright : Color.Lerp(BoardView.PlayerIndicatorColor(id), Color.white, 0.38f);
            Color glow = accent;
            glow.a = current ? 1f : completed ? 0.36f : 0.8f;
            piece.SetTurnQueueGlow(glow);
            if (!visible)
                return;

            // The number is the Apostle's fixed place in this round's turn order (1 = acts first), not how many
            // turns away it is, so it doesn't count down as turns pass. It changes when a new round sets a new order.
            int turnNumber = _roundOrder.IndexOf(id) + 1;
            if (marker.Position != turnNumber)
            {
                marker.Position = turnNumber;
                marker.Number.SetText("{0}", marker.Position);
            }
            marker.Number.color = current ? Kit.GoldBright : completed ? Kit.Muted : Kit.Text;
            marker.Border.color = completed ? Kit.Line : accent;
            marker.Rect.anchoredPosition = area.min + Vector2.Scale(area.size, new Vector2(viewport.x, viewport.y))
                + Vector2.up * BadgeGap;
        }

        private void Toggle() => SetShowing(!_showing);

        private void SetShowing(bool show)
        {
            if (_showing == show)
                return;
            _showing = show;
            _badges.gameObject.SetActive(show);
            _buttonLabel.text = show ? "Hide Queue" : "Turn Queue";
            ApplyButtonLook();
            if (_namePlates != null)
                _namePlates.TurnQueueClearance = show ? BadgeSize + BadgeGap + 4f : 0f;
            if (show)
                return;
            foreach (Marker marker in _markers)
                if (marker.Piece != null)
                    marker.Piece.SetTurnQueueGlow(Color.clear);
        }

        // With the icon the "Hide Queue" words are hidden, so the on state has to show in the button itself:
        // a gold-lit frame and bright icon while the queue is up, a dimmer icon while it is off.
        private void ApplyButtonLook()
        {
            if (_buttonFrame != null)
                _buttonFrame.color = _showing ? Color.Lerp(Color.white, Kit.GoldBright, 0.6f) : Color.white;
            if (_buttonRing != null)
                _buttonRing.enabled = _showing;
            if (_buttonBar != null)
                _buttonBar.enabled = _showing;
            if (_buttonIcon != null)
                _buttonIcon.color = _showing ? Kit.GoldBright : Color.Lerp(Color.white, Kit.Muted, 0.35f);
            if (_buttonLabel != null)
                _buttonLabel.color = _showing ? Kit.GoldBright : Kit.Text;
            UpdateButtonGlow();
        }

        private void UpdateButtonGlow()
        {
            bool animate = GraphicsQuality.AnimateUi && !MotionStyle.ReduceMotion && !MotionStyle.ReduceFlashing;
            float pulse = animate ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2f) : 0.5f;
            Color glow = Kit.GoldBright;
            glow.a = _showing ? Mathf.Lerp(0.27f, 0.55f, pulse) : Mathf.Lerp(0.09f, 0.32f, pulse);
            _buttonGlow.color = glow;
        }

        private void OnDisable() => SetShowing(false);
    }
}
