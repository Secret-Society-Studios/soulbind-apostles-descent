using SoulBind.Managers;
using SoulBind.UI;
using UnityEngine;

namespace SoulBind.Entities
{
    /// <summary>
    /// Plays the avatar's frames on one Apostle's piece. Walking is worked out from how the piece
    /// moves, so it needs no calls; attacks and hits are started by ApostleView.
    /// The sprite always faces the camera, and left, right, up and down always mean as seen on screen,
    /// wherever the camera has turned.
    /// </summary>
    public sealed class AvatarAnimator : MonoBehaviour
    {
        private enum Clip { Idle, WalkUp, WalkDown, WalkLeft, WalkRight, Attack, Damaged }

        private const float MinSpeed = 0.05f;   // world units per second that count as walking
        private const float StopDelay = 0.12f;  // seconds still before going back to idle
        private const float IdleFacingDeadZone = 0.04f;
        internal static readonly Color FrozenTint = new Color(0.62f, 0.5f, 0.95f); // over its colour in stopped time

        private SpriteRenderer _renderer;
        private AvatarSkin _skin;
        private Sprite[] _frames;
        private float _fps;
        private Clip _clip;
        private bool _loop;
        private float _time;      // seconds into the current clip
        private float _stillTime; // seconds since the piece last moved
        private Vector3 _lastPosition;
        private float _frameHeight; // of a frame, before scaling; the frames stand on their bottom edge
        private Vector3 _facing;    // the last movement, attack or hit, in world space
        private bool _corrupted;    // shows the Corrupted frames
        private bool _severe;
        private bool _awakened;     // Awakened (20 Souls): its own frames win over every Corruption look
        private bool _mirrorSevereDamage;
        private bool _mirrorSevereIdle; // severe idle-left frames shown mirrored for facing right
        private bool _mirrorAwakenedDamage; // awakened damaged-left frames shown mirrored for a hit from the right
        private bool _mirrorAwakenedIdle;   // awakened idle-left frames shown mirrored for facing right
        private bool? _verticalArtFacesRight;
        private bool _frozen;       // caught in The World's stopped time
        private Color _color;       // the renderer's colour outside stopped time
        private bool _looksRight = true; // which way a Corrupted idle faces: the side it last walked towards

        private const float SquashSeconds = 0.24f; // was 0.18
        private const float SquashShare = 0.45f;  // how far a full squash (amount 1) moves each axis (was 0.3)
        private const float FlashSeconds = 0.14f;      // the soft red tint (Reduce flashing, or no blink shader)
        private const float BlinkHoldSeconds = 0.05f;  // pure white for about two frames
        private const float BlinkFadeSeconds = 0.10f;  // then eases back
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");

        // ---------- Awakened glow ----------
        // The glow around the Awakened avatar is drawn here, not painted into the frames: a soft copy of the
        // current frame's shape, a little larger, behind the avatar, pulsing. Colour and size are on AvatarSkin.
        private SpriteRenderer _glow;
        private SpriteRenderer _glowPool; // a soft round pool of light behind it, so it reads as a light source
        private static Material _glowMaterial; // shared by every avatar; rebuilt after a Play (see ResetGlowMaterial)
        private static Material _poolMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetGlowMaterial()
        {
            _glowMaterial = null;
            _poolMaterial = null;
        }

        private void UpdateGlow()
        {
            bool show = _awakened && _skin != null && _renderer != null && _renderer.sprite != null
                && _renderer.enabled && _skin.AwakenedGlowColor.a > 0f;
            if (!show)
            {
                if (_glow != null && _glow.enabled)
                    _glow.enabled = false;
                if (_glowPool != null && _glowPool.enabled)
                    _glowPool.enabled = false;
                return;
            }
            if (_glow == null && !BuildGlow())
                return;

            Sprite sprite = _renderer.sprite;
            if (_glow.sprite != sprite)
                _glow.sprite = sprite;
            _glow.flipX = _renderer.flipX;
            _glow.sortingOrder = _renderer.sortingOrder - 1;
            // Grow from the middle of the frame, not from its feet (the pivot), so the ring is even all round.
            float size = _skin.AwakenedGlowSize;
            Vector3 middle = sprite.bounds.center;
            if (_renderer.flipX)
                middle.x = -middle.x;
            _glow.transform.localScale = new Vector3(size, size, 1f);
            _glow.transform.localPosition = new Vector3(-middle.x * (size - 1f), -middle.y * (size - 1f), 0.01f);
            // A slow breath on real time, still when UI animation is off.
            float breath = GraphicsQuality.AnimateUi
                ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * _skin.AwakenedGlowSpeed * Mathf.PI * 2f) : 1f;
            Color color = _skin.AwakenedGlowColor;
            color.a *= 1f - _skin.AwakenedGlowPulse * (1f - breath);
            if (_frozen)
                color *= FrozenTint; // greyed with everyone else in The World's stopped time
            _glow.color = color;
            _glow.enabled = true;

