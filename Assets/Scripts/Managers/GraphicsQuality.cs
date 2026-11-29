using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SoulBind.Managers
{
    /// <summary>
    /// Low, Medium or High graphics, picked for the device on first launch (cheap phones get Low,
    /// laptops with built-in graphics get Medium) and changeable from the match Menu. It sets the frame
    /// rate, the render resolution, HDR and post-processing, and tells the map how many effects to make.
    /// The project's settings files are never changed: it works on a copy of the URP asset.
    /// </summary>
    public static class GraphicsQuality
    {
        public enum Tier { Low, Medium, High }

        private const string PrefKey = "graphicsQuality"; // -1 = auto, else (int)Tier
        private const int Auto = -1;
        private const string DisplayModeKey = "graphicsDisplayMode";
        private const string WidthKey = "graphicsWidth";
        private const string HeightKey = "graphicsHeight";
        private const string AspectKey = "graphicsAspect";
        private static readonly string[] AspectNames = { "Any", "16:9", "16:10", "21:9", "4:3" };
        private static readonly float[] Aspects = { 0f, 16f / 9f, 16f / 10f, 21f / 9f, 4f / 3f };
        private static readonly float[] MobileScales = { 0f, 0.7f, 0.85f, 1f };
        private static readonly string[] MobileScaleNames = { "Preset", "70%", "85%", "100%" };
        private static readonly FullScreenMode[] DisplayModes =
            { FullScreenMode.Windowed, FullScreenMode.FullScreenWindow, FullScreenMode.ExclusiveFullScreen };
        private static readonly string[] DisplayNames = { "Windowed", "Borderless", "Fullscreen" };
        private static readonly string[] BloomNames = { "Preset", "Off", "On" };
        private static float _originalExposure;
        private static float _originalBloomIntensity;
        private static bool _originalContrastOverride;
        private static bool _originalSaturationOverride;
        private static Camera _postCamera;
        private static VolumeProfile _postProfile;
        private static Volume _ownedVolume;

        private static UniversalRenderPipelineAsset _original; // the project's asset, never edited
        private static UniversalRenderPipelineAsset _copy;     // the one actually used
        private static RenderPipelineAsset _qualityPipeline;   // the quality level's own slot, put back after Play
        private static int _originalVSync;
        private static int _originalFrameRate;
        private static bool _started;
        private static bool _hosting;

        /// <summary>The tier in use now.</summary>
        public static Tier Current { get; private set; } = Tier.High;

        /// <summary>True when the player left it on Auto (the device decides).</summary>
        public static bool IsAuto => PlayerPrefs.GetInt(PrefKey, Auto) == Auto;

        /// <summary>How many map effects to make (embers, floating rocks), as a share of MapSkin's counts.</summary>
        public static float EffectsScale => Current == Tier.Low ? 0.35f : Current == Tier.Medium ? 0.7f : 1f;

        /// <summary>False on Low: glows hold still instead of pulsing, so the UI is not redrawn every frame.</summary>
        public static bool AnimateUi => Current != Tier.Low;

        /// <summary>The far sky layer: hidden behind the fire sea with the match camera, so only High draws it.</summary>
        public static bool ShowFarLayers => Current == Tier.High;

        /// <summary>A button label such as "Graphics: Auto (Medium)".</summary>
        public static string Label => IsAuto ? "Graphics: Auto (" + Current + ")" : "Graphics: " + Current;

        /// <summary>Just the setting, such as "Auto (Medium)" or "Low", for a row that already says Graphics.</summary>
        public static string ShortLabel => IsAuto ? "Auto (" + Current + ")" : Current.ToString();

        public const string Detail = "Medium uses 70% of map effects and 85% phone resolution. " +
            "High uses 100% and adds the distant sky. Map changes apply next match.";

        public static bool HasDesktopDisplay => !Application.isMobilePlatform;
        private static int DisplayIndex => Mathf.Clamp(PlayerPrefs.GetInt(DisplayModeKey,
            Screen.fullScreenMode == FullScreenMode.Windowed ? 0 : Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen ? 2 : 1), 0, 2);
        private static int AspectIndex => ReadOption(AspectKey, Aspects.Length);
        private static int MobileScale => ReadOption("graphicsMobileScale", MobileScales.Length);
        private static int BloomMode => ReadOption("graphicsBloom", BloomNames.Length);

        public static string DisplayLabel => DisplayNames[DisplayIndex];
        public static string AspectLabel => AspectNames[AspectIndex];
        public static string ResolutionLabel => HasDesktopDisplay
            ? $"{PlayerPrefs.GetInt(WidthKey, Screen.width)} × {PlayerPrefs.GetInt(HeightKey, Screen.height)}"
            : MobileScaleNames[MobileScale];
        public static string BloomLabel => BloomNames[BloomMode];

        public static float Brightness
        {
            get => PlayerPrefs.GetFloat("graphicsBrightness", 0.5f);
            set => SetPostSetting("graphicsBrightness", value);
        }

        public static float Gamma
        {
            get => PlayerPrefs.GetFloat("graphicsGamma", 0.5f);
            set => SetPostSetting("graphicsGamma", value);
        }

        private static int ReadOption(string key, int count) => Mathf.Clamp(PlayerPrefs.GetInt(key, 0), 0, count - 1);

        private static void SetPostSetting(string key, float value)
        {
            PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));
            ApplyCamera();
        }

        public static void CycleBloom()
        {
            PlayerPrefs.SetInt("graphicsBloom", (BloomMode + 1) % BloomNames.Length);
            ApplyPipeline(Application.isMobilePlatform);
            ApplyCamera();
        }

        public static void CycleDisplay()
        {
            PlayerPrefs.SetInt(DisplayModeKey, (DisplayIndex + 1) % DisplayModes.Length);
            ApplyDisplay();
        }

        public static void CycleAspect()
        {
            for (int offset = 1; offset < Aspects.Length; offset++)
            {
                int next = (AspectIndex + offset) % Aspects.Length;
                List<Vector2Int> sizes = DisplaySizes(next);
                if (sizes.Count == 0)
                    continue;
                PlayerPrefs.SetInt(AspectKey, next);
                SetResolution(sizes[sizes.Count - 1]);
                return;
            }
        }

        public static void CycleResolution()
        {
            if (!HasDesktopDisplay)
            {
                PlayerPrefs.SetInt("graphicsMobileScale", (MobileScale + 1) % MobileScales.Length);
                ApplyPipeline(true);
                return;
            }

            List<Vector2Int> sizes = DisplaySizes(AspectIndex);
            if (sizes.Count == 0)
                return;
            var current = new Vector2Int(PlayerPrefs.GetInt(WidthKey, Screen.width),
                PlayerPrefs.GetInt(HeightKey, Screen.height));
            SetResolution(sizes[(sizes.IndexOf(current) + 1) % sizes.Count]);
        }

        private static List<Vector2Int> DisplaySizes(int aspect)
        {
            var sizes = new List<Vector2Int>();
            foreach (Resolution resolution in Screen.resolutions)
            {
                if (aspect != 0 && Mathf.Abs((float)resolution.width / resolution.height - Aspects[aspect]) > 0.065f)
                    continue;
                var size = new Vector2Int(resolution.width, resolution.height);
                if (!sizes.Contains(size))
                    sizes.Add(size);
            }
            return sizes;
        }

        private static void SetResolution(Vector2Int size)
        {
            PlayerPrefs.SetInt(WidthKey, size.x);
            PlayerPrefs.SetInt(HeightKey, size.y);
            ApplyDisplay();
        }

        private static void ApplyDisplay()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer)
                return;
            FullScreenMode mode = DisplayModes[DisplayIndex];
            var size = new Vector2Int(PlayerPrefs.GetInt(WidthKey, Screen.width),
                PlayerPrefs.GetInt(HeightKey, Screen.height));
            if (mode == FullScreenMode.ExclusiveFullScreen && !DisplaySizes(0).Contains(size))
            {
                Resolution native = Screen.currentResolution;
                size = new Vector2Int(native.width, native.height);
            }
            Screen.SetResolution(size.x, size.y, mode);
        }

        // ---------- Starting ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Start()
        {
            if (_started)
                return;
            _started = true;
            _qualityPipeline = QualitySettings.renderPipeline;
            _original = _qualityPipeline as UniversalRenderPipelineAsset;
            if (_original == null)
                _original = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            _originalVSync = QualitySettings.vSyncCount;
            _originalFrameRate = Application.targetFrameRate;
            SceneManager.sceneLoaded += OnSceneLoaded;
            // In the editor, put everything back when Play stops.
            Application.quitting += Restore;
            if (PlayerPrefs.HasKey(WidthKey) || PlayerPrefs.HasKey(DisplayModeKey))
                ApplyDisplay();
            Apply();
        }

        // Domain reload may be off in the editor: start fresh on every Play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _started = false;
            _hosting = false;
            _copy = null;
            _postCamera = null;
            _postProfile = null;
            _ownedVolume = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Application.quitting -= Restore;
        }

        // A new scene brings new cameras, so set them up for the current level again.
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ApplyCamera();

        // ---------- Changing ----------

        /// <summary>Auto, Low, Medium, High, then Auto again. Saved for next time.</summary>
        public static void Cycle()
        {
            int saved = PlayerPrefs.GetInt(PrefKey, Auto);
            int next = saved >= (int)Tier.High ? Auto : saved + 1;
            PlayerPrefs.SetInt(PrefKey, next);
            PlayerPrefs.Save();
            Apply();
        }

        /// <summary>Works out the tier and applies it. Map effect counts change from the next match.</summary>
        public static void Apply()
        {
            int saved = PlayerPrefs.GetInt(PrefKey, Auto);
            Current = saved == Auto ? Detect() : (Tier)Mathf.Clamp(saved, 0, 2);
            bool phone = Application.isMobilePlatform;

            ApplyFrameRate(phone);

            ApplyPipeline(phone);
            ApplyCamera();
            Debug.Log("[GQ] Graphics " + Label + ", " + SystemInfo.systemMemorySize + " MB RAM, "
                + SystemInfo.graphicsMemorySize + " MB video, " + SystemInfo.processorCount + " cores.");
        }

        // Phones: a fixed frame rate saves battery and heat. A turn-based game reads fine at 30.
        // Computers: follow the screen's refresh (vSync), or every other refresh on Low.
        // Exception: while this device hosts an online match, Low runs at 60 with vSync off. The host
        // handles every command and sends every snapshot once per frame, so at 30 fps its frame time
        // (33 ms, often more) is added to every player's delay.
        private static void ApplyFrameRate(bool phone)
        {
            bool hostBoost = _hosting && Current == Tier.Low;
            if (phone)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = Current == Tier.Low && !hostBoost ? 30 : 60;
            }
            else if (hostBoost)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 60;
            }
            else
            {
                QualitySettings.vSyncCount = Current == Tier.Low ? 2 : 1;
                Application.targetFrameRate = -1;
            }
        }

        /// <summary>
        /// Called by NetworkMatch on the host when the online match starts and stops. On Low it switches the
        /// frame rate to 60 while hosting and back afterwards.
        /// </summary>
        public static void SetHosting(bool hosting)
        {
            if (_hosting == hosting)
                return;
            _hosting = hosting;
            if (_started)
                ApplyFrameRate(Application.isMobilePlatform);
        }

        // Cheap phones: 3 GB of memory or less, or 4 cores or fewer. Laptops with built-in graphics
        // (little video memory of their own) or 8 GB of memory or less: Medium.
        private static Tier Detect()
        {
            int ram = SystemInfo.systemMemorySize;
            if (Application.isMobilePlatform)
            {
                if (ram <= 3072 || SystemInfo.processorCount <= 4)
                    return Tier.Low;
                return ram <= 6144 ? Tier.Medium : Tier.High;
            }
            if (SystemInfo.graphicsMemorySize < 2048 || ram <= 8192)
                return Tier.Medium;
            return Tier.High;
        }

        // Fewer pixels to draw is the biggest saving on a phone. The HUD text stays sharp: it is drawn
        // at full resolution on top.
        private static void ApplyPipeline(bool phone)
        {
            if (_original == null)
                return;
            if (_copy == null)
            {
                _copy = Object.Instantiate(_original);
                _copy.name = _original.name + " (runtime)";
            }

            float scale;
            if (Current == Tier.Low)
                scale = phone ? 0.7f : 0.85f;
            else if (Current == Tier.Medium)
                scale = phone ? 0.85f : 1f;
            else
                scale = 1f;
            _copy.renderScale = phone && MobileScale != 0 ? MobileScales[MobileScale] : scale;
            _copy.supportsHDR = (Current != Tier.Low || BloomMode == 2) && _original.supportsHDR;
            _copy.msaaSampleCount = 1; // pixel art needs no anti-aliasing
            _copy.shadowDistance = Current == Tier.Low ? 0f : _original.shadowDistance;
            QualitySettings.renderPipeline = _copy;
        }

        // Use runtime profiles so adjustments never edit the scene's artwork settings.
        private static void ApplyCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
                return;
            cam.allowMSAA = false;
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            if (data == null)
                return;

            if (_postCamera != cam)
            {
                ReleasePostProfile();
                _postCamera = cam;
                Volume sceneVolume = null;
                foreach (Volume volume in Object.FindObjectsByType<Volume>())
                    if (volume.isGlobal && volume.sharedProfile != null &&
                        (data.volumeLayerMask.value & (1 << volume.gameObject.layer)) != 0 &&
                        (sceneVolume == null || volume.priority > sceneVolume.priority))
                        sceneVolume = volume;
                if (sceneVolume == null)
                {
                    var volumeObject = new GameObject("Display Adjustments");
                    volumeObject.transform.SetParent(cam.transform, false);
                    data.volumeLayerMask = data.volumeLayerMask.value | 1;
                    _ownedVolume = volumeObject.AddComponent<Volume>();
                    _ownedVolume.isGlobal = true;
                    _ownedVolume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
                    sceneVolume = _ownedVolume;
                }
                else
                {
                    _ownedVolume = null;
                }
                _postProfile = sceneVolume.profile;
                bool hasColors = _postProfile.TryGet(out ColorAdjustments exposure);
                _originalExposure = hasColors ? exposure.postExposure.value : 0f;
                _originalContrastOverride = hasColors && exposure.contrast.overrideState;
                _originalSaturationOverride = hasColors && exposure.saturation.overrideState;
                _originalBloomIntensity = _postProfile.TryGet(out Bloom bloom) ? bloom.intensity.value : 0f;
            }

            bool adjust = Brightness != 0.5f || Gamma != 0.5f;
            bool useBloom = BloomMode == 2 || (BloomMode == 0 && Current != Tier.Low);
            data.renderPostProcessing = _ownedVolume != null ? adjust
                : Current != Tier.Low || adjust || useBloom;
            if (!_postProfile.TryGet(out ColorAdjustments colors))
                colors = _postProfile.Add<ColorAdjustments>();
            colors.postExposure.Override((Current == Tier.Low ? 0f : _originalExposure) + (Brightness - 0.5f) * 2f);
            colors.contrast.overrideState = Current != Tier.Low && _originalContrastOverride;
            colors.saturation.overrideState = Current != Tier.Low && _originalSaturationOverride;

            if (!_postProfile.TryGet(out LiftGammaGain grading))
                grading = _postProfile.Add<LiftGammaGain>();
            grading.gamma.Override(new Vector4(1f, 1f, 1f, (Gamma - 0.5f) * 0.7f));

            if (_postProfile.TryGet(out Bloom effect))
                effect.intensity.Override(useBloom ? _originalBloomIntensity : 0f);
        }

        private static void ReleasePostProfile()
        {
            if (_postProfile == null)
                return;
            foreach (VolumeComponent component in _postProfile.components)
                Object.Destroy(component);
            Object.Destroy(_postProfile);
            _postProfile = null;
        }

        // Puts the project's own settings back, so Play mode never leaves them changed.
        private static void Restore()
        {
            ReleasePostProfile();
            QualitySettings.renderPipeline = _qualityPipeline;
            QualitySettings.vSyncCount = _originalVSync;
            Application.targetFrameRate = _originalFrameRate;
        }
    }
}
