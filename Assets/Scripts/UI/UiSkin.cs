using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace SoulBind.UI
{
    /// <summary>
    /// The art slots for the HUD's bars (Capacity, Vessel (HP), Corruption and Souls) and the quick chat emotes.
    /// It lives at Assets/Resources/UiSkin.asset. Drag a sprite into a slot and that part of the bar
    /// uses it; an empty slot keeps the code-drawn placeholder, so the art can arrive one piece at a time.
    /// Frames and backs should be 9-sliced in the Sprite Editor; fills are drawn as Filled, Horizontal.
    /// Panels, buttons and the game frame are tinted by the game, so draw them in white and greys.
    /// </summary>
    [CreateAssetMenu(menuName = "SoulBind/UI Skin", fileName = "UiSkin")]
    public sealed class UiSkin : ScriptableObject
    {
        [Header("Apostle portraits (Crimson, Azure, Emerald, Gold, Violet, Ember)")]
        [SerializeField] private Sprite[] apostlePortraits = new Sprite[6];
        public Sprite GetApostlePortrait(int paletteIndex) =>
            apostlePortraits != null && paletteIndex >= 0 && paletteIndex < apostlePortraits.Length
                ? apostlePortraits[paletteIndex] : null;

        [Header("Apostle HUD artwork")]
        [SerializeField] private Sprite apostleHudFrame;
        public Sprite ApostleHudFrame => apostleHudFrame;
        [SerializeField] private Sprite apostleHudSouls;
        public Sprite ApostleHudSouls => apostleHudSouls;
        [SerializeField] private Sprite apostleHudCorruption;
        public Sprite ApostleHudCorruption => apostleHudCorruption;
        [SerializeField] private Sprite apostleHudHeart;
        public Sprite ApostleHudHeart => apostleHudHeart;
        [SerializeField] private Sprite apostleHudSoulIcon;
        public Sprite ApostleHudSoulIcon => apostleHudSoulIcon;
        [SerializeField] private Sprite apostleHudCorruptionIcon;
        public Sprite ApostleHudCorruptionIcon => apostleHudCorruptionIcon;
        [SerializeField] private Sprite apostleHudDefenseIcon;
        public Sprite ApostleHudDefenseIcon => apostleHudDefenseIcon;

        [Header("Opponent name plates (all optional: empty keeps the drawn look)")]
        [Tooltip("The plate's backdrop and border in one picture. 9-slice it. Draw it in white and grey: the game tints it gold on the current turn and purple while it can be picked.")]
        [SerializeField] private Sprite plateFrame;
        [Tooltip("The seat number's diamond, drawn already rotated (about 42 x 42 on the plate). The number is drawn over it, upright.")]
        [SerializeField] private Sprite plateSeatDiamond;
        [Tooltip("One Souls or Corruption pip, drawn in white (about 3 x 12). The game tints it lit or unlit.")]
        [SerializeField] private Sprite platePip;
        public Sprite PlateFrame => plateFrame;
        public Sprite PlateSeatDiamond => plateSeatDiamond;
        public Sprite PlatePip => platePip;

        [Header("Capacity bar (above your hand)")]
        [Tooltip("One unspent Capacity point.")]
        [SerializeField] private Sprite capacityPipLit;
        [Tooltip("One spent Capacity point.")]
        [SerializeField] private Sprite capacityPipSpent;
        [Tooltip("Optional frame around the whole row of pips.")]
        [SerializeField] private Sprite capacityFrame;

        [Header("Vessel (HP) bar")]
        [SerializeField] private Sprite vesselBack;
        [SerializeField] private Sprite vesselFill;
        [SerializeField] private Sprite vesselFrame;

        [Header("Corruption bar")]
        [SerializeField] private Sprite corruptionBack;
        [SerializeField] private Sprite corruptionFill;
        [SerializeField] private Sprite corruptionFrame;

        [Header("Souls bar")]
        [SerializeField] private Sprite soulsBack;
        [SerializeField] private Sprite soulsFill;
        [SerializeField] private Sprite soulsFrame;

        [Header("Quick chat emotes")]
        [Tooltip("One sprite per emote slot (QuickChat.EmoteCount = 8). An empty slot shows a numbered placeholder.")]
        [SerializeField] private Sprite[] emotes = new Sprite[8];

        [Header("Menu icons")]
        [SerializeField] private Sprite menuAvatarIcon;
        [SerializeField] private Sprite menuCollectionIcon;
        [SerializeField] private Sprite menuSettingsIcon;
        [SerializeField] private Sprite gameChatIcon;
        [SerializeField] private Sprite gameRecenterIcon;
        [Tooltip("Icon on the in-game Turn Queue button. Draw it white: it shows as drawn. Empty shows the words.")]
        [SerializeField] private Sprite gameTurnQueueIcon;
        public Sprite MenuAvatarIcon => menuAvatarIcon;
        public Sprite MenuCollectionIcon => menuCollectionIcon;
        public Sprite MenuSettingsIcon => menuSettingsIcon;
        public Sprite GameChatIcon => gameChatIcon;
        public Sprite GameRecenterIcon => gameRecenterIcon;
        public Sprite GameTurnQueueIcon => gameTurnQueueIcon;

        [Header("Main menu design (Art/UI/MainMenu)")]
        [Tooltip("Full-screen still background. An animated one goes in FxLibrary > Main Menu Background.")]
        [SerializeField] private Sprite menuBackground;
        [SerializeField] private Sprite menuLogo;
        [Tooltip("Boxes and cards behind menu content. 9-slice it.")]
        [SerializeField] private Sprite menuPanel;
        [SerializeField] private Sprite menuButton;
        [SerializeField] private Sprite menuButtonPressed;
        [SerializeField] private Sprite menuButtonHighlighted;
        [SerializeField] private Sprite secondaryButton;
        [SerializeField] private Sprite secondaryButtonHighlighted;
        [SerializeField] private Sprite secondaryButtonPressed;
        [SerializeField] private Sprite menuBackButton;
        [Tooltip("The decorative border on menu containers, panels and buttons. 9-slice it, with a clear middle.")]
        [SerializeField] private Sprite menuFrame;

        [Header("In-game menu design (Art/UI/InGame)")]
        [Tooltip("The Menu, Settings, Help and result boxes. 9-slice it.")]
        [SerializeField] private Sprite gamePanel;
        [SerializeField] private Sprite gameButton;
        [SerializeField] private Sprite gameButtonPressed;
        [Tooltip("The border laid over panels and buttons. 9-slice it, with a clear middle. Draw it white: the game tints it gold.")]
        [SerializeField] private Sprite gameFrame;
        [SerializeField] private Sprite gameMenuIcon;
        [SerializeField] private Sprite gameHelpIcon;
        [SerializeField] private Sprite gameBanner;

        [Header("Phase start banner (Art/UI/InGame)")]
        [Tooltip("The round medallion behind the Roman numeral. Drawn square (about 96 px on the 1280x720 canvas). Empty: a drawn gold-ringed disc.")]
        [SerializeField] private Sprite phaseMedallion;
        [Tooltip("The whole ribbon including its folded tails, about 520 x 64. Empty: the in-game banner band with drawn tails.")]
        [SerializeField] private Sprite phaseRibbon;
        [Tooltip("One folded ribbon tail, drawn for the right-hand end (the game flips it for the left). Used only when Phase Ribbon is empty.")]
        [SerializeField] private Sprite phaseRibbonTail;

        [Header("Studio opening (Art/UI/StudioIntro)")]
        [SerializeField] private Sprite unitySplashLogo;
        [Tooltip("Shown after Made with Unity, before the main menu. A video wins over the logo.")]
        [SerializeField] private VideoClip studioVideo;
        [Tooltip("Still logo that fades in and out when there is no video.")]
        [SerializeField] private Sprite studioLogo;
        [SerializeField] private Color studioBackground = Color.black;
        [Tooltip("How long the logo stays up, in seconds (fades included). Videos play to the end.")]
        [SerializeField] private float studioSeconds = 3f;
        [Tooltip("Duration of each intro fade, in seconds. Skipping also fades out smoothly.")]
        [SerializeField, Min(0.05f)] private float studioFadeSeconds = 0.6f;

        [Header("Colours")]
        [Tooltip("Off: fill sprites show their own colours. On: the game still tints them " +
                 "(Corruption turns red when Corrupted, for example). Draw fills white to tint them.")]
        [SerializeField] private bool tintFills;

        public Sprite CapacityPipLit => capacityPipLit;
        public Sprite CapacityPipSpent => capacityPipSpent;
        public Sprite CapacityFrame => capacityFrame;
        public bool TintFills => tintFills;
        public VideoClip StudioVideo => studioVideo;
        public Sprite UnitySplashLogo => unitySplashLogo;
        public Sprite StudioLogo => studioLogo;
        public Color StudioBackground => studioBackground;
        public float StudioSeconds => studioSeconds;
        public float StudioFadeSeconds => studioFadeSeconds;
        public Sprite MenuBackground => menuBackground;
        public Sprite MenuLogo => menuLogo;
        public Sprite MenuPanel => menuPanel;
        public Sprite MenuButton => menuButton;
        public Sprite MenuButtonPressed => menuButtonPressed;
        public Sprite MenuButtonHighlighted => menuButtonHighlighted;
        public Sprite SecondaryButton => secondaryButton;
        public Sprite SecondaryButtonHighlighted => secondaryButtonHighlighted;
        public Sprite SecondaryButtonPressed => secondaryButtonPressed;
        public Sprite MenuBackButton => menuBackButton;
        public Sprite MenuFrame => menuFrame;
        public Sprite GamePanel => menuPanel != null ? menuPanel : gamePanel;
        public Sprite GameButton => menuButton != null ? menuButton : gameButton;
        public Sprite GameButtonPressed => gameButtonPressed;
        public Sprite GameFrame => menuFrame != null ? menuFrame : gameFrame;
        public Sprite GameMenuIcon => gameMenuIcon;
        public Sprite GameHelpIcon => gameHelpIcon;
        public Sprite GameBanner => gameBanner;
        public Sprite PhaseMedallion => phaseMedallion;
        public Sprite PhaseRibbon => phaseRibbon;
        public Sprite PhaseRibbonTail => phaseRibbonTail;

        /// <summary>The art for emote slot index, or null to keep its placeholder.</summary>
        public Sprite GetEmote(int index) =>
            emotes != null && index >= 0 && index < emotes.Length ? emotes[index] : null;

        private static UiSkin _current;
        private static bool _looked;

        // Looked up again on every Play, even with domain reload turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _looked = false;
            _current = null;
        }

        /// <summary>The skin at Resources/UiSkin, or null if there is none (everything stays placeholder).</summary>
        public static UiSkin Current
        {
            get
            {
                if (!_looked)
                {
                    _looked = true;
                    _current = Resources.Load<UiSkin>("UiSkin");
                }
                return _current;
            }
        }

        // ---------- Applying it ----------

        /// <summary>Puts the skin's sprites on a portrait box's bars (call after GothicTheme styled it).</summary>
        public void ApplyToPortrait(Transform portrait)
        {
            if (portrait == null)
                return;
            ApplyBar(portrait.Find("VesselBar"), vesselBack, vesselFill, vesselFrame);
            ApplyBar(portrait.Find("CorruptionBar"), corruptionBack, corruptionFill, corruptionFrame);
            ApplyBar(portrait.Find("SoulsBar"), soulsBack, soulsFill, soulsFrame);
        }

        // A bar is a back Image, a "Fill" child and the theme's "ThemeFrame" child; each slot is optional.
        private void ApplyBar(Transform bar, Sprite back, Sprite fill, Sprite frame)
        {
            if (bar == null)
                return;

            var backImage = (Image)bar.GetComponent(typeof(Image));
            if (back != null && backImage != null)
            {
                backImage.sprite = back;
                backImage.type = Image.Type.Sliced;
                backImage.color = Color.white;
            }

            Transform fillChild = bar.Find("Fill");
            var fillImage = fillChild != null ? (Image)fillChild.GetComponent(typeof(Image)) : null;
            if (fill != null && fillImage != null)
            {
                // Filled keeps the art from squashing as the bar empties; the view sets fillAmount.
                fillImage.sprite = fill;
                fillImage.type = Image.Type.Filled;
                fillImage.fillMethod = Image.FillMethod.Horizontal;
                fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
                var rect = (RectTransform)fillChild;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                if (!tintFills)
                    fillImage.color = Color.white;
            }

            Transform frameChild = bar.Find("ThemeFrame");
            var frameImage = frameChild != null ? (Image)frameChild.GetComponent(typeof(Image)) : null;
            Sprite borderArt = GameFrame != null ? GameFrame : frame;
            if (borderArt != null && frameImage != null)
            {
                frameImage.sprite = borderArt;
                frameImage.type = Image.Type.Sliced;
                frameImage.fillCenter = false;
                frameImage.color = Color.white;
            }
        }
    }
}
