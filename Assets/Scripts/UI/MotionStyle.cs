using UnityEngine;

namespace SoulBind.UI
{
    /// <summary>
    /// The game's motion style: one speed for every animation, the screen-shake switch, and the easing
    /// curves. Heavy, deliberate motion: things ease in and out, never bounce or overshoot.
    /// MatchController sets Speed and ScreenShake from its Inspector.
    /// </summary>
    public static class MotionStyle
    {
        /// <summary>1 = normal. 2 = twice as fast. Every animation's time is divided by it.</summary>
        /// <summary>
        /// The Inspector's animationSpeed (MatchController writes it) multiplied by the player's Game speed pick.
        /// Folding the setting into the getter means every view that already reads Speed follows it, and the
        /// Inspector value is still the base the player's choice scales.
        /// </summary>
        public static float Speed
        {
            get => _baseSpeed * GameSpeedAnim;
            set => _baseSpeed = value;
        }

        private static float _baseSpeed = 1f;

        private const string GameSpeedKey = "gameSpeed";
        private static int _gameSpeed = -1; // -1 = not read yet, else 0 Normal, 1 Fast, 2 Fastest
        private static readonly float[] BotDelayScales = { 1f, 0.6f, 0.35f };
        private static readonly float[] AnimScales = { 1f, 1.25f, 1.5f };
        public static readonly string[] GameSpeedNames = { "Normal", "Fast", "Fastest" };

        /// <summary>The player's Game speed: 0 Normal, 1 Fast, 2 Fastest. Saved in PlayerPrefs (gameSpeed).</summary>
        public static int GameSpeed
        {
            get
            {
                if (_gameSpeed < 0)
                    _gameSpeed = Mathf.Clamp(PlayerPrefs.GetInt(GameSpeedKey, 0), 0, 2);
                return _gameSpeed;
            }
            set
            {
                _gameSpeed = Mathf.Clamp(value, 0, 2);
                PlayerPrefs.SetInt(GameSpeedKey, _gameSpeed);
            }
        }

        /// <summary>Multiplies the bots' thinking pauses: 1.0 / 0.6 / 0.35. Shorter is faster.</summary>
        public static float BotDelayScale => BotDelayScales[GameSpeed];

        /// <summary>Multiplies animation speed: 1.0 / 1.25 / 1.5. Already part of Speed.</summary>
        public static float GameSpeedAnim => AnimScales[GameSpeed];

        private const string ShakeKey = "shakeStrength";
        private const string LegacyShakeKey = "screenShake"; // the old on/off switch, if one was ever saved
        private const float DefaultShake = 0.8f;            // below full, as the accessibility advice says
        private static float _shakeStrength = -1f;          // -1 = not read from PlayerPrefs yet

        // Domain reload is off: forget the cached value so a new Play session reads the saved one.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _shakeStrength = -1f;
            _gameSpeed = -1;
            _baseSpeed = 1f;
            ShakeAllowed = true;
            _reduceFlashing = -1;
            _reduceMotion = -1;
        }

        private const string ReduceFlashingKey = "reduceFlashing";
        private static int _reduceFlashing = -1; // -1 = not read yet, else 0 or 1

        /// <summary>
        /// Accessibility: when on, the white hit blink becomes a soft red tint, the screen-edge flash is skipped
        /// and the slash arc is dimmed. Off by default. Saved in PlayerPrefs (reduceFlashing).
        /// </summary>
        public static bool ReduceFlashing
        {
            get
            {
                if (_reduceFlashing < 0)
                    _reduceFlashing = PlayerPrefs.GetInt(ReduceFlashingKey, 0) != 0 ? 1 : 0;
                return _reduceFlashing == 1;
            }
            set
            {
                _reduceFlashing = value ? 1 : 0;
                PlayerPrefs.SetInt(ReduceFlashingKey, _reduceFlashing);
            }
        }

        private const string ReduceMotionKey = "reduceMotion";
        private static int _reduceMotion = -1; // -1 = not read yet, else 0 or 1

        /// <summary>
        /// Accessibility: when on, idle loops (menu drift, embers), screen shake, hit-stop, bouncing numbers and the
        /// time-stop wave are switched off or cut to a plain fade. Separate from ReduceFlashing, which is about
        /// brightness. Off by default. Saved in PlayerPrefs (reduceMotion). Other views just read this.
        /// </summary>
        public static bool ReduceMotion
        {
            get
            {
                if (_reduceMotion < 0)
                    _reduceMotion = PlayerPrefs.GetInt(ReduceMotionKey, 0) != 0 ? 1 : 0;
                return _reduceMotion == 1;
            }
            set
            {
                _reduceMotion = value ? 1 : 0;
                PlayerPrefs.SetInt(ReduceMotionKey, _reduceMotion);
            }
        }

