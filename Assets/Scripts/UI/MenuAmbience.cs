using SoulBind.Managers;
using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// Gentle motion laid over the main menu picture: embers rising off the lava and a slow pulse of
    /// moonlight. It lives on a rect that copies the picture's size, position and scale every frame,
    /// so everything is placed in the picture's own 0..1 space (top-left origin, like image UVs
    /// flipped in y) and stays glued to the art whatever the screen aspect and however it drifts.
    /// It sits above the backdrop's dimming layer so the glow and sparks aren't darkened with it.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class MenuAmbience : MonoBehaviour
    {
        private const int EmberCount = 24;
        // The moon and the lava river, as fractions of the picture (x from left, y from top).
        private static readonly Vector2 MoonUv = new Vector2(0.505f, 0.219f);
        private const float MoonGlowShare = 0.11f; // glow width as a share of the picture's width (about 3x the moon)
        private static readonly Vector2[] LavaPath =
        {
            new Vector2(0.871f, 0.321f),
            new Vector2(0.78f, 0.40f),
            new Vector2(0.68f, 0.46f),
            new Vector2(0.58f, 0.52f),
            new Vector2(0.48f, 0.58f),
            new Vector2(0.42f, 0.641f),
            new Vector2(0.33f, 0.748f),
        };

        private static readonly Color EmberCool = new Color(1f, 0.55f, 0.15f);
        private static readonly Color EmberHot = new Color(1f, 0.85f, 0.4f);
        private static readonly Color MoonTint = new Color(0.75f, 0.85f, 1f);

        private RectTransform _source;
        private RectTransform _rect;
        private Image _moon;

        private readonly RectTransform[] _rects = new RectTransform[EmberCount];
        private readonly Image[] _images = new Image[EmberCount];
        private readonly float[] _age = new float[EmberCount];
        private readonly float[] _life = new float[EmberCount];
        private readonly float[] _rise = new float[EmberCount];
        private readonly float[] _wobbleAmp = new float[EmberCount];
        private readonly float[] _wobbleRate = new float[EmberCount];
        private readonly float[] _phase = new float[EmberCount];
        private readonly float[] _heat = new float[EmberCount];

        /// <summary>Builds the ambience above the dim layer, following <paramref name="source"/>.</summary>
        public static MenuAmbience Create(RectTransform parent, RectTransform source)
        {
            RectTransform rect = UiKit.CreateRect("Ambience", parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            var ambience = rect.gameObject.AddComponent<MenuAmbience>();
            ambience._source = source;
            ambience._rect = rect;
            ambience.Build();
            ambience.Follow();
            return ambience;
        }

        private void Build()
        {
            RectTransform moon = UiKit.CreateRect("MoonGlow", transform);
            moon.anchorMin = moon.anchorMax = new Vector2(MoonUv.x, 1f - MoonUv.y);
            moon.pivot = new Vector2(0.5f, 0.5f);
            moon.anchoredPosition = Vector2.zero;
            _moon = moon.gameObject.AddComponent<Image>();
            _moon.sprite = MotionStyle.Glow;
            _moon.raycastTarget = false;

            for (int i = 0; i < EmberCount; i++)
            {
                RectTransform rect = UiKit.CreateRect("Ember", transform);
                rect.pivot = new Vector2(0.5f, 0.5f);
                float size = Mathf.Round(Random.Range(2f, 4.49f));
                rect.sizeDelta = Vector2.one * size;
                Image image = rect.gameObject.AddComponent<Image>();
                image.raycastTarget = false; // a plain white square: Image with no sprite draws a solid quad
                _rects[i] = rect;
                _images[i] = image;
                Respawn(i);
                _age[i] = Random.value * _life[i]; // staggered, so they don't all appear at once
            }
        }

        private void Respawn(int i)
        {
            // A random spot along the river: pick a segment, then a point on it.
            float along = Random.value * (LavaPath.Length - 1);
            int a = Mathf.Min((int)along, LavaPath.Length - 2);
            Vector2 uv = Vector2.Lerp(LavaPath[a], LavaPath[a + 1], along - a);
            RectTransform rect = _rects[i];
            rect.anchorMin = rect.anchorMax = new Vector2(uv.x, 1f - uv.y);
            rect.anchoredPosition = Vector2.zero;

            _age[i] = 0f;
            _life[i] = Random.Range(2.5f, 5f);
            _rise[i] = Random.Range(20f, 45f);
            _wobbleAmp[i] = Random.Range(2f, 6f);
            _wobbleRate[i] = Random.Range(1.2f, 2.6f);
            _phase[i] = Random.value * Mathf.PI * 2f;
            _heat[i] = Random.value;
        }

        // The picture is moved and scaled by the backdrop (drift, overscan, aspect fit); mirror it exactly.
        private void Follow()
        {
            if (_source == null)
                return;
            _rect.anchorMin = _source.anchorMin;
            _rect.anchorMax = _source.anchorMax;
            _rect.sizeDelta = _source.sizeDelta;
            _rect.anchoredPosition = _source.anchoredPosition;
            _rect.localScale = _source.localScale;
        }

        // Called by the backdrop after it moves the picture, so both use the same frame's position.
        public void Tick()
        {
            // A script recompile during Play mode resets readonly arrays to empty ones while this object lives on;
            // skip rather than throw every frame (players never hit this).
            if (_images[0] == null)
                return;
            Follow();

            // Reduce motion turns off the embers and holds the moon glow still.
            bool animate = GraphicsQuality.AnimateUi && !MotionStyle.ReduceMotion;
            float time = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;
            float width = _rect.rect.width;

            if (_moon != null)
            {
                float size = width * MoonGlowShare;
                _moon.rectTransform.sizeDelta = new Vector2(size, size);
                // A 6 s sine between 0.15 and 0.3, or a still 0.2 when animation is off.
                float alpha = animate ? 0.225f + 0.075f * Mathf.Sin(time * Mathf.PI * 2f / 6f) : 0.2f;
                _moon.color = new Color(MoonTint.r, MoonTint.g, MoonTint.b, alpha);
            }

            for (int i = 0; i < EmberCount; i++)
            {
                Image image = _images[i];
                if (image.enabled != animate)
                    image.enabled = animate;
                if (!animate)
                    continue;

                _age[i] += dt;
                if (_age[i] >= _life[i])
                    Respawn(i);

                float t = _age[i] / _life[i];
                float x = Mathf.Sin(_age[i] * _wobbleRate[i] + _phase[i]) * _wobbleAmp[i];
                _rects[i].anchoredPosition = new Vector2(x, _age[i] * _rise[i]);

                // Quick fade in, long fade out, with a fast flicker on top.
                float envelope = Mathf.Clamp01(t * 8f) * (1f - t);
                float flicker = 0.75f + 0.25f * Mathf.Sin(time * 14f + _phase[i] * 3f);
                Color color = Color.Lerp(EmberCool, EmberHot, _heat[i] * flicker);
                color.a = 0.9f * envelope * flicker;
                image.color = color;
            }
        }
    }
}
