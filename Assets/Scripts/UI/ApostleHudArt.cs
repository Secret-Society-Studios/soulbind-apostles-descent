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
            Label(root, "Name", PlayerNames.Get(id), 117, 36, 100, 16, 10);
            view._hp = Label(root, "HP", "", 23, 96, 62, 18, 14);
            view._hp.enableAutoSizing = true;
            view._hp.fontSizeMin = 9f;
            view._hp.fontSizeMax = 14f;
            var hpOutline = view._hp.gameObject.AddComponent<Outline>();
            hpOutline.effectColor = new Color(.18f, .015f, .025f, 1);
            hpOutline.effectDistance = new Vector2(1, -1);
            // No status line under the art ("CORRUPTED • SOULS LOCKED" / "OUT"): the LOCK badge on the Souls bar
            // and the "!" on the HP ring already say it.
            view._souls = Label(root, "Souls", "", 119, 53, 92, 14, 10);
            view._corruption = Label(root, "Corruption", "", 119, 70, 92, 14, 10);
            view._fullSoulLock = ApostleBarStatus.Create(view._souls.rectTransform, "LOCK", UiKit.GoldBright, 29f, 13f);
            view._fullCorruptionMark = ApostleBarStatus.Create(ringRect, "!", ApostleBarStatus.CorruptedTint, 16f, 16f);
            UiKit.At(view._fullCorruptionMark, 0f, 4f, 16f, 16f);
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
            view._compactHp = Label(view._compact, "HP", "", 0, 0, 228, 22, 12);
            var compactOutline = view._compactHp.gameObject.AddComponent<Outline>();
            compactOutline.effectColor = new Color(0.04f, 0.06f, 0.1f, 1f);
            compactOutline.effectDistance = new Vector2(1f, -1f);
            Picture("StatsBackground", view._compact, null, 0, 22, 228, 24).color = UiKit.Inset;
            view._compactSoulFill = CompactFill(view._compact, "SoulBar", 30, 27, 80, 14, new Color32(130, 76, 6, 255));
            view._compactCorruptionFill = CompactFill(view._compact, "CorruptionBar", 142, 27, 78, 14, new Color32(64, 28, 110, 255));
            Picture("SoulsIcon", view._compact, skin.ApostleHudSoulIcon, 8, 25, 18, 18);
            view._compactSouls = Label(view._compact, "Souls", "", 30, 23, 80, 22, 11);
            Picture("CorruptionIcon", view._compact, skin.ApostleHudCorruptionIcon, 120, 25, 18, 18);
            view._compactCorruption = Label(view._compact, "Corruption", "", 142, 23, 78, 22, 11);
            view._compactSoulLock = ApostleBarStatus.Create(view._compactSouls.rectTransform, "LOCK", UiKit.GoldBright, 27f, 13f);
            view._compactCorruptionMark = ApostleBarStatus.Create(view._compactHp.rectTransform, "CORRUPTED",
                ApostleBarStatus.CorruptedTint, 66f, 16f);
            RectTransform tip = UiKit.Box(view._compact, "StatusDetails", UiKit.Panel, UiKit.GoldLine, 5f);
            UiKit.At(tip, 0, 47, 228, 24);
            tip.GetComponent<Image>().raycastTarget = false;
            view._details = Label(tip, "Status", "", 4, 0, 220, 24, 10);
            view.SetExpanded(false);
            return view;
        }

        public void Show(ApostleState apostle)
        {
            int vessel = SoulBind.Managers.StrikeDisplay.ShownVessel(apostle);
            int souls = StrikeDisplay.ShownSouls(apostle);
            int defense = StrikeDisplay.ShownDefense(apostle);
            string shieldAmount = ApostleHealthDisplay.ShieldAmount(defense);
            _hp.text = vessel + shieldAmount;
            _compactHp.text = $"{vessel}/{GameConstants.MaxVessel}{shieldAmount}";
            _compactSouls.text = $"{souls}/{GameConstants.SoulsToAwaken}";
            _compactCorruption.text = apostle.Corruption.ToString();
            _compactSoulFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                80f * Mathf.Clamp01((float)souls / GameConstants.SoulsToAwaken));
            _compactCorruptionFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                78f * Mathf.Clamp01((float)apostle.Corruption / GameConstants.MaxCorruption));
            ApostleHealthDisplay.GetSegments(vessel, defense, out float healthEnd, out float shieldEnd);
            _healthFill.anchorMax = new Vector2(healthEnd, 1f);
            ApostleHealthDisplay.ShowShield(_shieldFill, _healthFill, healthEnd, shieldEnd);
            bool corrupted = !apostle.IsEliminated && apostle.IsCorrupted;
            bool soullocked = !apostle.IsEliminated && apostle.IsSoullocked;
            _compactSouls.alignment = soullocked ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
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

        internal static void Show(RectTransform badge, bool visible)
        {
            if (badge != null && badge.gameObject.activeSelf != visible)
                badge.gameObject.SetActive(visible);
        }
    }

    internal static class ApostleHealthDisplay
    {
        internal static readonly Color32 ShieldColor = new Color32(155, 210, 244, 255);

        internal static string ShieldAmount(int defense) => defense > 0 ? $" + {defense}" : string.Empty;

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
            shield.gameObject.SetActive(false);
            return shield;
        }

        internal static void ShowShield(RectTransform shield, RectTransform health, float healthEnd, float shieldEnd)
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
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            DrawArc(mesh, 0f, 1f, new Color(.18f, .025f, .035f, 1));
            DrawArc(mesh, 0f, _health, _corrupted ? ApostleBarStatus.CorruptedTint : HealthColor);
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
