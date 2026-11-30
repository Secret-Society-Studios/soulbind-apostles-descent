using SoulBind.Core;
using SoulBind.Managers;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    // The Avatar screen: pick your Apostle's colour, shown on the animated avatar.
    public sealed partial class MainMenuView
    {
        private const float SwatchLeft = 610f, SwatchTop = 170f;
        private const float SwatchWidth = 130f, SwatchHeight = 150f, SwatchGap = 16f;
        private const int SwatchesPerRow = 3;

        private GameObject _avatarScreen;
        private bool _avatarFromLobby;
        private TMP_Text _avatarSaveStatus;
        private readonly Button[] _avatarColorButtons = new Button[SeatColors.Count];
        private readonly TMP_Text[] _avatarColorLabels = new TMP_Text[SeatColors.Count];
        private float _nextAvatarRefresh;
        private Image _avatarPreview;
        private TMP_Text _avatarColorName;
        private readonly GameObject[] _swatchMarks = new GameObject[SeatColors.Count];
        private readonly RectTransform[] _swatchDiscs = new RectTransform[SeatColors.Count];
        private int _animatedAvatarColor = -1;
        private float _colorPickedAt;
        private Color _previewTint;

        // The preview on the left, the colours on the right.
        private void BuildAvatar()
        {
            RectTransform frame = BuildSubScreen("AvatarScreen", "Avatar");
            _avatarScreen = frame.gameObject;

            // Panel fill so the skin's panel art draws it, like the swatches: the darker Inset fill under the frame
            // art showed as a box inside the frame.
            RectTransform stage = Kit.Box(frame, "Preview", Kit.Panel, Kit.Line, 14f);
            Kit.At(stage, 240f, 170f, 330f, 400f);
            RectTransform art = Kit.CreateRect("Art", stage);
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(0.5f, 0.5f);
            art.anchoredPosition = Vector2.zero;
            art.sizeDelta = new Vector2(280f, 300f);
            _avatarPreview = art.gameObject.AddComponent<Image>();
            _avatarPreview.preserveAspect = true;
            _avatarPreview.raycastTarget = false;
            _avatarColorName = Kit.Label(stage, "ColorName", "", 26f, Kit.Display, Kit.Title, TextAlignmentOptions.Center);
            Kit.At(_avatarColorName.rectTransform, 0f, 336f, 330f, 40f);

            for (int i = 0; i < SeatColors.Count; i++)
                BuildSwatch(frame, i);

            TMP_Text note = Kit.Label(frame, "Note",
                "Online, colours held by other players are unavailable.", Kit.Readable(14f), Kit.Inter, Kit.Muted,
                TextAlignmentOptions.TopLeft);
            Kit.At(note.rectTransform, SwatchLeft, 516f, 3f * SwatchWidth + 2f * SwatchGap, 50f);

            _avatarSaveStatus = Kit.Label(frame, "SaveStatus", "", Kit.Readable(14f), Kit.Inter, Kit.Gold);
            Kit.At(_avatarSaveStatus.rectTransform, SwatchLeft, 574f, 422f, 40f);

            ShowAvatarColor();
        }

        // One colour: a tappable card with a gold edge while it is the picked one.
        private void BuildSwatch(RectTransform frame, int color)
        {
            float x = SwatchLeft + color % SwatchesPerRow * (SwatchWidth + SwatchGap);
            float y = SwatchTop + color / SwatchesPerRow * (SwatchHeight + SwatchGap);
            // Panel fill, so the box uses the skin's panel art like every other panel. The lighter rounded Raised
            // fill showed as a box inside the frame and poked out past the frame art's cut corners.
            RectTransform card = Kit.Box(frame, "Swatch " + color, Kit.Panel, Kit.Line, 12f);
            Kit.At(card, x, y, SwatchWidth, SwatchHeight);
            Button button = card.gameObject.AddComponent<Button>();
            _avatarColorButtons[color] = button;
            button.targetGraphic = card.GetComponent<Image>();
            // No colour tint: Unity's default tint recoloured the card's background on hover, press and select
            // (and greyed every card while a lobby colour saved). The gold "Picked" frame and the disc pulse show
            // the choice; taken colours are dimmed by hand in ShowAvatarColor.
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => PickAvatarColor(color));

            RectTransform disc = Kit.Circle(card, "Disc", 76f, ApostleColors.Palette(color), Kit.GoldLine, 2f);
            disc.anchorMin = disc.anchorMax = new Vector2(0.5f, 1f);
            disc.pivot = new Vector2(0.5f, 0.5f);
            disc.anchoredPosition = new Vector2(0f, -60f);
            _swatchDiscs[color] = disc;
            disc.GetComponent<Image>().raycastTarget = false;
            TMP_Text name = Kit.Label(card, "Name", ApostleColors.PaletteName(color), Kit.Readable(16f), Kit.InterSemiBold, Kit.Soft);
            _avatarColorLabels[color] = name;
            Kit.At(name.rectTransform, 0f, 102f, SwatchWidth, 44f);

            // Inside the frame's border, so the bright outline never sits outside the frame art.
            RectTransform mark = Kit.Box(card, "Picked", Color.clear, Kit.GoldBright, 6f, 3f);
            Kit.Stretch(mark, Kit.PanelArt != null ? 14f : 0f);
            _swatchMarks[color] = mark.gameObject;
        }

        // Saves the colour and shows it.
        private void PickAvatarColor(int color)
        {
            if (_avatarFromLobby)
            {
                PickLobbyColor(color);
                return;
            }
            ApostleColors.LocalChoice = color;
            ShowAvatarColor();
        }

        // Shows the saved colour on the preview and marks its card.
        private void ShowAvatarColor()
        {
            int picked = ApostleColors.LocalChoice;
            AvatarSkin skin = AvatarSkin.Current;
            bool hasFrames = skin != null && skin.HasFrames;
            _avatarPreview.enabled = hasFrames; // without frames the name and cards still show the pick
            if (hasFrames)
            {
                _previewTint = skin.Tinted(ApostleColors.Palette(picked));
                if (_animatedAvatarColor < 0 || !GraphicsQuality.AnimateUi)
                    _avatarPreview.color = _previewTint;
            }
            if (_animatedAvatarColor != picked)
            {
                if (_animatedAvatarColor >= 0)
                    _swatchDiscs[_animatedAvatarColor].localScale = Vector3.one;
                _animatedAvatarColor = picked;
                _colorPickedAt = Time.unscaledTime;
            }
            _avatarColorName.text = ApostleColors.PaletteName(picked);
            SoulBind.Online.OnlineSession session = SoulBind.Online.OnlineSession.Instance;
            for (int i = 0; i < _swatchMarks.Length; i++)
            {
                _swatchMarks[i].SetActive(i == picked);
                bool available = !_avatarFromLobby || (session != null && session.CanPickAvatarColor(i));
                _avatarColorButtons[i].interactable = available && !_savingLobbyColor;
                // Only a taken colour looks dimmed; saving just blocks clicks without changing the look.
                Image disc = _swatchDiscs[i].GetComponent<Image>();
                Color c = ApostleColors.Palette(i);
                c.a = available ? 1f : 0.3f;
                disc.color = c;
                _avatarColorLabels[i].text = ApostleColors.PaletteName(i) + (available ? "" : "\n(taken)");
                _avatarColorLabels[i].fontSize = Kit.Readable(available ? 16f : 13f);
            }
        }

        // Plays the idle clip on the preview while the screen is open.
        private void AnimateAvatarPreview()
        {
            if (_avatarFromLobby && Time.unscaledTime >= _nextAvatarRefresh)
            {
                _nextAvatarRefresh = Time.unscaledTime + 0.5f;
                SoulBind.Online.OnlineSession session = SoulBind.Online.OnlineSession.Instance;
                if (session != null)
                    session.GetRoomPlayers(_roomPlayers);
                ShowAvatarColor();
            }
            if (_animatedAvatarColor >= 0)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - _colorPickedAt) / 0.32f);
                float pulse = GraphicsQuality.AnimateUi ? Mathf.Sin(t * Mathf.PI) * 0.15f : 0f;
                _swatchDiscs[_animatedAvatarColor].localScale = Vector3.one * (1f + pulse);
                _avatarPreview.color = GraphicsQuality.AnimateUi
                    ? Color.Lerp(_avatarPreview.color, _previewTint, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime))
                    : _previewTint;
            }
            AvatarSkin skin = AvatarSkin.Current;
            if (skin == null || !skin.HasFrames)
                return;
            int frame = Mathf.FloorToInt(Time.unscaledTime * skin.IdleFps) % skin.Idle.Length;
            _avatarPreview.sprite = skin.Idle[frame];
        }
    }
}
