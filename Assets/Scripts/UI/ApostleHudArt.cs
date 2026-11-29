using SoulBind.Core;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using SoulBind.Managers;

namespace SoulBind.UI
{
    // Exports are 256 x 144; their visible artwork ends at x=228. Never shrink the layer images
    // to the visible bounds: all icon and label coordinates refer to the original export pixels.
    public sealed class ApostleHudArt : MonoBehaviour
    {
        private TMP_Text _hp, _souls, _corruption;
        private RectTransform _soulsClip, _corruptionClip;
        private ApostleHealthRing _ring;
        private TMP_Text _details;
        private RectTransform _full, _compact, _healthFill;
        private RectTransform _shieldFill;
        private TMP_Text _compactHp;
        private TMP_Text _compactSouls, _compactCorruption;
        private Image _compactHealthImage;
        private RectTransform _fullSoulLock, _compactSoulLock, _fullCorruptionMark, _compactCorruptionMark;
        private bool _showDetails;
        private RectTransform _compactSoulFill, _compactCorruptionFill;
        private bool _alwaysExpanded;
        private BarTrail _healthTrail, _soulTrail;

        /// <summary>The radial HP ring around the portrait, which the play queue lines its left edge up with.</summary>
        internal RectTransform RingRect => _ring != null ? _ring.rectTransform : null;

        internal void AttachSeatMarker(RectTransform marker)
        {
            marker.SetParent(_compact, false);
            marker.anchorMin = Vector2.zero;
            marker.anchorMax = Vector2.up;
            marker.offsetMin = Vector2.zero;
            marker.offsetMax = new Vector2(4f, 0f);
        }

        internal RectTransform StatTarget(SpecialTileType type)
        {
            bool full = _full.gameObject.activeSelf;
            switch (type)
            {
                case SpecialTileType.Heal: return full ? _hp.rectTransform : _compactHp.rectTransform;
                case SpecialTileType.Purify: return full ? _corruption.rectTransform : _compactCorruption.rectTransform;
                default: return full ? _souls.rectTransform : _compactSouls.rectTransform;
            }
        }

