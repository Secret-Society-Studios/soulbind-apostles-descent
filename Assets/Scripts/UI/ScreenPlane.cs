using UnityEngine;

namespace SoulBind.UI
{
    /// <summary>
    /// Keeps a World Space canvas glued to the camera, just in front of it and facing it, so it sits on the
    /// screen like the HUD while the camera moves and turns. Its code still works in world space (rays,
    /// corners, flights), so nothing else has to change. Positions use the HUD's 1920 x 1080 design.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public sealed class ScreenPlane : MonoBehaviour
    {
        private const float DesignWidth = 1920f;
        private const float DesignHeight = 1080f;
        private const float Distance = 1f; // world units in front of the camera

        private Camera _camera;
        private RectTransform _rect;
        private bool _fill;        // resize to the whole screen (the hands), or keep its own size (a pile)
        private Vector2 _offset;   // frame pixels from the middle of the screen
        private float _size = 1f;  // extra scale on top of one canvas pixel = one frame pixel
        private float _lastViewSize;
        private float _lastAspect;
        private bool _lastOrthographic;
        private Rect _lastSafeArea;

        internal static bool IsOnOverlay(Canvas canvas) => canvas != null
            && canvas.rootCanvas != canvas && canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay;

        /// <summary>Fills the screen: one canvas pixel is one frame pixel, (0, 0) is the middle.</summary>
        public static ScreenPlane Fill(RectTransform canvasRoot, Camera cam) =>
            Attach(canvasRoot, cam, true, Vector2.zero, 1f);

        /// <summary>Pins it at offset (frame pixels from the middle), drawn size times bigger.</summary>
        public static ScreenPlane Pin(RectTransform canvasRoot, Camera cam, Vector2 offset, float size) =>
            Attach(canvasRoot, cam, false, offset, size);

        // Puts the canvas on a plane in front of the camera, sized to fill the view.
        private static ScreenPlane Attach(RectTransform canvasRoot, Camera cam, bool fill, Vector2 offset, float size)
        {
            if (canvasRoot == null || cam == null)
                return null;
            ScreenPlane plane = canvasRoot.GetComponent<ScreenPlane>();
            if (plane == null)
                plane = canvasRoot.gameObject.AddComponent<ScreenPlane>();
            plane._camera = cam;
            plane._rect = canvasRoot;
            plane._fill = fill;
            plane._offset = offset;
            plane._size = size;
            canvasRoot.SetParent(cam.transform, false);
            plane.Fit();
            return plane;
        }

        private void LateUpdate()
        {
            if (_camera == null)
                return;
            float viewSize = _camera.orthographic ? _camera.orthographicSize : _camera.fieldOfView;
            if (viewSize != _lastViewSize || _camera.aspect != _lastAspect || _camera.orthographic != _lastOrthographic
                || (!_fill && Screen.safeArea != _lastSafeArea))
                Fit();
        }

        // Match the HUD's Expand scaling and keep pinned controls the same distance from the edges.
        private void Fit()
        {
            _lastOrthographic = _camera.orthographic;
            _lastViewSize = _lastOrthographic ? _camera.orthographicSize : _camera.fieldOfView;
            _lastAspect = Mathf.Max(0.01f, _camera.aspect);
            _lastSafeArea = Screen.safeArea;
            float height = Mathf.Max(DesignHeight, DesignWidth / _lastAspect);
            float width = height * _lastAspect;
            float halfViewHeight = _lastOrthographic ? _lastViewSize : Distance * Mathf.Tan(_lastViewSize * 0.5f * Mathf.Deg2Rad);
            float unit = 2f * halfViewHeight / height;
            Vector2 offset = _offset;
            if (!_fill)
            {
                if (offset.x != 0f) offset.x += Mathf.Sign(offset.x) * (width - DesignWidth) / 2f;
                if (offset.y != 0f) offset.y += Mathf.Sign(offset.y) * (height - DesignHeight) / 2f;
                if (Screen.width > 0 && Screen.height > 0)
                {
                    float xInset = offset.x < 0f ? _lastSafeArea.xMin : _lastSafeArea.xMax - Screen.width;
                    float yInset = offset.y < 0f ? _lastSafeArea.yMin : _lastSafeArea.yMax - Screen.height;
                    if (offset.x != 0f) offset.x += xInset * width / Screen.width;
                    if (offset.y != 0f) offset.y += yInset * height / Screen.height;
                }
            }
            _rect.localRotation = Quaternion.identity;
            _rect.localPosition = new Vector3(offset.x * unit, offset.y * unit, Distance);
            _rect.localScale = Vector3.one * (unit * _size);
            if (_fill)
                _rect.sizeDelta = new Vector2(width, height);
        }
    }
}
