using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace SoulBind.UI
{
    /// <summary>
    /// One opening canvas crossfades the Made with Unity badge and the studio art over the main menu.
    /// A tap, click or key skips it.
    /// </summary>
    public sealed class StudioIntro : MonoBehaviour
    {
        private const int SortOrder = 1000;     // above every menu canvas
        private const float UnityHold = 1.5f;

        private static bool _played;

        private Image _background;
        private Color _studioBackground;
        private Image _unityLogo;
        private float _unityTime;
        private float _videoWaitTime;
        private Image _logo;
        private RawImage _screen;
        private VideoPlayer _video;
        private RenderTexture _texture;
        private float _time;
        private float _length;
        private float _fadeSeconds;
        private float _exitTime;
        private float _exitStartAlpha;
        private float _exitUnityAlpha;
        private Color _exitBackground;
        private bool _ending;

        // Runs again on every Play, even with domain reload turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _played = false;
            Showing = false;
        }

        /// <summary>True while the opening is on screen.</summary>
        public static bool Showing { get; private set; }

        /// <summary>Shows the opening the first time the main menu loads; later visits skip it.</summary>
        public static void PlayOnce()
        {
            if (_played)
                return;
            _played = true;

            UiSkin skin = UiSkin.Current;
            if (skin == null || (skin.StudioVideo == null && skin.StudioLogo == null))
                return;

            var go = new GameObject("StudioIntro", typeof(RectTransform));
            Showing = true;
            go.AddComponent<StudioIntro>().Build(skin);
        }

        // Builds a full-screen canvas with the video or the logo on a solid background.
        private void Build(UiSkin skin)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortOrder;
            _fadeSeconds = Mathf.Max(0.05f, skin.StudioFadeSeconds);
            gameObject.AddComponent<GraphicRaycaster>(); // swallows taps meant for the menu

            _background = (Image)CreateChild("Background").AddComponent(typeof(Image));
            _studioBackground = skin.StudioBackground;
            _background.color = _studioBackground;

            if (skin.UnitySplashLogo != null)
            {
                _unityLogo = CreateChild("MadeWithUnity").AddComponent<Image>();
                _unityLogo.sprite = skin.UnitySplashLogo;
                _unityLogo.preserveAspect = true;
                _unityLogo.raycastTarget = false;
                _unityLogo.rectTransform.anchorMin = new Vector2(0.32f, 0.32f);
                _unityLogo.rectTransform.anchorMax = new Vector2(0.68f, 0.68f);
                _background.color = Color.white;
            }

            if (skin.StudioVideo != null)
                BuildVideo(skin.StudioVideo);
            else
                BuildLogo(skin);
        }

        // Plays the clip into a RawImage that fills the screen.
        private void BuildVideo(VideoClip clip)
        {
            _texture = new RenderTexture((int)clip.width, (int)clip.height, 0);
            _screen = (RawImage)CreateChild("Video").AddComponent(typeof(RawImage));
            _screen.texture = _texture;
            _screen.raycastTarget = false;
            var fitter = _screen.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = clip.width / Mathf.Max(1f, clip.height);

            _video = gameObject.AddComponent<VideoPlayer>();
            _video.playOnAwake = false;
            _video.clip = clip;
            _video.renderMode = VideoRenderMode.RenderTexture;
            _video.targetTexture = _texture;
            _video.audioOutputMode = VideoAudioOutputMode.Direct;
            _video.loopPointReached += _ => BeginFadeOut();
            _video.errorReceived += (_, message) =>
            {
                Debug.LogWarning("Studio intro video: " + message, this);
                BeginFadeOut();
            };
            _video.waitForFirstFrame = true;
            _video.Prepare();
            _length = float.MaxValue; // the video ends it
            SetContentAlpha(0f);
        }

        // Shows the logo in the middle, fading in and out over StudioSeconds.
        private void BuildLogo(UiSkin skin)
        {
            _logo = (Image)CreateChild("Logo").AddComponent(typeof(Image));
            _logo.sprite = skin.StudioLogo;
            _logo.preserveAspect = true;
            _logo.raycastTarget = false;
            var rect = (RectTransform)_logo.transform;
            rect.anchorMin = new Vector2(0.25f, 0.25f);
            rect.anchorMax = new Vector2(0.75f, 0.75f);
            _length = Mathf.Max(skin.StudioSeconds, 2f * _fadeSeconds);
            SetContentAlpha(0f);
        }

        private void Update()
        {
            if (!_ending && WasSkipPressed())
                BeginFadeOut();
            if (_ending)
            {
                // Hold the backdrop at its current opacity while the artwork fades away.
                _exitTime += Time.unscaledDeltaTime;
                float remaining = 1f - MotionStyle.InOut(_exitTime / _fadeSeconds);
                SetContentAlpha(_exitStartAlpha * remaining);
                SetUnityAlpha(_exitUnityAlpha * remaining);
                Color background = _exitBackground;
                background.a *= remaining;
                _background.color = background;
                if (_exitTime >= _fadeSeconds)
                    Finish();
                return;
            }
            if (_unityLogo != null && _unityTime < UnityHold)
            {
                _unityTime += Time.unscaledDeltaTime;
                return;
            }
            if (_video != null && !_video.isPlaying)
            {
                if (_video.isPrepared)
                    _video.Play();
                _videoWaitTime += Time.unscaledDeltaTime;
                if (_videoWaitTime >= 5f)
                    BeginFadeOut();
                return;
            }

            _time += Time.unscaledDeltaTime;
            float blend = MotionStyle.InOut(_time / _fadeSeconds);
            SetContentAlpha(blend);
            if (_unityLogo != null)
            {
                SetUnityAlpha(1f - blend);
                _background.color = Color.Lerp(Color.white, _studioBackground, blend);
            }
            if (_logo != null && _time >= _length - _fadeSeconds)
                BeginFadeOut();
        }

        private void BeginFadeOut()
        {
            if (_ending) return;
            _ending = true;
            _exitTime = 0f;
            Graphic content = _logo != null ? (Graphic)_logo : _screen;
            // Skipping during fade-in continues from the current opacity without flashing.
            _exitStartAlpha = content != null ? content.color.a : 0f;
            _exitUnityAlpha = _unityLogo != null ? _unityLogo.color.a : 0f;
            _exitBackground = _background.color;
            // Hold the last video frame while fading, instead of flashing an empty texture.
            if (_video != null) _video.Pause();
        }

        // Any tap, click or key skips the opening.
        private static bool WasSkipPressed()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                return true;
            Touchscreen touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
                return true;
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard.anyKey.wasPressedThisFrame;
        }

        // Fade either content type over the chosen solid studio background.
        private void SetContentAlpha(float alpha)
        {
            Graphic content = _logo != null ? (Graphic)_logo : _screen;
            if (content == null) return;
            Color color = content.color;
            color.a = alpha;
            content.color = color;
        }

        private void SetUnityAlpha(float alpha)
        {
            if (_unityLogo != null)
                _unityLogo.color = new Color(1f, 1f, 1f, alpha);
        }

        // Removes the opening and frees the video texture.
        private void Finish()
        {
            if (_video != null)
                _video.Stop();
            if (_texture != null)
            {
                _texture.Release();
                Destroy(_texture);
                _texture = null;
            }
            Showing = false;
            Destroy(gameObject);
        }

        // A child that fills the canvas.
        private GameObject CreateChild(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return go;
        }
    }
}