        public static ApostleHudArt Create(RectTransform parent, int id, float width, Sprite portrait = null, bool alwaysExpanded = false)
        {
            UiSkin skin = UiSkin.Current;
            if (skin == null || skin.ApostleHudFrame == null)
                return null;
            RectTransform root = Rect("ApostleHudArt", parent, 0, -32f * width / 228f, 228, 128);
            root.localScale = Vector3.one * (width / 228f);
            var view = root.gameObject.AddComponent<ApostleHudArt>();
            view._alwaysExpanded = alwaysExpanded;
            if (!alwaysExpanded)
                parent.gameObject.AddComponent<ApostleHudExpansion>().Initialize(view);
            // Display the exported frame intact; the portrait and stat layers cover it.
            Picture("Stone", root, skin.ApostleHudFrame, 0, 0, 256, 144);
            // A circular stencil keeps rectangular portraits inside the painted ring.
            // 74 wide, centred on the ring (a 5-thick ring); ApostlePortraitSync keeps it fitted to the ring after that.
            RectTransform mask = Rect("PortraitMask", root, 18f, 32.5f, 74f, 74f);
            var circle = mask.gameObject.AddComponent<ApostlePortraitMask>();
            circle.raycastTarget = false;
            // A dark backing, because the pixel avatar's transparent edges would otherwise show the stone.
            circle.color = UiKit.Inset;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            // The portrait is the live head of the board avatar (ApostlePortraitSync copies its frames).
            // The painted portrait is only a fallback for when there is no avatar art.
            AvatarSkin avatarSkin = AvatarSkin.Current;
            bool live = avatarSkin != null && avatarSkin.HasFrames && avatarSkin.Idle[0] != null;
            if (!live)
            {
                Sprite colourPortrait = skin.GetApostlePortrait(ApostleColors.GetPaletteIndex(id));
                if (colourPortrait != null) portrait = colourPortrait;
            }
            Image face = Picture("Portrait", mask, live ? null : portrait, 0, 0, 74, 74);
            face.preserveAspect = true;
            if (!live)
                UiKit.Stretch(face.rectTransform); // the painted portrait fills the mask whatever size it grows to
            face.color = live ? avatarSkin.Tinted(ApostleColors.Get(id)) : Color.white;
            if (live)
            {
                // Same selective tint as the board avatar. Left on the default material if the shader is missing.
                Material tintMaterial = AvatarTintMaterials.Ui(avatarSkin);
                if (tintMaterial != null)
                    face.material = tintMaterial;
            }
            var ringRect = Rect("RadialHP", root, 13, 27, 84, 85);
            view._ring = ringRect.gameObject.AddComponent<ApostleHealthRing>();
            view._ring.raycastTarget = false;
            view._soulsClip = Bar(root, skin.ApostleHudSouls, 54);
            view._corruptionClip = Bar(root, skin.ApostleHudCorruption, 71);
            Picture("Heart", root, skin.ApostleHudHeart, 32, 86, 44, 40);
            Picture("SoulsIcon", root, skin.ApostleHudSoulIcon, 98, 51, 19, 19);
            Picture("CorruptionIcon", root, skin.ApostleHudCorruptionIcon, 98, 68, 19, 19);
            // Label sizes are in export pixels, so they grow by 1 / (art scale) to stay readable on a phone.
            float fit = ReadableFont(width);
            Label(root, "Name", PlayerNames.Get(id), 117, 36, 100, 16, fit);
            view._hp = Label(root, "HP", "", 23, 96, 62, 18, 14);
            view._hp.enableAutoSizing = true;
            view._hp.fontSizeMin = fit;
            view._hp.fontSizeMax = Mathf.Max(14f, fit);
            var hpOutline = view._hp.gameObject.AddComponent<Outline>();
            hpOutline.effectColor = new Color(.18f, .015f, .025f, 1);
            hpOutline.effectDistance = new Vector2(1, -1);
            // No status line under the art ("CORRUPTED • SOULS LOCKED" / "OUT"): the LOCK badge on the Souls bar
            // and the "!" on the HP ring already say it.
            // 16 tall (was 14) so the larger digits are not clipped; the bars sit 17 apart, so the rows still do not touch.
            view._souls = Label(root, "Souls", "", 119, 52, 92, 16, fit);
            view._corruption = Label(root, "Corruption", "", 119, 69, 92, 16, fit);
            view._fullSoulLock = ApostleBarStatus.CreateSoulLock(view._souls.rectTransform, fit, 92f);
            // The same flame icon as the bars, a little taller than the readable text height. Top-left of the ring, as before.
            float markSize = ApostleBarStatus.IconBadgeSize(fit);
            view._fullCorruptionMark = ApostleBarStatus.CreateIcon(ringRect, skin.ApostleHudCorruptionIcon, "!",
                ApostleBarStatus.CorruptedTint, markSize);
            UiKit.At(view._fullCorruptionMark, 0f, 4f, markSize, markSize);
            // A glow behind the portrait for severe Corruption. Made before the loop below so it moves
            // into _full with everything else.
            Image glow = Picture("SevereGlow", root, MotionStyle.Glow, 55f - 37f * 1.35f, 69.5f - 37f * 1.35f,
                74f * 1.35f, 74f * 1.35f);
            glow.transform.SetSiblingIndex(mask.GetSiblingIndex());
            root.gameObject.AddComponent<ApostlePortraitSync>()
                .Initialize(id, face, mask, glow, live ? avatarSkin.Idle[0] : null, ringRect, view._ring);
            // Keep the painted HUD intact as the expanded view.
            view._full = Rect("FullStats", root, 0, 0, 256, 144);
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.parent == root && child != view._full)
                    child.SetParent(view._full, false);
            view._compact = Rect("CompactHP", root, 0, 32, 228, 46);
            Picture("Track", view._compact, null, 0, 0, 228, 22).color = UiKit.Inset;
            RectTransform healthTrack = Rect("HealthTrack", view._compact, 3, 3, 222, 16);
            view._healthFill = UiKit.Stretch(Picture("Health", healthTrack, null, 0, 0, 222, 16).rectTransform);
            view._compactHealthImage = view._healthFill.GetComponent<Image>();
            view._compactHealthImage.color = ApostleHealthRing.HealthColor;
            view._shieldFill = ApostleHealthDisplay.CreateShield(view._healthFill);
            for (int i = 1; i < 5; i++)
                Picture("Tick", view._compact, null, 3 + 222f * i / 5, 3, 2, 16).color = new Color(0, 0, 0, .65f);
            view._compactHp = Label(view._compact, "HP", "", 0, 0, 228, 22, fit);
            var compactOutline = view._compactHp.gameObject.AddComponent<Outline>();
            compactOutline.effectColor = new Color(0.04f, 0.06f, 0.1f, 1f);
            compactOutline.effectDistance = new Vector2(1f, -1f);
            Picture("StatsBackground", view._compact, null, 0, 22, 228, 24).color = UiKit.Inset;
            view._compactSoulFill = CompactFill(view._compact, "SoulBar", 30, 27, 80, 14, new Color32(130, 76, 6, 255));
            // The white lead / drain trails and the number pops. The host is the art root, which stays active
            // in both the compact and the expanded view, so the ring's trail keeps running when the bars are hidden.
            view._healthTrail = BarTrail.Attach(root.gameObject, view._healthFill, view._compactHealthImage,
                view._compact, BarTrail.HealPopColor, popOnLoss: true);
            if (view._healthTrail != null)
                view._healthTrail.Changed += (colour, white) => view._ring.SetTrail(white);
            view._soulTrail = BarTrail.Attach(root.gameObject, view._compactSoulFill,
                view._compactSoulFill.GetComponent<Image>(), view._compact, BarTrail.SoulPopColor, popOnLoss: false);
            view._compactCorruptionFill = CompactFill(view._compact, "CorruptionBar", 142, 27, 78, 14, new Color32(64, 28, 110, 255));
            Picture("SoulsIcon", view._compact, skin.ApostleHudSoulIcon, 8, 25, 18, 18);
            view._compactSouls = Label(view._compact, "Souls", "", 30, 23, 80, 22, fit);
            Picture("CorruptionIcon", view._compact, skin.ApostleHudCorruptionIcon, 120, 25, 18, 18);
            view._compactCorruption = Label(view._compact, "Corruption", "", 142, 23, 78, 22, fit);
            view._compactSoulLock = ApostleBarStatus.CreateSoulLock(view._compactSouls.rectTransform, fit, 80f);
            // An icon, not the word: the word would be too wide to sit beside the centred HP text at a readable size.
            // It hugs the right end of the 228-wide bar, far from the centred "50/50 + 99".
            view._compactCorruptionMark = ApostleBarStatus.CreateIcon(view._compactHp.rectTransform,
                skin.ApostleHudCorruptionIcon, "!", ApostleBarStatus.CorruptedTint, ApostleBarStatus.IconBadgeSize(fit));
            RectTransform tip = UiKit.Box(view._compact, "StatusDetails", UiKit.Panel, UiKit.GoldLine, 5f);
            // Two lines tall, because the status sentence will not fit one line at a readable size.
            UiKit.At(tip, 0, 47, 228, 2f * fit * 1.25f + 6f);
            tip.GetComponent<Image>().raycastTarget = false;
            view._details = Label(tip, "Status", "", 4, 0, 220, 2f * fit * 1.25f + 6f, fit);
            view._details.textWrappingMode = TextWrappingModes.Normal;
            view.SetExpanded(false);
            return view;
        }