            // The pool: centred on the frame's middle, a fixed size (it doesn't follow the frame's outline).
            if (_glowPool != null)
            {
                Color pool = color;
                pool.a *= _skin.AwakenedGlowPool;
                _glowPool.enabled = pool.a > 0f;
                _glowPool.color = pool;
                float poolSize = _skin.AwakenedGlowPoolSize * _frameHeight / Mathf.Max(0.0001f, _glowPool.sprite.bounds.size.y);
                _glowPool.transform.localScale = new Vector3(poolSize, poolSize, 1f);
                _glowPool.transform.localPosition = new Vector3(middle.x, middle.y, 0.02f);
                _glowPool.sortingOrder = _renderer.sortingOrder - 2;
            }
        }

        private bool BuildGlow()
        {
            if (_glowMaterial == null)
            {
                Shader shader = Resources.Load<Shader>("Shaders/SpriteGlowSilhouette");
                if (shader == null || !shader.isSupported)
                    return false; // no glow rather than a wrong-looking one
                _glowMaterial = new Material(shader) { name = "AwakenedGlow" };
            }
            var go = new GameObject("AwakenedGlow");
            go.transform.SetParent(transform, false);
            _glow = go.AddComponent<SpriteRenderer>();
            _glow.sharedMaterial = _glowMaterial;
            _glow.enabled = false;

            // The pool uses the soft round glow sprite with additive blending, so it brightens what's behind.
            if (_poolMaterial == null)
            {
                Shader additive = Resources.Load<Shader>("Shaders/SpriteAdditive");
                if (additive != null && additive.isSupported)
                    _poolMaterial = new Material(additive) { name = "AwakenedGlowPool" };
            }
            if (_poolMaterial != null && MotionStyle.Glow != null)
            {
                var pool = new GameObject("AwakenedGlowPool");
                pool.transform.SetParent(transform, false);
                _glowPool = pool.AddComponent<SpriteRenderer>();
                _glowPool.sprite = MotionStyle.Glow;
                _glowPool.sharedMaterial = _poolMaterial;
                _glowPool.enabled = false;
            }
            return true;
        }
        private const float RecoilSeconds = 0.22f;
        private const float FlashStrength = 0.75f; // share of the way to the hit colour at the first instant
        private Vector3 _baseScale = Vector3.one; // skin height over frame height, set in Build
        private float _squashAmount;
        private float _squashStart = -1f;         // unscaled time the pop began; < 0 = none
        private float _flashStart = -1f;          // unscaled time the hit tint began; < 0 = none
        private float _flashAmount;
        private bool _hasBlinkShader;             // the avatar material has _FlashAmount (AvatarSeatTint)
        private bool _flashWhite;                 // this flash is the white blink, not the red tint
        private MaterialPropertyBlock _blinkBlock;
        private float _recoilStart = -1f;         // unscaled time the knockback began; < 0 = none
        private Vector3 _recoilWorld;             // world offset at the peak of the knockback
        private Vector3 _recoilApplied;           // local offset currently added to the avatar's position

        /// <summary>Builds the avatar under parent, standing on its origin. Returns null without frames.</summary>
        public static AvatarAnimator Create(Transform parent, AvatarSkin skin, Color color, int sortingOrder)
        {
            if (skin == null || !skin.HasFrames)
                return null;

            var go = new GameObject("Avatar");
            go.transform.SetParent(parent, false);
            var animator = go.AddComponent<AvatarAnimator>();
            animator.Build(skin, color, sortingOrder);
            return animator;
        }

