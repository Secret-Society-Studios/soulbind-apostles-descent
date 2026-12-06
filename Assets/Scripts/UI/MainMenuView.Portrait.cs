using System.Collections.Generic;
using SoulBind.Managers;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    // The profile picture: the preview on the profile page and the picker that opens over it.
    // The choice is only a draft until Save, like the name (see SaveProfile and CloseProfile).
    public sealed partial class MainMenuView
    {
        // ---------- Layout (design pixels) ----------

        private const float PreviewSize = 104f;
        private const float PickerWidth = 800f;
        private const float PickerHeight = 600f;
        private const float PickerTileSize = 96f;
        private const float PickerGap = 12f;
        private const int PickerColumns = 7;          // 7 * 96 + 6 * 12 = 744, so 5+ fit on any phone
        private const float PickerViewX = 22f;
        private const float PickerViewY = 104f;
        private const float PickerViewW = 756f;
        private const float PickerViewH = 412f;
        private const float PickerEdge = 6f;          // room so the enlarged chosen tile is not clipped
        private const float SelectedTileScale = 1.08f;

        // New text here must stay readable: 20 px on desktop, 26 on phones (Docs/ArtBible.md).
        private static float PortraitTextSize => Application.isMobilePlatform ? 26f : 20f;

        private sealed class PickerTile
        {
            public string Id;
            public RectTransform Rect;
            public Image Border;
            public Image Picture;
        }

        private string _portraitDraft = ProfilePortraits.DefaultId;
        private GameObject _portraitPicker;
        private Image _profileCardPortrait;       // the main-screen card's picture
        private GameObject _profileCardPortraitBox;
        private GameObject _profileCardCircle;    // the old circle + initial, used when no sprite loads
        private Image _previewImage;              // the big preview on the profile page
        private ScrollRect _pickerScroll;
        private RectTransform _pickerContent;
        private TMP_Text _pickerCaption;
        private readonly List<PickerTile> _pickerTiles = new List<PickerTile>();
        private float _pickerContentHeight;
        private PickerTile _customTile;               // the player's own photo, hidden until one exists

        // A square picture with a border and the sprite inset 2 px, so the frame never covers the art.
        private static Image BuildPortraitBox(Transform parent, string name, float size, Color border, float radius,
            out RectTransform box)
        {
            box = Kit.Box(parent, name, Kit.Inset, border, radius, 2f);
            box.sizeDelta = new Vector2(size, size);
            RectTransform inner = Kit.Stretch(Kit.CreateRect("Picture", box), 2f);
            Image image = inner.gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        // The picture on the main-screen profile card. The circle and initial stay as the fallback.
        private void BuildProfileCardPortrait(RectTransform card, RectTransform circle)
        {
            _profileCardCircle = circle.gameObject;
            _profileCardPortrait = BuildPortraitBox(card, "Portrait", 52f, Kit.GoldLine, 6f, out RectTransform box);
            Kit.At(box, 10f, 10f, 52f, 52f);
            box.GetComponent<Image>().raycastTarget = false; // the card's own button takes the tap
            _profileCardPortraitBox = box.gameObject;
        }

        // Puts the saved portrait on the card, or the circle with the initial when the sprite is missing.
        private void ShowProfileCardPortrait()
        {
            if (_profileCardPortrait == null)
                return;
            Sprite sprite = ProfilePortraits.Load(ProfilePortraits.Selected);
            _profileCardPortrait.sprite = sprite;
            _profileCardPortraitBox.SetActive(sprite != null);
            _profileCardCircle.SetActive(sprite == null);
        }

        // The big preview and "Change" button, left of the name on the profile page.
        private void BuildPortraitPreview(RectTransform panel)
        {
            _previewImage = BuildPortraitBox(panel, "PortraitPreview", PreviewSize, Kit.GoldLine, 8f,
                out RectTransform box);
            Kit.At(box, 60f, 72f, PreviewSize, PreviewSize);
            // Tapping the picture works like the Change button under it.
            Button tap = box.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(OpenPortraitPicker);

            TMP_Text change = Kit.Button(panel, "ChangePortrait", "Change", Kit.ButtonStyle.Secondary,
                OpenPortraitPicker, PortraitTextSize, 8f);
            RectTransform changeRect = (RectTransform)change.transform.parent;
            Kit.At(changeRect, 60f, 180f, 150f, 40f);
            UiSounds.Mute(changeRect.GetComponent<Button>()); // opening the picker plays the popup sound
        }

        // Shows the draft choice on the profile page.
        private void ShowPortraitPreview()
        {
            if (_previewImage != null)
                _previewImage.sprite = DraftSprite();
        }

        // The picture for the draft choice. For the photo it prefers an upload that is not saved yet, so the
        // preview shows what Save will keep; the saved photo is only replaced on Save.
        private Sprite DraftSprite()
        {
            if (_portraitDraft == ProfilePortraits.CustomId)
            {
                Sprite photo = ProfilePortraits.LoadCustom(true);
                return photo != null ? photo : ProfilePortraits.Load(ProfilePortraits.DefaultId);
            }
            return ProfilePortraits.Load(_portraitDraft);
        }

        // ---------- Picker ----------

        // The overlay, built once. It sits above the profile page and has its own dim cover.
        private void BuildPortraitPicker()
        {
            RectTransform cover = Kit.Stretch(Kit.CreateRect("PortraitPicker", _root));
            Image dim = cover.gameObject.AddComponent<Image>();
            dim.color = Kit.Scrim;
            Button outside = cover.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(ClosePortraitPicker);
            _portraitPicker = cover.gameObject;

            RectTransform frame = Kit.CreateFrame(cover, "Frame");
            RectTransform panel = Kit.Box(frame, "Panel", Kit.Panel, Kit.GoldLine, 14f);
            Kit.At(panel, (1280f - PickerWidth) * 0.5f, (720f - PickerHeight) * 0.5f, PickerWidth, PickerHeight);
            // Takes its own taps, so a tap on the panel does not count as "outside" and close it.
            panel.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;

            TMP_Text title = Kit.Label(panel, "Title", "Choose your portrait", 30f, Kit.Display, Kit.Title);
            Kit.At(title.rectTransform, 0f, 20f, PickerWidth, 40f);
            _pickerCaption = Kit.Label(panel, "Caption", "", PortraitTextSize, Kit.Inter, Kit.Soft);
            Kit.At(_pickerCaption.rectTransform, 40f, 62f, PickerWidth - 80f, 32f);
            _pickerCaption.textWrappingMode = TextWrappingModes.NoWrap;
            _pickerCaption.overflowMode = TextOverflowModes.Ellipsis;

            // A vertical scroll list. The mask is a rect mask, which is cheap and clips to the box.
            RectTransform view = Kit.At(Kit.CreateRect("Scroll", panel), PickerViewX, PickerViewY, PickerViewW,
                PickerViewH);
            Image catcher = view.gameObject.AddComponent<Image>();
            catcher.color = Color.clear; // so dragging on the gaps between tiles still scrolls
            view.gameObject.AddComponent<RectMask2D>();
            _pickerScroll = view.gameObject.AddComponent<ScrollRect>();
            _pickerScroll.horizontal = false;
            _pickerScroll.vertical = true;
            _pickerScroll.movementType = ScrollRect.MovementType.Clamped;
            _pickerScroll.scrollSensitivity = 40f;
            _pickerScroll.viewport = view;

            _pickerContent = Kit.CreateRect("Content", view);
            _pickerContent.anchorMin = new Vector2(0f, 1f);
            _pickerContent.anchorMax = new Vector2(1f, 1f);
            _pickerContent.pivot = new Vector2(0.5f, 1f);
            _pickerScroll.content = _pickerContent;

            float y = PickerEdge;
            // Only where a picture can be chosen from the device (not on other platforms).
            if (ImagePicker.IsSupported)
            {
                y = BuildPhotoSection(y);
                y += 16f;
            }
            y = BuildPickerSection("Apostles", ProfilePortraits.Apostles, y);
            y += 16f;
            y = BuildPickerSection("Arcana", ProfilePortraits.Arcana, y);
            _pickerContentHeight = y + PickerEdge;
            _pickerContent.sizeDelta = new Vector2(0f, _pickerContentHeight);

            TMP_Text back = Kit.Button(panel, "Back", "Back", Kit.ButtonStyle.Ghost, ClosePortraitPicker,
                PortraitTextSize);
            RectTransform backRect = (RectTransform)back.transform.parent;
            Kit.At(backRect, (PickerWidth - 240f) * 0.5f, 528f, 240f, 56f);
            UiSounds.Mute(backRect.GetComponent<Button>()); // closing plays the popup sound

            _portraitPicker.SetActive(false);
        }

        // "Your photo": a + tile that opens the device's picture picker, then the player's own photo once there is
        // one. Returns the y below it.
        private float BuildPhotoSection(float y)
        {
            TMP_Text label = Kit.Label(_pickerContent, "PhotoLabel", "YOUR PHOTO  (TAP + TO UPLOAD)",
                PortraitTextSize, Kit.InterBold, Kit.Muted, TextAlignmentOptions.Left);
            Kit.At(label.rectTransform, PickerEdge, y, 700f, 32f);
            y += 40f;

            float gridWidth = PickerColumns * PickerTileSize + (PickerColumns - 1) * PickerGap;
            float left = (PickerViewW - gridWidth) * 0.5f;

            // The upload tile is a button, not a choice, so it is not in _pickerTiles and never gets the chosen look.
            Image uploadPicture = BuildPortraitBox(_pickerContent, "Tile Upload", PickerTileSize, Kit.GoldLine, 6f,
                out RectTransform upload);
            Kit.At(upload, left, y, PickerTileSize, PickerTileSize);
            uploadPicture.color = Kit.Inset;
            TMP_Text plus = Kit.Label(upload, "Plus", "+", 56f, Kit.InterBold, Kit.GoldBright);
            Kit.Stretch(plus.rectTransform);
            plus.raycastTarget = false;
            Button uploadButton = upload.gameObject.AddComponent<Button>();
            uploadButton.transition = Selectable.Transition.None;
            uploadButton.onClick.AddListener(UploadPhoto);

            BuildPickerTile(new ProfilePortraits.Entry(ProfilePortraits.CustomId, "Your photo"),
                left + PickerTileSize + PickerGap, y);
            _customTile = _pickerTiles[_pickerTiles.Count - 1];
            return y + PickerTileSize;
        }

        // Opens the device's picker. A good picture becomes the draft (saved with the profile, dropped by Cancel).
        private void UploadPhoto()
        {
            UiSounds.Click();
            ImagePicker.Pick(path =>
            {
                // The picture comes back later on Android; ignore it if the picker was closed in the meantime.
                if (path == null || _portraitPicker == null || !_portraitPicker.activeSelf)
                    return;
                if (!ProfilePortraits.StageCustom(path))
                {
                    _pickerCaption.text = "That picture could not be read";
                    return;
                }
                _portraitDraft = ProfilePortraits.CustomId;
                ShowPortraitPreview();
                _portraitPicker.SetActive(false);
            });
        }

        // The photo tile shows the upload waiting for Save, else the saved photo, and is hidden when there is none.
        private void RefreshCustomTile()
        {
            if (_customTile == null)
                return;
            Sprite photo = ProfilePortraits.LoadCustom(true);
            _customTile.Rect.gameObject.SetActive(photo != null);
            _customTile.Picture.sprite = photo;
        }

        // One labelled block of tiles at y inside the scroll content. Returns the y below it.
        private float BuildPickerSection(string heading, ProfilePortraits.Entry[] entries, float y)
        {
            TMP_Text label = Kit.Label(_pickerContent, heading + "Label", heading.ToUpperInvariant(),
                PortraitTextSize, Kit.InterBold, Kit.Muted, TextAlignmentOptions.Left);
            Kit.At(label.rectTransform, PickerEdge, y, 400f, 32f);
            y += 40f;

            float gridWidth = PickerColumns * PickerTileSize + (PickerColumns - 1) * PickerGap;
            float left = (PickerViewW - gridWidth) * 0.5f;
            for (int i = 0; i < entries.Length; i++)
            {
                float x = left + (i % PickerColumns) * (PickerTileSize + PickerGap);
                float ty = y + (i / PickerColumns) * (PickerTileSize + PickerGap);
                BuildPickerTile(entries[i], x, ty);
            }
            int rows = (entries.Length + PickerColumns - 1) / PickerColumns;
            return y + rows * PickerTileSize + (rows - 1) * PickerGap;
        }

        private void BuildPickerTile(ProfilePortraits.Entry entry, float x, float y)
        {
            Image picture = BuildPortraitBox(_pickerContent, "Tile " + entry.Id, PickerTileSize, Kit.Line, 6f,
                out RectTransform box);
            Kit.At(box, x, y, PickerTileSize, PickerTileSize);
            picture.sprite = ProfilePortraits.Load(entry.Id);
            // Pivot in the middle, so the chosen tile grows evenly instead of towards its bottom-right.
            box.pivot = new Vector2(0.5f, 0.5f);
            box.anchoredPosition += new Vector2(PickerTileSize * 0.5f, -PickerTileSize * 0.5f);

            string id = entry.Id;
            Button button = box.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => PickPortrait(id));

            _pickerTiles.Add(new PickerTile
            {
                Id = id,
                Rect = box,
                Border = box.Find("Border").GetComponent<Image>(),
                Picture = picture
            });
        }

        // The chosen tile gets a bright border and grows a little. Returns its top y in the content.
        private float MarkChosenTile()
        {
            float chosenY = 0f;
            foreach (PickerTile tile in _pickerTiles)
            {
                bool chosen = tile.Id == _portraitDraft;
                tile.Border.color = chosen ? Kit.GoldBright : Kit.Line;
                tile.Rect.localScale = chosen ? new Vector3(SelectedTileScale, SelectedTileScale, 1f) : Vector3.one;
                if (chosen)
                {
                    tile.Rect.SetAsLastSibling(); // drawn over its neighbours while it is bigger
                    chosenY = -tile.Rect.anchoredPosition.y - PickerTileSize * 0.5f;
                }
            }
            return chosenY;
        }

        private void OpenPortraitPicker()
        {
            RefreshCustomTile();
            float chosenY = MarkChosenTile();
            _pickerCaption.text = ProfilePortraits.NameOf(_portraitDraft);
            _portraitPicker.transform.SetAsLastSibling();
            _portraitPicker.SetActive(true);
            // Start with the current portrait in view, a row of context above it.
            float maxScroll = Mathf.Max(0f, _pickerContentHeight - PickerViewH);
            _pickerScroll.StopMovement();
            _pickerContent.anchoredPosition = new Vector2(0f,
                Mathf.Clamp(chosenY - PickerTileSize - PickerGap - 40f, 0f, maxScroll));
            UiSounds.PopupOpen();
        }

        // Closes the picker and keeps whatever was chosen before it opened.
        private void ClosePortraitPicker()
        {
            if (!_portraitPicker.activeSelf)
                return;
            _portraitPicker.SetActive(false);
            UiSounds.PopupClose();
        }

        // A tapped tile becomes the draft choice (saved with the profile) and the picker closes.
        private void PickPortrait(string id)
        {
            _portraitDraft = id;
            ShowPortraitPreview();
            _portraitPicker.SetActive(false);
            UiSounds.Click();
        }

        // Esc, which is also Android's Back button in the Input System, closes the top-most open popup, one
        // per press. With nothing open it steps back a screen, and on the main screen it asks to quit.
        private void UpdateBackKey()
        {
            if (StudioIntro.Showing)
                return;
            UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                HandleBack();
        }

        // The popups are listed top first: the portrait picker draws over the profile page, and the quit and
        // tutorial boxes are only reachable from the main screen.
        private void HandleBack()
        {
            if (_portraitPicker != null && _portraitPicker.activeSelf)
                ClosePortraitPicker();
            else if (_quitPopup != null && _quitPopup.activeSelf)
                CancelQuit();
            else if (_tutorialPopup != null && _tutorialPopup.activeSelf)
                CancelTutorial();
            else if (_setupPopup != null && _setupPopup.activeSelf)
                CancelSetup();
            else if (_profilePopup != null && _profilePopup.activeSelf)
                CloseProfile();
            else
                GoBackOneScreen();
        }

        // Does what the screen's own back button does.
        private void GoBackOneScreen()
        {
            switch (_screen)
            {
                case Screen.Main:
                    AskToQuit();
                    break;
                case Screen.Lobby:
                    LeaveRoom();
                    break;
                case Screen.Lan:
                    BackFromLan();
                    break;
                case Screen.Avatar:
                    if (!_savingLobbyColor)
                        ShowScreen(_avatarFromLobby ? Screen.Lobby : Screen.Main);
                    break;
                case Screen.Settings:
                    // Esc first cancels a key that is waiting to be bound.
                    if (_settingsPanel == null || !_settingsPanel.CancelBindingWithEscape())
                        ShowScreen(Screen.Main);
                    break;
                default:
                    ShowScreen(Screen.Main);
                    break;
            }
        }
    }
}
