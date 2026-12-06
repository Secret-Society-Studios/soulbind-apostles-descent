using SoulBind.Managers;
using SoulBind.Online;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    /// <summary>
    /// The start screens, built at runtime to match the SoulBind UI Screens design canvas:
    /// Main (this file), Play Online (MainMenuView.Online.cs) and the Lobby (MainMenuView.Lobby.cs).
    /// Each screen is laid out on a 1280 x 720 design frame that scales to the screen, using the
    /// design's own numbers. The menu scene needs no hand setup (SoulBind > Create Main Menu Scene).
    /// </summary>
    public sealed partial class MainMenuView : MonoBehaviour
    {
        [Tooltip("The match scene Play loads. It must be in File > Build Settings.")]
        [SerializeField] private string gameSceneName = "SampleScene";
        [SerializeField, Range(2, 6)] private int defaultPlayers = 4;

        private enum Screen { Main, Online, Lan, Lobby, Collections, Avatar, Settings }

        private Screen _screen;
        private int _players;
        private bool _busy;
        private RectTransform _root;
        private GameObject _mainScreen;
        private TMP_Text _mainStatus;

        // Profile (top-left on the main screen)
        private TMP_InputField _nameField;
        private GameObject _profilePopup;
        private TMP_Text _profileName;
        private TMP_Text _profileInitial;
        private Image _profileAvatar;
        private RectTransform _mainUtilities;

        private GameObject _quitPopup;
        private GameObject _tutorialPopup;
        private GameObject _setupPopup;
        private const float GreetDelay = 0.6f;

        // The narrator's welcome waits for the studio opening.
        private static System.Collections.IEnumerator GreetAfterIntro()
        {
            while (StudioIntro.Showing)
                yield return null;
            yield return new WaitForSecondsRealtime(GreetDelay);
            Narrator.Welcome();
        }

        private void Start()
        {
            _players = Mathf.Clamp(defaultPlayers, 2, 6);
            _root = (RectTransform)transform;
            PlayerProfile.RecoverAbandonedMatch(); // counts a match the last run was killed in as a loss, once
            Build();
            // Menu scenes made before the camera listener was added still need to play audio.
            Camera menuCamera = Camera.main;
            if (menuCamera != null && menuCamera.GetComponent<AudioListener>() == null)
                menuCamera.gameObject.AddComponent<AudioListener>();
            GameAudio.PlayMusic(SoundLibrary.Current != null ? SoundLibrary.Current.MainMenuMusic : null);

            OnlineSession session = OnlineSession.Instance;
            if (session != null && session.InSession && session.MatchStarted)
                session.Leave(); // back from an online match
            if (OnlineSession.LastMessage != null)
            {
                _mainStatus.text = OnlineSession.LastMessage;
                OnlineSession.LastMessage = null;
            }
            ShowScreen(Screen.Main);
            StudioIntro.PlayOnce();
            StartCoroutine(GreetAfterIntro());
        }

        private void Update()
        {
            UpdateBackKey();
            OnlineSession session = OnlineSession.Instance;
            bool inRoom = session != null && session.InSession;
            if (inRoom && _screen != Screen.Lobby && _screen != Screen.Avatar)
                ShowScreen(Screen.Lobby);
            else if (!inRoom && (_screen == Screen.Lobby || (_screen == Screen.Avatar && _avatarFromLobby)))
            {
                // The room ended: the host left, or the connection dropped.
                if (OnlineSession.LastMessage != null)
                {
                    if (_lastRoomWasLan)
                        _lanStatus.text = OnlineSession.LastMessage;
                    else
                        ShowOnlineStatus(OnlineSession.LastMessage);
                    OnlineSession.LastMessage = null;
                }
                ShowScreen(_lastRoomWasLan ? Screen.Lan : Screen.Online);
            }

            if (_screen == Screen.Avatar)
                AnimateAvatarPreview();
            else if (_screen == Screen.Lobby)
                ShowLobby(session, false);
            else if (_screen == Screen.Online)
                UpdateRoomList();
        }

        // ---------- Screen-corner pins (UI-11) ----------

        // The menu frame is 16:9 and a phone is about 20:9, so corner furniture pinned to the frame's corners floats
        // well inside the screen. A pinned rect follows the corner of the real screen's safe area instead (clear of the
        // notch and the gesture bar), while the central content stays in the frame.
        private enum PinCorner { TopLeft, TopRight, BottomRight }

        private struct Pin
        {
            public RectTransform Rect;
            public PinCorner Corner;
            public float MarginX;
            public float MarginY;
        }

        private readonly System.Collections.Generic.List<Pin> _pins = new System.Collections.Generic.List<Pin>();

        // Keeps rect a margin away from a corner of the safe area. marginX and marginY are the distances the layout
        // had from the frame's own edge, so a 16:9 screen looks exactly as before.
        private void PinToScreenCorner(RectTransform rect, PinCorner corner, float marginX, float marginY)
        {
            _pins.Add(new Pin { Rect = rect, Corner = corner, MarginX = marginX, MarginY = marginY });
        }

        private void LateUpdate()
        {
            if (_pins.Count == 0 || _root == null || UnityEngine.Screen.width <= 0 || UnityEngine.Screen.height <= 0)
                return;
            float scale = Mathf.Min(_root.rect.width / 1280f, _root.rect.height / 720f);
            if (scale <= 0f)
                return;
            // The screen's edges and the safe area's, in the frame's design pixels (the frame is centred and scaled).
            float halfW = _root.rect.width / scale * 0.5f;
            float halfH = _root.rect.height / scale * 0.5f;
            Rect safe = UnityEngine.Screen.safeArea;
            float sw = UnityEngine.Screen.width;
            float sh = UnityEngine.Screen.height;
            float left = 640f - halfW + safe.xMin / sw * halfW * 2f;
            float right = 640f + halfW - (sw - safe.xMax) / sw * halfW * 2f;
            float top = 360f - halfH + (sh - safe.yMax) / sh * halfH * 2f;
            float bottom = 360f + halfH - safe.yMin / sh * halfH * 2f;
            for (int i = 0; i < _pins.Count; i++)
            {
                Pin pin = _pins[i];
                if (pin.Rect == null)
                    continue;
                Vector2 size = pin.Rect.sizeDelta;
                float x = pin.Corner == PinCorner.TopLeft ? left + pin.MarginX : right - pin.MarginX - size.x;
                float y = pin.Corner == PinCorner.BottomRight ? bottom - pin.MarginY - size.y : top + pin.MarginY;
                pin.Rect.anchoredPosition = new Vector2(x, -y);
            }
        }

        // Shows one menu screen and hides the rest.
        private void ShowScreen(Screen screen)
        {
            if (screen == Screen.Avatar)
            {
                _avatarFromLobby = _screen == Screen.Lobby;
                _avatarSaveStatus.text = string.Empty;
                ShowAvatarColor();
            }
            _screen = screen;
            _mainScreen.SetActive(screen == Screen.Main);
            _collectionsScreen.SetActive(screen == Screen.Collections);
            _avatarScreen.SetActive(screen == Screen.Avatar);
            _settingsScreen.SetActive(screen == Screen.Settings);
            _onlineScreen.SetActive(screen == Screen.Online);
            _lanScreen.SetActive(screen == Screen.Lan);
            _lobbyScreen.SetActive(screen == Screen.Lobby);
            if (screen == Screen.Online)
                OnOpenOnline();
            else if (screen == Screen.Lobby)
            {
                _lobbyStatus.text = string.Empty;
                ShowLobby(OnlineSession.Instance, true);
            }
            if (screen == Screen.Main)
                ShowProfileName();
        }

        // ---------- Main screen actions ----------

        // PLAY: the first time offers the tutorial before anything is chosen, then Match Setup.
        // Every seat but yours is played by a bot.
        private void PlayBots()
        {
            if (TutorialProgress.IsDone)
            {
                OpenSetup();
                return;
            }
            _tutorialPopup.transform.SetAsLastSibling();
            _tutorialPopup.SetActive(true);
        }

        // The tutorial: one guided match against a bot, whatever the Apostles count says.
        private void PlayTutorial()
        {
            MatchSettings.SetTutorial();
            SceneManager.LoadScene(gameSceneName);
        }

        // "Not now" counts as done, so the offer doesn't nag; the offer's text says so and the menu keeps a Tutorial button.
        private void NotNowTutorial()
        {
            TutorialProgress.MarkDone();
            _tutorialPopup.SetActive(false);
            OpenSetup();
        }

        // Closes the offer. Nothing is decided, so the next PLAY asks again.
        private void CancelTutorial() => _tutorialPopup.SetActive(false);

        // Asks "Quit the game?" before closing anything.
        private void AskToQuit()
        {
            _quitPopup.transform.SetAsLastSibling();
            _quitPopup.SetActive(true);
        }

        // Closes the quit box without quitting.
        private void CancelQuit() => _quitPopup.SetActive(false);

        // Quits the game, or stops Play mode in the editor.
        private void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------- Building ----------

        // Builds the background and every menu screen once.
        private void OnDestroy() => Kit.MenuFrames = false;

        private void Build()
        {
            Kit.MenuFrames = true;
            Sprite picture = UiSkin.Current != null ? UiSkin.Current.MenuBackground : null;
            MenuBackdrop.Create(_root, picture, Kit.Background);

            BuildMain();
            BuildCollections();
            BuildAvatar();
            BuildSettings();
            BuildOnline();
            BuildLan();
            BuildLobby();
            BuildProfilePopup();
            BuildPortraitPicker(); // after the profile page, so it draws over it
            BuildQuitPopup();
            BuildSetupPopup(); // before the tutorial offer, so that draws over it
            BuildTutorialPopup();
        }

        // Builds the main screen: profile card, play buttons and the rest.
        private void BuildMain()
        {
            RectTransform frame = Kit.CreateFrame(_root, "MainScreen");
            _mainScreen = frame.gameObject;

            BuildTitle(frame);

            RectTransform column = Kit.At(Kit.CreateRect("Column", frame), 56f, 314f, 420f, PlayButtonHeight + (Application.isMobilePlatform ? 2f : 3f) * (MenuButtonHeight + MenuButtonGap));
            // One big PLAY starts a match against bots at once (the first time it offers the tutorial).
            // The rows below it start after its height, since it is taller than the other buttons.
            TMP_Text play = Kit.Button(column, "Play", "PLAY", Kit.ButtonStyle.Primary, PlayBots, 32f,
                distinguishMenuStyles: true);
            Kit.At((RectTransform)play.transform.parent, 0f, 0f, 420f, PlayButtonHeight);
            float rowsTop = PlayButtonHeight + MenuButtonGap;
            AddMenuButton(column, 0, "Multiplayer", Kit.ButtonStyle.Secondary, () => ShowScreen(Screen.Online), rowsTop);
            // A practice match against one bot, with a coach, before playing for real.
            AddMenuButton(column, 1, "Tutorial", Kit.ButtonStyle.Secondary, PlayTutorial, rowsTop);
            // No How to Play here: the Tutorial teaches the rules, and the match's "?" opens the help popup.
            // Shown on phones too: Back also asks to quit, but players on gesture navigation may not know that.
            AddMenuButton(column, 2, "Quit", Kit.ButtonStyle.Ghost, AskToQuit, rowsTop);
            UiSkin skin = UiSkin.Current;
            _mainUtilities = Kit.At(Kit.CreateRect("Utilities", frame), 944f, 506f, 280f, 172f); // 72 card + 12 + 88 tiles
            PinToScreenCorner(_mainUtilities, PinCorner.BottomRight, 56f, 42f);
            BuildProfileCard(_mainUtilities);
            AddFooterButton(_mainUtilities, 0, "Collections", skin != null ? skin.MenuCollectionIcon : null, () => ShowScreen(Screen.Collections));
            AddFooterButton(_mainUtilities, 1, "Avatar", skin != null ? skin.MenuAvatarIcon : null, () => ShowScreen(Screen.Avatar));
            AddFooterButton(_mainUtilities, 2, "Settings", skin != null ? skin.MenuSettingsIcon : null, () => ShowScreen(Screen.Settings));

            _mainStatus = Kit.Label(frame, "Status", "", Kit.Readable(14f), Kit.Inter, Kit.Gold);
            _mainStatus.richText = false;
            Kit.At(_mainStatus.rectTransform, 56f, 672f, 620f, 30f);

            TMP_Text version = Kit.Label(frame, "Version", "v" + Application.version, Kit.Readable(14f), Kit.Inter, Kit.Muted,
                TextAlignmentOptions.Right);
            Kit.At(version.rectTransform, 724f, 24f, 500f, 28f);
            PinToScreenCorner(version.rectTransform, PinCorner.TopRight, 56f, 24f);
        }

        // The logo art above the column, or the drawn emblem and text when UiSkin has none.
        private static void BuildTitle(RectTransform frame)
        {
            Sprite logo = UiSkin.Current != null ? UiSkin.Current.MenuLogo : null;
            if (logo != null)
            {
                RectTransform area = Kit.At(Kit.CreateRect("Logo", frame), 36f, 126f, 460f, 166f);
                Image image = area.gameObject.AddComponent<Image>();
                image.sprite = logo;
                image.preserveAspect = true;
                image.raycastTarget = false;
                return;
            }

            // Emblem: two rings, then the title and subtitle.
            RectTransform ring = Kit.Circle(frame, "Emblem", 56f, Color.clear, Kit.Gold, 2f);
            Kit.At(ring, 238f, 126f, 56f, 56f);
            RectTransform inner = Kit.Circle(ring, "Inner", 32f, Color.clear, Kit.GoldLine, 2f);
            Kit.At(inner, 12f, 12f, 32f, 32f);

            TMP_Text title = Kit.Label(frame, "Title", "SoulBind", 84f, Kit.DisplayHeavy, Kit.Title);
            Kit.At(title.rectTransform, 36f, 184f, 460f, 92f);
            title.characterSpacing = 4f;
            TMP_Text subtitle = Kit.Label(frame, "Subtitle", "APOSTLE'S DESCENT", 22f, Kit.Display, Kit.Soft);
            Kit.At(subtitle.rectTransform, 36f, 272f, 460f, 32f);
            subtitle.characterSpacing = 12f;
        }

        /// <summary>‹ count ›, the left button at x, y. Returns the count's text. 60x60 buttons for phone thumbs, 176 wide in all.</summary>
        private static TMP_Text BuildStepper(RectTransform parent, float x, float y, System.Action<int> change)
        {
            TMP_Text fewer = Kit.Button(parent, "Fewer", "‹", Kit.ButtonStyle.Secondary, () => change(-1), 30f, 8f);
            Kit.At((RectTransform)fewer.transform.parent, x, y, 60f, 60f);
            TMP_Text count = Kit.Label(parent, "Count", "4", 30f, Kit.Display, Kit.Text);
            Kit.At(count.rectTransform, x + 58f, y, 60f, 60f);
            TMP_Text more = Kit.Button(parent, "More", "›", Kit.ButtonStyle.Secondary, () => change(1), 30f, 8f);
            Kit.At((RectTransform)more.transform.parent, x + 116f, y, 60f, 60f);
            return count;
        }

        /// <summary>A back button using the shared menu artwork. 64x64 so it is a fair thumb target on a phone.</summary>
        private void BuildBackButton(RectTransform frame, UnityEngine.Events.UnityAction onClick)
        {
            TMP_Text back = Kit.Button(frame, "Back", "‹", Kit.ButtonStyle.Secondary, onClick, 38f, 26f);
            var rect = (RectTransform)back.transform.parent;
            Kit.At(rect, 52f, 38f, 64f, 64f);
            PinToScreenCorner(rect, PinCorner.TopLeft, 52f, 38f);
            if (UiSkin.Current != null)
                Kit.AddButtonIcon(back, UiSkin.Current.MenuBackButton, true);
        }

        // ---------- Profile ----------

        // Above the shortcuts: your avatar and name. Tap it to change the name.
        private void BuildProfileCard(RectTransform utilities)
        {
            RectTransform card = Kit.Box(utilities, "Profile", Kit.Panel, Kit.GoldLine, 36f);
            bool phone = Application.isMobilePlatform;
            float width = phone ? 240f : 280f;
            Kit.At(card, (utilities.rect.width - width) * 0.5f, 0f, width, 72f);
            card.gameObject.AddComponent<Button>().onClick.AddListener(OpenProfile);

            RectTransform avatar = Kit.Circle(card, "Avatar", 52f, Kit.Gold, Kit.GoldBright, 2f);
            Kit.At(avatar, 10f, 10f, 52f, 52f);
            avatar.GetComponent<Image>().raycastTarget = false;
            _profileAvatar = avatar.GetComponent<Image>();
            _profileInitial = Kit.Label(avatar, "Initial", "?", 24f, Kit.Display, Kit.Background);
            Kit.Stretch(_profileInitial.rectTransform);
            // The chosen portrait covers the circle; the circle shows only if the sprite can't load.
            BuildProfileCardPortrait(card, avatar);

            _profileName = Kit.Label(card, "Name", "", 18f, Kit.InterBold, Kit.Text, TextAlignmentOptions.Left);
            Kit.At(_profileName.rectTransform, 76f, 12f, phone ? 150f : 190f, 26f);
            _profileName.textWrappingMode = TextWrappingModes.NoWrap;
            _profileName.overflowMode = TextOverflowModes.Ellipsis;
            TMP_Text hint = Kit.Label(card, "Hint", phone ? "Profile" : "Profile & stats", Kit.Readable(12f), Kit.Inter, Kit.Muted,
                TextAlignmentOptions.Left);
            Kit.At(hint.rectTransform, 76f, 38f, phone ? 150f : 190f, 26f);
        }

        // The profile page: your name (type to change it) and your stats. Tapping outside cancels.
        private void BuildProfilePopup()
        {
            PopupKit.Popup popup = PopupKit.Create(_root, "ProfilePopup", "Profile",
                new Vector2(ProfileWidth, ProfileHeight), CloseProfile);
            _profilePopup = popup.Cover;
            RectTransform panel = popup.Panel;

            TMP_Text nameLabel = Kit.Label(panel, "NameLabel", "YOUR NAME", Kit.Readable(12f), Kit.InterBold, Kit.Muted,
                TextAlignmentOptions.Left);
            Kit.At(nameLabel.rectTransform, NameLeft, 68f, 300f, 26f);
            BuildPortraitPreview(panel);
            _nameField = CreateInputField(panel, "NameField", "Type your name", 26f, Kit.InterSemiBold, 0f);
            Kit.At((RectTransform)_nameField.transform, NameLeft, 94f, 660f - NameLeft, 60f);
            _nameField.characterLimit = PlayerNames.MaxLength;
            _nameField.onValidateInput = (string _, int __, char c) => PlayerNames.IsAllowed(c) ? c : '\0';
            _nameField.onSubmit.AddListener(_ => SaveProfile());

            BuildProfileStats(panel);

            TMP_Text cancel = Kit.Button(panel, "Cancel", "Cancel", Kit.ButtonStyle.Ghost, CloseProfile, Kit.Readable(16f));
            Kit.At((RectTransform)cancel.transform.parent, 60f, ProfileButtonsY, 290f, 56f);
            TMP_Text save = Kit.Button(panel, "Save", "Save", Kit.ButtonStyle.Primary, SaveProfile, 20f);
            Kit.At((RectTransform)save.transform.parent, 370f, ProfileButtonsY, 290f, 56f);

            _profilePopup.SetActive(false);
        }

        // Opens the profile popup with the saved name and stats.
        private void OpenProfile()
        {
            _nameField.text = PlayerNames.LocalName;
            ProfilePortraits.DiscardDraft(); // an upload nobody saved (for instance after a crash) must not come back
            _portraitDraft = ProfilePortraits.Selected;
            ShowPortraitPreview();
            ShowProfileStats();
            _profilePopup.transform.SetAsLastSibling();
            _profilePopup.SetActive(true);
        }

        // Saves the typed name and closes the popup.
        private void SaveProfile()
        {
            PlayerNames.LocalName = _nameField.text;
            bool portraitChanged = ProfilePortraits.Selected != _portraitDraft;
            // A new upload becomes the saved photo only now, even if a built-in tile was picked after it (the photo
            // tile then keeps showing it). This must come before Selected, which needs the file to exist.
            ProfilePortraits.CommitCustom();
            ProfilePortraits.Selected = _portraitDraft;
            // In a room, the other players see the new picture on your seat card.
            if (portraitChanged && SoulBind.Online.OnlineSession.Instance != null)
                SoulBind.Online.OnlineSession.Instance.SharePortrait();
            CloseProfile();
        }

        // Closes the profile popup and refreshes the name on the main screen.
        private void CloseProfile()
        {
            _profilePopup.SetActive(false);
            _portraitPicker.SetActive(false); // an unsaved pick is dropped with the page
            ProfilePortraits.DiscardDraft();  // Save already moved the draft over the saved photo, so this is a no-op then
            ShowProfileName();
        }

        // Shows the saved name, or a prompt to set one.
        private void ShowProfileName()
        {
            string typed = PlayerNames.LocalName;
            bool named = typed.Length > 0;
            _profileName.text = named ? typed : "Set your name";
            _profileInitial.text = named ? typed.Substring(0, 1).ToUpperInvariant() : "?";
            _profileAvatar.color = ApostleColors.Palette(ApostleColors.LocalChoice);
            ShowProfileCardPortrait();
            if (_playingAs != null)
                _playingAs.text = $"Playing as <color=#F5EBD8><b>{(named ? typed : "Apostle")}</b></color>";
        }

        // ---------- Quit ----------

        // "Quit the game?": dims the menu. Tapping outside the box means Stay.
        private void BuildQuitPopup()
        {
            PopupKit.Popup popup = PopupKit.Create(_root, "QuitPopup", "Quit SoulBind?", new Vector2(540f, 240f), CancelQuit);
            _quitPopup = popup.Cover;
            RectTransform panel = popup.Panel;

            TMP_Text text = Kit.Label(panel, "Text", "SoulBind will close.", Kit.Readable(16f), Kit.Inter, Kit.Soft);
            Kit.At(text.rectTransform, 40f, 80f, 460f, 60f);

            TMP_Text stay = Kit.Button(panel, "Cancel", "Cancel", Kit.ButtonStyle.Ghost, CancelQuit, Kit.Readable(16f));
            Kit.At((RectTransform)stay.transform.parent, 40f, 152f, 220f, 56f);
            TMP_Text quit = Kit.Button(panel, "Quit", "Quit", Kit.ButtonStyle.Primary, Quit, 20f);
            Kit.At((RectTransform)quit.transform.parent, 280f, 152f, 220f, 56f);

            _quitPopup.SetActive(false);
        }

        // The first PLAY: offers the tutorial before Match Setup, so a new player doesn't pick bots and a timer first.
        private void BuildTutorialPopup()
        {
            PopupKit.Popup popup = PopupKit.Create(_root, "TutorialPopup", "New to SoulBind?", new Vector2(540f, 300f),
                CancelTutorial, showClose: true);
            _tutorialPopup = popup.Cover;
            RectTransform panel = popup.Panel;

            TMP_Text text = Kit.Label(panel, "Text",
                "The tutorial teaches the game in one short guided match.\nYou can replay it any time from Tutorial on the main menu. Not now won't ask again.",
                Kit.Readable(16f), Kit.Inter, Kit.Soft);
            Kit.At(text.rectTransform, 40f, 76f, 460f, 120f);

            TMP_Text notNow = Kit.Button(panel, "NotNow", "Not now", Kit.ButtonStyle.Ghost, NotNowTutorial, Kit.Readable(16f));
            Kit.At((RectTransform)notNow.transform.parent, 40f, 212f, 220f, 56f);
            TMP_Text play = Kit.Button(panel, "PlayTutorial", "Play tutorial", Kit.ButtonStyle.Primary, PlayTutorial, 20f);
            Kit.At((RectTransform)play.transform.parent, 280f, 212f, 220f, 56f);

            _tutorialPopup.SetActive(false);
        }

        // ---------- Shared pieces ----------

        // A text box. On phones, tapping it opens the keyboard.
        private static TMP_InputField CreateInputField(RectTransform parent, string name, string placeholderText,
            float fontSize, TMP_FontAsset font, float spacing)
        {
            RectTransform box = Kit.Box(parent, name, Kit.Field, Kit.GoldLine, 10f, 2f);
            Kit.UseFrame(box);
            box.gameObject.SetActive(false); // set up completely before the field wakes up
            Image image = box.GetComponent<Image>();
            image.raycastTarget = true;
            // With the frame art on, its edges cover most of a short field and their inner face is the panel
            // colour. The darker Field fill left showing between them read as a black band across the middle,
            // so the fill matches the frame's face. Without art the thin line frame keeps the darker well.
            Transform border = box.Find("Border");
            Image borderImage = border != null ? border.GetComponent<Image>() : null;
            if (borderImage != null && borderImage.sprite != null)
                image.color = Kit.Panel;

            RectTransform area = Kit.Stretch(Kit.CreateRect("Text Area", box), 0f);
            area.offsetMin = new Vector2(18f, 4f);
            area.offsetMax = new Vector2(-18f, -4f);
            area.gameObject.AddComponent<RectMask2D>();

            TMP_Text placeholder = Kit.Label(area, "Placeholder", placeholderText, fontSize * 0.8f, Kit.Inter,
                Kit.Muted);
            Kit.Stretch(placeholder.rectTransform);
            TMP_Text text = Kit.Label(area, "Text", "", fontSize, font, Kit.Text);
            Kit.Stretch(text.rectTransform);
            text.characterSpacing = spacing;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;

            TMP_InputField field = box.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = area;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.targetGraphic = image;
            field.characterLimit = 10;
            // Letters and digits only, in capitals (this replaces the field's own validation).
            field.onValidateInput = (string _, int __, char c) =>
                char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : '\0';
            box.gameObject.SetActive(true);
            return field;
        }

        /// <summary>
        /// Two choices side by side; the picked one uses the ember button.
        /// Returns both labels so the caller can repaint them with ShowSegment.
        /// </summary>
        private static TMP_Text[] BuildSegmented(RectTransform parent, float x, float y, float width,
            string left, string right, System.Action<bool> pick)
        {
            RectTransform track = Kit.At(Kit.CreateRect("Segmented", parent), x, y, width, 52f);
            float half = (width - 8f) / 2f;
            TMP_Text a = Kit.Button(track, "Left", left, Kit.ButtonStyle.Secondary, () => pick(false), Kit.Readable(15f), 7f,
                distinguishMenuStyles: true);
            Kit.At((RectTransform)a.transform.parent, 4f, 4f, half, 44f);
            TMP_Text b = Kit.Button(track, "Right", right, Kit.ButtonStyle.Secondary, () => pick(true), Kit.Readable(15f), 7f,
                distinguishMenuStyles: true);
            Kit.At((RectTransform)b.transform.parent, 4f + half, 4f, half, 44f);
            return new[] { a, b };
        }

        // The selected option uses the same ember art as the main menu's primary actions.
        private static void ShowSegment(TMP_Text[] halves, bool rightPicked)
        {
            for (int i = 0; i < halves.Length; i++)
            {
                bool picked = (i == 1) == rightPicked;
                UnityEngine.UI.Button button = halves[i].transform.parent.GetComponent<UnityEngine.UI.Button>();
                Kit.StyleButton(button, picked ? Kit.ButtonStyle.Primary : Kit.ButtonStyle.Secondary,
                    7f, distinguishMenuStyles: true);
                halves[i].color = picked ? Kit.GoldBright : Kit.Text;
            }
        }
    }
}
