using System.Collections.Generic;
using SoulBind.Managers;
using SoulBind.UI;
using UnityEngine;

namespace SoulBind.Entities
{
    /// <summary>Display for one Apostle. It only shows state; the rules live in SoulBind.Core.</summary>
    public sealed class ApostleView : MonoBehaviour
    {
        private const int SortingOrder = 10;
        private const int HaloSortingOrder = 9;
        // The standing figure sits above every flat board effect (the target, DEF and pick rings at 11 and 12),
        // so a ring around this piece or a neighbour's never paints across a robe.
        private const int PieceSortingOrder = 14;
        private const float ActiveTurnScale = 1.25f;
        private const float HaloScale = 1.45f;
        private static readonly Color HaloColor = new Color(1f, 0.97f, 0.80f);

        [Header("Board piece (optional: empty keeps just the disc)")]
        [SerializeField] private ApostleArtLibrary art;
        [SerializeField] private float pieceScale = 0.6f;
        [Tooltip("Negative Z lifts the piece toward the camera, above the tiles.")]
        [SerializeField] private float pieceLift = -0.05f;
        [Tooltip("Set to 180 if you see the back of the standee.")]
        [SerializeField] private float pieceYaw = 0f;
        [Tooltip("On: the animated avatar from Resources/AvatarSkin. Off: the 3D pieces above.")]
        [SerializeField] private bool useAnimatedAvatar = true;

        private SpriteRenderer _renderer;
        private SpriteRenderer _halo;
        private SpriteRenderer _turnQueueGlow;
        private Color _turnQueueTint;
        private Color _attackTargetTint;

        // The soft aura shown behind the piece while a card is dragged over the play queue.
        private SpriteRenderer _previewAura;
        private Color _auraTint;
        private Vector3 _auraBaseScale;
        private float _auraLevel;   // 0..1 fade
        private bool _auraWanted;
        private const float AuraFadeSeconds = 0.15f;
        private const float AuraPulseSeconds = 1.2f;
        private const float AuraAlphaLow = 0.45f;
        private const float AuraAlphaHigh = 0.8f;
        private const float AuraBreath = 0.04f;
        private bool _previewShown;  // any part of the preview (glow, rings, icon) is visible, so LateUpdate ticks it

        // Ripple rings lying flat on the tile, like the disc, and an effect icon over the head.
        private const int RingCount = 3;
        private const float RippleSeconds = 1.2f;
        private const float RippleStagger = 0.4f;
        private const float RingScaleFrom = 0.7f;
        private const float RingScaleTo = 2.0f;
        private const float RingAlphaStart = 0.9f;
        private const float RingStaticScale = 1.4f;
        private const float RingStaticAlpha = 0.6f;
        // MotionStyle.Ring peaks at 60% of its radius, so a sprite 1/0.6 times the disc has its visible ring at disc size.
        private const float RingSpriteToVisible = 1f / 0.6f;
        private const float RingLift = -0.01f;          // toward the camera, so rings draw over the disc
        // The canvas is 1080 px tall. 32 px is exactly 2 screen pixels per pixel of the 16x16 art, so it stays
        // crisp. It was 22 to fit under a name plate (28 px above the head), but the icon only shows on your own
        // piece, and your own plate is hidden, so the bigger size doesn't clash.
        private const float CanvasHeightPixels = 1080f;
        private const float IconPixels = 32f;
        private const float IconGapPixels = 3f;
        private const float IconBobFraction = 0.06f;
        private const float IconBobSeconds = 1.0f;
        private const float IconWhiten = 0.35f;
        private SpriteRenderer[] _rings;
        private Vector3 _ringBaseScale;
        private SpriteRenderer _effectIcon;
        private ArcanaEffect _iconEffect;
        private BoardView.ColorVisionMode _shownPalette;
        private Color _seatColor;
        private Color _discColor;   // the disc's real colour; in the smoke trial the disc sprite itself is see-through

