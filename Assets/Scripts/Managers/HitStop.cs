using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulBind.Managers
{
    /// <summary>
    /// A split-second freeze when a heavy hit lands. It only slows Time.timeScale for a moment, so it is
    /// local presentation: the rules (and the host's snapshots) never look at scaled time. It never
    /// fights the menu pause: if timeScale is already something other than 1, a freeze is skipped.
    /// </summary>
    public static class HitStop
    {
        private const float SlowScale = 0.05f;
        private const float MaxSeconds = 0.18f; // longer freezes feel like lag; above the largest tier (0.15) so nothing is clipped

        private static Runner _runner;
        private static bool _active;
        private static int _generation;
        private static float _until; // real (unscaled) time the freeze ends

        // Domain reload is off, so a stale freeze from the last Play session must be dropped.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _runner = null;
            _active = false;
            _generation = 0;
            _until = 0f;
        }

        /// <summary>Slows time for this many real seconds (at most 0.18). The newest call owns the restore.</summary>
        public static void Freeze(float seconds)
        {
            seconds = Mathf.Min(seconds, MaxSeconds);
            // Reduce motion: a freeze is a sudden stall, so it is skipped entirely.
            if (seconds <= 0f || SoulBind.UI.MotionStyle.ReduceMotion)
                return;
            // Something else (the pause) owns timeScale: leave it alone.
            if (!_active && !Mathf.Approximately(Time.timeScale, 1f))
                return;

            if (_runner == null)
            {
                var go = new GameObject("HitStop") { hideFlags = HideFlags.HideAndDontSave };
                Object.DontDestroyOnLoad(go);
                _runner = go.AddComponent<Runner>();
            }

            _generation++;
            _active = true;
            _until = Time.unscaledTime + seconds;
            Time.timeScale = SlowScale;
        }

        /// <summary>Puts time back right now. Called by the pause, scene changes and shutdown.</summary>
        public static void Cancel()
        {
            if (!_active)
                return;
            _active = false;
            _generation++;
            // Only undo our own change; a pause that set 0 keeps it.
            if (Mathf.Approximately(Time.timeScale, SlowScale))
                Time.timeScale = 1f;
        }

        // Real-time clock for the restore: Update runs even while timeScale is tiny.
        private sealed class Runner : MonoBehaviour
        {
            private void OnEnable()
            {
                SceneManager.sceneUnloaded += OnSceneUnloaded;
                Application.quitting += Cancel;
            }

            private void OnDisable()
            {
                SceneManager.sceneUnloaded -= OnSceneUnloaded;
                Application.quitting -= Cancel;
                Cancel(); // time can never stay frozen
            }

            private void OnDestroy() => Cancel();

            private static void OnSceneUnloaded(Scene scene) => Cancel();

            private void Update()
            {
                if (!_active)
                    return;
                // Only the newest freeze restores time: a later Freeze moves _until forward, so an older
                // one can never end it early.
                if (Time.unscaledTime >= _until)
                    Cancel();
            }
        }
    }
}