        public Renderer Renderer => _renderer;

        // ---------- Read-only state, for the HUD portrait to mirror ----------

        public Sprite CurrentSprite => _renderer != null ? _renderer.sprite : null;
        public bool FlipX => _renderer != null && _renderer.flipX;
        /// <summary>The renderer's colour, with the seat tint and the frozen tint already applied.</summary>
        public Color CurrentColor => _renderer != null ? _renderer.color : Color.white;
        public bool IsCorrupted => _corrupted;
        public bool IsSevere => _severe;
        public bool IsAwakened => _awakened;
        public bool IsFrozen => _frozen;
        // Counters instead of events: a mirror compares them with the last value it saw.
        public int HitCount { get; private set; }
        public int AttackCount { get; private set; }
        public bool LastHitFromRight { get; private set; }
        public bool LastAttackRight { get; private set; }

        /// <summary>The top of the frame in world space. The avatar leans back to face the camera.</summary>
        public Vector3 TopPoint => transform.TransformPoint(0f, _frameHeight, 0f);

        // Adds the renderer and starts the idle clip.
        private void Build(AvatarSkin skin, Color color, int sortingOrder)
        {
            _skin = skin;
            _renderer = gameObject.AddComponent<SpriteRenderer>();
            _renderer.sortingOrder = sortingOrder;
            // The strong seat tint always goes in the vertex colour. With the selective-tint material the
            // shader eases it off on painted pixels (the purple Corruption art). Without it (shader missing
            // or unsupported) the strong tint muddies the severe purples, but at least shows the seat colour.
            _color = skin.Tinted(color);
            _renderer.color = _color;
            // Also refreshes the global _PaintedTint, so a slider change shows after restarting a match.
            Material tintMaterial = AvatarTintMaterials.Sprite(skin);
            if (tintMaterial != null)
            {
                _renderer.sharedMaterial = tintMaterial;
                _hasBlinkShader = tintMaterial.HasProperty(FlashAmountId);
            }

            // The frames import with Point filter (hard pixels), set in their .meta files.
            Sprite first = skin.Idle[0];
            // Scale so the frame is Height world units tall.
            _frameHeight = Mathf.Max(0.0001f, first.bounds.size.y);
            _baseScale = Vector3.one * (skin.Height / _frameHeight);
            transform.localScale = _baseScale;

            _lastPosition = transform.parent.position;
            Play(Clip.Idle, skin.Idle, skin.IdleFps, true);
            FaceCamera();
        }

        // ---------- Called by ApostleView ----------

        internal void SetSeatColor(Color color)
        {
            _color = _skin.Tinted(color);
            UpdateTint();
        }

        /// <summary>Swings towards a world direction, to that side of the screen.</summary>
        public float PlayAttack(Vector3 direction)
        {
            // The first Corrupted form still uses its walk; the severe form has its own attacks.
            AttackCount++;
            _facing = direction;
            _looksRight = IsToTheRight(direction);
            LastAttackRight = _looksRight;
            Sprite[] frames = _looksRight
                ? Form(_skin.AwakenedAttackRight, Look(_skin.AttackRight, _skin.CorruptedWalkRight, _skin.SevereAttackRight))
                : Form(_skin.AwakenedAttackLeft, Look(_skin.AttackLeft, _skin.CorruptedWalkLeft, _skin.SevereAttackLeft));
            Play(Clip.Attack, frames, _skin.AttackFps, false);
            return frames != null && _fps > 0f ? frames.Length / _fps : 0f;
        }