        // Trial (DebugScene only, see Trials.SmokeLook): smoke patch instead of the disc, and a smoke preview aura.
        private const int SmokeCount = 4;
        private const float SmokeAlpha = 0.55f;
        private const float SmokeDarken = 0.55f;
        private const float SmokeBreath = 0.12f;
        private const float SmokeDriftRadius = 0.12f;   // of the disc width
        private static readonly Color SmokeGrey = new Color(0.12f, 0.12f, 0.14f);
        private SpriteRenderer[] _smoke;
        private Vector3 _smokeDiscSize;

        private const int AuraPuffCount = 5;
        private const float AuraPuffRiseSeconds = 2.2f;
        private const float AuraPuffAlpha = 0.4f;
        private SpriteRenderer[] _auraPuffs;
        private float _puffHeight;   // how tall the piece is, in the puffs' parent's local units

        // The standee's renderers, found once, so TopPoint allocates nothing each frame.
        private Renderer[] _pieceRenderers;

        // The animated avatar, or null while the 3D piece (or just the disc) is shown.
        private AvatarAnimator _avatar;

        public int ApostleId { get; private set; }

        /// <summary>The animated avatar, or null while the 3D piece (or just the disc) is shown.</summary>
        public AvatarAnimator Avatar => _avatar;

        // So the HUD can find a piece's avatar by Apostle id and mirror it (read-only).
        private static readonly Dictionary<int, ApostleView> ById = new Dictionary<int, ApostleView>();

        // Domain reload is off, so views from a previous play session must not linger.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() => ById.Clear();

        /// <summary>The avatar of the piece for this Apostle, or null when there is none.</summary>
        public static AvatarAnimator FindAvatar(int apostleId) =>
            ById.TryGetValue(apostleId, out ApostleView view) && view != null ? view._avatar : null;

        private void OnDestroy()
        {
            // A rebuilt board may already have registered a newer view under this id.
            if (ById.TryGetValue(ApostleId, out ApostleView current) && current == this)
                ById.Remove(ApostleId);
        }

        // Sets up the piece for one Apostle: id, art and colour.
        public void Initialize(int apostleId, Sprite sprite, Color color)
        {
            ApostleId = apostleId;
            ById[apostleId] = this;

            _renderer = GetComponent<SpriteRenderer>();
            if (_renderer == null)
            {
                Debug.LogError("ApostleView: the Apostle prefab needs a SpriteRenderer.", this);
                return;
            }

            _renderer.sprite = sprite;
            _seatColor = color;
            UpdateDiscColor(BoardView.ColorVision);
            _renderer.sortingOrder = SortingOrder;

            if (Trials.SmokeLook)
                BuildDiscSmoke();

            if (!SpawnAvatar(_discColor))
                SpawnPiece(apostleId);
        }

        private void LateUpdate()
        {
            BoardView.ColorVisionMode palette = BoardView.ColorVision;
            if (_renderer != null && _shownPalette != palette)
                UpdateDiscColor(palette);
            if (_smoke != null)
                TickDiscSmoke();
            if (_previewShown)
                TickPreviewAura();
        }

        private void UpdateDiscColor(BoardView.ColorVisionMode palette)
        {
            _shownPalette = palette;
            _discColor = palette == BoardView.ColorVisionMode.Default ? _seatColor
                : BoardView.PlayerIndicatorColor(ApostleId);
            // The smoke trial hides the disc with alpha 0, not by disabling it, so the sprite bounds stay usable
            // for the rings and halo. The avatar still gets the opaque seat colour.
            Color shown = _discColor;
            if (Trials.SmokeLook)
                shown.a = 0f;
            _renderer.color = shown;
            if (_avatar != null)
                _avatar.SetSeatColor(_discColor);
        }

        // Trial: a few soft puffs lying flat on the tile where the disc was, in the seat colour dulled to smoke.
        private void BuildDiscSmoke()
        {
            if (_smoke != null || _renderer.sprite == null)
                return;
            _smokeDiscSize = _renderer.sprite.bounds.size;
            _smoke = new SpriteRenderer[SmokeCount];
            for (int i = 0; i < SmokeCount; i++)
            {
                // Children with no rotation lie flat exactly like the disc and the rings.
                var puffObject = new GameObject("Smoke Puff " + i);
                puffObject.layer = gameObject.layer;
                puffObject.transform.SetParent(transform, false);
                SpriteRenderer puff = puffObject.AddComponent<SpriteRenderer>();
                puff.sprite = MotionStyle.Glow;
                puff.sortingLayerID = _renderer.sortingLayerID;
                puff.sortingOrder = SortingOrder;
                _smoke[i] = puff;
            }
            TickDiscSmoke();
        }