        /// <summary>The player's screen-shake setting, 0 (off) to 1. Saved in PlayerPrefs.</summary>
        public static float ShakeStrength
        {
            get
            {
                if (_shakeStrength < 0f)
                {
                    // An old "off" becomes 0%; anything else gets the default.
                    _shakeStrength = PlayerPrefs.HasKey(ShakeKey) ? Mathf.Clamp01(PlayerPrefs.GetFloat(ShakeKey))
                        : PlayerPrefs.HasKey(LegacyShakeKey) && PlayerPrefs.GetInt(LegacyShakeKey) == 0 ? 0f
                        : DefaultShake;
                }
                return _shakeStrength;
            }
            set
            {
                _shakeStrength = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(ShakeKey, _shakeStrength);
            }
        }

        /// <summary>The Inspector's master switch (MatchController). False forces shake off whatever the slider says.</summary>
        public static bool ShakeAllowed { get; set; } = true;

        /// <summary>The strength the effects actually use: the slider, or 0 when the Inspector switch is off or Reduce motion is on.</summary>
        public static float AppliedShake => ShakeAllowed && !ReduceMotion ? ShakeStrength : 0f;

        /// <summary>True while any screen shake is on. Setting it only moves the Inspector switch.</summary>
        public static bool ScreenShake
        {
            get => AppliedShake > 0f;
            set => ShakeAllowed = value;
        }

        /// <summary>Real seconds for an animation designed to take this long at normal speed.</summary>
        public static float Seconds(float designed) => designed / Mathf.Max(0.1f, Speed);

        /// <summary>Starts and ends gently (smootherstep).</summary>
        public static float InOut(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        /// <summary>Starts fast, settles slowly.</summary>
        public static float Out(float t)
        {
            t = 1f - Mathf.Clamp01(t);
            return 1f - t * t * t;
        }

        /// <summary>Starts slowly, ends fast (a fall, a strike).</summary>
        public static float In(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t;
        }

        // Soft round glow, white with alpha fading to the edge: tinted for embers, auras and smoke.
        private static Sprite _glow;
        private static Sprite _smoke;
        private static Sprite _vignette;
        private static Sprite _ring;

        /// <summary>A soft glowing ring (brightest at 60% of the radius, clear in the middle): for halos around pieces.</summary>
        public static Sprite Ring
        {
            get
            {
                if (_ring != null)
                    return _ring;
                const int size = 128;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "Ring"
                };
                var pixels = new Color32[size * size];
                float half = size / 2f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f - half) / half;
                        float dy = (y + 0.5f - half) / half;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Exp(-((d - 0.6f) / 0.14f) * ((d - 0.6f) / 0.14f));
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                    }
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                _ring = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
                return _ring;
            }
        }

        public static Sprite Glow
        {
            get
            {
                if (_glow == null)
                    _glow = MakeRadial(128, 0f, 1f, 2f, "Glow");
                return _glow;
            }
        }

        public static Sprite Smoke
        {
            get
            {
                if (_smoke == null)
                    _smoke = MakeRadial(64, 0f, 0.77f, 1.45f, "Smoke", edgeNoise: 0.42f);
                return _smoke;
            }
        }

        /// <summary>Clear in the middle, dark at the edges: for the strike's dark pulse.</summary>
        public static Sprite Vignette
        {
            get
            {
                if (_vignette == null)
                    _vignette = MakeRadial(256, 0.45f, 1.05f, 1.6f, "Vignette", true);
                return _vignette;
            }
        }

        // A radial gradient: alpha 1 at the centre fading to 0 between inner and outer (in radii),
        // or the reverse when inverted.
        private static Sprite MakeRadial(int size, float inner, float outer, float power, string name,
            bool inverted = false, float edgeNoise = 0f)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = name
            };
            var pixels = new Color32[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (edgeNoise > 0f)
                        d += (Mathf.PerlinNoise(5f + dx * 2f, 5f + dy * 2f) - 0.5f) * edgeNoise;
                    float a = 1f - Mathf.Clamp01((d - inner) / (outer - inner));
                    a = Mathf.Pow(a, power);
                    if (inverted)
                        a = 1f - a;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
