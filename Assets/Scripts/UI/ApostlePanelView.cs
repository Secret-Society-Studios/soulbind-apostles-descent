using System;
using SoulBind.Utility;
using SoulBind.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// One Apostle's portrait box in the HUD: portrait, name, status, Vessel with shields, Corruption and Souls.
    /// Display only. Bars are fill rectangles whose width is set from the numbers, or Filled images
    /// once UiSkin gives them real sprites.
    /// </summary>
    public sealed class ApostlePanelView : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private Image background;
        [Tooltip("The portrait square, tinted in the Apostle's color (placeholder until portrait art exists).")]
        [SerializeField] private Image colorStripe;
        [SerializeField] private TMP_Text portraitText;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private RectTransform vesselFill;
        [SerializeField] private TMP_Text vesselText;
        [SerializeField] private RectTransform corruptionFill;
        [SerializeField] private Image corruptionFillImage;
        [SerializeField] private TMP_Text corruptionText;
        [SerializeField] private TMP_Text statsText;

        [Header("Colors")]
        [SerializeField] private Color normalBackground = new Color(0.16f, 0.15f, 0.14f, 0.95f);
        [SerializeField] private Color currentTurnBackground = new Color(0.30f, 0.26f, 0.21f, 0.95f);
        [SerializeField] private Color eliminatedBackground = new Color(0.10f, 0.10f, 0.10f, 0.80f);
        [SerializeField] private Color corruptionColor = new Color(0.55f, 0.30f, 0.70f);
        [SerializeField] private Color corruptedColor = new Color(0.85f, 0.15f, 0.30f);
        [SerializeField] private Color pickableBackground = new Color(0.55f, 0.20f, 0.45f, 0.95f);

        private static readonly Color EliminatedPortrait = new Color(0.35f, 0.35f, 0.35f);
        private static readonly Color SoulsColor = UiKit.Gold;

        // The Souls bar sits on the bottom row (pixels from the top, as built).
        private const float SoulsBarTop = 72f;
        private const float SoulsBarHeight = 16f;

        private const float BuffListGap = 6f;
        private static readonly Color BuffListBackground = new Color(0.07f, 0.06f, 0.05f, 0.85f);

        private bool _hasPortrait;
        private ApostleHudArt _hudArt;
        private Image _targetOutline;
        public bool UsesHudArt => _hudArt != null;
        private bool _readableLayout;
        public static readonly Vector2 ReadableSize = new Vector2(420f, 207f);
        private RectTransform _soulsFill;
        private RectTransform _shieldFill;
        private RectTransform _soulLockBadge;
        private RectTransform _corruptionBadge;
        private TMP_Text _soulsText;
        private Image _vesselImage;
        private Image _corruptionImage;
        private Image _soulsImage;
        private BarTrail _vesselTrail, _soulsTrail;
        private GameObject _buffList;
        private TMP_Text _buffText;
        public int ApostleId { get; private set; }

        internal RectTransform StatTarget(SpecialTileType type)
        {
            if (_hudArt != null)
                return _hudArt.StatTarget(type);
            switch (type)
            {
                case SpecialTileType.Heal: return vesselText != null ? vesselText.rectTransform
                    : vesselFill != null ? (RectTransform)vesselFill.parent : null;
                case SpecialTileType.Purify: return corruptionText != null ? corruptionText.rectTransform
                    : corruptionFill != null ? (RectTransform)corruptionFill.parent : null;
                default: return _soulsText != null ? _soulsText.rectTransform : statsText != null ? statsText.rectTransform : null;
            }
        }

        /// <summary>Raised with the Apostle's id when the portrait is left-clicked.</summary>
        public event Action<int> Clicked;

        // Sets up the panel for one Apostle: id, colour stripe and name.
        public void Initialize(int apostleId, Color color)
        {
            ApostleId = apostleId;
            if (colorStripe != null)
                colorStripe.color = color;
            if (nameText != null)
                nameText.text = PlayerNames.Get(ApostleId);
            if (portraitText != null)
                portraitText.text = $"A{apostleId}";

            // The background catches clicks, so the portrait can be picked as a target.
            if (background != null)
                background.raycastTarget = true;

            CreateSoulsBar();
            if (_shieldFill == null)
                _shieldFill = ApostleHealthDisplay.CreateShield(vesselFill);
            CreateBuffList();
            _vesselImage = FillImage(vesselFill);
            _corruptionImage = FillImage(corruptionFill);
            _soulsImage = FillImage(_soulsFill);
            // White lead / drain trails and number pops. The pops live on the bar, so they disappear with it when
            // the HUD art takes over (ApostleHudArt does the same job itself).
            if (vesselFill != null)
                _vesselTrail = BarTrail.Attach(gameObject, vesselFill, _vesselImage, (RectTransform)vesselFill.parent,
                    BarTrail.HealPopColor, popOnLoss: true);
            if (_soulsFill != null)
                _soulsTrail = BarTrail.Attach(gameObject, _soulsFill, _soulsImage, (RectTransform)_soulsFill.parent,
                    BarTrail.SoulPopColor, popOnLoss: false);
            if (vesselFill != null)
                _corruptionBadge =ApostleBarStatus.Create((RectTransform)vesselFill.parent, "CORRUPTED",
                    ApostleBarStatus.CorruptedTint, 68f, 16f);
            if (_soulsFill != null)
                _soulLockBadge = ApostleBarStatus.Create((RectTransform)_soulsFill.parent, "LOCK", UiKit.GoldBright, 38f, 16f);
        }

        // The Souls bar is a copy of the Vessel bar, made at runtime so the HUD needs no rebuild.
        private void CreateSoulsBar()
        {
            if (vesselFill == null || _soulsFill != null)
                return;
            var vesselBar = (RectTransform)vesselFill.parent;
            var bar = (RectTransform)Instantiate(vesselBar.gameObject, transform).transform;
            bar.name = "SoulsBar";
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.offsetMin = new Vector2(vesselBar.offsetMin.x, -SoulsBarTop - SoulsBarHeight);
            bar.offsetMax = new Vector2(vesselBar.offsetMax.x, -SoulsBarTop);

            _soulsFill = (RectTransform)bar.Find("Fill");
            var fill = FillImage(_soulsFill);
            if (fill != null)
                fill.color = SoulsColor;
            Transform label = bar.Find("Label");
            _soulsText = label != null ? (TMP_Text)label.GetComponent(typeof(TMP_Text)) : null;

        }

        // Buffs in force or starting next round, one per line beside the player panel.
        private void CreateBuffList()
        {
            if (_buffList != null)
                return;
            _buffList = new GameObject("BuffList", typeof(RectTransform));
            _buffList.layer = gameObject.layer;
            var rect = (RectTransform)_buffList.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-BuffListGap, 0f);

            var back = (Image)_buffList.AddComponent(typeof(Image));
            back.color = BuffListBackground;
            back.raycastTarget = false;

            var column = _buffList.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(10, 10, 6, 6);
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = false;
            column.childForceExpandHeight = false;

            var fitter = _buffList.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var label = new GameObject("Text", typeof(RectTransform));
            label.layer = gameObject.layer;
            label.transform.SetParent(rect, false);
            var text = label.AddComponent<TextMeshProUGUI>();
            text.fontSize = 18f;
            UiKit.ApplyTypography(text);
            text.alignment = TextAlignmentOptions.Right;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            _buffText = text;

            _buffList.SetActive(false);
        }

        /// <summary>A larger layout for the local player's corner panel.</summary>
        public void UseReadableLayout()
        {
            if (_readableLayout)
                return;
            _readableLayout = true;
            var rect = (RectTransform)transform;
            _hudArt = ApostleHudArt.Create(rect, ApostleId, ReadableSize.x,
                colorStripe != null ? colorStripe.sprite : null, alwaysExpanded: true, showSeat: true);
            var buffs = (RectTransform)_buffList.transform;
            buffs.pivot = new Vector2(0f, 1f);
            buffs.anchoredPosition = new Vector2(0f, -BuffListGap);
            float artLift = 0f;
            if (_hudArt != null)
            {
                var artRect = (RectTransform)_hudArt.transform;
                artLift = 170f - artRect.anchoredPosition.y;
                artRect.anchoredPosition += Vector2.up * artLift;
                buffs.anchoredPosition += Vector2.up * artLift;
                foreach (Transform child in transform)
                    if (child != _hudArt.transform && child != _buffList.transform &&
                        (statusText == null || child != statusText.transform))
                        child.gameObject.SetActive(false);
                // The readable layout is your own panel. Its invisible background covered 420 x 207, far more
                // than the art, and swallowed board taps under the empty part. You never pick yourself as a
                // combo target (the only use of a portrait click), so it doesn't need to catch clicks at all.
                if (background != null) { background.sprite = null; background.color = Color.clear; background.raycastTarget = false; }
            }
            rect.sizeDelta = ReadableSize;
            LayoutElement layout = GetComponent<LayoutElement>();
            if (layout != null)
            {
                layout.minWidth = layout.preferredWidth = ReadableSize.x;
                layout.minHeight = layout.preferredHeight = ReadableSize.y;
            }
            if (colorStripe != null)
                UiKit.At(colorStripe.rectTransform, 12f, 60f, 56f, 64f);
            PlaceReadableText(nameText, 12f, 10f, 220f, 26f, 20f, TextAlignmentOptions.Left);
            PlaceReadableText(statusText, 240f, 12f, 128f, 22f, 14f, TextAlignmentOptions.Right);
            PlaceReadableBar(vesselFill, vesselText, 42f, 286f);
            if (vesselText != null)
            {
                vesselText.enableAutoSizing = true;
                vesselText.fontSizeMin = 13f;
                vesselText.fontSizeMax = 20f;
                vesselText.overflowMode = TextOverflowModes.Ellipsis;
            }
            PlaceReadableBar(corruptionFill, corruptionText, 76f, 286f);
            PlaceReadableBar(_soulsFill, _soulsText, 110f, 286f);
            PlaceReadableText(statsText, 278f, 110f, 90f, 28f, 20f, TextAlignmentOptions.Right);
            if (_hudArt != null)
                PlaceReadableText(statusText, 140f, -26f - artLift, 228f, 22f, 14f, TextAlignmentOptions.Right);
        }

        private static void PlaceReadableBar(RectTransform fill, TMP_Text label, float top, float width)
        {
            if (fill != null)
                UiKit.At((RectTransform)fill.parent, 82f, top, width, 28f);
            if (label == null)
                return;
            UiKit.Stretch(label.rectTransform, 4f);
            label.enableAutoSizing = false;
            label.fontSize = 20f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.alignment = TextAlignmentOptions.Center;
            label.color = UiKit.Text;
        }

        private static void PlaceReadableText(TMP_Text label, float x, float y, float width, float height,
            float size, TextAlignmentOptions alignment)
        {
            if (label == null)
                return;
            UiKit.At(label.rectTransform, x, y, width, height);
            label.enableAutoSizing = false;
            label.fontSize = size;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.alignment = alignment;
            label.color = UiKit.Text;
        }

        // The Image on a bar fill, or null when the bar is missing.
        private static Image FillImage(RectTransform fill) =>
            fill != null ? (Image)fill.GetComponent(typeof(Image)) : null;

        /// <summary>Swaps the placeholder color square for the Apostle's portrait.</summary>
        public void SetPortrait(Sprite portrait)
        {
            if (colorStripe == null || portrait == null)
                return;

            colorStripe.sprite = portrait;
            colorStripe.color = Color.white;
            colorStripe.preserveAspect = true;
            _hasPortrait = true;

            if (portraitText != null)
                portraitText.gameObject.SetActive(false);
        }

        internal void SetTargetOutline(Color color)
        {
            if (_targetOutline == null && color.a > 0f)
            {
                RectTransform portrait = transform.Find("Portrait") as RectTransform;
                _targetOutline = UiKit.AddBorder(portrait != null ? portrait : (RectTransform)transform, color, 5f, 7f);
                _targetOutline.name = "TargetOutline";
            }
            if (_targetOutline != null)
            {
                _targetOutline.enabled = color.a > 0f;
                _targetOutline.color = color;
            }
        }

        /// <summary>
        /// Shows the Apostle's current numbers. Called whenever the match state changes.
        /// isPickable highlights the portrait when the player is choosing a target for an effect.
        /// </summary>
        public void Show(ApostleState apostle, bool isCurrentTurn, bool isAwakened, bool isPickable = false)
        {
            if (_hudArt != null) _hudArt.Show(apostle);
            if (_hasPortrait && colorStripe != null)
                colorStripe.color = apostle.IsEliminated ? EliminatedPortrait : Color.white;

            if (background != null)
            {
                background.color = apostle.IsEliminated ? eliminatedBackground
                    : isPickable ? pickableBackground
                    : isCurrentTurn ? currentTurnBackground
                    : normalBackground;
            }

            if (statusText != null)
            {
                statusText.text = apostle.IsEliminated ? "OUT"
                    : isPickable ? "PICK"
                    : isAwakened ? "AWAKENED"
                    : isCurrentTurn ? "TURN"
                    : string.Empty;
            }

            int vessel = SoulBind.Managers.StrikeDisplay.ShownVessel(apostle);
            int souls = SoulBind.Managers.StrikeDisplay.ShownSouls(apostle);
            int defense = SoulBind.Managers.StrikeDisplay.ShownDefense(apostle);
            int corruption = SoulBind.Managers.StrikeDisplay.ShownCorruption(apostle);
            bool corrupted = corruption >= GameConstants.CorruptionThreshold;
            ApostleHealthDisplay.GetSegments(vessel, defense, out float healthEnd, out float shieldEnd);
            if (_vesselTrail != null)
                _vesselTrail.Set(healthEnd, vessel);
            else
                SetFill(vesselFill, _vesselImage, healthEnd);
            ApostleHealthDisplay.ShowShield(_shieldFill, vesselFill, healthEnd, shieldEnd, defense);
            ApostleBarStatus.Show(_corruptionBadge, !apostle.IsEliminated && corrupted);
            ApostleBarStatus.Show(_soulLockBadge, !apostle.IsEliminated && corrupted);
            if (vesselText != null)
                vesselText.text = $"Vessel {vessel}/{GameConstants.MaxVessel}"; // the shield number is on the bar

            SetFill(corruptionFill, _corruptionImage, (float)corruption / GameConstants.MaxCorruption);
            if (corruptionFillImage != null && KeepsGameColours(corruptionFillImage))
                corruptionFillImage.color = corrupted ? corruptedColor : corruptionColor;
            if (corruptionText != null)
                corruptionText.text = corrupted ? $"Corruption {corruption}  CORRUPTED"
                                                          : $"Corruption {corruption}";

            if (_soulsTrail != null)
                _soulsTrail.Set((float)souls / GameConstants.SoulsToAwaken, souls);
            else
                SetFill(_soulsFill, _soulsImage, (float)souls / GameConstants.SoulsToAwaken);
            if (_soulsText != null)
                _soulsText.text = $"Souls {souls}/{GameConstants.SoulsToAwaken}";

            if (statsText != null)
                statsText.text = _soulsFill != null ? string.Empty : $"Souls {souls}/{GameConstants.SoulsToAwaken}";

            if (_hudArt != null && background != null) background.color = Color.clear;
            ShowBuffs(apostle);
        }

        // Lists the buffs, and hides the list when there are none.
        private void ShowBuffs(ApostleState apostle)
        {
            if (_buffList == null)
                return;
            string buffs = BuffText.Format(apostle, "\n");
            _buffText.text = buffs;
            bool show = buffs.Length > 0;
            if (_buffList.activeSelf != show)
                _buffList.SetActive(show);
        }

        // A fill drawn from real art keeps its own colours unless the skin says to tint it.
        private static bool KeepsGameColours(Image fill)
        {
            UiSkin skin = UiSkin.Current;
            return fill.type != Image.Type.Filled || skin == null || skin.TintFills;
        }

        // A left click on the panel selects that Apostle.
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                Clicked?.Invoke(ApostleId);
        }

        // A placeholder fill stretches from the left edge to this fraction of the bar's width;
        // a skinned (Filled) one stays full width and fills by fillAmount, so its art never squashes.
        private static void SetFill(RectTransform fill, Image image, float fraction)
        {
            if (fill == null)
                return;
            fraction = Mathf.Clamp01(fraction);
            if (image != null && image.type == Image.Type.Filled)
            {
                fill.anchorMax = Vector2.one;
                image.fillAmount = fraction;
                return;
            }
            fill.anchorMax = new Vector2(fraction, 1f);
        }
    }
}
