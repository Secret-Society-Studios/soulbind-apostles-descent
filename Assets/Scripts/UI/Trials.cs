using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulBind.UI
{
    /// <summary>
    /// Switches for visual trials that only run in the cloned DebugScene, so the real match is never touched.
    /// See Docs/Features/debug-smoke-trial.md.
    /// </summary>
    internal static class Trials
    {
        private const string DebugSceneName = "DebugScene";

        // 0 = not checked for this scene yet, 1 = off, 2 = on.
        private static int _state;

        /// <summary>Smoke under the Apostle, one preview for hover/hold/drag, smoke preview auras.</summary>
        public static bool SmokeLook
        {
            get
            {
                if (_state == 0)
                    _state = SceneManager.GetActiveScene().name == DebugSceneName ? 2 : 1;
                return _state == 2;
            }
        }

        // Domain reload is off, so the cached answer must be dropped on entering play mode and on every
        // scene switch, or it would carry over from the previous scene.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            _state = 0;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            SceneManager.activeSceneChanged += OnSceneChanged;
        }

        private static void OnSceneChanged(Scene from, Scene to) => _state = 0;
    }
}