        // Each puff drifts in a small circle and breathes in size and opacity, out of step with its neighbours.
        // Unscaled time, so The World's stopped time doesn't freeze it; still when UI animation is off.
        private void TickDiscSmoke()
        {
            Color baseColor = Color.Lerp(_discColor, SmokeGrey, SmokeDarken);
            bool animate = GraphicsQuality.AnimateUi;
            float time = animate ? Time.unscaledTime : 0f;
            bool visible = _renderer.enabled;
            float aspect = _smokeDiscSize.y / Mathf.Max(0.0001f, _smokeDiscSize.x);
            for (int i = 0; i < _smoke.Length; i++)
            {
                SpriteRenderer puff = _smoke[i];
                puff.enabled = visible;
                float phase = i * 1.7f;
                float angle = time * (0.35f + 0.08f * i) * (i % 2 == 0 ? 1f : -1f) + phase;
                float radius = _smokeDiscSize.x * SmokeDriftRadius * (0.6f + 0.25f * i);
                puff.transform.localPosition = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
                float breath = Mathf.Sin(time * (0.8f + 0.1f * i) + phase);
                float size = _smokeDiscSize.x * (0.75f + 0.12f * i) * (1f + breath * SmokeBreath);
                puff.transform.localScale = new Vector3(size, size * aspect, 1f);
                Color c = baseColor;
                c.a = SmokeAlpha * (1f + breath * 0.2f);
                puff.color = c;
            }
        }

        /// <summary>The avatar swings towards a world direction.</summary>
        public float PlayAttack(Vector3 direction) => _avatar != null ? _avatar.PlayAttack(direction) : 0f;

        /// <summary>The avatar flinches, facing the world direction the hit came from.</summary>
        public void PlayDamaged(Vector3 towardAttacker)
        {
            if (_avatar != null)
                _avatar.PlayDamaged(towardAttacker);
        }

        /// <summary>A short squash pop on the avatar when it is hit (0 to 1). Visual only.</summary>
        public void Squash(float amount)
        {
            if (_avatar != null)
                _avatar.Squash(amount);
        }

        /// <summary>Knocks the avatar back along a world direction (away from the attacker). Visual only.</summary>
        public void Recoil(Vector3 awayWorld, float distance)
        {
            if (_avatar != null)
                _avatar.Recoil(awayWorld, distance);
        }

        /// <summary>Holds the avatar still, for The World's stopped time.</summary>
        public void SetFrozen(bool frozen)
        {
            if (_avatar != null)
                _avatar.SetFrozen(frozen);
        }

        /// <summary>Shows the avatar's appearance for its current Corruption level.</summary>
        public void SetCorruption(int corruption)
        {
            if (_avatar != null)
                _avatar.SetCorruption(corruption);
        }

        /// <summary>
        /// The top of the piece in world space: the avatar's head, or for a 3D piece the point nearest
        /// the camera, since the board faces -Z and pieces stand toward it. Name plates float above this.
        /// </summary>
        public Vector3 TopPoint
        {
            get
            {
                if (_avatar != null)
                    return _avatar.TopPoint;
                Vector3 position = transform.position;
                float top = position.z + pieceLift;
                if (_pieceRenderers != null)
                {
                    for (int i = 0; i < _pieceRenderers.Length; i++)
                    {
                        if (_pieceRenderers[i] != null)
                            top = Mathf.Min(top, _pieceRenderers[i].bounds.min.z);
                    }
                }
                return new Vector3(position.x, position.y, top);
            }
        }

        /// <summary>The Apostle whose turn it is is drawn larger.</summary>
        public void SetActiveTurn(bool isActive)
        {
            transform.localScale = Vector3.one * (isActive ? ActiveTurnScale : 1f);
        }