        public void Show(ApostleState apostle)
        {
            int vessel = SoulBind.Managers.StrikeDisplay.ShownVessel(apostle);
            int souls = StrikeDisplay.ShownSouls(apostle);
            int defense = StrikeDisplay.ShownDefense(apostle);
            // The shield number sits on the blue shield segment of the bar (ShowShield), not as "+ N" after the HP.
            // The expanded view has only the ring, so its number is tinted shield-blue beside the HP instead.
            _hp.text = defense > 0 ? $"{vessel} {ApostleHealthDisplay.ShieldTag(defense)}" : vessel.ToString();
            _compactHp.text = $"{vessel}/{GameConstants.MaxVessel}";
            _compactSouls.text = $"{souls}/{GameConstants.SoulsToAwaken}";
            _compactCorruption.text = apostle.Corruption.ToString();
            float soulFraction = Mathf.Clamp01((float)souls / GameConstants.SoulsToAwaken);
            if (_soulTrail != null)
                _soulTrail.Set(soulFraction, souls);
            else
                _compactSoulFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 80f * soulFraction);
            _compactCorruptionFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                78f * Mathf.Clamp01((float)apostle.Corruption / GameConstants.MaxCorruption));
            ApostleHealthDisplay.GetSegments(vessel, defense, out float healthEnd, out float shieldEnd);
            // The trail owns the colour fill so a heal can grow into its white lead; a hit snaps it down at once.
            if (_healthTrail != null)
                _healthTrail.Set(healthEnd, vessel);
            else
                _healthFill.anchorMax = new Vector2(healthEnd, 1f);
            ApostleHealthDisplay.ShowShield(_shieldFill, _healthFill, healthEnd, shieldEnd, defense);
            bool corrupted = !apostle.IsEliminated && apostle.IsCorrupted;
            bool soullocked = !apostle.IsEliminated && apostle.IsSoullocked;
            // Pushed left while locked so the LOCK badge or padlock has the right side of the bar to itself.
            _compactSouls.alignment = soullocked ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            _souls.alignment = soullocked ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            _ring.SetSegments(healthEnd, shieldEnd, corrupted);
            _compactHealthImage.color = corrupted ? ApostleBarStatus.CorruptedTint : ApostleHealthRing.HealthColor;
            ApostleBarStatus.Show(_fullCorruptionMark, corrupted);
            ApostleBarStatus.Show(_compactCorruptionMark, corrupted);
            ApostleBarStatus.Show(_fullSoulLock, soullocked);
            ApostleBarStatus.Show(_compactSoulLock, soullocked);
            _details.text = apostle.Corruption >= GameConstants.SevereCorruptionThreshold
                ? $"Souls locked · −{GameConstants.SevereCorruptionDamage} HP per turn"
                : apostle.IsSoullocked ? "Cannot gain Souls"
                : defense > 0 ? "DEF absorbs incoming damage" : string.Empty;
            _details.transform.parent.gameObject.SetActive(_showDetails && _details.text.Length > 0);
            _souls.text = $"{souls}/{GameConstants.SoulsToAwaken}";
            _corruption.text = $"{apostle.Corruption}/{GameConstants.MaxCorruption}";
            _soulsClip.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 110 * Mathf.Clamp01((float)souls / GameConstants.SoulsToAwaken));
            _corruptionClip.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                110 * Mathf.Clamp01((float)apostle.Corruption / GameConstants.MaxCorruption));
        }

        public void SetExpanded(bool expanded)
        {
            if (_full == null) return;
            _showDetails = expanded && !_alwaysExpanded;
            _full.gameObject.SetActive(_alwaysExpanded);
            _compact.gameObject.SetActive(!_alwaysExpanded);
            if (!_alwaysExpanded)
                ((RectTransform)transform.parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 61f);
            _details.transform.parent.gameObject.SetActive(_showDetails && _details.text.Length > 0);
        }

        // The font size, in export pixels, that renders at least 26 canvas px tall on a phone (20 on desktop).
        // Both MatchHud and NamePlates scale the whole panel by 1.2 on phones on top of width / 228.
        private static float ReadableFont(float width)
        {
            float phone = Application.isMobilePlatform ? 1.2f : 1f;
            float target = Application.isMobilePlatform ? 26f : 20f;
            return Mathf.Ceil(target / (width / 228f * phone) * 2f) / 2f;
        }

        private static RectTransform CompactFill(RectTransform parent, string name, float x, float y,
            float width, float height, Color color)
        {
            Picture(name + "Track", parent, null, x, y, width, height).color = UiKit.Background;
            Image fill = Picture(name + "Fill", parent, null, x, y, width, height);
            fill.color = color;
            return fill.rectTransform;
        }

        private static RectTransform Bar(RectTransform root, Sprite sprite, float top)
        {
            // Thicken the painted pixels too, not just the transparent clipping rectangle.
            // Scale around the existing centre line so icons and numbers stay aligned.
            const float thicknessScale = 1.25f;
            RectTransform row = Rect("StatBar", root, 104, top - 13 * (thicknessScale - 1) / 2, 110, 13);
            row.localScale = new Vector3(1, thicknessScale, 1);
            RectTransform track = Rect("BarTrack", row, 0, 0, 110, 13);
            track.gameObject.AddComponent<RectMask2D>();
            Image back = Picture("BarBack", track, sprite, -104, -top, 256, 144);
            back.color = new Color(.22f, .22f, .22f, 1);
            RectTransform clip = Rect("BarClip", row, 0, 0, 110, 13);
            clip.gameObject.AddComponent<RectMask2D>();
            Picture("Fill", clip, sprite, -104, -top, 256, 144);
            return clip;
        }

        private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            UiKit.At(rect, x, y, w, h);
            return rect;
        }

        private static Image Picture(string name, Transform parent, Sprite sprite, float x, float y, float w, float h)
        {
            Image image = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text Label(Transform parent, string name, string text, float x, float y, float w, float h, float size)
        {
            var label = Rect(name, parent, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            UiKit.ApplyTypography(label);
            label.text = text;
            label.fontSize = size;
            label.fontStyle = FontStyles.Bold;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            return label;
        }
    }

    internal static class ApostleBarStatus
    {
        internal static readonly Color CorruptedTint = new Color32(197, 125, 246, 255);

        internal static RectTransform Create(RectTransform bar, string text, Color tint, float width, float height)
        {
            RectTransform badge = UiKit.Box(bar, text + " Badge", UiKit.Field, tint, 4f);
            badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(1f, 0.5f);
            badge.anchoredPosition = new Vector2(-2f, 0f);
            badge.sizeDelta = new Vector2(width, height);
            badge.GetComponent<Image>().raycastTarget = false;
            TMP_Text label = UiKit.Label(badge, "Status", text, height * 0.69f, UiKit.InterBold, tint);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            UiKit.Stretch(label.rectTransform);
            badge.gameObject.SetActive(false);
            return badge;
        }

        // The game's text font is Silkscreen (pixel), whose capitals and digits run about 0.75-0.8 em wide, so
        // "20/20" and "LOCK" are each about 3.8 em. (An Inter estimate of 2.9 em let the word badge through
        // where it would overlap the number; with the real widths, tight bars get the padlock instead.)
        private const float EmsPerWord = 3.8f;

        // A square badge a little bigger than the icon, so the icon keeps the readable height (fontSize, in
        // export pixels) with a pixel or two of border around it. Capped by the 22-tall compact bar.
        internal static float IconBadgeSize(float fontSize) => Mathf.Min(Mathf.Ceil(fontSize + 3f), 22f);

        /// <summary>A small square badge showing an icon, or a bold fallback text when the sprite is missing.</summary>
        internal static RectTransform CreateIcon(RectTransform bar, Sprite icon, string fallback, Color tint, float size)
        {
            RectTransform badge = UiKit.Box(bar, fallback + " Badge", UiKit.Field, tint, 4f);
            badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(1f, 0.5f);
            badge.anchoredPosition = new Vector2(-2f, 0f);
            badge.sizeDelta = new Vector2(size, size);
            badge.GetComponent<Image>().raycastTarget = false;
            if (icon != null)
            {
                RectTransform art = UiKit.CreateRect("Icon", badge);
                UiKit.Stretch(art, 1.5f);
                Image image = art.gameObject.AddComponent<Image>();
                image.sprite = icon;
                image.preserveAspect = true;
                image.raycastTarget = false;
            }
            else
            {
                TMP_Text label = UiKit.Label(badge, "Status", fallback, size * 0.8f, UiKit.InterBold, tint);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                UiKit.Stretch(label.rectTransform);
            }
            badge.gameObject.SetActive(false);
            return badge;
        }

        /// <summary>
        /// The Souls-locked marker for a bar whose number sits on the left. The word LOCK when it fits beside
        /// the widest number ("20/20") at the readable font size; otherwise a drawn padlock, which is narrower.
        /// room is the width of the number's label.
        /// </summary>
        internal static RectTransform CreateSoulLock(RectTransform bar, float fontSize, float room)
        {
            float word = fontSize * EmsPerWord;
            float badgeWidth = word + 8f;
            if (badgeWidth + word + 4f <= room)
            {
                RectTransform badge = Create(bar, "LOCK", UiKit.GoldBright, badgeWidth, fontSize + 4f);
                badge.GetComponentInChildren<TMP_Text>(true).fontSize = fontSize;
                return badge;
            }
            return CreatePadlock(bar, UiKit.GoldBright, IconBadgeSize(fontSize));
        }

        // A padlock from two boxes: a filled body and an open ring for the shackle, drawn first so the body hides its feet.
        private static RectTransform CreatePadlock(RectTransform bar, Color tint, float size)
        {
            RectTransform badge = UiKit.Box(bar, "LOCK Badge", UiKit.Field, tint, 4f);
            badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(1f, 0.5f);
            badge.anchoredPosition = new Vector2(-2f, 0f);
            badge.sizeDelta = new Vector2(size, size);
            badge.GetComponent<Image>().raycastTarget = false;
            float line = Mathf.Max(1.5f, size * 0.1f);
            PadlockPart(badge, "Shackle", Color.clear, tint, size * 0.34f, size * 0.42f, size * 0.12f, size * 0.17f, line);
            PadlockPart(badge, "Body", tint, Color.clear, size * 0.56f, size * 0.40f, -size * 0.14f, 1.5f, 0f);
            badge.gameObject.SetActive(false);
            return badge;
        }

        private static void PadlockPart(RectTransform parent, string name, Color fill, Color border,
            float w, float h, float y, float radius, float lineWidth)
        {
            RectTransform part = UiKit.Box(parent, name, fill, border, radius, lineWidth);
            part.anchorMin = part.anchorMax = part.pivot = new Vector2(0.5f, 0.5f);
            part.anchoredPosition = new Vector2(0f, y);
            part.sizeDelta = new Vector2(w, h);
        }

        internal static void Show(RectTransform badge, bool visible)
        {
            if (badge != null && badge.gameObject.activeSelf != visible)
                badge.gameObject.SetActive(visible);
        }
    }

    internal static class ApostleHealthDisplay
    {
        internal static readonly Color32 ShieldColor = new Color32(155, 210, 244, 255);

        // Dark ink on the light blue shield, so the number reads like the HP text reads on red.
        private static readonly Color32 ShieldInk = new Color32(10, 28, 48, 255);
        private const float ShieldFontSize = 13f;
        // Narrower than this, the shield segment can't fit a readable number, so it is hidden.
        private const float ShieldLabelMinWidth = 12f;

        // The shield amount tinted shield-blue, for text that has no bar to sit on (the expanded HUD's ring).
        internal static string ShieldTag(int defense) =>
            $"<color=#{ShieldColor.r:X2}{ShieldColor.g:X2}{ShieldColor.b:X2}>{defense}</color>";

        internal static void GetSegments(int vessel, int defense, out float healthEnd, out float shieldEnd)
        {
            float health = Mathf.Clamp(vessel, 0, GameConstants.MaxVessel);
            float protectedHealth = health + Mathf.Max(0, defense);
            // HP and shields use the same scale, even when a shield takes the total above max HP.
            float capacity = Mathf.Max(GameConstants.MaxVessel, protectedHealth);
            healthEnd = health / capacity;
            shieldEnd = protectedHealth / capacity;
        }

        internal static RectTransform CreateShield(RectTransform health)
        {
            if (health == null)
                return null;
            RectTransform shield = UiKit.CreateRect("ShieldFill", health.parent);
            shield.SetSiblingIndex(health.GetSiblingIndex() + 1);
            var image = shield.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = ShieldColor;
            image.raycastTarget = false;
            // The shield's value is written on the segment itself (it used to be "+ N" after the HP text).
            TMP_Text amount = UiKit.Label(shield, "ShieldAmount", "", ShieldFontSize, UiKit.InterBold, ShieldInk);
            UiKit.Stretch((RectTransform)amount.transform);
            amount.textWrappingMode = TextWrappingModes.NoWrap;
            amount.enableAutoSizing = true;
            amount.fontSizeMin = 8f;
            amount.fontSizeMax = ShieldFontSize;
            amount.margin = Vector4.zero;
            shield.gameObject.SetActive(false);
            return shield;
        }

        internal static void ShowShield(RectTransform shield, RectTransform health, float healthEnd, float shieldEnd,
            int defense)
        {
            if (shield == null)
                return;
            bool visible = shieldEnd > healthEnd;
            if (shield.gameObject.activeSelf != visible)
                shield.gameObject.SetActive(visible);
            if (!visible)
                return;
            shield.anchorMin = new Vector2(healthEnd, health.anchorMin.y);
            shield.anchorMax = new Vector2(shieldEnd, health.anchorMax.y);
            // Map the shield onto the same inset track as the underlying HP fill.
            float left = health.offsetMin.x;
            float right = health.offsetMax.x;
            shield.offsetMin = new Vector2(Mathf.Lerp(left, right, healthEnd), health.offsetMin.y);
            shield.offsetMax = new Vector2(Mathf.Lerp(left, right, shieldEnd), health.offsetMax.y);
            TMP_Text amount = shield.GetComponentInChildren<TMP_Text>(true);
            if (amount != null)
            {
                amount.text = defense.ToString();
                bool fits = shield.rect.width >= ShieldLabelMinWidth;
                if (amount.gameObject.activeSelf != fits)
                    amount.gameObject.SetActive(fits);
            }
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ApostleHealthRing : MaskableGraphic
    {
        internal static readonly Color HealthColor = new Color32(154, 0, 0, 255);
        // The old ring was 8 thick. Thinner lets the portrait grow; ApostlePortraitSync refits the portrait
        // to this, so it can be tried live in Play mode from the Inspector.
        [SerializeField, Range(2f, 10f)] private float thickness = 5f;
        private float _health = 1;
        private float _shield = 1;
        private float _trail = 1; // top of the white drain trail; only drawn above _health
        private static readonly Color TrailColor = new Color(1f, 1f, 1f, 0.92f);
        private bool _corrupted;

        public float Thickness => thickness;

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            SetVerticesDirty();
        }
#endif

        internal void SetSegments(float health, float shield, bool corrupted)
        {
            if (Mathf.Approximately(_health, health) && Mathf.Approximately(_shield, shield) && _corrupted == corrupted)
                return;
            _health = health;
            _shield = shield;
            _corrupted = corrupted;
            SetVerticesDirty();
        }
        // The white trail from the bar's BarTrail. Under the shield arc, like the bar, and a heal lead needs no arc
        // because the ring's health is already the new value.
        internal void SetTrail(float trail)
        {
            if (Mathf.Approximately(_trail, trail))
                return;
            _trail = trail;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            DrawArc(mesh, 0f, 1f, new Color(.18f, .025f, .035f, 1));
            DrawArc(mesh, 0f, _health, _corrupted ? ApostleBarStatus.CorruptedTint : HealthColor);
            DrawArc(mesh, _health, _trail, TrailColor);
            DrawArc(mesh, _health, _shield, ApostleHealthDisplay.ShieldColor);
        }
        private void DrawArc(VertexHelper mesh, float from, float to, Color tint)
        {
            if (to <= from)
                return;
            Rect r = rectTransform.rect;
            float radius = Mathf.Min(r.width, r.height) / 2;
            int first = Mathf.FloorToInt(96f * from);
            int steps = Mathf.CeilToInt(96f * to);
            for (int i = first; i < steps; i++)
            {
                // Draw the remaining HP clockwise so the gap grows from 6 o'clock up the right side.
                float a = -Mathf.PI / 2 - Mathf.PI * 2 * Mathf.Max(i / 96f, from);
                float b = -Mathf.PI / 2 - Mathf.PI * 2 * Mathf.Min((i + 1) / 96f, to);
                int start = mesh.currentVertCount;
                Vector2 pointA = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 pointB = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                mesh.AddVert(r.center + pointA * radius, tint, Vector2.zero);
                mesh.AddVert(r.center + pointA * (radius - thickness), tint, Vector2.zero);
                mesh.AddVert(r.center + pointB * (radius - thickness), tint, Vector2.zero);
                mesh.AddVert(r.center + pointB * radius, tint, Vector2.zero);
                mesh.AddTriangle(start, start + 2, start + 1);
                mesh.AddTriangle(start, start + 3, start + 2);
            }
        }
    }

    [DefaultExecutionOrder(100)]
    public sealed class ApostleHudExpansion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private static ApostleHudExpansion _active;
        private ApostleHudArt _art;
        private RectTransform _rect;
        private Canvas _canvas;
        private MatchController _controller;
        private bool _expanded;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() => _active = null;
        public void Initialize(ApostleHudArt art)
        {
            _art = art;
            _rect = (RectTransform)transform;
            _canvas = GetComponentInParent<Canvas>();
            _controller = FindAnyObjectByType<MatchController>();
        }
        private void Expand(bool expanded)
        {
            if (expanded && _controller != null && _controller.IsChoosingComboTarget) return;
            if (expanded && _active != null && _active != this) _active.Expand(false);
            _expanded = expanded;
            _art.SetExpanded(expanded);
            if (expanded) { _active = this; transform.SetAsLastSibling(); }
            else if (_active == this) _active = null;
        }
        public void OnPointerEnter(PointerEventData data) { if (!Application.isMobilePlatform) Expand(true); }
        public void OnPointerExit(PointerEventData data) { if (!Application.isMobilePlatform) Expand(false); }
        public void OnPointerClick(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left && Application.isMobilePlatform) Expand(!_expanded);
        }
        private void Update()
        {
            if (_expanded && _controller != null && _controller.IsChoosingComboTarget) Expand(false);
            if (_expanded && Pointer.current != null && Pointer.current.press.wasPressedThisFrame &&
                !RectTransformUtility.RectangleContainsScreenPoint(_rect, Pointer.current.position.ReadValue(),
                    _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null)) Expand(false);
        }
        private void OnDisable()
        {
            if (_active == this) _active = null;
            _expanded = false;
            if (_art != null) _art.SetExpanded(false);
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ApostlePortraitMask : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            mesh.AddVert(r.center, color, Vector2.zero);
            const int segments = 64;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2 / segments;
                mesh.AddVert(r.center + new Vector2(Mathf.Cos(angle) * r.width / 2, Mathf.Sin(angle) * r.height / 2), color, Vector2.zero);
                if (i > 0) mesh.AddTriangle(0, i, i + 1);
            }
        }
    }
}
