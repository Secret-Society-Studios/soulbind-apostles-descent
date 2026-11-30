using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// Scales a sliced pixel-art button so its art is exactly as tall as the button.
    /// The button frames are 16 px tall with details (the gold studs) in the middle rows. A 9-slice stretches the
    /// middle rows to fill a taller button, which turned the studs into tall bars. Matching the art's height to the
    /// rect means only the middle columns stretch, sideways, and every art pixel stays square.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class PixelArtFit : MonoBehaviour
    {
        private Image _image;

        /// <summary>
        /// Largest size one art pixel may be drawn at, in canvas units (0 = no cap). A big square icon button would
        /// otherwise draw its 16 px art at 6x, so the frame took over the button. When capped, the art no longer
        /// fills the height and its middle rows stretch, which is fine for frames without studs.
        /// </summary>
        public float MaxPixelScale;

        private void OnEnable() => Apply();

        private void OnRectTransformDimensionsChange() => Apply();

        public void Apply()
        {
            if (_image == null)
                _image = GetComponent<Image>();
            Sprite sprite = _image != null ? _image.sprite : null;
            float height = ((RectTransform)transform).rect.height;
            if (sprite == null || height <= 0f)
                return;
            Canvas canvas = _image.canvas;
            float referencePpu = canvas != null ? canvas.referencePixelsPerUnit : 100f;
            // A sliced Image draws its borders at border / (sprite PPU / canvas reference PPU * multiplier).
            float multiplier = sprite.rect.height / (height * sprite.pixelsPerUnit / referencePpu);
            // One art pixel is drawn at referencePpu / (sprite PPU * multiplier) canvas units; keep that under the cap.
            if (MaxPixelScale > 0f)
                multiplier = Mathf.Max(multiplier, referencePpu / (MaxPixelScale * sprite.pixelsPerUnit));
            // Snap to a whole number of screen pixels per art pixel so edges do not shimmer. Only when that stays
            // within 15% of the exact fit, otherwise the frame's studs would stretch; then the exact value is kept.
            float screenScale = canvas != null ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f;
            float artPixel = referencePpu / (sprite.pixelsPerUnit * multiplier) * screenScale; // screen px per art px
            float whole = Mathf.Max(1f, Mathf.Round(artPixel));
            if (Mathf.Abs(whole - artPixel) / artPixel <= 0.15f)
                multiplier = referencePpu * screenScale / (sprite.pixelsPerUnit * whole);
            if (!Mathf.Approximately(_image.pixelsPerUnitMultiplier, multiplier))
                _image.pixelsPerUnitMultiplier = multiplier;
        }
    }
}
