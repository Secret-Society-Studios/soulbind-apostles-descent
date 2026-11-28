using System.Collections.Generic;
using System.IO;
using SoulBind.UI;
using UnityEditor;
using UnityEngine;

namespace SoulBind.Editor
{
    /// <summary>
    /// Works out where the head sits in every avatar frame and stores it on AvatarSkin, so the HUD
    /// portrait can line the head up the same way for every state. The avatar textures are not
    /// readable at runtime, so the pixels are read here from the source PNGs instead.
    /// </summary>
    internal static class AvatarHeadAnchorBaker
    {
        private const int HeadRows = 14; // rows from the top that count as "the head" when finding its centre
        private static bool _scheduled;

        [InitializeOnLoadMethod]
        private static void CheckOnLoad()
        {
            // Wait a tick: the asset database is not always ready while scripts reload.
            EditorApplication.delayCall += () =>
            {
                AvatarSkin skin = Resources.Load<AvatarSkin>("AvatarSkin");
                if (skin != null && (skin.HeadAnchorCount != CountDistinctSprites(skin) || OverridesStale(skin)))
                    Bake(skin);
            };
        }

        [MenuItem("SoulBind/Avatar/Bake Portrait Head Anchors")]
        private static void BakeMenu()
        {
            AvatarSkin skin = Resources.Load<AvatarSkin>("AvatarSkin");
            if (skin == null)
            {
                Debug.LogWarning("Head anchors: no AvatarSkin at Resources/AvatarSkin.");
                return;
            }
            Bake(skin);
        }

        // Called by the postprocessor. Many imports in one batch only schedule one bake.
        internal static void ScheduleBake()
        {
            if (_scheduled)
                return;
            _scheduled = true;
            EditorApplication.delayCall += () =>
            {
                _scheduled = false;
                AvatarSkin skin = Resources.Load<AvatarSkin>("AvatarSkin");
                if (skin != null)
                    Bake(skin);
            };
        }

        // True when a hand-set override differs from what is stored for its clip, so a freshly added
        // or edited override gets baked after the next recompile.
        private static bool OverridesStale(AvatarSkin skin)
        {
            foreach (KeyValuePair<string, Sprite[]> entry in skin.AllClips())
            {
                if (entry.Value == null || !skin.TryGetPortraitOverride(entry.Key, out Vector2 wanted))
                    continue;
                foreach (Sprite sprite in entry.Value)
                {
                    if (sprite == null)
                        continue;
                    if (!skin.TryGetHeadAnchor(sprite, out Vector2 stored) || (stored - wanted).sqrMagnitude > 1e-6f)
                        return true;
                }
            }
            return false;
        }

        private static int CountDistinctSprites(AvatarSkin skin)
        {
            var seen = new HashSet<Sprite>();
            foreach (KeyValuePair<string, Sprite[]> entry in skin.AllClips())
            {
                Sprite[] clip = entry.Value;
                if (clip == null)
                    continue;
                foreach (Sprite sprite in clip)
                {
                    if (sprite != null)
                        seen.Add(sprite);
                }
            }
            return seen.Count;
        }

