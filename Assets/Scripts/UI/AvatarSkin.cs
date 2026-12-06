using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace SoulBind.UI
{
    /// <summary>
    /// The animated avatar every Apostle uses on the board: frame lists for idle, walking four ways,
    /// attacking and getting hit. It lives at Assets/Resources/AvatarSkin.asset.
    /// The base frames take the Apostle's seat colour. Severe frames have their own painted colours.
    /// The Awakened form (20 Souls) is a whole extra set that wins over the Corruption looks.
    /// Empty Idle frames turn the avatar off and the 3D pieces in ApostleArtLibrary come back.
    /// </summary>
    [CreateAssetMenu(menuName = "SoulBind/Avatar Skin", fileName = "AvatarSkin")]
    public sealed class AvatarSkin : ScriptableObject
    {
        [Header("Frames (in order)")]
        [SerializeField] private Sprite[] idle = new Sprite[0];
        [SerializeField] private Sprite[] walkUp = new Sprite[0];
        [SerializeField] private Sprite[] walkDown = new Sprite[0];
        [SerializeField] private Sprite[] walkLeft = new Sprite[0];
        [SerializeField] private Sprite[] walkRight = new Sprite[0];
        [SerializeField] private Sprite[] attackLeft = new Sprite[0];
        [SerializeField] private Sprite[] attackRight = new Sprite[0];
        [SerializeField] private Sprite[] damagedLeft = new Sprite[0];
        [SerializeField] private Sprite[] damagedRight = new Sprite[0];

        [Header("Corrupted frames (5+ Corruption; an empty list uses the normal frames)")]
        [SerializeField] private Sprite[] corruptedIdleLeft = new Sprite[0];
        [SerializeField] private Sprite[] corruptedIdleRight = new Sprite[0];
        [SerializeField] private Sprite[] corruptedWalkUp = new Sprite[0];
        [SerializeField] private Sprite[] corruptedWalkDown = new Sprite[0];
        [SerializeField] private Sprite[] corruptedWalkLeft = new Sprite[0];
        [SerializeField] private Sprite[] corruptedWalkRight = new Sprite[0];
        [SerializeField] private Sprite[] corruptedDamagedLeft = new Sprite[0];
        [SerializeField] private Sprite[] corruptedDamagedRight = new Sprite[0];

        [Header("Severe Corruption frames (10+; empty clips use the Corrupted look)")]
        [SerializeField] private Sprite[] severeIdleLeft = new Sprite[0];
        [SerializeField] private Sprite[] severeIdleRight = new Sprite[0];
        [SerializeField] private Sprite[] severeWalkUp = new Sprite[0];
        [SerializeField] private Sprite[] severeWalkDown = new Sprite[0];
        [SerializeField] private Sprite[] severeWalkLeft = new Sprite[0];
        [SerializeField] private Sprite[] severeWalkRight = new Sprite[0];
        [SerializeField] private Sprite[] severeAttackLeft = new Sprite[0];
        [SerializeField] private Sprite[] severeAttackRight = new Sprite[0];
        [SerializeField] private Sprite[] severeDamagedLeft = new Sprite[0];
        [SerializeField] private Sprite[] severeDamagedRight = new Sprite[0];
        [Tooltip("The severe idle-right frames still carry the grey hood of the normal form. While this is on, " +
                 "a severe Apostle at rest facing right shows the idle-left frames mirrored instead. " +
                 "Turn it off once idle-right is redrawn.")]
        [SerializeField] private bool mirrorSevereIdleLeft = true;

        [Header("Awakened frames (20 Souls; empty clips use the current Corruption look)")]
        [SerializeField] private Sprite[] awakenedIdleLeft = new Sprite[0];
        [SerializeField] private Sprite[] awakenedIdleRight = new Sprite[0];
        [SerializeField] private Sprite[] awakenedWalkUp = new Sprite[0];
        [SerializeField] private Sprite[] awakenedWalkDown = new Sprite[0];
        [SerializeField] private Sprite[] awakenedWalkLeft = new Sprite[0];
        [SerializeField] private Sprite[] awakenedWalkRight = new Sprite[0];
        [SerializeField] private Sprite[] awakenedAttackLeft = new Sprite[0];
        [SerializeField] private Sprite[] awakenedAttackRight = new Sprite[0];
        [SerializeField] private Sprite[] awakenedDamagedLeft = new Sprite[0];
        [SerializeField] private Sprite[] awakenedDamagedRight = new Sprite[0];

        [Header("Awakened glow (drawn in code, not in the frames)")]
        [Tooltip("The glow's colour; alpha is its strength at the brightest point of the pulse.")]
        [SerializeField] private Color awakenedGlowColor = new Color(0.95f, 1f, 0.72f, 0.85f);
        [Tooltip("How much bigger than the avatar the glow is drawn (1.18 = 18% larger all round).")]
        [SerializeField, Range(1f, 1.5f)] private float awakenedGlowSize = 1.18f;
        [Tooltip("The soft round pool of light behind the Awakened Apostle, as a share of the glow's strength. " +
                 "0 = only the light around its outline.")]
        [SerializeField, Range(0f, 1f)] private float awakenedGlowPool = 0.45f;
        [Tooltip("How wide the pool of light is, in avatar heights.")]
        [SerializeField, Min(0.1f)] private float awakenedGlowPoolSize = 1.7f;
        [Tooltip("How far the glow's strength dips on each pulse: 0 = steady, 0.5 = down to half.")]
        [SerializeField, Range(0f, 1f)] private float awakenedGlowPulse = 0.35f;
        [Tooltip("Pulses per second.")]
        [SerializeField, Min(0f)] private float awakenedGlowSpeed = 0.6f;

        [Header("Speed (frames per second)")]
        [SerializeField, Min(1f)] private float idleFps = 10f;
        [SerializeField, Min(1f)] private float walkFps = 10f;
        [SerializeField, Min(1f)] private float attackFps = 12f;
        [SerializeField, Min(1f)] private float damagedFps = 10f;

        [Header("Look")]
        [Tooltip("How tall the avatar stands, in world units (a tile is about 1 across).")]
        [SerializeField, Min(0.1f)] private float height = 1.1f;
        [Tooltip("How much the Apostle's colour tints the grey frames: 0 = stays grey, 1 = full colour.")]
        [SerializeField, Range(0f, 1f)] private float tint = 0.7f;
        [Tooltip("How much seat colour the painted (saturated) pixels keep, such as the purple Corruption art, " +
                 "while grey pixels take the full Tint. 0 = painted pixels keep their own colours.")]
        [FormerlySerializedAs("severeTint")]
        [SerializeField, Range(0f, 1f)] private float paintedTint = 0.25f;

        public bool HasFrames => idle != null && idle.Length > 0;
        public Sprite[] Idle => idle;
        public Sprite[] WalkUp => walkUp;
        public Sprite[] WalkDown => walkDown;
        public Sprite[] WalkLeft => walkLeft;
        public Sprite[] WalkRight => walkRight;
        public Sprite[] AttackLeft => attackLeft;
        public Sprite[] AttackRight => attackRight;
        public Sprite[] DamagedLeft => damagedLeft;
        public Sprite[] DamagedRight => damagedRight;
        public Sprite[] CorruptedIdleLeft => corruptedIdleLeft;
        public Sprite[] CorruptedIdleRight => corruptedIdleRight;
        public Sprite[] CorruptedWalkUp => corruptedWalkUp;
        public Sprite[] CorruptedWalkDown => corruptedWalkDown;
        public Sprite[] CorruptedWalkLeft => corruptedWalkLeft;
        public Sprite[] CorruptedWalkRight => corruptedWalkRight;
        public Sprite[] CorruptedDamagedLeft => corruptedDamagedLeft;
        public Sprite[] CorruptedDamagedRight => corruptedDamagedRight;
        public Sprite[] SevereIdleLeft => severeIdleLeft;
        public Sprite[] SevereIdleRight => severeIdleRight;
        public Sprite[] SevereWalkUp => severeWalkUp;
        public Sprite[] SevereWalkDown => severeWalkDown;
        public Sprite[] SevereWalkLeft => severeWalkLeft;
        public Sprite[] SevereWalkRight => severeWalkRight;
        public Sprite[] SevereAttackLeft => severeAttackLeft;
        public Sprite[] SevereAttackRight => severeAttackRight;
        public Sprite[] SevereDamagedLeft => severeDamagedLeft;
        public Sprite[] SevereDamagedRight => severeDamagedRight;
        public Sprite[] AwakenedIdleLeft => awakenedIdleLeft;
        public Sprite[] AwakenedIdleRight => awakenedIdleRight;
        public Sprite[] AwakenedWalkUp => awakenedWalkUp;
        public Sprite[] AwakenedWalkDown => awakenedWalkDown;
        public Sprite[] AwakenedWalkLeft => awakenedWalkLeft;
        public Sprite[] AwakenedWalkRight => awakenedWalkRight;
        public Sprite[] AwakenedAttackLeft => awakenedAttackLeft;
        public Sprite[] AwakenedAttackRight => awakenedAttackRight;
        public Sprite[] AwakenedDamagedLeft => awakenedDamagedLeft;
        public Sprite[] AwakenedDamagedRight => awakenedDamagedRight;
        public Color AwakenedGlowColor => awakenedGlowColor;
        public float AwakenedGlowSize => awakenedGlowSize;
        public float AwakenedGlowPool => awakenedGlowPool;
        public float AwakenedGlowPoolSize => awakenedGlowPoolSize;
        public float AwakenedGlowPulse => awakenedGlowPulse;
        public float AwakenedGlowSpeed => awakenedGlowSpeed;
        public bool MirrorSevereIdleLeft => mirrorSevereIdleLeft;
        public float IdleFps => idleFps;
        public float WalkFps => walkFps;
        public float AttackFps => attackFps;
        public float DamagedFps => damagedFps;
        public float Height => height;
        public float Tint => tint;

        /// <summary>
        /// Where the head sits in a frame, in source pixels from the frame's top-left corner: x is the
        /// head's centre, y is the head's top row. Baked by the editor (AvatarHeadAnchorBaker) because
        /// the textures cannot be read at runtime.
        /// </summary>
        [Serializable]
        public struct HeadAnchor
        {
            public Sprite sprite;
            public Vector2 anchor;
        }

        /// <summary>A hand-set head anchor for one clip, matched by the clip's field name (e.g. "severeWalkUp").</summary>
        [Serializable]
        public struct PortraitAnchorOverride
        {
            public string clip;
            public Vector2 anchor;
        }

        [Header("HUD portrait framing")]
        [Tooltip("Hand-set head anchors (source pixels from the frame's top-left) for clips whose aura fools the automatic measurement. Each value is the face's eye centre minus (3.5, 11), so the face lands where the normal idle face does. Run SoulBind > Avatar > Bake Portrait Head Anchors after editing.")]
        [SerializeField] private PortraitAnchorOverride[] portraitAnchorOverrides = new PortraitAnchorOverride[0];

        /// <summary>The hand-set anchor for a clip name, or false when that clip is measured automatically.</summary>
        public bool TryGetPortraitOverride(string clip, out Vector2 anchor)
        {
            anchor = Vector2.zero;
            if (portraitAnchorOverrides == null)
                return false;
            for (int i = 0; i < portraitAnchorOverrides.Length; i++)
            {
                if (portraitAnchorOverrides[i].clip == clip)
                {
                    anchor = portraitAnchorOverrides[i].anchor;
                    return true;
                }
            }
            return false;
        }

        [SerializeField, HideInInspector] private HeadAnchor[] headAnchors = new HeadAnchor[0];
        private Dictionary<Sprite, Vector2> _anchorLookup;

        public int HeadAnchorCount => headAnchors != null ? headAnchors.Length : 0;

        private void OnEnable()
        {
            _anchorLookup = null;
        }

        /// <summary>The baked head position for a frame, or false when it has not been baked.</summary>
        public bool TryGetHeadAnchor(Sprite sprite, out Vector2 anchor)
        {
            anchor = Vector2.zero;
            if (sprite == null)
                return false;
            if (_anchorLookup == null)
            {
                _anchorLookup = new Dictionary<Sprite, Vector2>();
                if (headAnchors != null)
                {
                    for (int i = 0; i < headAnchors.Length; i++)
                    {
                        if (headAnchors[i].sprite != null)
                            _anchorLookup[headAnchors[i].sprite] = headAnchors[i].anchor;
                    }
                }
            }
            return _anchorLookup.TryGetValue(sprite, out anchor);
        }

        /// <summary>Every clip (frame list) with its field name, so the editor can bake one head anchor per clip
        /// and match hand-set overrides by name.</summary>
        public IEnumerable<KeyValuePair<string, Sprite[]>> AllClips()
        {
            yield return new KeyValuePair<string, Sprite[]>("idle", idle);
            yield return new KeyValuePair<string, Sprite[]>("walkUp", walkUp);
            yield return new KeyValuePair<string, Sprite[]>("walkDown", walkDown);
            yield return new KeyValuePair<string, Sprite[]>("walkLeft", walkLeft);
            yield return new KeyValuePair<string, Sprite[]>("walkRight", walkRight);
            yield return new KeyValuePair<string, Sprite[]>("attackLeft", attackLeft);
            yield return new KeyValuePair<string, Sprite[]>("attackRight", attackRight);
            yield return new KeyValuePair<string, Sprite[]>("damagedLeft", damagedLeft);
            yield return new KeyValuePair<string, Sprite[]>("damagedRight", damagedRight);
            yield return new KeyValuePair<string, Sprite[]>("corruptedIdleLeft", corruptedIdleLeft);
            yield return new KeyValuePair<string, Sprite[]>("corruptedIdleRight", corruptedIdleRight);
            yield return new KeyValuePair<string, Sprite[]>("corruptedWalkUp", corruptedWalkUp);
            yield return new KeyValuePair<string, Sprite[]>("corruptedWalkDown", corruptedWalkDown);
            yield return new KeyValuePair<string, Sprite[]>("corruptedWalkLeft", corruptedWalkLeft);
            yield return new KeyValuePair<string, Sprite[]>("corruptedWalkRight", corruptedWalkRight);
            yield return new KeyValuePair<string, Sprite[]>("corruptedDamagedLeft", corruptedDamagedLeft);
            yield return new KeyValuePair<string, Sprite[]>("corruptedDamagedRight", corruptedDamagedRight);
            yield return new KeyValuePair<string, Sprite[]>("severeIdleLeft", severeIdleLeft);
            yield return new KeyValuePair<string, Sprite[]>("severeIdleRight", severeIdleRight);
            yield return new KeyValuePair<string, Sprite[]>("severeWalkUp", severeWalkUp);
            yield return new KeyValuePair<string, Sprite[]>("severeWalkDown", severeWalkDown);
            yield return new KeyValuePair<string, Sprite[]>("severeWalkLeft", severeWalkLeft);
            yield return new KeyValuePair<string, Sprite[]>("severeWalkRight", severeWalkRight);
            yield return new KeyValuePair<string, Sprite[]>("severeAttackLeft", severeAttackLeft);
            yield return new KeyValuePair<string, Sprite[]>("severeAttackRight", severeAttackRight);
            yield return new KeyValuePair<string, Sprite[]>("severeDamagedLeft", severeDamagedLeft);
            yield return new KeyValuePair<string, Sprite[]>("severeDamagedRight", severeDamagedRight);
            yield return new KeyValuePair<string, Sprite[]>("awakenedIdleLeft", awakenedIdleLeft);
            yield return new KeyValuePair<string, Sprite[]>("awakenedIdleRight", awakenedIdleRight);
            yield return new KeyValuePair<string, Sprite[]>("awakenedWalkUp", awakenedWalkUp);
            yield return new KeyValuePair<string, Sprite[]>("awakenedWalkDown", awakenedWalkDown);
            yield return new KeyValuePair<string, Sprite[]>("awakenedWalkLeft", awakenedWalkLeft);
            yield return new KeyValuePair<string, Sprite[]>("awakenedWalkRight", awakenedWalkRight);
            yield return new KeyValuePair<string, Sprite[]>("awakenedAttackLeft", awakenedAttackLeft);
            yield return new KeyValuePair<string, Sprite[]>("awakenedAttackRight", awakenedAttackRight);
            yield return new KeyValuePair<string, Sprite[]>("awakenedDamagedLeft", awakenedDamagedLeft);
            yield return new KeyValuePair<string, Sprite[]>("awakenedDamagedRight", awakenedDamagedRight);
        }

#if UNITY_EDITOR
        public void SetHeadAnchors(HeadAnchor[] anchors)
        {
            headAnchors = anchors ?? new HeadAnchor[0];
            _anchorLookup = null;
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif

        /// <summary>The sprite colour that tints the grey frames with this Apostle colour.</summary>
        public Color Tinted(Color color) => Color.Lerp(Color.white, color, tint);

        /// <summary>The fraction of the vertex tint that painted pixels keep. The vertex colour already
        /// holds the full Tint, so this is paintedTint relative to it.</summary>
        public float PaintedTintFraction => tint > 0.001f ? Mathf.Clamp01(paintedTint / tint) : 0f;

        private static AvatarSkin _current;
        private static bool _looked;

        // Looked up again on every Play, even with domain reload turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _looked = false;
            _current = null;
        }

        /// <summary>The skin at Resources/AvatarSkin, or null if there is none.</summary>
        public static AvatarSkin Current
        {
            get
            {
                if (_looked)
                    return _current;
                _looked = true;
                _current = Resources.Load<AvatarSkin>("AvatarSkin");
                return _current;
            }
        }
    }
}
