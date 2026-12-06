using System.Collections.Generic;
using SoulBind.Managers;
using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// Effects on the table, all drawn with one soft glow sprite: dust kicked up by moving pieces,
    /// the strike's crimson slash and impact flash, the slow aura under the Apostle whose turn it is,
    /// a dark pulse at the screen's edges, and a subtle camera shake.
    /// MatchController creates it at runtime. Everything is pooled, so nothing is allocated per frame.
    /// </summary>
    public sealed class TableEffects : MonoBehaviour
    {
        private const int DustOrder = 8;    // over the board, under the pieces' shadows (10)
        private const int AuraOrder = 9;
        private const int StrikeOrder = 40; // over the pieces (14), under the name plates' HP bars (50)

        private sealed class Effect
        {
            public SpriteRenderer Renderer;
            public Vector3 Position;
            public Vector3 Drift;
            public Color Color;
            public float Age;
            public float Duration;
            public float StartSize;
            public float EndSize;
            public bool IsSlash;
            public bool Active;
        }

        private readonly List<Effect> _effects = new List<Effect>(32);
        private SpriteRenderer _aura;
        private readonly SpriteRenderer[] _defense = new SpriteRenderer[6];
        private readonly SpriteRenderer[] _defenseRing = new SpriteRenderer[6];
        private const int RingOrder = 11; // over a flat disc's edge (10), under standing pieces (14)
        private const int PickOrder = 12; // also under standing pieces, or the ring paints across the robe
        private readonly SpriteRenderer[] _pick = new SpriteRenderer[6];
        private Color _pickColor;
        private readonly Color[] _defenseColor = new Color[6];
        private readonly float[] _defenseSize = new float[6];
        private Color _auraColor;
        private float _auraTime;
        private float _auraSize = 1f;

        // Trauma shake: hits add trauma (0 to 1), it drains at a fixed real-time rate, and the camera moves
        // by trauma squared, so light hits barely nudge it and heavy ones punch.
        private const float TraumaDecay = 1.2f;      // per real second
        private const float MaxShakeOffset = 0.45f;  // world units at trauma 1 (was 0.24: hits were not noticeable)
        private const float MaxShakeRoll = 2.5f;     // degrees at trauma 1 (was 1.2)
        private const float NoiseSpeed = 28f;
        private float _trauma;
        private float _noiseTime;
        private Vector3 _shakeOffset;
        private Quaternion _shakeRoll = Quaternion.identity;
        private Vector3 _shakenPosition;
        private Quaternion _shakenRotation;
        private bool _shaken;

        private Image _vignette;
        private float _pulseTime = -1f;
        private float _pulseDuration;
        private float _pulseStrength;

        // Red edge flash for the heaviest hits. Real time, so a hit-stop freeze cannot stretch it.
        private const float FlashSeconds = 0.15f;
        private const float FlashPeak = 0.5f;        // edges only (a vignette), never a full-screen blast
        private Image _flash;
        private float _flashTime = -1f;
        private float _flashStrength;
        private HitFx _hitFx;

        // Creates the table effects under a parent.
        public static TableEffects Create(Transform parent)
        {
            var go = new GameObject("TableEffects");
            go.transform.SetParent(parent, false);
            TableEffects effects = go.AddComponent<TableEffects>();
            effects.Build();
            return effects;
        }

        // Creates the aura, the dark pulse and the pooled hit effects.
        private void Build()
        {
            _aura = CreateRenderer("Aura", AuraOrder);
            _aura.gameObject.SetActive(false);

            // The dark pulse: a full-screen vignette under every HUD canvas.
            var canvasObject = new GameObject("DarkPulse", typeof(Canvas));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -5;
            var imageObject = new GameObject("Vignette", typeof(RectTransform));
            imageObject.transform.SetParent(canvasObject.transform, false);
            var rect = (RectTransform)imageObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _vignette = imageObject.AddComponent<Image>();
            _vignette.sprite = MotionStyle.Vignette;
            _vignette.raycastTarget = false;
            _vignette.color = new Color(0f, 0f, 0f, 0f);
            _vignette.enabled = false;

            var flashObject = new GameObject("HitFlash", typeof(RectTransform));
            flashObject.transform.SetParent(canvasObject.transform, false);
            var flashRect = (RectTransform)flashObject.transform;
            flashRect.anchorMin = Vector2.zero;
            flashRect.anchorMax = Vector2.one;
            flashRect.offsetMin = Vector2.zero;
            flashRect.offsetMax = Vector2.zero;
            _flash = flashObject.AddComponent<Image>();
            _flash.sprite = MotionStyle.Vignette;
            _flash.raycastTarget = false;
            _flash.color = new Color(UiKit.HitFlash.r, UiKit.HitFlash.g, UiKit.HitFlash.b, 0f);
            _flash.enabled = false;

            _hitFx = HitFx.Create(transform);
        }

        // ---------- What other scripts call ----------

        /// <summary>
        /// The bright slash arc and spark burst at a contact point. direction is the attacker-to-target world
        /// direction; tier is 0 small, 1 medium, 2 large (small has sparks only).
        /// </summary>
        public void HitBurst(Vector3 contact, Vector3 direction, int tier)
        {
            if (_hitFx != null)
                _hitFx.Burst(contact, direction, tier);
        }

        /// <summary>A small fan of dust that drifts back from a piece as it leaves a tile.</summary>
        public void MoveDust(Vector3 position, Vector3 direction, float size)
        {
            if (!GraphicsQuality.AnimateUi || MotionStyle.ReduceMotion)
                return;

            Vector3 back = -direction * size;
            Vector3 side = new Vector3(-back.y, back.x, 0f);
            Vector3 origin = position + back * 0.25f;
            var color = new Color(0.66f, 0.46f, 0.31f, 0.52f);
            float duration = MotionStyle.Seconds(0.38f);
            Begin(Take(DustOrder), origin + side * 0.14f, Vector3.zero, color, duration,
                size * 0.32f, size * 0.85f, false, back * 0.46f + side * 0.18f);
            Begin(Take(DustOrder), origin - side * 0.17f, Vector3.zero, color, duration * 0.85f,
                size * 0.24f, size * 0.63f, false, back * 0.35f - side * 0.25f);
            if (GraphicsQuality.Current == GraphicsQuality.Tier.High)
                Begin(Take(DustOrder), origin, Vector3.zero, color, duration * 0.73f,
                    size * 0.18f, size * 0.46f, false, back * 0.65f);
        }

        /// <summary>The strike landing on a target: a crimson slash across it and a flash of light.</summary>
        public void Strike(Vector3 target, Vector3 direction, float size)
        {
            Vector3 across = new Vector3(-direction.y, direction.x, 0f);
            if (across.sqrMagnitude < 0.0001f)
                across = Vector3.right;
            across.Normalize();
            // The slash runs diagonally across the line of attack.
            Vector3 slashDirection = (across + direction.normalized * 0.6f).normalized;

            Effect slash = Take(StrikeOrder + 1);
            Begin(slash, target, slashDirection, new Color(0.85f, 0.08f, 0.12f, 1f), MotionStyle.Seconds(0.45f),
                0f, size * 2.2f, true);

            Effect flash = Take(StrikeOrder);
            Begin(flash, target, Vector3.zero, new Color(0.75f, 0.10f, 0.12f, 0.75f), MotionStyle.Seconds(0.55f),
                size * 0.4f, size * 1.8f, false);
        }

        /// <summary>A soft glow, e.g. in an element's colour where something lands.</summary>
        public void Glow(Vector3 position, Color color, float size)
        {
            Effect effect = Take(StrikeOrder);
            Begin(effect, position, Vector3.zero, color, MotionStyle.Seconds(0.6f), size * 0.5f, size * 1.6f, false);
        }

        /// <summary>The slow pulsing glow under the Apostle whose turn it is. Call every frame while it moves.</summary>
        public void SetAura(bool visible, Vector3 position, Color color, float size)
        {
            _aura.gameObject.SetActive(visible);
            if (!visible)
                return;
            _aura.transform.position = position + new Vector3(0f, 0f, -0.01f);
            _auraColor = color;
            _auraSize = size;
        }

        /// <summary>
        /// A steady blue glow under a piece while its Apostle has DEF (index = the piece's slot, 0 to 5).
        /// Call every frame with the piece's position, so it follows the piece as it moves.
        /// </summary>
        /// <summary>
        /// A fast-pulsing ring around a piece the player can pick right now (the Nocturne combo's or
        /// Wheel of Fortune's target). Call every frame with the piece's position.
        /// </summary>
        public void SetPickRing(int index, bool visible, Vector3 position, Color color, float size)
        {
            if (index < 0 || index >= _pick.Length)
                return;
            if (_pick[index] == null)
            {
                if (!visible)
                    return;
                _pick[index] = CreateRenderer("PickRing", PickOrder);
                _pick[index].sprite = MotionStyle.Ring;
            }
            SpriteRenderer ring = _pick[index];
            if (ring.gameObject.activeSelf != visible)
                ring.gameObject.SetActive(visible);
            if (!visible)
                return;
            ring.transform.position = position + new Vector3(0f, 0f, -0.02f);
            float pulse = (Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 0.9f) + 1f) / 2f;
            Color c = Color.Lerp(color, Color.white, 0.25f * pulse);
            c.a = Mathf.Lerp(0.6f, 1f, pulse);
            ring.color = c;
            ring.transform.localScale = Vector3.one * (size * Mathf.Lerp(0.95f, 1.15f, pulse));
        }

        // Shows or hides the shield glow under one Apostle.
        public void SetDefenseGlow(int index, bool visible, Vector3 position, Color color, float size)
        {
            if (index < 0 || index >= _defense.Length)
                return;
            if (_defense[index] == null)
            {
                if (!visible)
                    return;
                _defense[index] = CreateRenderer("DefenseGlow", AuraOrder);
                _defenseRing[index] = CreateRenderer("DefenseRing", RingOrder);
                _defenseRing[index].sprite = MotionStyle.Ring;
            }
            SpriteRenderer glow = _defense[index];
            SpriteRenderer ring = _defenseRing[index];
            if (glow.gameObject.activeSelf != visible)
            {
                glow.gameObject.SetActive(visible);
                ring.gameObject.SetActive(visible);
            }
            if (!visible)
                return;
            glow.transform.position = position + new Vector3(0f, 0f, -0.01f);
            ring.transform.position = position + new Vector3(0f, 0f, -0.015f);
            _defenseColor[index] = color;
            _defenseSize[index] = size;
        }

        /// <summary>The edges of the screen darken briefly.</summary>
        public void DarkPulse(float strength)
        {
            _pulseTime = 0f;
            _pulseDuration = MotionStyle.Seconds(0.7f);
            _pulseStrength = Mathf.Clamp01(strength);
            _vignette.enabled = true;
        }

        /// <summary>
        /// A quick red flash at the screen's edges (0.15 s) for the heaviest hits. Skipped when Screen shake is
        /// 0%, UI animation is off or Reduce flashing is on, so those players get no sudden flashes at all.
        /// </summary>
        public void HitFlash(float strength)
        {
            if (MotionStyle.AppliedShake <= 0f || !GraphicsQuality.AnimateUi || MotionStyle.ReduceFlashing)
                return;
            _flashTime = 0f;
            _flashStrength = Mathf.Clamp01(strength);
            _flash.enabled = true;
        }

        /// <summary>
        /// Adds screen-shake trauma (0 to 1). Hits add to what is left, they do not reset it. Does nothing
        /// when the player set Screen shake to 0%.
        /// </summary>
        public void AddTrauma(float amount)
        {
            if (MotionStyle.AppliedShake <= 0f)
                return;
            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        /// <summary>
        /// The older call, kept for callers such as the cinematics. strength was world units (0.05 slight,
        /// 0.12 strong, 0.3 huge); it now maps roughly linearly to trauma. duration is ignored: trauma
        /// decays on its own.
        /// </summary>
        public void Shake(float strength, float duration)
        {
            // Two straight segments through the three sizes in use: 0.05 -> 0.15, 0.12 -> 0.35, 0.3 -> 0.6.
            float trauma = strength <= 0.12f
                ? Mathf.Lerp(0.15f, 0.35f, Mathf.InverseLerp(0.05f, 0.12f, strength))
                : Mathf.Lerp(0.35f, 0.6f, Mathf.InverseLerp(0.12f, 0.3f, strength));
            AddTrauma(trauma);
        }

        // ---------- Running the effects ----------

        private void Update()
        {
            float delta = Time.deltaTime;
            for (int i = 0; i < _effects.Count; i++)
            {
                Effect effect = _effects[i];
                if (!effect.Active)
                    continue;
                effect.Age += delta;
                float t = effect.Age / effect.Duration;
                if (t >= 1f)
                {
                    effect.Active = false;
                    effect.Renderer.gameObject.SetActive(false);
                    continue;
                }
                Place(effect, t);
            }

            _auraTime += delta * Mathf.Max(0.1f, MotionStyle.Speed);
            if (_aura.gameObject.activeSelf)
            {
                float wave = (Mathf.Sin(_auraTime * Mathf.PI * 2f / 2.4f) + 1f) / 2f; // one breath every 2.4 s
                Color color = _auraColor;
                color.a = Mathf.Lerp(0.35f, 0.7f, wave);
                _aura.color = color;
                _aura.transform.localScale = Vector3.one * (_auraSize * Mathf.Lerp(0.95f, 1.1f, wave));
            }

            // The DEF glows shimmer faintly, slower than the turn aura.
            float shimmer = (Mathf.Sin(_auraTime * Mathf.PI * 2f / 3.7f) + 1f) / 2f;
            for (int i = 0; i < _defense.Length; i++)
            {
                SpriteRenderer glow = _defense[i];
                if (glow == null || !glow.gameObject.activeSelf)
                    continue;
                // A wide soft glow, plus a bright ring hugging the piece's base, so it reads at a glance.
                Color color = _defenseColor[i];
                color.a = 1f;
                glow.color = color;
                glow.transform.localScale = Vector3.one * (_defenseSize[i] * 1.35f * Mathf.Lerp(0.97f, 1.06f, shimmer));
                SpriteRenderer ring = _defenseRing[i];
                Color ringColor = Color.Lerp(color, Color.white, 0.35f);
                ringColor.a = Mathf.Lerp(0.85f, 1f, shimmer);
                ring.color = ringColor;
                ring.transform.localScale = Vector3.one * (_defenseSize[i] * 0.95f);
            }

            if (_flashTime >= 0f)
            {
                _flashTime += Time.unscaledDeltaTime;
                float f = _flashTime / FlashSeconds;
                if (f >= 1f)
                {
                    _flashTime = -1f;
                    _flash.enabled = false;
                }
                else
                {
                    // Jumps in over the first fifth, then falls away.
                    float a = f < 0.2f ? f / 0.2f : 1f - (f - 0.2f) / 0.8f;
                    Color c = UiKit.HitFlash;
                    c.a = a * a * FlashPeak * _flashStrength;
                    _flash.color = c;
                }
            }

            if (_pulseTime >= 0f)
            {
                _pulseTime += delta;
                float t = _pulseTime / _pulseDuration;
                if (t >= 1f)
                {
                    _pulseTime = -1f;
                    _vignette.enabled = false;
                }
                else
                {
                    // Darkens quickly, lifts slowly.
                    float alpha = t < 0.2f ? MotionStyle.Out(t / 0.2f) : 1f - MotionStyle.InOut((t - 0.2f) / 0.8f);
                    _vignette.color = new Color(0f, 0f, 0f, alpha * _pulseStrength);
                }
            }
        }

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null)
                return;
            Transform camTransform = cam.transform;

            // Take back last frame's offset and roll, unless something else moved the camera since (then
            // its new pose is the real one).
            if (_shaken)
            {
                if (camTransform.position == _shakenPosition)
                    camTransform.position -= _shakeOffset;
                if (camTransform.rotation == _shakenRotation)
                    camTransform.rotation = Quaternion.Inverse(_shakeRoll) * camTransform.rotation;
            }
            _shaken = false;
            _shakeOffset = Vector3.zero;
            _shakeRoll = Quaternion.identity;

            if (_trauma <= 0f)
                return;
            // Real time, so a hit-stop freeze neither stalls the decay nor leaves the camera off-centre.
            float delta = Time.unscaledDeltaTime;
            _trauma = Mathf.Max(0f, _trauma - TraumaDecay * delta);
            float applied = MotionStyle.AppliedShake;
            if (_trauma <= 0f || applied <= 0f)
            {
                if (applied <= 0f)
                    _trauma = 0f;
                return;
            }

            float shake = _trauma * _trauma * applied;
            _noiseTime += delta * NoiseSpeed;
            // Smooth noise rather than random jumps: a heavy shudder, not a rattle. Only the camera moves,
            // never the pieces.
            float x = (Mathf.PerlinNoise(_noiseTime, 0.3f) - 0.5f) * 2f;
            float y = (Mathf.PerlinNoise(0.7f, _noiseTime) - 0.5f) * 2f;
            float roll = (Mathf.PerlinNoise(_noiseTime * 0.8f, 5.1f) - 0.5f) * 2f;
            _shakeOffset = camTransform.right * (x * MaxShakeOffset * shake)
                           + camTransform.up * (y * MaxShakeOffset * shake);
            _shakeRoll = Quaternion.AngleAxis(roll * MaxShakeRoll * shake, camTransform.forward);
            camTransform.position += _shakeOffset;
            camTransform.rotation = _shakeRoll * camTransform.rotation;
            _shakenPosition = camTransform.position;
            _shakenRotation = camTransform.rotation;
            _shaken = true;
        }

        // Moves, sizes and fades one effect at time t (0 to 1).
        private void Place(Effect effect, float t)
        {
            Transform effectTransform = effect.Renderer.transform;
            Color color = effect.Color;
            if (effect.IsSlash)
            {
                // Cuts across fast, then thins and fades.
                float cut = MotionStyle.Out(Mathf.Clamp01(t / 0.3f));
                float thin = 1f - MotionStyle.InOut(t);
                effectTransform.localScale = new Vector3(effect.EndSize * cut, effect.EndSize * 0.07f * thin + 0.01f, 1f);
                color.a *= 1f - MotionStyle.In(t);
            }
            else
            {
                float spread = MotionStyle.Out(t);
                float size = Mathf.Lerp(effect.StartSize, effect.EndSize, spread);
                if (effect.Drift != Vector3.zero)
                    effectTransform.position = effect.Position + effect.Drift * spread;
                effectTransform.localScale = new Vector3(size, size, 1f);
                color.a *= 1f - MotionStyle.InOut(t);
            }
            effect.Renderer.color = color;
        }

        // Starts an effect from the pool.
        private void Begin(Effect effect, Vector3 position, Vector3 direction, Color color, float duration,
            float startSize, float endSize, bool isSlash, Vector3 drift = default)
        {
            effect.Position = position + new Vector3(0f, 0f, effect.Renderer.sortingOrder >= StrikeOrder ? -0.6f : -0.02f);
            effect.Drift = drift;
            effect.Color = color;
            effect.Age = 0f;
            effect.Duration = Mathf.Max(0.05f, duration);
            effect.StartSize = startSize;
            effect.EndSize = endSize;
            effect.IsSlash = isSlash;
            effect.Active = true;

            Transform effectTransform = effect.Renderer.transform;
            effectTransform.position = effect.Position;
            float angle = direction.sqrMagnitude > 0f ? Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg : 0f;
            effectTransform.rotation = Quaternion.Euler(0f, 0f, angle);
            effect.Renderer.gameObject.SetActive(true);
            Place(effect, 0f);
        }

        // A free effect from the pool, growing it only when every one is busy.
        private Effect Take(int sortingOrder)
        {
            Effect effect = null;
            for (int i = 0; i < _effects.Count; i++)
            {
                if (!_effects[i].Active)
                {
                    effect = _effects[i];
                    break;
                }
            }
            if (effect == null)
            {
                effect = new Effect { Renderer = CreateRenderer("Effect", sortingOrder) };
                _effects.Add(effect);
            }
            effect.Renderer.sortingOrder = sortingOrder;
            return effect;
        }

        // Creates a sprite renderer for an effect.
        private SpriteRenderer CreateRenderer(string name, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            SpriteRenderer spriteRenderer = go.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = MotionStyle.Glow;
            spriteRenderer.sortingOrder = sortingOrder;
            go.SetActive(false);
            return spriteRenderer;
        }
    }
}
