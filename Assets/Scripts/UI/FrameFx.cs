using System.Collections.Generic;
using UnityEngine;

namespace SoulBind.UI
{
    // Top-to-bottom rows in Resources/ArcanaEffects.png.
    internal enum ArcanaEffect { Slash, Heal, Purify, Buff, Debuff, Clock }

    /// <summary>
    /// Plays FxLibrary animations on the board: each stands on a world point, faces the camera like the
    /// avatars, plays once and goes away. A sprite's pivot is the spot that sits on that point.
    /// MatchController creates it at runtime. Renderers are pooled, so playing one allocates nothing.
    /// </summary>
    public sealed class FrameFx : MonoBehaviour
    {
        /// <summary>
        /// Over the pieces, but under the name plates (a camera canvas at 50), so a hit never covers the
        /// HP and Souls bars that are showing the damage.
        /// </summary>
        public const int OverPieces = 40;

        /// <summary>Over the tiles, under the pieces (the discs are 10, the avatars 14).</summary>
        public const int UnderPieces = 9;

        private const int FrameSize = 64;
        private const int FramesPerEffect = 12;
        private const int EffectCount = 6;

        private sealed class Running
        {
            public SpriteRenderer Renderer;
            public FrameClip Clip;
            public Transform Follow; // it stays on this while it plays; null = it stays where it started
            public bool FollowsPiece;
            public float Age;
            public bool Active;
        }

        private readonly List<Running> _running = new List<Running>(6);
        private readonly FrameClip[] _arcanaClips = new FrameClip[EffectCount];

        internal bool HasArcanaEffects => _arcanaClips[0].HasFrames;

        /// <summary>Creates the player under parent.</summary>
        public static FrameFx Create(Transform parent)
        {
            var go = new GameObject("FrameFx");
            go.transform.SetParent(parent, false);
            FrameFx player = go.AddComponent<FrameFx>();
            player.LoadArcanaClips();
            return player;
        }

        private void LoadArcanaClips()
        {
            Texture2D atlas = Resources.Load<Texture2D>("ArcanaEffects");
            if (atlas == null || atlas.width != FrameSize * FramesPerEffect || atlas.height != FrameSize * EffectCount)
                return;

            for (int row = 0; row < EffectCount; row++)
            {
                var frames = new Sprite[FramesPerEffect];
                float y = (EffectCount - 1 - row) * FrameSize;
                // The clock centers on the wave's origin. The other effects stand at the Apostle's feet.
                var pivot = new Vector2(0.5f, row == (int)ArcanaEffect.Clock ? 0.5f : 0.2f);
                for (int i = 0; i < frames.Length; i++)
                {
                    var rect = new Rect(i * FrameSize, y, FrameSize, FrameSize);
                    frames[i] = Sprite.Create(atlas, rect, pivot, FrameSize, 0, SpriteMeshType.FullRect);
                }
                _arcanaClips[row] = new FrameClip { Frames = frames };
            }
        }

        internal bool PlayArcana(ArcanaEffect effect, Vector3 position, float height, Transform follow = null,
            bool preview = false, bool flip = false, float delay = 0f, int sortingOrder = OverPieces)
        {
            FrameClip clip = ArcanaClip(effect, preview);
            if (!clip.HasFrames)
                return false;

            Color tint = new Color(1f, 1f, 1f, preview ? 0.72f : 1f);
            Begin(clip, position, height * (preview ? 0.8f : 1f), tint, sortingOrder, follow, flip, delay);
            return true;
        }

        internal FrameClip ArcanaClip(ArcanaEffect effect, bool preview = false)
        {
            FrameClip clip = _arcanaClips[(int)effect];
            if (clip.HasFrames)
            {
                float duration = preview ? 0.34f : effect == ArcanaEffect.Slash ? 0.54f : 0.8f;
                clip.Fps = FramesPerEffect / MotionStyle.Seconds(duration);
            }
            return clip;
        }

        /// <summary>
        /// Plays a clip once on a world point, its frames this tall in world units. Given follow, it stays
        /// on that object while it plays. An empty clip does nothing.
        /// </summary>
        public void Play(FrameClip clip, Vector3 position, float height, int sortingOrder = OverPieces,
            Transform follow = null)
        {
            Play(clip, position, height, Color.white, sortingOrder, follow);
        }

        /// <summary>The same, tinted: for grey art that takes an Apostle's colour.</summary>
        public void Play(FrameClip clip, Vector3 position, float height, Color tint,
            int sortingOrder = OverPieces, Transform follow = null) =>
            Begin(clip, position, height, tint, sortingOrder, follow, false, 0f);

        private void Begin(FrameClip clip, Vector3 position, float height, Color tint,
            int sortingOrder, Transform follow, bool flip, float delay)
        {
            if (!clip.HasFrames || clip.Fps <= 0f)
                return;

            Running effect = FindFree();
            effect.Clip = clip;
            effect.Follow = follow;
            effect.FollowsPiece = follow != null;
            effect.Age = -delay;
            effect.Active = true;

            SpriteRenderer spriteRenderer = effect.Renderer;
            spriteRenderer.sprite = clip.Frames[0];
            spriteRenderer.color = tint;
            spriteRenderer.flipX = flip;
            spriteRenderer.sortingOrder = sortingOrder;
            spriteRenderer.transform.position = position;
            spriteRenderer.transform.localScale =
                Vector3.one * (height / Mathf.Max(0.0001f, clip.Frames[0].bounds.size.y));
            spriteRenderer.gameObject.SetActive(delay <= 0f);
            FaceCamera(spriteRenderer.transform);
        }

        // A renderer that is not in use, or a new one.
        private Running FindFree()
        {
            for (int i = 0; i < _running.Count; i++)
            {
                if (!_running[i].Active)
                    return _running[i];
            }

            var go = new GameObject("Frame Effect");
            go.transform.SetParent(transform, false);
            var spriteRenderer = go.AddComponent<SpriteRenderer>();
            var effect = new Running { Renderer = spriteRenderer };
            _running.Add(effect);
            return effect;
        }

        private void LateUpdate()
        {
            for (int i = 0; i < _running.Count; i++)
            {
                Running effect = _running[i];
                if (!effect.Active)
                    continue;

                effect.Age += Time.deltaTime;
                if (effect.Age < 0f)
                    continue;
                int frame = (int)(effect.Age * effect.Clip.Fps);
                if (frame >= effect.Clip.Frames.Length
                    || (effect.FollowsPiece && (effect.Follow == null || !effect.Follow.gameObject.activeInHierarchy)))
                {
                    effect.Active = false;
                    effect.Renderer.gameObject.SetActive(false);
                    continue;
                }
                effect.Renderer.sprite = effect.Clip.Frames[frame];
                if (effect.Follow != null)
                    effect.Renderer.transform.position = effect.Follow.position;
                FaceCamera(effect.Renderer.transform);
                if (!effect.Renderer.gameObject.activeSelf)
                    effect.Renderer.gameObject.SetActive(true);
            }
        }

        private void OnDestroy()
        {
            foreach (FrameClip clip in _arcanaClips)
            {
                if (!clip.HasFrames)
                    continue;
                foreach (Sprite frame in clip.Frames)
                    Destroy(frame);
            }
        }

        private static void FaceCamera(Transform target)
        {
            Camera cam = Camera.main;
            if (cam != null)
                target.rotation = cam.transform.rotation;
        }
    }
}
