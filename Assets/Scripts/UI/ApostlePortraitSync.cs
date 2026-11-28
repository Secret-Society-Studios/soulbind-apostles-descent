using SoulBind.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// Makes one HUD portrait the live head of that Apostle's board piece. It copies the avatar's
    /// current frame, flip and tint every frame, so the Corrupted and severe looks, frozen time,
    /// flinches and attacks match the board exactly. It adds a hit flash and a small shake, an
    /// attack push and a severe glow. It only READS the avatar (the rules already drive it), so it
    /// never changes a result.
    /// </summary>
    public sealed class ApostlePortraitSync : MonoBehaviour
    {
        private const float GlowPeriod = 0.9f;
        private const float HitSeconds = 0.35f;
        private const float AttackSeconds = 0.25f;
        private const float HitShakePixels = 3f;
        private const float AttackPushPixels = 4f;
        private const float AttackScaleUp = 0.06f;
        private const float GlowScale = 1.35f; // the severe glow is this much bigger than the mask
        private const float DefaultMaskSize = 70f; // used until a ring tells us the real size
        // How many source rows the circle's height covers, and how many empty rows sit between the
        // circle's top and the head's top (the spacing above the head).
        private const float VisibleRows = 40f;
        private const float HeadroomRows = 5f;
        // Where a head sits when its frame has not been baked yet (source px from the frame's top-left).
        private static readonly Vector2 DefaultAnchor = new Vector2(16f, 6f);
        private static readonly Color HitFlash = new Color(1f, 0.25f, 0.2f);
        private static readonly Color GlowColor = new Color(0.62f, 0.3f, 0.85f, 0.4f);

        private int _id;
        private Image _face;
        private RectTransform _faceRect;
        private RectTransform _mask;
        private Image _glow;
        private RectTransform _glowRect;
        private Color _baseColor;
        private Vector2 _home; // the mask's centre; shake and push offsets are added to it

        private AvatarSkin _skin;
        private RectTransform _ringRect;
        private ApostleHealthRing _ring;
        private float _lastThickness = float.NaN; // NaN so the first fit always runs
        private float _maskSize = DefaultMaskSize;

        // What the face was last laid out for, so nothing is recomputed unless one of these changes.
        private Sprite _laidSprite;
        private bool _laidFlip;
        private float _laidSize = -1f;

        private AvatarAnimator _avatar;
        private int _seenHits, _seenAttacks;
        private float _glowPhase; // in cycles; held while frozen so the glow stops with time
        private float _hitStart = float.NegativeInfinity;
        private float _hitDirection;
        private float _attackStart = float.NegativeInfinity;
        private float _attackDirection;

        /// <summary>
        /// face sits in the circular mask. firstFrame is the avatar's first idle frame, shown as a head
        /// until the board piece exists. It is null when there is no avatar art and face keeps the
        /// painted portrait. The ring decides how big the mask is: the portrait grows to meet its
        /// inner edge, so a thinner ring gives a bigger portrait.
        /// </summary>
        internal void Initialize(int apostleId, Image face, RectTransform mask, Image glow, Sprite firstFrame,
            RectTransform ringRect, ApostleHealthRing ring)
        {
            _id = apostleId;
            _face = face;
            _faceRect = face != null ? face.rectTransform : null;
            _mask = mask;
            _glow = glow;
            _glowRect = glow != null ? glow.rectTransform : null;
            _baseColor = face != null ? face.color : Color.white;
            _skin = AvatarSkin.Current;
            _ringRect = ringRect;
            _ring = ring;

            if (_mask != null)
            {
                // Scale-ups (the attack push) must grow from the middle, so pivot on the centre. Moving
                // the pivot would shift the circle, so first note where its centre is.
                Vector2 size = _mask.rect.size;
                Vector2 centre = _mask.anchoredPosition + new Vector2(size.x / 2f, -size.y / 2f);
                _mask.pivot = new Vector2(0.5f, 0.5f);
                _mask.anchoredPosition = centre;
                _maskSize = size.x > 0f ? size.x : DefaultMaskSize;
                _home = centre;
            }

            FitToRing();
            if (_glow != null)
                _glow.gameObject.SetActive(false);
            if (firstFrame != null && _face != null)
                Place(firstFrame, false);
        }

        // Resizes and recentres the mask inside the ring's inner edge, whenever the ring's thickness changes.
        private void FitToRing()
        {
            if (_ring == null || _ringRect == null || _mask == null)
                return;
            float thickness = _ring.Thickness;
            if (thickness == _lastThickness)
                return;
            _lastThickness = thickness;

            Rect ringArea = _ringRect.rect;
            float size = Mathf.Max(1f, Mathf.Min(ringArea.width, ringArea.height) - 2f * thickness);
            // The ring's pivot sits at its anchored position, so the centre is that plus the rect's centre.
            Vector2 centre = _ringRect.anchoredPosition + ringArea.center;

            _maskSize = size;
            _home = centre;
            _mask.sizeDelta = new Vector2(size, size);
            _mask.anchoredPosition = centre;

            if (_glowRect != null)
            {
                float glowSize = size * GlowScale;
                _glowRect.sizeDelta = new Vector2(glowSize, glowSize);
                // The glow keeps the top-left pivot UiKit.At gave it.
                _glowRect.anchoredPosition = centre + new Vector2(-glowSize / 2f, glowSize / 2f);
            }

            // The face is laid out in mask pixels, so redo it for the new size.
            if (_laidSprite != null)
                Place(_laidSprite, _laidFlip);
        }

        private void LateUpdate()
        {
            if (_face == null || _mask == null)
                return;

            FitToRing();

            // The board is rebuilt between matches, so look again whenever the cached avatar is gone.
            if (_avatar == null)
            {
                _avatar = ApostleView.FindAvatar(_id);
                if (_avatar != null)
                {
                    // Start from the current counts so an old hit does not replay.
                    _seenHits = _avatar.HitCount;
                    _seenAttacks = _avatar.AttackCount;
                }
            }

            if (_avatar == null)
            {
                ShowStill();
                return;
            }

            float now = Time.unscaledTime;
            if (_avatar.HitCount != _seenHits)
            {
                _seenHits = _avatar.HitCount;
                _hitStart = now;
                // Pushed away from the side the hit came from.
                _hitDirection = _avatar.LastHitFromRight ? -1f : 1f;
            }
            if (_avatar.AttackCount != _seenAttacks)
            {
                _seenAttacks = _avatar.AttackCount;
                _attackStart = now;
                _attackDirection = _avatar.LastAttackRight ? 1f : -1f;
            }

            Sprite source = _avatar.CurrentSprite;
            if (source != null)
                Place(source, _avatar.FlipX);

            ApplyColor(now);
            ApplyMotion(now);
        }

        // No board piece yet: the still portrait, with no effects.
        private void ShowStill()
        {
            if (_face.color != _baseColor)
                _face.color = _baseColor;
            if (_mask.anchoredPosition != _home)
                _mask.anchoredPosition = _home;
            if (_mask.localScale != Vector3.one)
                _mask.localScale = Vector3.one;
            if (_glow != null && _glow.gameObject.activeSelf)
                _glow.gameObject.SetActive(false);
        }

        // Shows the WHOLE frame and slides it so the head lands in the same spot of the circle for every
        // state. Corrupted and severe frames hold the head in different places, so a fixed crop cut
        // them off; the baked head anchor says where this clip's head is instead.
        private void Place(Sprite sprite, bool flip)
        {
            if (sprite == _laidSprite && flip == _laidFlip && _maskSize == _laidSize)
                return;
            _laidSprite = sprite;
            _laidFlip = flip;
            _laidSize = _maskSize;

            Rect frame = sprite.rect;
            float frameW = frame.width;
            float frameH = frame.height;
            float scale = _maskSize / VisibleRows; // design px per source px

            Vector2 anchor;
            if (_skin == null || !_skin.TryGetHeadAnchor(sprite, out anchor))
                anchor = DefaultAnchor;

            float sign = flip ? -1f : 1f;
            // Top-left anchors with a centre pivot, so the flip (localScale.x = -1) mirrors around the
            // image's own middle instead of its corner, which threw the head out of the circle.
            float x = _maskSize / 2f - (anchor.x - frameW / 2f) * scale * sign;
            float y = HeadroomRows * scale + (frameH / 2f - anchor.y) * scale;

            if (_face.sprite != sprite)
                _face.sprite = sprite;
            _face.preserveAspect = false;
            _faceRect.anchorMin = _faceRect.anchorMax = new Vector2(0f, 1f);
            _faceRect.pivot = new Vector2(0.5f, 0.5f);
            _faceRect.sizeDelta = new Vector2(frameW * scale, frameH * scale);
            _faceRect.anchoredPosition = new Vector2(x, -y);
            _faceRect.localScale = new Vector3(sign, 1f, 1f);
        }

        private void ApplyColor(float now)
        {
            // The avatar's own colour already carries the seat tint, its severe look and the frozen tint.
            Color color = _avatar.CurrentColor;
            float flash = 1f - Mathf.Clamp01((now - _hitStart) / MotionStyle.Seconds(HitSeconds));
            if (flash > 0f)
            {
                float alpha = color.a;
                color = Color.Lerp(color, HitFlash, flash);
                color.a = alpha;
            }
            if (_face.color != color)
                _face.color = color;

            if (_glow == null)
                return;
            bool glowOn = _avatar.IsSevere;
            if (_glow.gameObject.activeSelf != glowOn)
                _glow.gameObject.SetActive(glowOn);
            if (!glowOn)
                return;
            if (!_avatar.IsFrozen)
                _glowPhase = Mathf.Repeat(_glowPhase + Time.unscaledDeltaTime / GlowPeriod, 1f);
            Color glow = GlowColor;
            glow.a *= 0.6f + 0.4f * Mathf.Sin(_glowPhase * Mathf.PI * 2f);
            if (_glow.color != glow)
                _glow.color = glow;
        }

        // The final position is always the stored home plus the current offsets, so nothing drifts.
        private void ApplyMotion(float now)
        {
            Vector2 offset = Vector2.zero;
            float scale = 1f;

            float hit = (now - _hitStart) / MotionStyle.Seconds(HitSeconds);
            if (MotionStyle.ScreenShake && hit >= 0f && hit < 1f)
                offset.x += _hitDirection * HitShakePixels * (1f - hit);

            float attack = (now - _attackStart) / MotionStyle.Seconds(AttackSeconds);
            if (attack >= 0f && attack < 1f)
            {
                // Out and back again.
                float push = Mathf.Sin(attack * Mathf.PI);
                offset.x += _attackDirection * AttackPushPixels * push;
                scale += AttackScaleUp * push;
            }

            Vector2 position = _home + offset;
            if (_mask.anchoredPosition != position)
                _mask.anchoredPosition = position;
            Vector3 size = new Vector3(scale, scale, 1f);
            if (_mask.localScale != size)
                _mask.localScale = size;
        }
    }
}