        /// <summary>Shows or hides the halo that marks the Awakened Apostle.</summary>
        public void SetAwakened(bool isAwakened)
        {
            // The Awakened frames follow Awakening on their own, whether or not a halo exists.
            if (_avatar != null)
                _avatar.SetAwakened(isAwakened);
            // With Awakened art, the new look and its glow already mark the Apostle, so the disc stays as it is
            // for everyone else (the user asked for that). The bright halo is only the fallback without the art.
            AvatarSkin skin = AvatarSkin.Current;
            if (isAwakened && _avatar != null && skin != null && skin.AwakenedIdleLeft != null
                && skin.AwakenedIdleLeft.Length > 0)
                isAwakened = false;
            if (_halo == null)
            {
                if (!isAwakened)
                    return;
                _halo = CreateHalo();
                if (_halo == null)
                    return;
            }
            _halo.enabled = isAwakened;
        }

        internal void SetTurnQueueGlow(Color tint)
        {
            if (_turnQueueTint == tint)
                return;
            _turnQueueTint = tint;
            RefreshPieceGlow();
        }

        internal void SetAttackTargetGlow(Color tint)
        {
            if (_attackTargetTint == tint)
                return;
            _attackTargetTint = tint;
            RefreshPieceGlow();
        }

        private void RefreshPieceGlow()
        {
            Color tint = _attackTargetTint.a > 0f ? _attackTargetTint : _turnQueueTint;
            if (tint.a <= 0f)
            {
                if (_turnQueueGlow != null)
                    _turnQueueGlow.enabled = false;
                return;
            }

            if (_turnQueueGlow == null)
            {
                // Share the avatar's billboard and casting poses so the glow moves with the sprite.
                Transform anchor = _avatar != null ? _avatar.transform : transform;
                var glowObject = new GameObject("Turn Queue Glow");
                glowObject.layer = anchor.gameObject.layer;
                glowObject.transform.SetParent(anchor, false);
                if (_avatar != null)
                {
                    float height = anchor.InverseTransformPoint(_avatar.TopPoint).y;
                    glowObject.transform.localPosition = Vector3.up * (height * 0.52f);
                    glowObject.transform.localScale = new Vector3(height * 1.5f, height * 1.7f, 1f);
                }
                else if (_renderer != null && _renderer.sprite != null)
                {
                    Vector3 size = _renderer.sprite.bounds.size;
                    glowObject.transform.localScale = new Vector3(size.x * 2.1f, size.y * 2.1f, 1f);
                }

                _turnQueueGlow = glowObject.AddComponent<SpriteRenderer>();
                _turnQueueGlow.sprite = MotionStyle.Glow;
                if (_renderer != null)
                    _turnQueueGlow.sortingLayerID = _renderer.sortingLayerID;
                _turnQueueGlow.sortingOrder = HaloSortingOrder - 1;
            }

            _turnQueueGlow.color = tint;
            _turnQueueGlow.enabled = true;
        }

        // Stands the animated avatar on the disc, tinted with the Apostle's colour. False if there are no frames.
        private bool SpawnAvatar(Color color)
        {
            if (!useAnimatedAvatar)
                return false;
            _avatar = AvatarAnimator.Create(transform, AvatarSkin.Current, color, PieceSortingOrder);
            if (_avatar == null)
                return false;
            _avatar.transform.localPosition = new Vector3(0f, 0f, pieceLift);
            return true;
        }

        // Puts the Apostle's standee (or pawn) on top of its colored disc.
        private void SpawnPiece(int apostleId)
        {
            GameObject prefab = art != null ? art.GetPiece(apostleId) : null;
            if (prefab == null)
                return;

            GameObject piece = Instantiate(prefab, transform);
            piece.name = "Piece";
            piece.transform.localPosition = new Vector3(0f, 0f, pieceLift);
            // The models stand along +Y; the board faces -Z, so tip them up toward the camera.
            piece.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f) * Quaternion.Euler(0f, pieceYaw, 0f);
            piece.transform.localScale = Vector3.one * pieceScale;

