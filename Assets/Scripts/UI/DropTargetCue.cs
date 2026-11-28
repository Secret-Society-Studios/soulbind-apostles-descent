using UnityEngine;
using UnityEngine.UI;
using SoulBind.Managers;

namespace SoulBind.UI
{
    /// <summary>
    /// The shared "drop the card here" look for the play queue and the discard pile, so both targets read
    /// the same way: a gold border plus a soft gold halo behind the target. It pulses while a playable card
    /// is being dragged, and settles bright and slightly larger when the card is over the target.
    /// Only the cue's own border and halo scale, never the target, so its content and hit area stay put.
    /// </summary>
    public sealed class DropTargetCue : MonoBehaviour
    {
        private const float GlowReach = 18f;       // the edge glow's band width, so the halo ends at the target's edge
        private const float PulseSeconds = 1.4f;
        private const float OverScale = 1.04f;
        private const float EaseSeconds = 0.12f;   // how fast "over" fades in and out
        private const float GlowLow = 0.25f;
        private const float GlowHigh = 0.55f;
        private const float GlowOver = 0.8f;

        private RectTransform _borderRoot;
        private RectTransform _glowRoot;
        private Image _border;
        private Image _glow;
        private bool _active;
        private bool _over;
        private float _over01;     // 0 = pulsing, 1 = steady and enlarged
        private float _startTime;  // so the pulse always begins at its dim point

        /// <summary>Adds the cue to a target. Its border sits on top of the target, its halo behind it.</summary>
        public static DropTargetCue Attach(RectTransform target, float radius, float borderWidth)
        {
            DropTargetCue cue = target.gameObject.AddComponent<DropTargetCue>();

            // The halo goes first so the target's own art draws over its middle.
            RectTransform glow = UiKit.CreateRect("Drop Cue Glow", target);
            glow.SetAsFirstSibling();
            glow.anchorMin = Vector2.zero;
            glow.anchorMax = Vector2.one;
            glow.offsetMin = new Vector2(-GlowReach, -GlowReach);
            glow.offsetMax = new Vector2(GlowReach, GlowReach);
            Image glowImage = glow.gameObject.AddComponent<Image>();
            // The 9-sliced edge glow (the same one the hand tray uses) lights only an 18 px band at the rim.
            // A radial glow was tried first: its bright centre hid behind the target and the edges barely showed.
            glowImage.sprite = GothicTheme.EdgeGlowSprite;
            glowImage.type = Image.Type.Sliced;
            glowImage.color = new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0f);
            glowImage.raycastTarget = false;
            glowImage.enabled = false;

            // The border lives under its own stretched root so scaling it leaves the target alone.
            RectTransform borderRoot = UiKit.Stretch(UiKit.CreateRect("Drop Cue", target));
            Image border = UiKit.AddBorder(borderRoot, UiKit.Gold, radius, borderWidth);
            border.enabled = false;

            cue._glowRoot = glow;
            cue._glow = glowImage;
            cue._borderRoot = borderRoot;
            cue._border = border;
            cue.enabled = false;
            return cue;
        }

        /// <summary>
        /// Moves the border to draw just after drawnAbove (a sibling of the target), keeping it on the target's
        /// exact rectangle. Used when the target's content is a sibling drawn after it, like the discard pile's
        /// card stack, which would otherwise cover the border.
        /// </summary>
        public void DrawBorderAbove(RectTransform drawnAbove)
        {
            if (drawnAbove == null || _borderRoot == null || drawnAbove.parent != transform.parent)
                return;
            var target = (RectTransform)transform;
            _borderRoot.SetParent(drawnAbove.parent, false);
            _borderRoot.anchorMin = target.anchorMin;
            _borderRoot.anchorMax = target.anchorMax;
            _borderRoot.pivot = target.pivot;
            _borderRoot.anchoredPosition = target.anchoredPosition;
            _borderRoot.sizeDelta = target.sizeDelta;
            _borderRoot.localRotation = target.localRotation;
            _borderRoot.SetSiblingIndex(drawnAbove.GetSiblingIndex() + 1);
        }

        /// <summary>active: a playable card is being dragged. over: the pointer is on this target.</summary>
        public void SetState(bool active, bool over)
        {
            over &= active;
            if (active && !_active)
                _startTime = Time.unscaledTime;
            _active = active;
            _over = over;
            if (active)
            {
                _border.enabled = true;
                _glow.enabled = true;
                enabled = true;
                Apply();
            }
            else if (_over01 <= 0f)
            {
                Hide();
            }
            else
            {
                enabled = true; // let the "over" scale ease back before hiding
            }
        }

        private void Update() => Apply();

        private void OnDisable()
        {
            // Never leave a stale cue behind if the target is switched off mid-drag.
            if (!_active && _border != null)
                Hide();
        }

        private void Apply()
        {
            float step = Time.unscaledDeltaTime / MotionStyle.Seconds(EaseSeconds);
            _over01 = Mathf.MoveTowards(_over01, _over ? 1f : 0f, step);
            if (!_active && _over01 <= 0f)
            {
                Hide();
                return;
            }

            // Midpoint when animation is off, so the cue is still visible but doesn't move.
            float pulse = 0.5f;
            if (GraphicsQuality.AnimateUi)
            {
                float phase = (Time.unscaledTime - _startTime) / MotionStyle.Seconds(PulseSeconds);
                pulse = 0.5f - 0.5f * Mathf.Cos(phase * Mathf.PI * 2f);
            }

            float eased = MotionStyle.InOut(_over01);
            Color pulsing = Color.Lerp(UiKit.Gold, UiKit.GoldBright, pulse);
            _border.color = Color.Lerp(pulsing, UiKit.GoldBright, eased);

            Color glow = UiKit.Gold;
            float pulseAlpha = Mathf.Lerp(GlowLow, GlowHigh, pulse);
            glow.a = Mathf.Lerp(pulseAlpha, GlowOver, eased);
            _glow.color = glow;

            float scale = Mathf.Lerp(1f, OverScale, eased);
            Vector3 size = new Vector3(scale, scale, 1f);
            _borderRoot.localScale = size;
            _glowRoot.localScale = size;
        }

        private void Hide()
        {
            _over01 = 0f;
            _border.enabled = false;
            _glow.enabled = false;
            _borderRoot.localScale = Vector3.one;
            _glowRoot.localScale = Vector3.one;
            enabled = false;
        }
    }
}
