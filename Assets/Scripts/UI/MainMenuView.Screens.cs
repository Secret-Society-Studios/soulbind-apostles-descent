using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    // The screens the main menu's column opens: Singleplayer, Collections and Settings.
    // (Multiplayer is MainMenuView.Online.cs; the Lobby is MainMenuView.Lobby.cs.)
    public sealed partial class MainMenuView
    {
        // ---------- Main column ----------

        private const float MenuButtonHeight = 50f;
        private const float MenuButtonGap = 10f;
        private const float PlayButtonHeight = MenuButtonHeight * 1.4f; // the big PLAY on the main menu

        private GameObject _singleScreen;
        private GameObject _collectionsScreen;
        private GameObject _settingsScreen;
        private SettingsPanel _settingsPanel;

        private static void AddFooterButton(RectTransform utilities, int index, string name, Sprite icon,
            UnityEngine.Events.UnityAction onClick)
        {
            // Square icon tiles built like the lobby's Avatar button: the frame capped at the menu's 3x pixels
            // (fitted to the tile's height it was drawn at ~5x and very thick) and the icon filling most of the tile.
            // Was 88x72 with a 32 px icon squeezed inside a ~27 px frame.
            const float size = 88f;
            TMP_Text label = Kit.Button(utilities, name, name, Kit.ButtonStyle.Secondary, onClick, Kit.Readable(15f),
                distinguishMenuStyles: true);
            label.enableAutoSizing = true;
            label.fontSizeMin = Kit.MinText;
            label.fontSizeMax = Kit.Readable(15f);
            var button = (RectTransform)label.transform.parent;
            Kit.At(button, index * 96f, 84f, size, size);
            Kit.AddButtonIcon(label, icon, true, framed: true);
            PixelArtFit fit = button.GetComponent<PixelArtFit>();
            if (fit != null)
            {
                fit.MaxPixelScale = Kit.MenuPixelScale;
                fit.Apply();
            }
            if (button.Find("Icon") is RectTransform iconRect)
            {
                iconRect.anchorMin = new Vector2(0.16f, 0.16f);
                iconRect.anchorMax = new Vector2(0.84f, 0.84f);
            }
        }

        // One full-width button in the main column, row 0 at the top.
        private static void AddMenuButton(RectTransform column, int row, string text, Kit.ButtonStyle style,
            UnityEngine.Events.UnityAction onClick, float top = 0f)
        {
            float size = style == Kit.ButtonStyle.Primary || style == Kit.ButtonStyle.Outline ? 21f : 18f;
            TMP_Text label = Kit.Button(column, text, text, style, onClick, size, distinguishMenuStyles: true);
            float y = top + row * (MenuButtonHeight + MenuButtonGap);
            Kit.At((RectTransform)label.transform.parent, 0f, y, 420f, MenuButtonHeight);
        }

        // Two half-width buttons side by side in one row of the main column.
        private static void AddMenuPair(RectTransform column, int row, string left, UnityEngine.Events.UnityAction onLeft,
            string right, UnityEngine.Events.UnityAction onRight)
        {
            float y = row * (MenuButtonHeight + MenuButtonGap);
            float width = (420f - MenuButtonGap) / 2f;
            TMP_Text a = Kit.Button(column, left, left, Kit.ButtonStyle.Secondary, onLeft, 18f);
            Kit.At((RectTransform)a.transform.parent, 0f, y, width, MenuButtonHeight);
            if (UiSkin.Current != null) Kit.AddButtonIcon(a, UiSkin.Current.MenuCollectionIcon);
            TMP_Text b = Kit.Button(column, right, right, Kit.ButtonStyle.Secondary, onRight, 18f);
            Kit.At((RectTransform)b.transform.parent, width + MenuButtonGap, y, width, MenuButtonHeight);
            if (UiSkin.Current != null) Kit.AddButtonIcon(b, UiSkin.Current.MenuAvatarIcon);
        }

        // A sub-screen: frame lines, the back button and a title. Starts hidden.
        private RectTransform BuildSubScreen(string name, string title)
        {
            RectTransform frame = Kit.CreateFrame(_root, name);
            BuildBackButton(frame, () =>
            {
                if (name == "AvatarScreen" && _savingLobbyColor)
                    return;
                ShowScreen(name == "AvatarScreen" && _avatarFromLobby ? Screen.Lobby : Screen.Main);
            });
            TMP_Text heading = Kit.Label(frame, "Title", title, 44f, Kit.Display, Kit.Title);
            Kit.At(heading.rectTransform, 0f, 50f, 1280f, 56f);
            frame.gameObject.SetActive(false);
            return frame;
        }

        // ---------- Singleplayer ----------

        // How many Apostles, then Play vs Bots or Pass & Play on this device.
        private void BuildSingleplayer()
        {
            RectTransform frame = BuildSubScreen("SingleplayerScreen", "Singleplayer");
            _singleScreen = frame.gameObject;

            RectTransform column = Kit.At(Kit.CreateRect("Column", frame), 430f, 200f, 420f, 360f);
            RectTransform stepper = Kit.Box(column, "Apostles", Kit.Panel, Kit.Line, 10f);
            Kit.At(stepper, 0f, 0f, 420f, 60f);
            TMP_Text label = Kit.Label(stepper, "Label", "APOSTLES", Kit.Readable(16f), Kit.Display, Kit.Soft,
                TextAlignmentOptions.Left);
            Kit.At(label.rectTransform, 20f, 0f, 230f, 60f);
            label.characterSpacing = 8f;
            _mainPlayers = BuildStepper(stepper, 270f, 8f, ChangePlayers);

            _botsLine = Kit.Label(column, "BotsLine", "", Kit.Readable(14f), Kit.Inter, Kit.Muted);
            Kit.At(_botsLine.rectTransform, 0f, 68f, 420f, 30f);

            TMP_Text play = Kit.Button(column, "PlayBots", "Play vs Bots", Kit.ButtonStyle.Primary, PlayBots, 24f);
            Kit.At((RectTransform)play.transform.parent, 0f, 106f, 420f, 64f);

            TMP_Text local = Kit.Button(column, "PassAndPlay", "Pass & Play", Kit.ButtonStyle.Secondary,
                PassAndPlay, 18f);
            Kit.At((RectTransform)local.transform.parent, 0f, 184f, 420f, 56f);
            TMP_Text localNote = Kit.Label(column, "PassAndPlayNote",
                "Everyone plays on this device, taking turns.", Kit.Readable(13f), Kit.Inter, Kit.Muted);
            Kit.At(localNote.rectTransform, 0f, 246f, 420f, 52f);
        }

        // ---------- Collections ----------

        private const int GalleryColumns = 8;
        private const float GalleryLeft = 60f, GalleryTop = 186f;
        private const float FilterTop = 128f, FilterHeight = 40f;
        private const float TileWidth = 84f, TileHeight = 118f, TileGap = 8f; // about the art's 5:7
        private const float PreviewLeft = 820f, PreviewWidth = 300f, PreviewHeight = 420f;

        private CardViewer360 _previewCard;
        private TMP_Text _previewName;
        private TMP_Text _previewStats;
        private TMP_Text _previewEffect;
        private TMP_Text _previewMissing;
        private readonly List<RectTransform> _galleryTiles = new List<RectTransform>(22);
        private readonly List<CardDefinition> _galleryCards = new List<CardDefinition>(22);
        private readonly List<TMP_Text> _filterLabels = new List<TMP_Text>(5);
        private int _filter = -1; // -1 = all cards, else the SoulBind.Core.Element shown

        // The card gallery: every card's art in a grid, with element filters on top. Tapping a card shows
        // it in the 360 view on the right.
        private void BuildCollections()
        {
            RectTransform frame = BuildSubScreen("CollectionsScreen", "Collections");
            _collectionsScreen = frame.gameObject;

            BuildFilters(frame);
            CardArtLibrary art = CardArtLibrary.Current;
            IReadOnlyList<CardDefinition> cards = CardCatalog.All;
            for (int i = 0; i < cards.Count; i++)
            {
                _galleryTiles.Add(BuildGalleryTile(frame, cards[i], art));
                _galleryCards.Add(cards[i]);
            }

            BuildPreview(frame);
            SetFilter(-1);
            if (cards.Count > 0)
                ShowCard(cards[0].Id);
        }

        // All, then one button per element (the card type).
        private void BuildFilters(RectTransform frame)
        {
            float width = (GalleryColumns * (TileWidth + TileGap) - TileGap - 4f * TileGap) / 5f;
            for (int i = -1; i < 4; i++)
            {
                int filter = i;
                string name = i < 0 ? "All" : ((SoulBind.Core.Element)i).ToString();
                TMP_Text label = Kit.Button(frame, "Filter" + name, name, Kit.ButtonStyle.Secondary,
                    () => SetFilter(filter), Kit.Readable(15f), 8f, distinguishMenuStyles: true);
                var button = (RectTransform)label.transform.parent;
                Kit.At(button, GalleryLeft + (i + 1) * (width + TileGap), FilterTop, width, FilterHeight);
                _filterLabels.Add(label);
            }
        }

        // Shows only the chosen element's cards (or all), packed into the grid from the top-left.
        private void SetFilter(int filter)
        {
            _filter = filter;
            for (int i = 0; i < _filterLabels.Count; i++)
            {
                bool on = i - 1 == filter;
                Color element = i == 0 ? Kit.Gold : CardView.GetElementColor((SoulBind.Core.Element)(i - 1));
                TMP_Text label = _filterLabels[i];
                Kit.StyleButton(label.transform.parent.GetComponent<UnityEngine.UI.Button>(),
                    on ? Kit.ButtonStyle.Primary : Kit.ButtonStyle.Secondary, 8f, distinguishMenuStyles: true);
                label.color = on ? Kit.GoldBright : element;
            }

            int slot = 0;
            for (int i = 0; i < _galleryTiles.Count; i++)
            {
                bool shown = filter < 0 || (int)_galleryCards[i].Element == filter;
                _galleryTiles[i].gameObject.SetActive(shown);
                if (!shown)
                    continue;
                float x = GalleryLeft + (slot % GalleryColumns) * (TileWidth + TileGap);
                float y = GalleryTop + (slot / GalleryColumns) * (TileHeight + TileGap);
                Kit.At(_galleryTiles[i], x, y, TileWidth, TileHeight);
                slot++;
            }
        }

        // One card: its art, or its name on a plain tile while it has none. Placed by SetFilter.
        private RectTransform BuildGalleryTile(RectTransform frame, CardDefinition card, CardArtLibrary art)
        {
            ArcanaId id = card.Id;
            TMP_Text label = Kit.Button(frame, card.Name, "", Kit.ButtonStyle.Ghost, () => ShowCard(id), Kit.Readable(12f), 8f);
            var tile = (RectTransform)label.transform.parent;

            Sprite front = art != null ? art.GetFront(id) : null;
            if (front != null)
            {
                AddArt(tile, front, 3f);
                return tile;
            }
            tile.GetComponent<Image>().color = Kit.Panel;
            label.text = card.Name;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.enableAutoSizing = true; // a long name on a plain tile shrinks rather than spills
            label.fontSizeMax = Kit.Readable(12f);
            label.fontSizeMin = 9f;
            return tile;
        }

        // Builds the big card preview on the Collections screen.
        private void BuildPreview(RectTransform frame)
        {
            RectTransform box = Kit.Box(frame, "Preview", Kit.Inset, Kit.GoldLine, 12f);
            Kit.UseFrame(box);
            Kit.At(box, PreviewLeft, FilterTop, PreviewWidth, PreviewHeight);
            _previewCard = CardViewer360.Create(box, 6f, new Vector2(PreviewWidth, PreviewHeight));
            _previewMissing = Kit.Label(box, "NoArt", "No art yet", 18f, Kit.Inter, Kit.Muted);
            Kit.Stretch(_previewMissing.rectTransform);

            _previewName = Kit.Label(frame, "PreviewName", "", 22f, Kit.Display, Kit.Title);
            Kit.At(_previewName.rectTransform, PreviewLeft - 40f, FilterTop + PreviewHeight + 10f,
                PreviewWidth + 80f, 30f);
            _previewStats = Kit.Label(frame, "PreviewStats", "", Kit.Readable(14f), Kit.InterSemiBold, Kit.Soft);
            Kit.At(_previewStats.rectTransform, PreviewLeft - 60f, FilterTop + PreviewHeight + 42f,
                PreviewWidth + 120f, 28f);
            _previewEffect = Kit.Label(frame, "PreviewEffect", "", Kit.Readable(13f), Kit.Inter, Kit.Muted);
            Kit.At(_previewEffect.rectTransform, PreviewLeft - 60f, FilterTop + PreviewHeight + 74f,
                PreviewWidth + 120f, 66f);

            // The left side's bottom line, under the grid.
            TMP_Text note = Kit.Label(frame, "Note", "Tap a card to see it. Drag it on the right to spin it in 360°.", Kit.Readable(14f), Kit.Inter, Kit.Muted);
            float gridBottom = GalleryTop + 3f * (TileHeight + TileGap);
            Kit.At(note.rectTransform, GalleryLeft, gridBottom + 6f,
                GalleryColumns * (TileWidth + TileGap) - TileGap, 48f);
        }

        // Shows a card in the preview with its art, stats and text.
        private void ShowCard(ArcanaId id)
        {
            CardDefinition card = CardCatalog.Get(id);
            CardArtLibrary art = CardArtLibrary.Current;
            Sprite front = art != null ? art.GetFront(id) : null;
            _previewCard.Show(card);
            _previewMissing.gameObject.SetActive(front == null);
            _previewName.text = card.Name;
            _previewStats.text = $"{card.Element.ToString().ToUpperInvariant()}   ATK {card.Attack}   " +
                                 $"DEF {card.Defense}   CAP {card.Cap}";
            _previewEffect.text = card.Effect;
        }

        // A sprite filling parent (kept in proportion), not clickable itself.
        private static Image AddArt(RectTransform parent, Sprite sprite, float inset)
        {
            RectTransform rect = Kit.Stretch(Kit.CreateRect("Art", parent), inset);
            var image = (Image)rect.gameObject.AddComponent(typeof(Image));
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = sprite != null;
            return image;
        }

        // ---------- Settings ----------

        // Keeps the shared settings inside the menu's framed panel.
        private void BuildSettings()
        {
            RectTransform frame = BuildSubScreen("SettingsScreen", "Settings");
            _settingsScreen = frame.gameObject;

            RectTransform container = Kit.At(
                Kit.Box(frame, "SettingsContainer", Kit.Panel, Kit.GoldLine, 14f, 2f),
                330f, 146f, 620f, SettingsPanel.ContentHeight + 40f);
            _settingsPanel = SettingsPanel.Build(container, 60f, 20f, 500f);
        }
    }
}