        /// <summary>Flinches facing the attacker, given the world direction towards them.</summary>
        public void PlayDamaged(Vector3 towardAttacker)
        {
            _facing = towardAttacker;
            HitCount++;
            bool right = IsToTheRight(towardAttacker);
            LastHitFromRight = right;
            _looksRight = right;
            // Awakened art wins per clip. A hit from the right with no awakened-right frames reuses
            // awakened-left mirrored, the same trick the severe form uses.
            bool awakenedMirrored = _awakened && right && !Has(_skin.AwakenedDamagedRight)
                && Has(_skin.AwakenedDamagedLeft);
            Sprite[] awakened = right
                ? (awakenedMirrored ? _skin.AwakenedDamagedLeft : _skin.AwakenedDamagedRight)
                : _skin.AwakenedDamagedLeft;
            bool useAwakened = _awakened && Has(awakened);
            _mirrorAwakenedDamage = useAwakened && awakenedMirrored;
            // Severe mirroring only applies when the severe frames are what is actually shown, or the
            // awakened frames would be flipped by mistake.
            _mirrorSevereDamage = !useAwakened && _severe && right && !Has(_skin.SevereDamagedRight)
                && Has(_skin.SevereDamagedLeft);
            Sprite[] severeRight = _mirrorSevereDamage ? _skin.SevereDamagedLeft : _skin.SevereDamagedRight;
            Sprite[] frames = right
                ? Form(awakened, Look(_skin.DamagedRight, _skin.CorruptedDamagedRight, severeRight))
                : Form(awakened, Look(_skin.DamagedLeft, _skin.CorruptedDamagedLeft, _skin.SevereDamagedLeft));
            Play(Clip.Damaged, frames, _skin.DamagedFps, false);
        }

        /// <summary>
        /// A quick squash pop on a hit: wider and shorter, then easing back with a small overshoot. Visual
        /// only. It uses real time, so a hit-stop freeze does not stretch it.
        /// </summary>
        public void Squash(float amount)
        {
            _squashAmount = Mathf.Clamp01(amount);
            _squashStart = Time.unscaledTime;
            // The body blinks with the squash: pure white through the shader's _FlashAmount (a multiplicative
            // tint cannot get whiter than the sprite). Reduce flashing, or a missing shader, falls back to the
            // old soft red tint. With UI animation off there is no flash at all.
            if (GraphicsQuality.AnimateUi)
            {
                _flashStart = Time.unscaledTime;
                _flashAmount = _squashAmount;
                _flashWhite = _hasBlinkShader && !MotionStyle.ReduceFlashing;
                if (!_flashWhite)
                    SetBlink(0f); // a red tint must not start on top of a leftover blink
            }
        }

        /// <summary>
        /// Knocks the avatar back along a world direction (away from the attacker) by up to distance world
        /// units, then eases it home. Visual only, real time. Skipped when Screen shake is 0%, as motion.
        /// </summary>
        public void Recoil(Vector3 awayWorld, float distance)
        {
            if (MotionStyle.AppliedShake <= 0f || distance <= 0f)
                return;
            _recoilWorld = awayWorld.normalized * distance;
            _recoilStart = Time.unscaledTime;
        }

        /// <summary>Holds the current frame, for The World's stopped time.</summary>
        public void SetFrozen(bool frozen)
        {
            _frozen = frozen;
            UpdateTint();
        }

        private void UpdateTint()
        {
            // Every form uses the same colour; the shader lightens it on painted pixels by itself.
            _renderer.color = _frozen ? ShownColor * FrozenTint : ShownColor;
        }

        // The Awakened art is shown in its own colours (white, as drawn), not the seat tint: the new look
        // and its glow already say who it is. Without Awakened art the normal look keeps the seat tint.
        private Color ShownColor => _awakened && _skin != null && Has(_skin.AwakenedIdleLeft) ? Color.white : _color;

        /// <summary>Shows the normal, Corrupted or severe look from the rules' current Corruption.</summary>
        public void SetCorruption(int corruption)
        {
            bool corrupted = corruption >= SoulBind.Core.GameConstants.CorruptionThreshold;
            bool severe = corruption >= SoulBind.Core.GameConstants.SevereCorruptionThreshold;
            if (_corrupted == corrupted && _severe == severe)
                return;
            _corrupted = corrupted;
            _severe = severe;
            UpdateTint();

            // An attack or a hit finishes first; idle then picks up the new look.
            if (_clip == Clip.Attack || _clip == Clip.Damaged)
                return;
            if (_clip == Clip.Idle)
                PlayIdle();
            else
                PlayWalkClip(_clip);
        }

