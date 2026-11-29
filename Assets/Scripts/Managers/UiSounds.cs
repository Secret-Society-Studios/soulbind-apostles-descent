using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SoulBind.Managers
{
    /// <summary>
    /// The small interface sounds: button click and hover, popups opening and closing, a refused action.
    /// Each one goes through GameAudio.PlaySfx, so the Sounds volume applies, and stays silent when its
    /// slot in the SoundLibrary is empty.
    /// </summary>
    public static class UiSounds
    {
        private const float HoverGap = 0.06f;      // sweeping across buttons must not rattle
        private const float NotAllowedGap = 0.25f; // repeated taps on a dimmed card must not buzz every frame

        private static float _lastHover = -10f;
        private static float _lastNotAllowed = -10f;

        // Unity keeps statics between Plays when domain reload is off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _lastHover = -10f;
            _lastNotAllowed = -10f;
        }

        public static void Click() => Play(Library != null ? Library.ButtonClick : null);

        public static void Hover()
        {
            if (Application.isMobilePlatform || Time.unscaledTime - _lastHover < HoverGap)
                return;
            _lastHover = Time.unscaledTime;
            Play(Library != null ? Library.ButtonHover : null);
        }

        public static void PopupOpen() => Play(Library != null ? Library.PopupOpen : null);

        public static void PopupClose() => Play(Library != null ? Library.PopupClose : null);

        public static void NotAllowed()
        {
            if (Time.unscaledTime - _lastNotAllowed < NotAllowedGap)
                return;
            _lastNotAllowed = Time.unscaledTime;
            Play(Library != null ? Library.NotAllowed : null);
        }

        /// <summary>
        /// Stops a button from making the click and hover sounds, for buttons whose result already plays
        /// a sound of its own (a popup opening or closing). Safe to call before or after the button is styled.
        /// </summary>
        public static void Mute(Button button)
        {
            if (button != null && button.GetComponent<QuietButton>() == null)
                button.gameObject.AddComponent<QuietButton>();
        }

        private static SoundLibrary Library => SoundLibrary.Current;

        private static void Play(AudioClip clip)
        {
            if (clip != null)
                GameAudio.PlaySfx(clip);
        }

        /// <summary>Marker: this button plays its own sound, so it gets no click or hover sound.</summary>
        public sealed class QuietButton : MonoBehaviour
        {
        }

        /// <summary>
        /// Added once to every styled button by UiKit.StyleButton. Restyling a button (the settings tabs do
        /// it on every page change) finds this component and adds nothing, so a click never plays twice.
        /// </summary>
        public sealed class ButtonSound : MonoBehaviour, IPointerEnterHandler
        {
            private Button _button;

            /// <summary>Adds the sound to a button the first time it is styled.</summary>
            public static void Attach(Button button)
            {
                if (button == null || button.GetComponent<ButtonSound>() != null)
                    return;
                ButtonSound sound = button.gameObject.AddComponent<ButtonSound>();
                sound._button = button;
                button.onClick.AddListener(sound.OnClicked);
            }

            private void OnClicked()
            {
                if (GetComponent<QuietButton>() == null)
                    Click();
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (_button != null && _button.IsInteractable() && GetComponent<QuietButton>() == null)
                    Hover();
            }
        }
    }
}