        private static void Bake(AvatarSkin skin)
        {
            // Never touch assets in the middle of Play mode or a compile.
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                return;

            var anchors = new List<AvatarSkin.HeadAnchor>();
            var done = new HashSet<Sprite>();
            foreach (KeyValuePair<string, Sprite[]> entry in skin.AllClips())
            {
                Sprite[] clip = entry.Value;
                if (clip == null || clip.Length == 0)
                    continue;

                bool hasOverride = skin.TryGetPortraitOverride(entry.Key, out Vector2 overrideAnchor);

                Vector2 sum = Vector2.zero;
                int measured = 0;
                var members = new List<Sprite>();
                foreach (Sprite sprite in clip)
                {
                    // If a sprite is in more than one clip, the first clip wins.
                    if (sprite == null || done.Contains(sprite))
                        continue;
                    members.Add(sprite);
                    // A hand-set clip skips measuring: its aura would fool the topmost-row search.
                    if (!hasOverride && Measure(sprite, out Vector2 head))
                    {
                        sum += head;
                        measured++;
                    }
                }
                if (measured == 0 && !hasOverride)
                    continue;

                // One anchor per clip keeps the small motion inside a clip (breathing, an attack lunge)
                // visible in the portrait, while different states still line up with each other.
                Vector2 average = hasOverride ? overrideAnchor : sum / measured;
                foreach (Sprite sprite in members)
                {
                    done.Add(sprite);
                    anchors.Add(new AvatarSkin.HeadAnchor { sprite = sprite, anchor = average });
                }
            }

            // Skip the write when nothing changed. Saving the skin re-imports it, which would
            // otherwise trigger the postprocessor and bake again forever.
            if (anchors.Count == skin.HeadAnchorCount && SameAnchors(skin, anchors))
                return;

            skin.SetHeadAnchors(anchors.ToArray());
            AssetDatabase.SaveAssetIfDirty(skin);
            Debug.Log($"Head anchors: baked {anchors.Count} avatar frames.");
        }

        private static bool SameAnchors(AvatarSkin skin, List<AvatarSkin.HeadAnchor> anchors)
        {
            foreach (AvatarSkin.HeadAnchor entry in anchors)
            {
                if (!skin.TryGetHeadAnchor(entry.sprite, out Vector2 old) || (old - entry.anchor).sqrMagnitude > 1e-6f)
                    return false;
            }
            return true;
        }

        // Head centre x and top row of one frame, in pixels from the frame's top-left. False if the frame is empty.
        private static bool Measure(Sprite sprite, out Vector2 head)
        {
            head = Vector2.zero;
            string path = AssetDatabase.GetAssetPath(sprite);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return false;

            // Reading the PNG file directly works even though the texture is not marked readable.
            var texture = new Texture2D(2, 2);
            try
            {
                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path)))
                    return false;
                Color32[] pixels = texture.GetPixels32();
                int texWidth = texture.width;
                int texHeight = texture.height;

                Rect rect = sprite.rect; // bottom-left origin, in texture pixels
                int left = Mathf.Max(0, Mathf.RoundToInt(rect.x));
                int bottom = Mathf.Max(0, Mathf.RoundToInt(rect.y));
                int width = Mathf.Min(Mathf.RoundToInt(rect.width), texWidth - left);
                int height = Mathf.Min(Mathf.RoundToInt(rect.height), texHeight - bottom);
                if (width <= 0 || height <= 0)
                    return false;

                int top = -1;
                int minX = int.MaxValue, maxX = int.MinValue;
                for (int row = 0; row < height; row++)
                {
                    // Row 0 is the top of the frame; texture rows count up from the bottom.
                    int textureY = bottom + (Mathf.RoundToInt(rect.height) - 1 - row);
                    if (textureY < 0 || textureY >= texHeight)
                        continue;
                    if (top >= 0 && row >= top + HeadRows)
                        break;
                    for (int x = 0; x < width; x++)
                    {
                        if (pixels[textureY * texWidth + left + x].a == 0)
                            continue;
                        if (top < 0)
                            top = row;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                    }
                }
                if (top < 0)
                    return false;

                // Pixel columns span x to x+1, so the middle of the opaque span is (min + max + 1) / 2.
                head = new Vector2((minX + maxX + 1) / 2f, top);
                return true;
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }
    }

    /// <summary>Re-bakes the head anchors when avatar art or the skin asset changes.</summary>
    internal sealed class AvatarHeadAnchorPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (Touches(imported) || Touches(moved))
                AvatarHeadAnchorBaker.ScheduleBake();
        }

        private static bool Touches(string[] paths)
        {
            foreach (string path in paths)
            {
                if (path.StartsWith("Assets/Art/Avatar/") || path.EndsWith("AvatarSkin.asset"))
                    return true;
            }
            return false;
        }
    }
}
