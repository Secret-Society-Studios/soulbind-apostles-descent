using SoulBind.Core;
using SoulBind.Managers;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoulBind.UI
{
    /// <summary>
    /// The short moment a legendary card gets when it resolves: The Sun's rays of light, The Moon's
    /// darkness and pale glow, The Emperor's face and shake, and The World's clock over the freeze wave.
    /// MatchController creates it at runtime and calls Play.
    /// </summary>
    public sealed class CardCinematic : MonoBehaviour
    {
        private const int DarkOrder = -3;  // over TimeStopEffect (-5, -4), under the tiles
        private const int LightOrder = -2;
        private const float QuadDistance = 1f;
        private const float QuadOverscan = 1.2f;
        private const float RiseShare = 0.15f;  // of the moment, to reach full strength
        private const float FallFrom = 0.6f;    // of the moment, when it starts to fade
        // Slowed down at the user's request (was 1.5, 1.9 and 1.1 s), so each moment can be taken in.
        private const float SunSeconds = 2.6f;
        private const float MoonSeconds = 2.8f;
        private const float EmperorSeconds = 2.0f; // a little faster again at the user's request (was 2.6)
        private const float WorldSeconds = 2.6f;
        private const float MoonDarkness = 0.7f;
        private const float MoonGlowRadius = 0.55f; // screen heights
        private const float MoonGlowSoftness = 0.5f;
        private const float EmperorShake = 0.3f;
        // The Sun and The Moon: the whole board darkens (tiles and pieces too) and the face animation plays in
        // front of the caster, lit by its own glow. The user asked for the face in front and the rest dark.
        private const float FaceShare = 0.15f;      // of the moment, when the face starts (once it is dark)
        private const float FaceDarkness = 0.75f;
        private const float FaceGlowRadius = 0.35f; // screen heights, the light right around the face
        // Over everything on the board, the name plates (a camera canvas at 50) included, so only the face shows.
        private const int FaceDarkOrder = 60;
        private const int FaceGlowOrder = 61;
        private const int FaceOrder = 62;
        // The face is drawn this far in front of the camera, scaled so it looks exactly the same. At its real
        // spot on the board, a 3D edge rock between it and the zoomed-in camera hid it (rocks test depth).
        private const float FaceDepth = 0.3f;
        // The Emperor plays on a fully black screen with no glow, at the user's request (a mock-up of the hooded
        // figure alone on black). The Sun and Moon keep a dimmed board and their glow.
        private const float EmperorDarkness = 1f;
        private const float EmperorGlowStrength = 0f;
        private const float FaceEndShare = 0.85f;  // of the moment, when the dark starts to lift
        private const float FaceTail = 0.2f;        // seconds the last frame of the face holds before that

        private static readonly Color SunLight = new Color(1f, 0.82f, 0.4f);
        private static readonly Color MoonLight = new Color(0.45f, 0.55f, 0.8f);
        private static readonly Color WorldLight = new Color(0.75f, 0.8f, 0.88f);
        // Red, not gold, at the user's request: it matches the Emperor art's red hood and eyes.
        private static readonly Color EmperorRed = new Color(0.85f, 0.1f, 0.08f);

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int CenterId = Shader.PropertyToID("_Center");
        private static readonly int RadiusId = Shader.PropertyToID("_Radius");
        private static readonly int RingGlowId = Shader.PropertyToID("_RingGlow");
        private static readonly int StrengthId = Shader.PropertyToID("_Strength");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private static readonly int SoftId = Shader.PropertyToID("_Soft");
        private static readonly int RaysId = Shader.PropertyToID("_Rays");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");

        /// <summary>Set while the card is still flying: its moment waits for it to land.</summary>
        public bool Hold { get; set; }
        public bool IsPlaying => _waiting || _playing;
        internal bool IsPresentingWorld => _darkMaterial != null && _card == ArcanaId.World && IsPlaying;

        private TableEffects _effects;
        private FrameFx _frameFx;
        private Transform _faceAnchor; // child of the camera that the face rides on
        private Mesh _quad;
        private Transform _dark;
        private Transform _light;
        private MeshRenderer _darkRenderer;
        private MeshRenderer _lightRenderer;
        private Material _darkMaterial;
        private Material _lightMaterial;

        private bool _waiting;  // asked for, waiting for the card to land
        private bool _playing;
        private ArcanaId _card;
        private Vector3 _center;
        private float _age;
        private float _seconds;
        private FrameClip _faceClip;
        private bool _faceShown; // the Sun's or Moon's face has started (at the turn between dark and light)

        /// <summary>
        /// Creates the effect. effects gives The Emperor its screen shake; frameFx plays the Sun and Moon
        /// animations from FxLibrary on the Apostle, the same way The World's clock plays.
        /// </summary>
        public static CardCinematic Create(Transform parent, TableEffects effects, FrameFx frameFx = null)
        {
            var go = new GameObject("CardCinematic");
            go.transform.SetParent(parent, false);
            CardCinematic cinematic = go.AddComponent<CardCinematic>();
            cinematic._effects = effects;
            cinematic._frameFx = frameFx;
            cinematic.Build();
            return cinematic;
        }

        /// <summary>True for the cards with a moment of their own here.</summary>
        public static bool HasMoment(ArcanaId card) =>
            card == ArcanaId.Sun || card == ArcanaId.Moon || card == ArcanaId.Emperor || card == ArcanaId.World;

        /// <summary>Plays this card's moment, spreading from a world point, once the card has landed.</summary>
        public void Play(ArcanaId card, Vector3 center)
        {
            if (!HasMoment(card))
                return;
            _card = card;
            _center = center;
            _waiting = true;
        }

        internal void Cancel()
        {
            _waiting = false;
            if (_playing)
                Finish();
        }

        private void Build()
        {
            Shader shader = Resources.Load<Shader>("TimeStopWave");
            if (shader == null)
            {
                Debug.LogWarning("CardCinematic: Resources/TimeStopWave is missing, so legendary cards have no moment.");
                return;
            }

            _quad = new Mesh { name = "CardCinematicQuad" };
            _quad.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f)
            };
            _quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _quad.RecalculateBounds();

            // Dark takes colour away from the map; light adds it.
            _darkMaterial = new Material(shader);
            _darkMaterial.SetFloat(SrcBlendId, (float)BlendMode.Zero);
            _darkMaterial.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
            _dark = NewLayer("CinematicDark", _darkMaterial, DarkOrder, out _darkRenderer);

            _lightMaterial = new Material(shader);
            _lightMaterial.SetFloat(SrcBlendId, (float)BlendMode.One);
            _lightMaterial.SetFloat(DstBlendId, (float)BlendMode.One);
            _light = NewLayer("CinematicLight", _lightMaterial, LightOrder, out _lightRenderer);
        }

        private Transform NewLayer(string name, Material material, int order, out MeshRenderer meshRenderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _quad;
            meshRenderer = go.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.sortingOrder = order;
            meshRenderer.enabled = false;
            return go.transform;
        }

        private void LateUpdate()
        {
            if (_waiting && !Hold)
            {
                _waiting = false;
                Begin();
            }
            if (!_playing)
                return;

            FollowCamera();
            _age += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(_age / _seconds);
            if (!_faceShown && progress >= FaceShare)
                ShowFace();
            Show(progress);
            if (progress >= 1f)
                Finish();
        }

        private void Begin()
        {
            FxLibrary fx = FxLibrary.Current;
            switch (_card)
            {
                case ArcanaId.Sun:
                    _seconds = SunSeconds;
                    GameAudio.PlaySfx(fx != null ? fx.SunSound : null);
                    break;
                case ArcanaId.Moon:
                    _seconds = MoonSeconds;
                    GameAudio.PlaySfx(fx != null ? fx.MoonSound : null);
                    break;
                case ArcanaId.World:
                    _seconds = WorldSeconds; // TimeStopEffect owns the freeze and resume audio.
                    break;
                default:
                    _seconds = EmperorSeconds;
                    GameAudio.PlaySfx(fx != null ? fx.EmperorSound : null);
                    if (_effects != null)
                        _effects.Shake(EmperorShake, EmperorSeconds * 0.6f);
                    break;
            }

            // A slow face animation stretches the moment, so the face always finishes before the dark lifts
            // (at 85%) and the cutscene never cuts it off, whatever Fps is set on FxLibrary.
            _faceClip = FaceClip(fx);
            float faceLength = _faceClip.HasFrames && _faceClip.Fps > 0f ? _faceClip.Frames.Length / _faceClip.Fps : 0f;
            if (faceLength > 0f)
                _seconds = Mathf.Max(_seconds, (faceLength + FaceTail) / (FaceEndShare - FaceShare));

            if (_darkMaterial == null)
                return;
            _age = 0f;
            _playing = true;
            _faceShown = false;
            // The Sun, the Moon and the Emperor all darken the board and show their animation in front.
            bool face = true;
            _darkRenderer.sortingOrder = face ? FaceDarkOrder : DarkOrder;
            _lightRenderer.sortingOrder = face ? FaceGlowOrder : LightOrder;
            _darkRenderer.enabled = face;
            _lightRenderer.enabled = true;
        }

        private FrameClip FaceClip(FxLibrary fx)
        {
            if (_card == ArcanaId.World)
            {
                FrameClip atlasClock = _frameFx != null ? _frameFx.ArcanaClip(ArcanaEffect.Clock) : default;
                return atlasClock.HasFrames || fx == null ? atlasClock : fx.WorldClock;
            }
            if (fx == null)
                return default;
            return _card == ArcanaId.Sun ? fx.SunAnimation
                : _card == ArcanaId.Moon ? fx.MoonAnimation
                : _card == ArcanaId.Emperor ? fx.EmperorAnimation : default(FrameClip);
        }

        // The middle of the face on screen. The face's pivot (0.5, 0.25) stands on the caster, so its middle is a
        // quarter of its height above that point.
        private Vector3 FaceMiddle(Camera cam)
        {
            if (cam == null)
                return new Vector3(0.5f, 0.5f, 0f);
            return cam.WorldToViewportPoint(_center + cam.transform.up * (FaceHeight() * 0.25f));
        }

        private float FaceHeight()
        {
            FxLibrary fx = FxLibrary.Current;
            if (fx == null)
                return 3f;
            return _card == ArcanaId.Moon ? fx.MoonAnimationHeight
                : _card == ArcanaId.Emperor ? fx.EmperorAnimationHeight
                : _card == ArcanaId.World ? fx.WorldClockHeight : fx.SunAnimationHeight;
        }

        private void ShowFace()
        {
            _faceShown = true;
            if (_frameFx != null && _faceClip.HasFrames)
                PlayFace(_faceClip, FaceHeight());
        }

        // Shrinking a camera-facing picture toward the camera, by the same factor as its size, keeps it pixel for
        // pixel where it was on screen. So the face is moved just in front of the camera, where no rock or piece
        // can be in the way, and looks the same as if it stood on the caster.
        private void PlayFace(FrameClip clip, float height)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                _frameFx.Play(clip, _center, height, FaceOrder);
                return;
            }
            // The clock's pivot is centered, while the face sprites already extend up from their pivot.
            Vector3 location = _card == ArcanaId.World ? _center + cam.transform.up * (height * 0.25f) : _center;
            Vector3 fromCamera = location - cam.transform.position;
            float depth = Vector3.Dot(fromCamera, cam.transform.forward);
            float shrink = depth > FaceDepth ? FaceDepth / depth : 1f;
            // Held by an anchor parented to the camera, so the Emperor's screen shake moves the face with the
            // view instead of making something this close to the lens jump around.
            if (_faceAnchor == null)
                _faceAnchor = new GameObject("CinematicFaceAnchor").transform;
            _faceAnchor.SetParent(cam.transform, false);
            _faceAnchor.position = cam.transform.position + fromCamera * shrink;
            // The Emperor sits in the middle of the screen (the user's request), not on the caster: its frame's
            // middle goes on the view's centre line. The pivot is a quarter up the frame, so that is a quarter
            // of its height below the centre. Same depth, so the same size.
            if (_card == ArcanaId.Emperor)
                _faceAnchor.position = cam.transform.position + cam.transform.forward * FaceDepth
                    - cam.transform.up * (height * shrink * 0.25f);
            _faceAnchor.gameObject.SetActive(true);
            _frameFx.Play(clip, _faceAnchor.position, height * shrink, FaceOrder, _faceAnchor);
        }

        private void Finish()
        {
            _playing = false;
            _darkRenderer.enabled = false;
            _lightRenderer.enabled = false;
            if (_faceAnchor != null)
                _faceAnchor.gameObject.SetActive(false);
        }

        // Keeps the two layers across the whole view.
        private void FollowCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
                return;
            float height = 2f * QuadDistance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * QuadOverscan;
            Vector3 size = new Vector3(height * cam.aspect, height, 1f);
            Vector3 spot = cam.transform.position + cam.transform.forward * QuadDistance;
            _dark.SetPositionAndRotation(spot, cam.transform.rotation);
            _dark.localScale = size;
            _light.SetPositionAndRotation(spot, cam.transform.rotation);
            _light.localScale = size;
        }

        // One moment of the effect: it rises fast, holds, then fades.
        private void Show(float progress)
        {
            Camera cam = Camera.main;
            Vector3 point = cam != null ? cam.WorldToViewportPoint(_center) : new Vector3(0.5f, 0.5f, 0f);
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float reach = Mathf.Sqrt(aspect * aspect + 1f) * 1.2f;
            float eased = 1f - (1f - progress) * (1f - progress);
            float strength = Mathf.Clamp01(progress / RiseShare) * (1f - Mathf.InverseLerp(FallFrom, 1f, progress));
            bool wave = GraphicsQuality.AnimateUi;
            float grow = wave ? eased * reach : reach * 2f;
            float ringFade = wave ? 1f - Mathf.InverseLerp(0.3f, 0.8f, progress) : 0f;

            switch (_card)
            {
                case ArcanaId.Sun:
                case ArcanaId.Moon:
                case ArcanaId.Emperor:
                case ArcanaId.World:
                {
                    // Dark falls over the whole board, holds while the face plays in front of the caster, and lifts
                    // at the end. A soft glow (warm for the Sun, pale for the Moon) lights the face from behind.
                    float dark = Mathf.Clamp01(progress / RiseShare) * (1f - MotionStyle.InOut(Mathf.InverseLerp(0.85f, 1f, progress)));
                    float darkness = _card == ArcanaId.Moon ? MoonDarkness : _card == ArcanaId.Emperor ? EmperorDarkness : FaceDarkness;
                    ApplyTo(_darkMaterial, Color.black, point, reach * 2f, 0f, dark * darkness, aspect, 0.01f, 0f);
                    float lit = Mathf.InverseLerp(FaceShare, FaceShare + RiseShare, progress)
                        * (1f - Mathf.InverseLerp(0.85f, 1f, progress));
                    float bloom = wave ? FaceGlowRadius * (0.6f + 0.4f * lit) : FaceGlowRadius;
                    Color glowColor = _card == ArcanaId.Moon ? MoonLight : _card == ArcanaId.Emperor ? EmperorRed
                        : _card == ArcanaId.World ? WorldLight : SunLight;
                    float glowStrength = _card == ArcanaId.Emperor ? EmperorGlowStrength : 0.6f;
                    ApplyTo(_lightMaterial, glowColor, FaceMiddle(cam), bloom + MoonGlowSoftness, 0f, lit * glowStrength, aspect,
                        MoonGlowSoftness, 0f);
                    break;
                }
                default:
                    ApplyTo(_lightMaterial, EmperorRed, point, grow, ringFade, strength * 0.7f, aspect, 0.1f, 0f);
                    break;
            }
        }

        private static void ApplyTo(Material material, Color color, Vector3 point, float radius, float ring,
            float strength, float aspect, float soft, float rays)
        {
            material.SetColor(ColorId, color);
            material.SetVector(CenterId, new Vector4(point.x, point.y, 0f, 0f));
            material.SetFloat(RadiusId, radius);
            material.SetFloat(RingGlowId, ring);
            material.SetFloat(StrengthId, strength);
            material.SetFloat(AspectId, aspect);
            material.SetFloat(SoftId, soft);
            material.SetFloat(RaysId, rays);
        }

        private void OnDestroy()
        {
            if (_darkMaterial != null)
                Destroy(_darkMaterial);
            if (_lightMaterial != null)
                Destroy(_lightMaterial);
            if (_quad != null)
                Destroy(_quad);
            // It lives under the camera, not under this object, so it would outlive the match otherwise.
            if (_faceAnchor != null)
                Destroy(_faceAnchor.gameObject);
        }
    }
}
