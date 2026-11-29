using System;
using SoulBind.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// The "delayed white bar" every fighting game has, plus a number that pops off the bar's end.
    /// It owns a white Image just under a bar's colour fill, and drives that fill itself, so the three
    /// HUD views (compact HUD art, panel, name plate) behave the same.
    ///   Loss: the colour fill snaps down, the white segment holds, then drains to it.
    ///   Gain: the white segment shows the new value at once, then the colour fill grows into it.
    /// Display only. It never changes what the match says; the views feed it the shown value each refresh.
    /// All timing is unscaled, so hit-stop does not make it crawl, and every effect ends exactly at rest.
    /// </summary>
    internal sealed class BarTrail : MonoBehaviour
    {
        // ---- Tuning (seconds / canvas pixels) ----
        internal const float LossHold = 0.35f;     // white waits before it drains
        internal const float LossDrain = 0.4f;
        internal const float GainHold = 0.12f;     // white leads, colour waits a beat, then catches up
        internal const float GainCatchUp = 0.4f;
        private const float PopPunch = 0.2f;       // the scale overshoot
        private const float PopLife = 0.7f;        // drift up and fade
        private const float PopFadeStart = 0.45f;  // fraction of PopLife that stays fully opaque
        private const float PopStartScale = 1.6f;
        private const float PopRise = 36f;         // canvas px it drifts upward
        private const float PopSpread = 14f;       // canvas px of random sideways drift, so stacked hits fan out
        private const float PopFontDesktop = 22f;  // canvas px (the rule is 20 desktop, 26 phone, at least)
        private const float PopFontPhone = 28f;
        private const int PopPoolSize = 6;
        private const float MinSegment = 0.002f;

        private static readonly Color TrailColor = new Color(1f, 1f, 1f, 0.92f);
        // Named here, not in UiKit (another change is editing it): the green of "ready", the gold of Souls.
        internal static readonly Color HealPopColor = UiKit.ReadyText;
        internal static readonly Color SoulPopColor = UiKit.GoldBright;
        private static readonly Color LossPopColor = UiKit.HitFlash;

        private sealed class Pop
        {
            public RectTransform Rect;
            public TMP_Text Label;
            public Color Color;
            public float Start;
            public Vector3 Base;
            public float Rise;
            public float Drift;
            public bool Live;
        }

        private RectTransform _fill, _trailRect, _popParent;
        private Image _fillImage, _trailImage;
        private bool _widthMode;      // fill is a fixed-anchor rect whose width is the value (compact Souls bar)
        private float _fullWidth;
        private Color _gainPopColor;
        private bool _popOnLoss;

        private bool _has;            // false until the first Set, which must not animate
        private float _target;        // where the colour fill ends up
        private float _colour;        // the colour fill as shown now
        private float _white;         // the top of the white segment (always >= _colour)
        private int _amount;
        private bool _animating, _healing;
        private float _holdUntil, _duration, _drainFrom, _riseFrom;
        private readonly Pop[] _pops = new Pop[PopPoolSize];

        /// <summary>Raised whenever the shown colour value or white top changes (the HP ring draws from it).</summary>
        internal event Action<float, float> Changed;

        /// <summary>The top of the white segment right now; equals the value when nothing is trailing.</summary>
        internal float WhiteEnd => _white;

        /// <summary>
        /// Adds a trail under <paramref name="fill"/> and takes over setting that fill. host is any object that stays
        /// active while the bar can be seen (it runs the animation). popParent is where "-N" labels are made (may be null).
        /// </summary>
        internal static BarTrail Attach(GameObject host, RectTransform fill, Image fillImage, RectTransform popParent,
            Color gainPopColor, bool popOnLoss)
        {
            if (host == null || fill == null || fill.parent == null)
                return null;
            var trail = host.AddComponent<BarTrail>();
            trail._fill = fill;
            trail._fillImage = fillImage;
            trail._popParent = popParent;
            trail._gainPopColor = gainPopColor;
            trail._popOnLoss = popOnLoss;
            // The compact Souls bar is a top-left rect whose width is the value; the others stretch (anchorMax) or are
            // Filled images. Decided once here: an empty stretch bar also has anchorMin.x == anchorMax.x later on.
            bool filled = fillImage != null && fillImage.type == Image.Type.Filled;
            trail._widthMode = !filled && Mathf.Approximately(fill.anchorMin.x, fill.anchorMax.x);
            trail._fullWidth = trail._widthMode ? fill.sizeDelta.x : 0f;

            // Just below the fill: the colour covers the white where they overlap, and only the lost / gained part shows.
            trail._trailRect = UiKit.CreateRect("Trail", fill.parent);
            trail._trailRect.SetSiblingIndex(fill.GetSiblingIndex());
            trail._trailImage = trail._trailRect.gameObject.AddComponent<Image>();
            trail._trailImage.color = TrailColor;
            trail._trailImage.raycastTarget = false;
            trail._trailRect.gameObject.SetActive(false);
            trail.enabled = false; // only ticks while something is moving
            return trail;
        }

        /// <summary>
        /// Shows the bar at <paramref name="normalized"/> (0..1). amount is the number behind it (HP, Souls) so the
        /// pop can say how much changed. The first call, a hidden bar, or Low graphics quality just snap.
        /// </summary>
        internal void Set(float normalized, int amount)
        {
            if (_fill == null)
                return;
            float v = Mathf.Clamp01(normalized);
            if (!_has || !GraphicsQuality.AnimateUi || !gameObject.activeInHierarchy)
            {
                Snap(v, amount);
                return;
            }
            if (Mathf.Approximately(v, _target))
            {
                _amount = amount;
                return;
            }

            float now = Time.unscaledTime;
            float previous = _target;
            int delta = amount - _amount;
            _target = v;
            _amount = amount;

            if (v < previous)
            {
                // Loss: colour drops now; the white keeps its current top (so a second hit only extends the hold).
                _healing = false;
                _colour = v;
                _white = Mathf.Max(_white, previous);
                _drainFrom = _white;
                _holdUntil = now + LossHold;
                _duration = LossDrain;
                if (_popOnLoss && delta < 0)
                    SpawnPop("-" + (-delta), LossPopColor, v);
            }
            else
            {
                // Gain: white shows the new value now, colour catches up.
                _healing = true;
                _white = v;
                _colour = Mathf.Min(_colour, v);
                _riseFrom = _colour;
                _holdUntil = now + GainHold;
                _duration = GainCatchUp;
                if (delta > 0)
                    SpawnPop("+" + delta, _gainPopColor, v);
            }
            _animating = true;
            ApplyVisuals();
            enabled = true;
        }

        /// <summary>Jumps to the value with no trail and no pop (first display, new match, reconnect).</summary>
        internal void Snap(float normalized, int amount)
        {
            if (_fill == null)
                return;
            float v = Mathf.Clamp01(normalized);
            _has = true;
            _target = _colour = _white = v;
            _amount = amount;
            _animating = false;
            HideAllPops();
            ApplyVisuals();
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            bool busy = false;
            if (_animating)
            {
                busy = true;
                if (now >= _holdUntil)
                {
                    float t = Mathf.Clamp01((now - _holdUntil) / Mathf.Max(0.01f, _duration));
                    float e = 1f - (1f - t) * (1f - t); // ease-out: fast at first, settles
                    if (_healing)
                        _colour = Mathf.Lerp(_riseFrom, _white, e);
                    else
                        _white = Mathf.Lerp(_drainFrom, _colour, e);
                    if (t >= 1f)
                    {
                        _colour = _white = _target; // land exactly on rest
                        _animating = false;
                    }
                    ApplyVisuals();
                }
            }
            for (int i = 0; i < _pops.Length; i++)
            {
                Pop pop = _pops[i];
                if (pop == null || !pop.Live)
                    continue;
                if (AnimatePop(pop, now))
                    busy = true;
            }
            if (!busy)
                enabled = false;
        }

        // Hidden or disabled mid-animation: rest values, no leftover pops.
        private void OnDisable()
        {
            if (_fill == null || _trailRect == null || !_has)
                return;
            _colour = _white = _target;
            _animating = false;
            HideAllPops();
            ApplyVisuals();
        }

        // ---------- Drawing the fill and the white segment ----------

        private void ApplyVisuals()
        {
            if (_fill == null || _trailRect == null)
                return;
            SetColourFill(_colour);

            float lo = _colour;
            float hi = _white;
            bool show = hi - lo > MinSegment;
            if (_trailRect.gameObject.activeSelf != show)
                _trailRect.gameObject.SetActive(show);
            if (show)
            {
                if (_widthMode)
                {
                    _trailRect.anchorMin = _fill.anchorMin;
                    _trailRect.anchorMax = _fill.anchorMax;
                    _trailRect.pivot = _fill.pivot;
                    _trailRect.sizeDelta = new Vector2(_fullWidth * (hi - lo), _fill.sizeDelta.y);
                    _trailRect.anchoredPosition = new Vector2(_fill.anchoredPosition.x + _fullWidth * lo,
                        _fill.anchoredPosition.y);
                }
                else
                {
                    // Same inset mapping as ApostleHealthDisplay.ShowShield, so the white lines up with the fill.
                    float left = _fill.offsetMin.x;
                    float right = _fill.offsetMax.x;
                    _trailRect.anchorMin = new Vector2(lo, _fill.anchorMin.y);
                    _trailRect.anchorMax = new Vector2(hi, _fill.anchorMax.y);
                    _trailRect.offsetMin = new Vector2(Mathf.Lerp(left, right, lo), _fill.offsetMin.y);
                    _trailRect.offsetMax = new Vector2(Mathf.Lerp(left, right, hi), _fill.offsetMax.y);
                }
            }
            Changed?.Invoke(_colour, _white);
        }

        // The three ways the views draw a fill: a skinned Filled image, a fixed-width rect, or a stretched anchor.
        private void SetColourFill(float v)
        {
            if (_fillImage != null && _fillImage.type == Image.Type.Filled)
            {
                _fill.anchorMax = Vector2.one;
                _fillImage.fillAmount = v;
            }
            else if (_widthMode)
                _fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, _fullWidth * v);
            else
                _fill.anchorMax = new Vector2(v, _fill.anchorMax.y);
        }

        // ---------- The number that pops off the bar ----------

        // World point at the end of the fill for value v, in the middle of the bar's height.
        private Vector3 EndPoint(float v)
        {
            var parent = (RectTransform)_fill.parent;
            Rect r = parent.rect;
            float x, y;
            if (_widthMode)
            {
                x = r.xMin + _fill.anchoredPosition.x + _fullWidth * v;
                y = r.yMax + _fill.anchoredPosition.y - _fill.sizeDelta.y * 0.5f;
            }
            else
            {
                x = Mathf.Lerp(r.xMin + _fill.offsetMin.x, r.xMax + _fill.offsetMax.x, v);
                y = r.center.y;
            }
            return parent.TransformPoint(new Vector3(x, y, 0f));
        }

        private void SpawnPop(string text, Color color, float v)
        {
            if (_popParent == null || !_popParent.gameObject.activeInHierarchy)
                return;
            Pop pop = null;
            int oldest = 0;
            for (int i = 0; i < _pops.Length; i++)
            {
                if (_pops[i] == null || !_pops[i].Live)
                {
                    if (_pops[i] == null)
                        _pops[i] = new Pop();
                    pop = _pops[i];
                    break;
                }
                if (_pops[i].Start < _pops[oldest].Start)
                    oldest = i;
            }
            if (pop == null)
                pop = _pops[oldest]; // all busy: reuse the oldest

            if (pop.Rect == null)
                MakePopLabel(pop);

            // Local units per canvas pixel: the HUD art and phone plates are scaled, and the text must stay readable.
            Canvas canvas = _popParent.GetComponentInParent<Canvas>();
            float canvasScale = canvas != null ? canvas.rootCanvas.transform.lossyScale.x : 1f;
            float ratio = canvasScale > 0.0001f ? _popParent.lossyScale.x / canvasScale : 1f;
            if (ratio < 0.01f)
                ratio = 1f;
            float px = 1f / ratio;
            float size = (Application.isMobilePlatform ? PopFontPhone : PopFontDesktop) * px;

            pop.Label.text = text;
            pop.Label.fontSize = size;
            pop.Label.color = color;
            pop.Color = color;
            pop.Rect.sizeDelta = new Vector2(size * 5f, size * 1.5f);
            Outline outline = pop.Label.GetComponent<Outline>();
            if (outline != null)
                outline.effectDistance = new Vector2(1f, -1f) * Mathf.Max(1f, size / 12f);
            pop.Rect.SetAsLastSibling();
            pop.Rect.position = EndPoint(v);
            pop.Base = pop.Rect.localPosition;
            pop.Rise = PopRise * px;
            pop.Drift = UnityEngine.Random.Range(-PopSpread, PopSpread) * px;
            pop.Start = Time.unscaledTime;
            pop.Live = true;
            pop.Rect.localScale = Vector3.one * PopStartScale;
            pop.Rect.gameObject.SetActive(true);
            enabled = true;
        }

        private void MakePopLabel(Pop pop)
        {
            RectTransform rect = UiKit.CreateRect("BarPop", _popParent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            // Not the serif button font, even when the plate is a Button: this is a stat number.
            UiKit.ApplyTypography(label, allowButtonFont: false);
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = UiKit.ButtonTextOutline; // the dark outline the HUD text uses
            rect.gameObject.SetActive(false);
            pop.Rect = rect;
            pop.Label = label;
        }

        // Returns true while the pop is still moving.
        private static bool AnimatePop(Pop pop, float now)
        {
            if (pop.Rect == null)
            {
                pop.Live = false;
                return false;
            }
            float age = now - pop.Start;
            if (age >= PopLife)
            {
                HidePop(pop);
                return false;
            }
            // Punch: 1.6x settles to 1x with an overshoot, then stays.
            float scale = age < PopPunch ? Mathf.LerpUnclamped(PopStartScale, 1f, EaseOutBack(age / PopPunch)) : 1f;
            float t = age / PopLife;
            float rise = 1f - (1f - t) * (1f - t);
            pop.Rect.localScale = Vector3.one * scale;
            pop.Rect.localPosition = pop.Base + new Vector3(pop.Drift * rise, pop.Rise * rise, 0f);
            float fade = t < PopFadeStart ? 1f : 1f - (t - PopFadeStart) / (1f - PopFadeStart);
            Color c = pop.Color;
            c.a = Mathf.Clamp01(fade);
            pop.Label.color = c;
            return true;
        }

        private static void HidePop(Pop pop)
        {
            pop.Live = false;
            if (pop.Rect != null)
            {
                pop.Rect.localScale = Vector3.one; // rest value, ready for the next pop
                pop.Rect.gameObject.SetActive(false);
            }
        }

        private void HideAllPops()
        {
            for (int i = 0; i < _pops.Length; i++)
                if (_pops[i] != null && _pops[i].Live)
                    HidePop(_pops[i]);
        }

        private static float EaseOutBack(float k)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            k = Mathf.Clamp01(k) - 1f;
            return 1f + c3 * k * k * k + c1 * k * k;
        }
    }
}