        /// <summary>Switches to the Awakened frames, and back when Awakening ends.</summary>
        public void SetAwakened(bool awakened)
        {
            if (_awakened == awakened)
                return;
            _awakened = awakened;
            UpdateTint();

            // Same as SetCorruption: an attack or a hit finishes first; idle then picks up the new look.
            if (_clip == Clip.Attack || _clip == Clip.Damaged)
                return;
            if (_clip == Clip.Idle)
                PlayIdle();
            else
                PlayWalkClip(_clip);
        }

        // ---------- Every frame ----------

        private void Update()
        {
            if (_frames == null)
                return;

            Vector3 position = transform.parent.position;
            Vector3 moved = position - _lastPosition;
            _lastPosition = position;
            float delta = Time.deltaTime;
            if (_frozen || delta <= 0f)
                return;
            _time += delta;
            bool busy = _clip == Clip.Attack || _clip == Clip.Damaged;

            if (busy)
            {
                // An attack or a hit plays once, then the avatar goes back to idle.
                if (_time * _fps >= _frames.Length)
                    PlayIdle();
            }
            else if (moved.magnitude / delta >= MinSpeed)
            {
                _stillTime = 0f;
                _facing = moved;
                _looksRight = IsToTheRight(moved);
                PlayWalk(moved);
            }
            else if (_clip != Clip.Idle)
            {
                _stillTime += delta;
                if (_stillTime >= StopDelay)
                    PlayIdle();
            }
            else if ((_corrupted || _awakened) && _facing != Vector3.zero)
            {
                Camera cam = Camera.main;
                float facing = Vector3.Dot(_facing.normalized, cam != null ? cam.transform.right : Vector3.right);
                if (Mathf.Abs(facing) > IdleFacingDeadZone && _looksRight != (facing > 0f))
                {
                    // Turning the camera can switch idle art without restarting its breathing cycle.
                    float phase = Mathf.Repeat(_time * _fps / _frames.Length, 1f);
                    _looksRight = facing > 0f;
                    PlayIdle();
                    _time = phase * _frames.Length / _fps;
                }
            }

            ShowFrame();
        }

        private void LateUpdate()
        {
            FaceCamera();
            ApplySquash();
            ApplyRecoil();
            ApplyFlash();
            UpdateGlow();
        }

        // Multiplies the base scale by the squash pop. The frames stand on their bottom edge, so the
        // piece squashes into the ground instead of floating.
        private void ApplySquash()
        {
            if (_squashStart < 0f)
                return;
            float k = (Time.unscaledTime - _squashStart) / SquashSeconds;
            if (k >= 1f)
            {
                _squashStart = -1f;
                transform.localScale = _baseScale; // snap to rest so nothing drifts
                return;
            }
            float ease = EaseOutBack(Mathf.Max(0f, k));
            float wide = Mathf.LerpUnclamped(1f + SquashShare * _squashAmount, 1f, ease);
            float flat = Mathf.LerpUnclamped(1f - SquashShare * _squashAmount, 1f, ease);
            transform.localScale = new Vector3(_baseScale.x * wide, _baseScale.y * flat, _baseScale.z);
        }

        // Pushes the piece away from the attacker fast, then eases it home. Added to whatever local position the
        // avatar has (ApostleView lifts it), so it never fights that.
        private void ApplyRecoil()
        {
            if (_recoilStart < 0f)
                return;
            float k = (Time.unscaledTime - _recoilStart) / RecoilSeconds;
            Vector3 target = Vector3.zero;
            if (k < 1f)
            {
                // Out over the first fifth (ease-out), back over the rest (ease-in-out).
                float push = k < 0.2f ? MotionStyle.Out(k / 0.2f) : 1f - MotionStyle.InOut((k - 0.2f) / 0.8f);
                target = transform.parent.InverseTransformVector(_recoilWorld) * push;
            }
            else
                _recoilStart = -1f;
            transform.localPosition += target - _recoilApplied;
            _recoilApplied = target;
        }