            _pieceRenderers = piece.GetComponentsInChildren<Renderer>();
            foreach (Renderer r in _pieceRenderers)
                r.sortingOrder = PieceSortingOrder;
        }

        /// <summary>
        /// Shows a soft pulsing aura behind the piece in this colour, or fades it out for null. Used while a
        /// card is dragged, so the player sees what it will do without any animation playing.
        /// </summary>
        internal void SetPreviewAura(Color? tint, ArcanaEffect effect)
        {
            if (tint.HasValue)
            {
                if (_previewAura == null && !BuildPreviewAura())
                    return;
                BuildPreviewExtras();
                _auraTint = tint.Value;
                _auraWanted = true;
                _previewShown = true;
                _previewAura.enabled = true;
                if (_effectIcon != null)
                {
                    if (_iconEffect != effect || _effectIcon.sprite == null)
                    {
                        _iconEffect = effect;
                        _effectIcon.sprite = EffectIcons.Get(effect);
                    }
                    _effectIcon.enabled = true;
                }
                if (!GraphicsQuality.AnimateUi)
                    _auraLevel = 1f;
                ApplyPreviewAura();
            }
            else
            {
                _auraWanted = false;
                if (_previewAura == null)
                    return;
                if (!GraphicsQuality.AnimateUi)
                {
                    _auraLevel = 0f;
                    HidePreview();
                }
            }
        }

        private void HidePreview()
        {
            _previewShown = false;
            _previewAura.enabled = false;
            if (_rings != null)
            {
                for (int i = 0; i < _rings.Length; i++)
                    _rings[i].enabled = false;
            }
            if (_effectIcon != null)
                _effectIcon.enabled = false;
            if (_auraPuffs != null)
            {
                for (int i = 0; i < _auraPuffs.Length; i++)
                    _auraPuffs[i].enabled = false;
            }
        }

        // Builds the ripple rings and the icon once, the first time a card is dragged.
        private void BuildPreviewExtras()
        {
            if (_rings == null && _renderer != null && _renderer.sprite != null)
            {
                // Rings are children of the piece with no rotation of their own, so they lie flat exactly
                // like the disc (which is the piece root's own sprite) and never face the camera.
                Vector3 discSize = _renderer.sprite.bounds.size;
                _ringBaseScale = new Vector3(discSize.x * RingSpriteToVisible, discSize.y * RingSpriteToVisible, 1f);
                _rings = new SpriteRenderer[RingCount];
                for (int i = 0; i < RingCount; i++)
                {
                    var ringObject = new GameObject("Card Preview Ripple " + i);
                    ringObject.layer = gameObject.layer;
                    ringObject.transform.SetParent(transform, false);
                    ringObject.transform.localPosition = new Vector3(0f, 0f, RingLift);
                    SpriteRenderer ring = ringObject.AddComponent<SpriteRenderer>();
                    ring.sprite = MotionStyle.Ring;
                    ring.sortingLayerID = _renderer.sortingLayerID;
                    ring.sortingOrder = SortingOrder;
                    ring.enabled = false;
                    _rings[i] = ring;
                }
            }

            if (_effectIcon == null)
            {
                var iconObject = new GameObject("Card Preview Icon");
                iconObject.layer = gameObject.layer;
                iconObject.transform.SetParent(transform, false);
                _effectIcon = iconObject.AddComponent<SpriteRenderer>();
                if (_renderer != null)
                    _effectIcon.sortingLayerID = _renderer.sortingLayerID;
                // Over the avatar, so the piece never covers it.
                _effectIcon.sortingOrder = PieceSortingOrder + 1;
                _effectIcon.enabled = false;
            }
        }

