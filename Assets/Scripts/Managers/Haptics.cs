using UnityEngine;

namespace SoulBind.Managers
{
    /// <summary>
    /// Short phone vibrations for hits and for the start of your turn. Does nothing outside Android, and
    /// nothing when the player turned Vibration off in Settings.
    /// </summary>
    public static class Haptics
    {
        private const string Key = "vibration";

        /// <summary>Whether vibration is on. On unless the player turned it off.</summary>
        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(Key, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Vibrates the phone for this many milliseconds.</summary>
        public static void Pulse(int milliseconds)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Enabled || milliseconds <= 0)
                return;
            if (!TryNativePulse(milliseconds))
            {
                // Handheld.Vibrate() must stay in the code: Unity only adds the android.permission.VIBRATE
                // entry to the manifest when it sees this call, and the native route above needs that
                // permission too. It is also the fallback when the Java call fails.
                Handheld.Vibrate();
            }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject _vibrator;
        private static AndroidJavaClass _effectClass;
        private static int _apiLevel;
        private static bool _ready;

        // Forgets the cached Java objects on every Play, since domain reload is off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _vibrator = null;
            _effectClass = null;
            _ready = false;
        }

        private static bool TryNativePulse(int milliseconds)
        {
            try
            {
                if (!_ready)
                {
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    {
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                        _apiLevel = version.GetStatic<int>("SDK_INT");
                    }
                    if (_apiLevel >= 26)
                        _effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                    _ready = true;
                }
                if (_vibrator == null)
                    return false;
                if (_apiLevel >= 26 && _effectClass != null)
                {
                    int amplitude = _effectClass.GetStatic<int>("DEFAULT_AMPLITUDE");
                    using (AndroidJavaObject effect = _effectClass.CallStatic<AndroidJavaObject>(
                               "createOneShot", (long)milliseconds, amplitude))
                        _vibrator.Call("vibrate", effect);
                }
                else
                    _vibrator.Call("vibrate", (long)milliseconds);
                return true;
            }
            catch (System.Exception)
            {
                return false;
            }
        }
#endif
    }
}