        // Writes the shader's white amount for this renderer only. A property block keeps the shared material
        // untouched (no material instance to leak) and is cleared at rest so the renderer is as before.
        private void SetBlink(float amount)
        {
            if (!_hasBlinkShader)
                return;
            if (amount <= 0f)
            {
                _renderer.SetPropertyBlock(null);
                return;
            }
            if (_blinkBlock == null)
                _blinkBlock = new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_blinkBlock);
            _blinkBlock.SetFloat(FlashAmountId, amount);
            _renderer.SetPropertyBlock(_blinkBlock);
        }

        // Blinks white (or tints toward the hit colour) and eases back; restores rest at the end. Real time,
        // so the hit-stop freeze shows the full white pose and does not stretch the blink.
        private void ApplyFlash()
        {
            if (_flashStart < 0f)
                return;
            if (_flashWhite)
            {
                float elapsed = Time.unscaledTime - _flashStart;
                if (elapsed >= BlinkHoldSeconds + BlinkFadeSeconds)
                {
                    _flashStart = -1f;
                    SetBlink(0f);
                    return;
                }
                float peak = _flashAmount < 0.8f ? 0.65f : 1f; // a small hit blinks less than a medium or large one
                float fade = Mathf.Clamp01((elapsed - BlinkHoldSeconds) / BlinkFadeSeconds);
                SetBlink(peak * (1f - fade) * (1f - fade));
                return;
            }
            float k = (Time.unscaledTime - _flashStart) / FlashSeconds;
            if (k >= 1f)
            {
                _flashStart = -1f;
                UpdateTint();
                return;
            }
            Color baseColor = _frozen ? ShownColor * FrozenTint : ShownColor;
            float mix = (1f - k) * (1f - k) * FlashStrength * Mathf.Lerp(0.5f, 1f, _flashAmount);
            _renderer.color = Color.Lerp(baseColor, UiKit.HitFlash, mix);
        }

        // 0 to 1, overshooting about 10% past 1 on the way.
        private static float EaseOutBack(float k)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float m = k - 1f;
            return 1f + c3 * m * m * m + c1 * m * m;
        }

        // Walks the way it is moving on screen.
        private void PlayWalk(Vector3 moved)
        {
            Clip clip = WalkClipFor(moved);
            if (clip != _clip)
                PlayWalkClip(clip);
        }

        // Which walk clip a world direction looks like on screen right now.
        private static Clip WalkClipFor(Vector3 direction)
        {
            Camera cam = Camera.main;
            float across = Vector3.Dot(direction, cam != null ? cam.transform.right : Vector3.right);
            float up = Vector3.Dot(direction, cam != null ? cam.transform.up : Vector3.up);
            if (Mathf.Abs(across) >= Mathf.Abs(up))
                return across >= 0f ? Clip.WalkRight : Clip.WalkLeft;
            return up >= 0f ? Clip.WalkUp : Clip.WalkDown;
        }

        // True when a world direction points to the right of the screen.
        private static bool IsToTheRight(Vector3 direction)
        {
            Camera cam = Camera.main;
            return Vector3.Dot(direction, cam != null ? cam.transform.right : Vector3.right) >= 0f;
        }

        // Starts one of the four walk clips.
        private void PlayWalkClip(Clip clip)
        {
            Sprite[] frames = clip switch
            {
                Clip.WalkUp => Form(_skin.AwakenedWalkUp, Look(_skin.WalkUp, _skin.CorruptedWalkUp, _skin.SevereWalkUp)),
                Clip.WalkDown => Form(_skin.AwakenedWalkDown, Look(_skin.WalkDown, _skin.CorruptedWalkDown, _skin.SevereWalkDown)),
                Clip.WalkLeft => Form(_skin.AwakenedWalkLeft, Look(_skin.WalkLeft, _skin.CorruptedWalkLeft, _skin.SevereWalkLeft)),
                _ => Form(_skin.AwakenedWalkRight, Look(_skin.WalkRight, _skin.CorruptedWalkRight, _skin.SevereWalkRight))
            };
            Play(clip, frames, _skin.WalkFps, true);
            // The severe vertical clips are drawn facing right; the earlier form faces left.
            // Awakened vertical clips are shown as drawn (no flip), so the artist controls their facing.
            if (clip == Clip.WalkUp || clip == Clip.WalkDown)
            {
                Sprite[] severe = clip == Clip.WalkUp ? _skin.SevereWalkUp : _skin.SevereWalkDown;
                Sprite[] corrupted = clip == Clip.WalkUp ? _skin.CorruptedWalkUp : _skin.CorruptedWalkDown;
                Sprite[] awakened = clip == Clip.WalkUp ? _skin.AwakenedWalkUp : _skin.AwakenedWalkDown;
                _verticalArtFacesRight = _awakened && ReferenceEquals(frames, awakened) ? null
                    : ReferenceEquals(frames, severe) ? true
                    : ReferenceEquals(frames, corrupted) ? false : null;
                ShowFrame();
            }
        }

        // Goes back to the looping idle clip.
        private void PlayIdle()
        {
            Sprite[] corrupted = _looksRight ? _skin.CorruptedIdleRight : _skin.CorruptedIdleLeft;
            // The severe idle-right art still has the normal form's grey hood, so facing right shows
            // idle-left mirrored instead (AvatarSkin.MirrorSevereIdleLeft). Set before Play, which draws
            // the first frame.
            // Awakened idle first: with no idle-right art it mirrors idle-left, like the severe form.
            bool awakenedMirrored = _awakened && _looksRight && !Has(_skin.AwakenedIdleRight)
                && Has(_skin.AwakenedIdleLeft);
            Sprite[] awakened = awakenedMirrored ? _skin.AwakenedIdleLeft
                : _looksRight ? _skin.AwakenedIdleRight : _skin.AwakenedIdleLeft;
            bool useAwakened = _awakened && Has(awakened);
            _mirrorAwakenedIdle = useAwakened && awakenedMirrored;
            // Severe mirroring must be off whenever awakened art is shown, or it would flip those frames.
            _mirrorSevereIdle = !useAwakened && _severe && _looksRight && _skin.MirrorSevereIdleLeft
                && Has(_skin.SevereIdleLeft);
            Sprite[] severe = _mirrorSevereIdle ? _skin.SevereIdleLeft
                : _looksRight ? _skin.SevereIdleRight : _skin.SevereIdleLeft;
            Play(Clip.Idle, Form(awakened, Look(_skin.Idle, corrupted, severe)), _skin.IdleFps, true);
        }

        private static bool Has(Sprite[] frames) => frames != null && frames.Length > 0;

        // While Awakened, that form's clip wins over every Corruption look; an empty one keeps the current look.
        private Sprite[] Form(Sprite[] awakened, Sprite[] current) =>
            _awakened && Has(awakened) ? awakened : current;

        // Missing art falls back through the lower Corruption forms.
        private Sprite[] Look(Sprite[] normal, Sprite[] corrupted, Sprite[] severe) =>
            _severe && severe != null && severe.Length > 0 ? severe
                : (_corrupted && corrupted != null && corrupted.Length > 0 ? corrupted : normal);

        // An empty clip (art not in yet) falls back to idle, so nothing ever disappears.
        private void Play(Clip clip, Sprite[] frames, float fps, bool loop)
        {
            if (frames == null || frames.Length == 0)
            {
                clip = Clip.Idle;
                frames = _skin.Idle;
                fps = _skin.IdleFps;
                loop = true;
            }
            _clip = clip;
            _verticalArtFacesRight = null;
            _frames = frames;
            _fps = fps;
            _loop = loop;
            _time = 0f;
            ShowFrame();
        }

        // Shows the frame for the current clip time, only touching the renderer when it changes.
        private void ShowFrame()
        {
            int index = (int)(_time * _fps);
            index = _loop ? index % _frames.Length : Mathf.Min(index, _frames.Length - 1);
            Sprite sprite = _frames[index];
            if (_renderer.sprite != sprite)
                _renderer.sprite = sprite;

            bool flip = ((_mirrorSevereDamage || _mirrorAwakenedDamage) && _clip == Clip.Damaged)
                || ((_mirrorSevereIdle || _mirrorAwakenedIdle) && _clip == Clip.Idle)
                || (_verticalArtFacesRight.HasValue && _verticalArtFacesRight.Value != _looksRight);
            if (_renderer.flipX != flip)
                _renderer.flipX = flip;
        }

        // A flat sprite turned to the camera reads as standing up on the tilted board.
        private void FaceCamera()
        {
            Camera cam = Camera.main;
            if (cam != null)
                transform.rotation = cam.transform.rotation;
        }
    }
}