        // Builds the aura once, like the turn queue glow but a little larger so both can show together.
        private bool BuildPreviewAura()
        {
            Transform anchor = _avatar != null ? _avatar.transform : transform;
            var auraObject = new GameObject("Card Preview Aura");
            auraObject.layer = anchor.gameObject.layer;
            auraObject.transform.SetParent(anchor, false);
            if (_avatar != null)
            {
                float height = anchor.InverseTransformPoint(_avatar.TopPoint).y;
                auraObject.transform.localPosition = Vector3.up * (height * 0.52f);
                _auraBaseScale = new Vector3(height * 1.9f, height * 2.15f, 1f);
            }
            else if (_renderer != null && _renderer.sprite != null)
            {
                Vector3 size = _renderer.sprite.bounds.size;
                _auraBaseScale = new Vector3(size.x * 2.6f, size.y * 2.6f, 1f);
            }
            else
            {
                Destroy(auraObject);
                return false;
            }
            auraObject.transform.localScale = _auraBaseScale;
            if (Trials.SmokeLook)
                BuildAuraPuffs(anchor);

            _previewAura = auraObject.AddComponent<SpriteRenderer>();
            _previewAura.sprite = MotionStyle.Glow;
            if (_renderer != null)
                _previewAura.sortingLayerID = _renderer.sortingLayerID;
            // Behind the turn queue glow, which sits behind the halo.
            _previewAura.sortingOrder = HaloSortingOrder - 2;
            _previewAura.enabled = false;
            _auraLevel = 0f;
            return true;
        }

        // Trial: the wisps that replace the single glow. They are siblings of the glow, so the glow's breathing
        // scale doesn't drag them about.
        private void BuildAuraPuffs(Transform anchor)
        {
            _puffHeight = _avatar != null ? anchor.InverseTransformPoint(_avatar.TopPoint).y
                : _renderer.sprite.bounds.size.y * 1.6f;
            _auraPuffs = new SpriteRenderer[AuraPuffCount];
            for (int i = 0; i < AuraPuffCount; i++)
            {
                var puffObject = new GameObject("Card Preview Smoke " + i);
                puffObject.layer = anchor.gameObject.layer;
                puffObject.transform.SetParent(anchor, false);
                SpriteRenderer puff = puffObject.AddComponent<SpriteRenderer>();
                puff.sprite = MotionStyle.Glow;
                if (_renderer != null)
                    puff.sortingLayerID = _renderer.sortingLayerID;
                puff.sortingOrder = HaloSortingOrder - 2;
                puff.enabled = false;
                _auraPuffs[i] = puff;
            }
        }

        // Each wisp rises from the feet, sways, swells and fades, then starts again; the staggered phases keep
        // the column continuous. The tint keeps the effect's hue and the fade-in/out level still applies.
        private void ApplyAuraPuffs()
        {
            bool animate = GraphicsQuality.AnimateUi;
            float time = animate ? Time.unscaledTime : 0f;
            for (int i = 0; i < _auraPuffs.Length; i++)
            {
                SpriteRenderer puff = _auraPuffs[i];
                float stagger = (float)i / _auraPuffs.Length;
                float life = animate ? Mathf.Repeat(time / AuraPuffRiseSeconds + stagger, 1f) : 0.2f + stagger * 0.6f;
                float sway = Mathf.Sin(i * 2.4f + life * 3.5f) * _puffHeight * 0.22f;
                puff.transform.localPosition = new Vector3(sway, Mathf.Lerp(0.05f, 1.0f, life) * _puffHeight, 0f);
                float size = _puffHeight * Mathf.Lerp(0.5f, 0.95f, life);
                puff.transform.localScale = new Vector3(size, size, 1f);
                // A quick fade in, then a long fade out as it climbs.
                float fade = Mathf.Min(1f, life * 6f) * (1f - life);
                Color c = _auraTint;
                c.a *= AuraPuffAlpha * fade * _auraLevel;
                puff.color = c;
                puff.enabled = true;
            }
        }

        // Runs each frame while the aura is visible. It uses unscaled time so The World's stopped time
        // does not freeze it, and it allocates nothing.
        private void TickPreviewAura()
        {
            float target = _auraWanted ? 1f : 0f;
            if (!GraphicsQuality.AnimateUi)
                _auraLevel = target;
            else
                _auraLevel = Mathf.MoveTowards(_auraLevel, target, Time.unscaledDeltaTime / AuraFadeSeconds);

            if (!_auraWanted && _auraLevel <= 0f)
            {
                HidePreview();
                return;
            }
            ApplyPreviewAura();
        }

