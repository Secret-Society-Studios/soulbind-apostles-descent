using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// A drawn hexagon for UI: a fill colour (the Graphic colour) and an optional darker copy shifted
    /// down, so it reads as a thick tile. Used by the How to Play pictures, which must work with no
    /// tile art. It fits the rect, so a non-square rect gives a squashed hex.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HexShape : MaskableGraphic
    {
        [SerializeField] private bool flatTop = true;
        // Named extrudeDepth because Graphic already has a "depth" member; the attribute keeps saved values.
        [UnityEngine.Serialization.FormerlySerializedAs("depth")]
        [SerializeField] private float extrudeDepth;
        [SerializeField] private Color sideColor = new Color(0f, 0f, 0f, 0.45f);

        /// <summary>True: a flat edge on top. False: a corner on top.</summary>
        public bool FlatTop
        {
            get => flatTop;
            set { flatTop = value; SetVerticesDirty(); }
        }

        /// <summary>How far the dark side edge shows under the top face, in pixels. 0 draws none.</summary>
        public float Depth
        {
            get => extrudeDepth;
            set { extrudeDepth = Mathf.Max(0f, value); SetVerticesDirty(); }
        }

        /// <summary>The colour of the side edge.</summary>
        public Color SideColor
        {
            get => sideColor;
            set { sideColor = value; SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            float d = Mathf.Min(extrudeDepth, rect.height * 0.5f);
            // The top face sits in the upper part of the rect, the side edge fills what is left below.
            Vector2 centre = new Vector2(rect.center.x, rect.center.y + d * 0.5f);
            float rx = rect.width * 0.5f;
            float ry = (rect.height - d) * 0.5f;

            if (d > 0f && sideColor.a > 0f)
                AddFan(vh, centre + new Vector2(0f, -d), rx, ry, sideColor);
            AddFan(vh, centre, rx, ry, color);
        }

        // One filled hexagon as a triangle fan around its middle.
        private void AddFan(VertexHelper vh, Vector2 centre, float rx, float ry, Color32 fill)
        {
            int start = vh.currentVertCount;
            vh.AddVert(centre, fill, Vector2.zero);
            float offset = flatTop ? 0f : 30f;
            for (int i = 0; i < 6; i++)
            {
                float angle = (offset + 60f * i) * Mathf.Deg2Rad;
                vh.AddVert(centre + new Vector2(Mathf.Cos(angle) * rx, Mathf.Sin(angle) * ry), fill, Vector2.zero);
            }
            for (int i = 0; i < 6; i++)
                vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 6);
        }
    }
}
