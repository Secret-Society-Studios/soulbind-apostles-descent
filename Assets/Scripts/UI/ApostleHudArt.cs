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
        private Image _heartRim;
        private RectTransform _shieldBadge;
        private TMP_Text _shieldBadgeAmount;
        private int _shownDefense;
        private float _badgePop = -1f; // seconds into the pop-in; below 0 when not popping
        private float _badgeShake = -1f; // seconds into the chip shake (shield hit but not broken)
        private float _badgeBreak = -1f; // seconds into the shatter (shield hit to 0)
        private Image _badgeIcon;
        private CanvasGroup _badgeFade;
        private Image[] _badgeShards;
        private Vector2 _shardStart;

        private const float BadgePopTime = 0.3f;
        private const float BadgeShakeTime = 0.25f;
        private const float BadgeBreakTime = 0.55f;
        private const int ShardCount = 6;
        private const float StatBarWidth = 85f; // compact Souls and Corruption bars, in the 228-wide art space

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

        public static ApostleHudArt Create(RectTransform parent, int id, float width, Sprite portrait = null, bool alwaysExpanded = false, bool showSeat = false)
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
            // A shield-blue glow behind the heart while a shield is up, so "protected" reads before any number does.
            // Not a uGUI Outline: that multiplies its colour with the red heart pixels and comes out dark maroon.
            view._heartRim = Picture("HeartShieldGlow", root, MotionStyle.Glow, 32f - 10f, 86f - 10f, 64f, 60f);
            view._heartRim.color = ApostleHealthDisplay.ShieldColor;
            view._heartRim.gameObject.SetActive(false);
            Picture("Heart", root, skin.ApostleHudHeart, 32, 86, 44, 40);
            Picture("SoulsIcon", root, skin.ApostleHudSoulIcon, 98, 51, 19, 19);
            Picture("CorruptionIcon", root, skin.ApostleHudCorruptionIcon, 98, 68, 19, 19);
            // Label sizes are in export pixels, so they grow by 1 / (art scale) to stay readable on a phone.
            float fit = ReadableFont(width);
            view.CreateShieldBadge(root, skin.ApostleHudDefenseIcon, fit);
            Label(root, "Name", PlayerNames.Get(id), 117, 36, 100, 16, fit);
            view._hp = Label(root, "HP", "", 23, 96, 62, 18, 14);
            view._hp.enableAutoSizing = true;
            view._hp.fontSizeMin = fit;
            view._hp.fontSizeMax = Mathf.Max(14f, fit);
            // TextOutline, not a uGUI Outline: that does nothing on TMP text, so this number had no outline at all.
            TextOutline.Add(view._hp, new Color(.18f, .015f, .025f, 1), 1.5f);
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
            if (showSeat)
                CreateSeatBadge(view._full, id, fit);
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
            TextOutline.Add(view._compactHp, ApostleHealthDisplay.BarTextOutline, 1.5f);
            Picture("StatsBackground", view._compact, null, 0, 22, 228, 24).color = UiKit.Inset;
            // The stat rows line up with the HP track above (inner edges 3 and 225): Souls starts at its left edge
            // and Corruption ends at its right edge, both bars StatBarWidth wide.
            view._compactSoulFill = CompactFill(view._compact, "SoulBar", 25, 27, StatBarWidth, 14, new Color32(130, 76, 6, 255));
            // The white lead / drain trails and the number pops. The host is the art root, which stays active
            // in both the compact and the expanded view, so the ring's trail keeps running when the bars are hidden.
            view._healthTrail = BarTrail.Attach(root.gameObject, view._healthFill, view._compactHealthImage,
                view._compact, BarTrail.HealPopColor, popOnLoss: true);
            if (view._healthTrail != null)
                view._healthTrail.Changed += (colour, white) => view._ring.SetTrail(white);
            view._soulTrail = BarTrail.Attach(root.gameObject, view._compactSoulFill,
                view._compactSoulFill.GetComponent<Image>(), view._compact, BarTrail.SoulPopColor, popOnLoss: false);
            view._compactCorruptionFill = CompactFill(view._compact, "CorruptionBar", 140, 27, StatBarWidth, 14, new Color32(64, 28, 110, 255));
            Picture("SoulsIcon", view._compact, skin.ApostleHudSoulIcon, 3, 25, 18, 18);
            view._compactSouls = Label(view._compact, "Souls", "", 25, 23, StatBarWidth, 22, fit);
            Picture("CorruptionIcon", view._compact, skin.ApostleHudCorruptionIcon, 118, 25, 18, 18);
            view._compactCorruption = Label(view._compact, "Corruption", "", 140, 23, StatBarWidth, 22, fit);
            view._compactSoulLock = ApostleBarStatus.CreateSoulLock(view._compactSouls.rectTransform, fit, StatBarWidth);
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
            int corruption = StrikeDisplay.ShownCorruption(apostle);
            int defense = StrikeDisplay.ShownDefense(apostle);
            // The shield number sits on the blue shield segment of the bar (ShowShield), not as "+ N" after the HP.
            // The expanded view has no bar, so its shield gets its own badge on the heart; the heart shows only HP.
            _hp.text = vessel.ToString();
            ShowShieldBadge(defense);
            _compactHp.text = $"{vessel}/{GameConstants.MaxVessel}";
            _compactSouls.text = $"{souls}/{GameConstants.SoulsToAwaken}";
            _compactCorruption.text = corruption.ToString();
            float soulFraction = Mathf.Clamp01((float)souls / GameConstants.SoulsToAwaken);
            if (_soulTrail != null)
                _soulTrail.Set(soulFraction, souls);
            else
                _compactSoulFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, StatBarWidth * soulFraction);
            _compactCorruptionFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                StatBarWidth * Mathf.Clamp01((float)corruption / GameConstants.MaxCorruption));
            ApostleHealthDisplay.GetSegments(vessel, defense, out float healthEnd, out float shieldEnd);
            // The trail owns the colour fill so a heal can grow into its white lead; a hit snaps it down at once.
            if (_healthTrail != null)
                _healthTrail.Set(healthEnd, vessel);
            else
                _healthFill.anchorMax = new Vector2(healthEnd, 1f);
            ApostleHealthDisplay.ShowShield(_shieldFill, _healthFill, healthEnd, shieldEnd, defense);
            bool corrupted = !apostle.IsEliminated && corruption >= GameConstants.CorruptionThreshold;
            // Pushed left while locked so the LOCK badge or padlock has the right side of the bar to itself.
            _compactSouls.alignment = corrupted ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            _souls.alignment = corrupted ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            _ring.SetSegments(healthEnd, shieldEnd, corrupted);
            _compactHealthImage.color = corrupted ? ApostleBarStatus.CorruptedTint : ApostleHealthRing.HealthColor;
            ApostleBarStatus.Show(_fullCorruptionMark, corrupted);
            ApostleBarStatus.Show(_compactCorruptionMark, corrupted);
            ApostleBarStatus.Show(_fullSoulLock, corrupted);
            ApostleBarStatus.Show(_compactSoulLock, corrupted);
            _details.text = corruption >= GameConstants.SevereCorruptionThreshold
                ? $"Souls locked · −{GameConstants.SevereCorruptionDamage} HP per turn"
                : corruption >= GameConstants.CorruptionThreshold ? "Cannot gain Souls"
                : defense > 0 ? "DEF absorbs incoming damage" : string.Empty;
            _details.transform.parent.gameObject.SetActive(_showDetails && _details.text.Length > 0);
            _souls.text = $"{souls}/{GameConstants.SoulsToAwaken}";
            _corruption.text = $"{corruption}/{GameConstants.MaxCorruption}";
            _soulsClip.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 110 * Mathf.Clamp01((float)souls / GameConstants.SoulsToAwaken));
            _corruptionClip.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                110 * Mathf.Clamp01((float)corruption / GameConstants.MaxCorruption));
        }

        // The seat number (1-6) in the panel's top-left corner, the same badge as on the opponents' name plates
        // (inset fill, gold theme frame), so a colour-blind player can find their own seat in the turn queue too.
        // The corner above the ring's top-left is empty: the ring starts at y 27 and the corruption mark sits inside it.
        private static void CreateSeatBadge(RectTransform parent, int id, float fit)
        {
            float size = Mathf.Ceil(fit * 1.4f);
            RectTransform seat = Rect("SeatNumber", parent, 1f, 1f, size, size);
            Picture("Back", seat, null, 0, 0, size, size).color = UiKit.Inset;
            UiKit.Stretch(seat.Find("Back") as RectTransform);
            GothicTheme.AddThemeFrame(seat, GothicTheme.GoldBright, 2f);
            TMP_Text number = Label(seat, "Number", id.ToString(), 0, 0, size, size, fit);
            UiKit.Stretch(number.rectTransform);
            number.color = UiKit.Text;
        }

        // A shield badge on the heart's lower-right corner, like Hearthstone's armor on the hero's health.
        // It was "48 4" in one line, which read as one number and spilled off the heart.
        private void CreateShieldBadge(RectTransform root, Sprite icon, float fit)
        {
            // Big enough to read at a glance next to the heart (it was 22, which the user found too small),
            // and always well above the readable number size so a phone-sized font sits inside the shield.
            float size = Mathf.Max(34f, fit * 2.3f);
            // Centred on the heart's lower-right corner (heart is 32..76 x 86..126).
            _shieldBadge = Rect("ShieldBadge", root, 74f - size / 2f, 116f - size / 2f, size, size);
            Image image = Picture("Icon", _shieldBadge, icon, 0, 0, size, size);
            UiKit.Stretch(image.rectTransform);
            image.preserveAspect = true;
            if (icon == null)
                image.color = ApostleHealthDisplay.ShieldColor; // no art: a plain blue square still says "shield"
            // Scale from the middle for the pop, not from the top-left corner.
            image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            // The number grows with the badge, but never below the readable size.
            _shieldBadgeAmount = Label(image.transform, "Amount", "", 0, 0, size, size, Mathf.Max(fit, size * 0.5f));
            UiKit.Stretch(_shieldBadgeAmount.rectTransform);
            // White on a dark outline, the same as the HP number, so it reads over the icon's diagonal shine.
            // TextOutline copies, not a uGUI Outline (which TMP ignores), so the outline actually shows.
            TextOutline.Add(_shieldBadgeAmount, new Color(0.04f, 0.06f, 0.1f, 1f), 2f);
            _badgeIcon = image;
            // Fades the icon, number and shards together when the shield breaks.
            _badgeFade = _shieldBadge.gameObject.AddComponent<CanvasGroup>();
            _badgeFade.blocksRaycasts = false;
            _badgeFade.interactable = false;
            // Square pixel shards that burst out when the shield breaks. Hidden until then.
            float shard = Mathf.Max(3f, size * 0.16f);
            _badgeShards = new Image[ShardCount];
            for (int i = 0; i < ShardCount; i++)
            {
                _badgeShards[i] = Picture("Shard", _shieldBadge, null, size / 2f - shard / 2f, size / 2f - shard / 2f,
                    shard, shard);
                // Alternate the icon's frame grey and face blue so the shards look like pieces of it.
                _badgeShards[i].color = i % 2 == 0 ? new Color32(146, 170, 164, 255) : new Color32(82, 108, 140, 255);
                _badgeShards[i].gameObject.SetActive(false);
            }
            _shardStart = _badgeShards[0].rectTransform.anchoredPosition;
            _shieldBadge.gameObject.SetActive(false);
        }

        private void ShowShieldBadge(int defense)
        {
            if (_shieldBadge == null)
                return;
            bool up = defense > 0;
            if (_heartRim != null && _heartRim.gameObject.activeSelf != up)
                _heartRim.gameObject.SetActive(up);
            if (up)
            {
                // A new shield during a break replaces the break with a fresh pop.
                if (_badgeBreak >= 0f)
                    EndBreak();
                if (!_shieldBadge.gameObject.activeSelf)
                    _shieldBadge.gameObject.SetActive(true);
                _shieldBadgeAmount.text = defense.ToString();
                // Pop when the shield is gained or grows; shake when a hit chips it but it holds.
                if (defense > _shownDefense)
                    _badgePop = 0f;
                else if (defense < _shownDefense)
                    _badgeShake = 0f;
            }
            else if (_shownDefense > 0 && _shieldBadge.gameObject.activeSelf)
            {
                // The shield just went from something to nothing: shatter instead of vanishing.
                _badgePop = -1f;
                _badgeShake = -1f;
                _badgeBreak = 0f;
                _badgeIcon.rectTransform.localScale = Vector3.one; // a pop cut short would leave it mid-size
                _shieldBadgeAmount.gameObject.SetActive(false);
                // The shards appear when the crack phase ends (StepBreak), not over the shaking icon.
            }
            else if (_badgeBreak < 0f && _shieldBadge.gameObject.activeSelf)
                _shieldBadge.gameObject.SetActive(false);
            _shownDefense = defense;
        }

        private void Update()
        {
            if (_shieldBadge == null)
                return;
            float dt = Time.unscaledDeltaTime;
            RectTransform icon = _badgeIcon.rectTransform;
            if (_badgePop >= 0f)
            {
                _badgePop += dt;
                float t = Mathf.Clamp01(_badgePop / BadgePopTime);
                // Grows from nothing, overshoots to 1.25, then settles at 1.
                float scale = t < 0.6f ? Mathf.Lerp(0f, 1.25f, t / 0.6f) : Mathf.Lerp(1.25f, 1f, (t - 0.6f) / 0.4f);
                icon.localScale = Vector3.one * scale;
                if (t >= 1f)
                    _badgePop = -1f;
            }
            if (_badgeShake >= 0f)
            {
                _badgeShake += dt;
                float t = Mathf.Clamp01(_badgeShake / BadgeShakeTime);
                icon.anchoredPosition = new Vector2(Mathf.Sin(t * 40f) * 2.5f * (1f - t), 0f);
                if (t >= 1f)
                {
                    _badgeShake = -1f;
                    icon.anchoredPosition = Vector2.zero;
                }
            }
            if (_badgeBreak >= 0f)
                StepBreak(icon, dt);
        }

        // Shatter: a hard shake and blink, then the shield swells and fades while shards fly out and fall.
        private void StepBreak(RectTransform icon, float dt)
        {
            _badgeBreak += dt;
            float t = Mathf.Clamp01(_badgeBreak / BadgeBreakTime);
            const float crack = 0.3f; // first 30%: the shield cracks in place
            if (t < crack)
            {
                float c = t / crack;
                icon.anchoredPosition = new Vector2(Mathf.Sin(c * 50f) * 3f, 0f);
                // A hard blink, not a white flash: vertex colour can't brighten a sprite past how it is drawn.
                _badgeFade.alpha = Mathf.Repeat(c * 4f, 1f) < 0.5f ? 1f : 0.35f;
            }
            else
            {
                float b = (t - crack) / (1f - crack);
                if (!_badgeShards[0].gameObject.activeSelf)
                    foreach (Image piece in _badgeShards)
                        piece.gameObject.SetActive(true);
                icon.anchoredPosition = Vector2.zero;
                icon.localScale = Vector3.one * Mathf.Lerp(1f, 1.35f, b);
                _badgeFade.alpha = 1f - b * b;
                for (int i = 0; i < _badgeShards.Length; i++)
                {
                    // Evenly spread upward-biased directions, then gravity pulls them down.
                    float angle = (i / (float)_badgeShards.Length) * Mathf.PI * 2f + 0.4f;
                    var velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) + 0.6f) * 34f;
                    float s = b * BadgeBreakTime;
                    Vector2 offset = velocity * s + new Vector2(0f, -120f) * (0.5f * s * s);
                    RectTransform shard = _badgeShards[i].rectTransform;
                    shard.anchoredPosition = _shardStart + offset;
                    shard.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 1f : -1f) * 360f * b);
                }
            }
            if (t >= 1f)
            {
                EndBreak();
                _shieldBadge.gameObject.SetActive(false);
            }
        }

        // Puts every piece back as it was, so the next shield starts clean.
        private void EndBreak()
        {
            _badgeBreak = -1f;
            RectTransform icon = _badgeIcon.rectTransform;
            icon.anchoredPosition = Vector2.zero;
            icon.localScale = Vector3.one;
            _badgeFade.alpha = 1f;
            _shieldBadgeAmount.gameObject.SetActive(true);
            foreach (Image shard in _badgeShards)
            {
                shard.gameObject.SetActive(false);
                shard.rectTransform.anchoredPosition = _shardStart;
                shard.rectTransform.localRotation = Quaternion.identity;
            }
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

        private const float ShieldFontSize = 13f;
        // Narrower than this, the shield segment can't fit a readable number, so it is hidden.
        private const float ShieldLabelMinWidth = 12f;

        internal static void GetSegments(int vessel, int defense, out float healthEnd, out float shieldEnd)
        {
            float health = Mathf.Clamp(vessel, 0, GameConstants.MaxVessel);
            float capacity = GetCapacity(vessel, defense);
            healthEnd = health / capacity;
            shieldEnd = (health + Mathf.Max(0, defense)) / capacity;
        }

        // What a full bar stands for in HP. HP and shields use the same scale, even when a shield takes the
        // total above max HP. The name plates place their 10 HP tick lines with it.
        internal static float GetCapacity(int vessel, int defense)
        {
            float protectedHealth = Mathf.Clamp(vessel, 0, GameConstants.MaxVessel) + Mathf.Max(0, defense);
            return Mathf.Max(GameConstants.MaxVessel, protectedHealth);
        }

        /// <summary>The dark outline colour for the Vessel and shield numbers on HP bars.</summary>
        internal static readonly Color BarTextOutline = new Color(0.04f, 0.06f, 0.1f, 1f);

        // fontSize 0 keeps the shared default; the name plates ask for a larger, readable number.
        internal static RectTransform CreateShield(RectTransform health, float fontSize = 0f)
        {
            if (health == null)
                return null;
            RectTransform shield = UiKit.CreateRect("ShieldFill", health.parent);
            shield.SetSiblingIndex(health.GetSiblingIndex() + 1);
            var image = shield.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = ShieldColor;
            image.raycastTarget = false;
            // The shield's value is written on the segment itself (it used to be "+ N" after the HP text).
            float size = fontSize > 0f ? fontSize : ShieldFontSize;
            TMP_Text amount = UiKit.Label(shield, "ShieldAmount", "", size, UiKit.InterBold, Color.white);
            UiKit.Stretch((RectTransform)amount.transform);
            amount.textWrappingMode = TextWrappingModes.NoWrap;
            amount.enableAutoSizing = true;
            amount.fontSizeMin = 8f;
            amount.fontSizeMax = size;
            amount.margin = Vector4.zero;
            // A dark outline so the white number reads on the light blue (asked for 2026-12-01; it was plain before).
            // TextOutline copies, since a uGUI Outline does nothing on TMP text.
            TextOutline.Add(amount, BarTextOutline, 1.5f);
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
            // FindLabel, not GetComponentInChildren: that would return one of the outline copies.
            TMP_Text amount = TextOutline.FindLabel(shield);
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
        // The ring's own red is lighter than the bar's, so it stands out against the dark portrait and stone.
        // The bar keeps HealthColor: it sits on a light-edged track where the darker red already reads.
        internal static readonly Color RingHealthColor = new Color32(232, 50, 74, 255);
        private static readonly Color OutlineColor = new Color32(12, 4, 8, 255);
        private static readonly Color TrackColor = new Color(.18f, .025f, .035f, 1);
        private const float OutlineWidth = 1.5f;
        // 5 read as too thin (2026-11-29). ApostlePortraitSync refits the portrait to this, so it can be tried
        // live in Play mode from the Inspector.
        [SerializeField, Range(2f, 12f)] private float thickness = 8f;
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
            Rect r = rectTransform.rect;
            float outer = Mathf.Min(r.width, r.height) / 2;
            float inner = outer - thickness;
            // A dark ring under everything, a little wider on both sides, so the band has a crisp outline.
            DrawArc(mesh, 0f, 1f, OutlineColor, outer + OutlineWidth, inner - OutlineWidth);
            DrawArc(mesh, 0f, 1f, TrackColor, outer, inner);
            DrawArc(mesh, 0f, _health, _corrupted ? ApostleBarStatus.CorruptedTint : RingHealthColor, outer, inner);
            DrawArc(mesh, _health, _trail, TrailColor, outer, inner);
            DrawArc(mesh, _health, _shield, ApostleHealthDisplay.ShieldColor, outer, inner);
        }
        private void DrawArc(VertexHelper mesh, float from, float to, Color tint, float radius, float innerRadius)
        {
            if (to <= from)
                return;
            Rect r = rectTransform.rect;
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
                mesh.AddVert(r.center + pointA * innerRadius, tint, Vector2.zero);
                mesh.AddVert(r.center + pointB * innerRadius, tint, Vector2.zero);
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