        // Rings ripple outward and the icon bobs over the head. Both are skipped (static ring, no bob) when
        // UI animation is off.
        private void ApplyPreviewExtras()
        {
            bool animate = GraphicsQuality.AnimateUi;
            if (_rings != null)
            {
                float time = Time.unscaledTime;
                for (int i = 0; i < _rings.Length; i++)
                {
                    SpriteRenderer ring = _rings[i];
                    float scale;
                    float alpha;
                    if (animate)
                    {
                        float phase = Mathf.Repeat((time - i * RippleStagger) / RippleSeconds, 1f);
                        scale = Mathf.Lerp(RingScaleFrom, RingScaleTo, MotionStyle.Out(phase));
                        alpha = RingAlphaStart * (1f - phase);
                        ring.enabled = true;
                    }
                    else
                    {
                        scale = RingStaticScale;
                        alpha = RingStaticAlpha;
                        ring.enabled = i == 0;
                    }
                    Color c = _auraTint;
                    c.a *= alpha * _auraLevel;
                    ring.color = c;
                    ring.transform.localScale = _ringBaseScale * scale;
                }
            }

            if (_effectIcon != null && _effectIcon.enabled)
            {
                Camera cam = Camera.main;
                if (cam != null)
                {
                    Vector3 top = TopPoint;
                    float viewHeight = cam.orthographic
                        ? cam.orthographicSize * 2f
                        : 2f * Mathf.Max(0.01f, Vector3.Dot(top - cam.transform.position, cam.transform.forward))
                            * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    float worldPerPixel = viewHeight / CanvasHeightPixels;
                    float size = IconPixels * worldPerPixel;
                    float bob = animate
                        ? Mathf.Sin(Time.unscaledTime * (Mathf.PI * 2f / IconBobSeconds)) * IconBobFraction * size
                        : 0f;
                    Transform icon = _effectIcon.transform;
                    icon.rotation = cam.transform.rotation;
                    icon.position = top + cam.transform.up * (IconGapPixels * worldPerPixel + size * 0.5f + bob);
                    // The piece may be scaled (active turn), so cancel that to keep a constant world size.
                    float parentScale = Mathf.Max(0.0001f, transform.lossyScale.x);
                    icon.localScale = Vector3.one * (size / parentScale);

                    Color c = Color.Lerp(_auraTint, Color.white, IconWhiten);
                    c.a = _auraTint.a * _auraLevel;
                    _effectIcon.color = c;
                }
            }
        }

        private void ApplyPreviewAura()
        {
            float wave = 0f;
            if (GraphicsQuality.AnimateUi)
                wave = Mathf.Sin(Time.unscaledTime * (Mathf.PI * 2f / AuraPulseSeconds));
            // Wave runs -1..1; alpha swings between the low and high mark around their midpoint.
            float mid = (AuraAlphaLow + AuraAlphaHigh) * 0.5f;
            float alpha = mid + wave * (AuraAlphaHigh - AuraAlphaLow) * 0.5f;
            Color c = _auraTint;
            c.a *= alpha * _auraLevel;
            if (_auraPuffs != null)
            {
                // Trial: smoke wisps stand in for the solid glow, which is kept hidden (alpha 0).
                c.a = 0f;
                ApplyAuraPuffs();
            }
            _previewAura.color = c;
            _previewAura.transform.localScale = _auraBaseScale * (1f + wave * AuraBreath);
            ApplyPreviewExtras();
        }

        // Builds the halo once: the same disc sprite, larger, behind the Apostle.
        private SpriteRenderer CreateHalo()
        {
            if (_renderer == null || _renderer.sprite == null)
                return null;

            var haloObject = new GameObject("Awakened Halo");
            haloObject.transform.SetParent(transform, false);
            haloObject.transform.localScale = Vector3.one * HaloScale;

            var halo = haloObject.AddComponent<SpriteRenderer>();
            halo.sprite = _renderer.sprite;
            halo.color = HaloColor;
            halo.sortingLayerID = _renderer.sortingLayerID;
            halo.sortingOrder = HaloSortingOrder;
            return halo;
        }
    }
}
