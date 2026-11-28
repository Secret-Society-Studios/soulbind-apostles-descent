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
        private bool _mirrorSevereDamage;
        private bool _mirrorSevereIdle; // severe idle-left frames shown mirrored for facing right
        private bool? _verticalArtFacesRight;
        private bool _frozen;       // caught in The World's stopped time
        private Color _color;       // the renderer's colour outside stopped time
        private bool _looksRight = true; // which way a Corrupted idle faces: the side it last walked towards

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
                _renderer.sharedMaterial = tintMaterial;

            // The frames import with Point filter (hard pixels), set in their .meta files.
            Sprite first = skin.Idle[0];
            // Scale so the frame is Height world units tall.
            _frameHeight = Mathf.Max(0.0001f, first.bounds.size.y);
            transform.localScale = Vector3.one * (skin.Height / _frameHeight);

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
                ? Look(_skin.AttackRight, _skin.CorruptedWalkRight, _skin.SevereAttackRight)
                : Look(_skin.AttackLeft, _skin.CorruptedWalkLeft, _skin.SevereAttackLeft);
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
            _mirrorSevereDamage = _severe && right && _skin.SevereDamagedRight.Length == 0
                && _skin.SevereDamagedLeft.Length > 0;
            Sprite[] severeRight = _mirrorSevereDamage ? _skin.SevereDamagedLeft : _skin.SevereDamagedRight;
            Sprite[] frames = right
                ? Look(_skin.DamagedRight, _skin.CorruptedDamagedRight, severeRight)
                : Look(_skin.DamagedLeft, _skin.CorruptedDamagedLeft, _skin.SevereDamagedLeft);
            Play(Clip.Damaged, frames, _skin.DamagedFps, false);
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
            _renderer.color = _frozen ? _color * FrozenTint : _color;
        }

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
            else if (_corrupted && _facing != Vector3.zero)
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
                Clip.WalkUp => Look(_skin.WalkUp, _skin.CorruptedWalkUp, _skin.SevereWalkUp),
                Clip.WalkDown => Look(_skin.WalkDown, _skin.CorruptedWalkDown, _skin.SevereWalkDown),
                Clip.WalkLeft => Look(_skin.WalkLeft, _skin.CorruptedWalkLeft, _skin.SevereWalkLeft),
                _ => Look(_skin.WalkRight, _skin.CorruptedWalkRight, _skin.SevereWalkRight)
            };
            Play(clip, frames, _skin.WalkFps, true);
            // The severe vertical clips are drawn facing right; the earlier form faces left.
            if (clip == Clip.WalkUp || clip == Clip.WalkDown)
            {
                Sprite[] severe = clip == Clip.WalkUp ? _skin.SevereWalkUp : _skin.SevereWalkDown;
                Sprite[] corrupted = clip == Clip.WalkUp ? _skin.CorruptedWalkUp : _skin.CorruptedWalkDown;
                _verticalArtFacesRight = ReferenceEquals(frames, severe) ? true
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
            _mirrorSevereIdle = _severe && _looksRight && _skin.MirrorSevereIdleLeft
                && _skin.SevereIdleLeft != null && _skin.SevereIdleLeft.Length > 0;
            Sprite[] severe = _mirrorSevereIdle ? _skin.SevereIdleLeft
                : _looksRight ? _skin.SevereIdleRight : _skin.SevereIdleLeft;
            Play(Clip.Idle, Look(_skin.Idle, corrupted, severe), _skin.IdleFps, true);
        }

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

            bool flip = (_mirrorSevereDamage && _clip == Clip.Damaged)
                || (_mirrorSevereIdle && _clip == Clip.Idle)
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
