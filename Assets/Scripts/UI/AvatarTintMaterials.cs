using UnityEngine;

namespace SoulBind.UI
{
    /// <summary>
    /// Shared materials for the selective seat tint (grey pixels take the full seat colour, painted
    /// pixels such as the purple Corruption art keep a light one). Null when the shader is missing
    /// or unsupported, so callers fall back to a plain tint.
    /// </summary>
    public static class AvatarTintMaterials
    {
        private static Material _sprite, _ui;
        private static bool _madeSprite, _madeUi;

        // Drop the references only; the materials die with the play session and nothing else owns them.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _sprite = null;
            _ui = null;
            _madeSprite = false;
            _madeUi = false;
        }

        /// <summary>Material for the board's SpriteRenderer, or null.</summary>
        public static Material Sprite(AvatarSkin skin)
        {
            if (!_madeSprite)
            {
                _madeSprite = true;
                _sprite = Make("Shaders/AvatarSeatTint", "AvatarSeatTint (shared)");
            }
            Refresh(skin);
            return _sprite;
        }

        /// <summary>Material for the HUD portrait Image, or null.</summary>
        public static Material Ui(AvatarSkin skin)
        {
            if (!_madeUi)
            {
                _madeUi = true;
                _ui = Make("Shaders/AvatarSeatTintUI", "AvatarSeatTintUI (shared)");
            }
            Refresh(skin);
            return _ui;
        }

        // The global is read by both shaders; set it again on each request so slider changes
        // are picked up when a match restarts.
        private static void Refresh(AvatarSkin skin)
        {
            if (skin != null)
                Shader.SetGlobalFloat("_PaintedTint", skin.PaintedTintFraction);
        }

        private static Material Make(string path, string name)
        {
            Shader shader = Resources.Load<Shader>(path);
            if (shader == null || !shader.isSupported)
                return null;
            return new Material(shader) { name = name };
        }
    }
}
