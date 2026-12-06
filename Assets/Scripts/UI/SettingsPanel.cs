using System;
using System.Collections.Generic;
using SoulBind.Managers;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    /// <summary>Settings shared by the main menu and the in-match popup.</summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        private const float RowHeight = 38f;
        private const float RowGap = 44f;
        private const float LabelWidth = 200f;
        private const float PageTop = 56f;
        private const float NoteGap = 4f;
        private const float NoteHeight = 72f;
        internal const float ContentHeight = PageTop + 7f * RowGap + NoteGap + NoteHeight;
        private readonly List<Action> _refresh = new List<Action>();
        private readonly RectTransform[] _pages = new RectTransform[4];
        private readonly TMP_Text[] _tabs = new TMP_Text[4];
        private PcControls.Action? _binding;
        private int _bindingFrame;
        private int _cancelledAtFrame = -1;

        /// <summary>Builds the rows at x, y (design pixels from the parent's top-left), width wide.</summary>
        public static SettingsPanel Build(RectTransform parent, float x, float y, float width)
        {
            RectTransform root = Kit.At(Kit.CreateRect("Settings", parent), x, y, width, ContentHeight);
            SettingsPanel panel = root.gameObject.AddComponent<SettingsPanel>();
            panel.BuildPages(root, width);
            return panel;
        }

        private void BuildPages(RectTransform root, float width)
        {
            string[] names = { "Graphics", "Audio", "Controls", "Accessibility" };
            float tabWidth = (width - 18f) / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                int tab = i;
                _tabs[i] = Kit.Button(root, names[i], names[i], Kit.ButtonStyle.Secondary, () => ShowPage(tab), Kit.Readable(15f),
                    distinguishMenuStyles: true);
                _tabs[i].enableAutoSizing = true; // "Accessibility" is the widest word and may need to shrink a little
                _tabs[i].fontSizeMax = Kit.Readable(15f);
                _tabs[i].fontSizeMin = 13f;
                Kit.At((RectTransform)_tabs[i].transform.parent, i * (tabWidth + 6f), 0f, tabWidth, 40f);
                _pages[i] = Kit.At(Kit.CreateRect(names[i] + "Page", root), 0f, PageTop, width, ContentHeight - PageTop);
            }

            BuildGraphics(_pages[0], width);
            BuildAudio(_pages[1], width);
            BuildControls(_pages[2], width);
            BuildAccessibility(_pages[3], width);
            Refresh();
            ShowPage(0);
        }

        private void ShowPage(int active)
        {
            CancelBinding();
            for (int i = 0; i < _pages.Length; i++)
            {
                bool selected = i == active;
                _pages[i].gameObject.SetActive(selected);
                Button button = _tabs[i].transform.parent.GetComponent<Button>();
                Kit.StyleButton(button, selected ? Kit.ButtonStyle.Primary : Kit.ButtonStyle.Secondary,
                    distinguishMenuStyles: true, useMainMenuArt: true);
                _tabs[i].color = selected ? Kit.GoldBright : Kit.Text;
            }
        }

        private void BuildGraphics(RectTransform page, float width)
        {
            int row = 0;
            Choice(page, "Quality preset", row++, width, () => GraphicsQuality.ShortLabel, GraphicsQuality.Cycle);
            Choice(page, GraphicsQuality.HasDesktopDisplay ? "Resolution" : "Render resolution",
                row++, width, () => GraphicsQuality.ResolutionLabel, GraphicsQuality.CycleResolution);
            if (GraphicsQuality.HasDesktopDisplay)
            {
                Choice(page, "Aspect ratio", row++, width, () => GraphicsQuality.AspectLabel, GraphicsQuality.CycleAspect);
                Choice(page, "Display mode", row++, width, () => GraphicsQuality.DisplayLabel, GraphicsQuality.CycleDisplay);
            }
            Range(page, "Brightness", row++, width, () => GraphicsQuality.Brightness, v => GraphicsQuality.Brightness = v);
            Range(page, "Gamma", row++, width, () => GraphicsQuality.Gamma, v => GraphicsQuality.Gamma = v);
            Choice(page, "Bloom", row++, width, () => GraphicsQuality.BloomLabel, GraphicsQuality.CycleBloom);
            Note(page, row, width, () => GraphicsQuality.Detail);
        }

        private void BuildAudio(RectTransform page, float width)
        {
            Range(page, "Master", 0, width, () => GameAudio.MasterVolume, v => GameAudio.MasterVolume = v);
            Range(page, "Music", 1, width, () => GameAudio.MusicVolume, v => GameAudio.MusicVolume = v);
            Range(page, "Sounds", 2, width, () => GameAudio.SoundVolume, v => GameAudio.SoundVolume = v);
            Range(page, "Narrator", 3, width, () => GameAudio.NarratorVolume, v => GameAudio.NarratorVolume = v);
            Range(page, "Voice", 4, width, () => GameAudio.VoiceVolume, v => GameAudio.VoiceVolume = v);
            Choice(page, "Narrator style", 5, width, () => Narrator.Voice.ToString(), () =>
            {
                Narrator.CycleVoice();
                GameAudio.StopVoice();
                Narrator.Preview();
            });
            Toggle(page, "Vibration", 6, width, () => Haptics.Enabled, () => Haptics.Enabled = !Haptics.Enabled);
            Note(page, 7, width, () => "Voice is reserved for player voice chat. Vibration works on phones.");
        }

        private void BuildControls(RectTransform page, float width)
        {
            RectTransform general = page;
            if (!Application.isMobilePlatform)
            {
                var groups = new RectTransform[3];
                string[] labels = { "Camera", "Movement keys", "Camera keys" };
                TMP_Text[] tabs = new TMP_Text[groups.Length];
                float tabWidth = (width - 12f) / groups.Length;
                void ShowControls(int index)
                {
                    CancelBinding();
                    for (int i = 0; i < groups.Length; i++)
                    {
                        groups[i].gameObject.SetActive(i == index);
                        tabs[i].color = i == index ? Kit.GoldBright : Kit.Text;
                    }
                }

                for (int i = 0; i < groups.Length; i++)
                {
                    int index = i;
                    tabs[i] = Kit.Button(page, labels[i], labels[i], Kit.ButtonStyle.Secondary, () => ShowControls(index), Kit.Readable(15f));
                    Kit.At((RectTransform)tabs[i].transform.parent, i * (tabWidth + 6f), 0f, tabWidth, 34f);
                    groups[i] = Kit.At(Kit.CreateRect(labels[i] + "Group", page), 0f, 44f, width, 7f * RowGap);
                }
                general = groups[0];
                BuildKeyRows(groups[1], width, PcControls.Action.MoveEast,
                    new[] { "East", "North-east", "North-west", "West", "South-west", "South-east" });
                Note(groups[1], 6, width, () => "Movement keys follow the board’s six directions.");
                BuildKeyRows(groups[2], width, PcControls.Action.PanLeft,
                    new[] { "Pan left", "Pan right", "Pan up", "Pan down", "Turn left", "Turn right", "Recenter", "Zoom in", "Zoom out" },
                    34f, 31f);
                ShowControls(0);
            }

            // How fast bots think and animations play; the match reads MotionStyle.BotDelayScale and Speed.
            Choice(general, "Game speed", 0, width, () => MotionStyle.GameSpeedNames[MotionStyle.GameSpeed],
                () => MotionStyle.GameSpeed = (MotionStyle.GameSpeed + 1) % MotionStyle.GameSpeedNames.Length);
            Toggle(general, "Invert camera X", 1, width, () => MatchCamera.InvertRotation,
                () => MatchCamera.InvertRotation = !MatchCamera.InvertRotation);
            Toggle(general, "Invert camera Y", 2, width, () => MatchCamera.InvertY,
                () => MatchCamera.InvertY = !MatchCamera.InvertY);
            Range(general, "Camera sensitivity", 3, width, () => MatchCamera.Sensitivity, v => MatchCamera.Sensitivity = v, 0.5f, 1.5f);
            Range(general, "Acceleration", 4, width, () => MatchCamera.Acceleration, v => MatchCamera.Acceleration = v);
            // While a card is hovered or grabbed, the camera brings your Apostle into view if the hand hides it.
            Toggle(general, "Show me on cards", 5, width, () => MatchCamera.ShowSelfOnCards,
                () => MatchCamera.ShowSelfOnCards = !MatchCamera.ShowSelfOnCards);
            Note(general, 6, width, () => Application.isMobilePlatform
                ? "Swipe the upper half to pan. In the lower half, swipe up or down to pan and sideways to turn. Pinch to zoom."
                : "Drag the upper half to pan or the lower half to turn. Scroll to zoom. Open Camera keys to view or change shortcuts.");
        }

        private void BuildKeyRows(RectTransform page, float width, PcControls.Action first, string[] names,
            float rowGap = RowGap, float height = RowHeight)
        {
            for (int i = 0; i < names.Length; i++)
            {
                var action = (PcControls.Action)((int)first + i);
                Choice(page, names[i], i, width, () => _binding == action ? "Press a key" : PcControls.Label(action), () =>
                {
                    _binding = action;
                    _bindingFrame = Time.frameCount;
                }, rowGap, height);
            }
        }

        internal bool CancelBindingWithEscape()
        {
            if (_cancelledAtFrame == Time.frameCount)
                return true;
            if (!_binding.HasValue)
                return false;
            _cancelledAtFrame = Time.frameCount;
            CancelBinding();
            return true;
        }

        private void CancelBinding()
        {
            if (!_binding.HasValue)
                return;
            _binding = null;
            Refresh();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (!_binding.HasValue || keyboard == null || _bindingFrame == Time.frameCount)
                return;
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                CancelBindingWithEscape();
                return;
            }
            foreach (var control in keyboard.allKeys)
            {
                if (!control.wasPressedThisFrame || !PcControls.CanBind(control.keyCode))
                    continue;
                PcControls.Bind(_binding.Value, control.keyCode);
                CancelBinding();
                break;
            }
        }

        private void BuildAccessibility(RectTransform page, float width)
        {
            Choice(page, "Colorblind mode", 0, width, () => ColorVisionName(BoardView.ColorVision), () =>
            {
                BoardView.ColorVision = (BoardView.ColorVisionMode)(((int)BoardView.ColorVision + 1) % 4);
                BoardView board = FindAnyObjectByType<BoardView>();
                if (board != null)
                    board.RefreshPalette();
            });
            Toggle(page, "Match chat", 1, width, () => ChatSettings.Enabled,
                () => ChatSettings.Enabled = !ChatSettings.Enabled);
            Range(page, "Enemy HUD opacity", 2, width, () => NamePlates.EnemyOpacity, v => NamePlates.EnemyOpacity = v, 0.2f);
            // 0% turns every screen shake off; the quick freeze and squash on hits stay, they are tiny.
            Range(page, "Screen shake", 3, width, () => MotionStyle.ShakeStrength, v => MotionStyle.ShakeStrength = v);
            // Swaps the white hit blink for a soft red tint and drops the screen-edge flash.
            Toggle(page, "Reduce flashing", 4, width, () => MotionStyle.ReduceFlashing,
                () => MotionStyle.ReduceFlashing = !MotionStyle.ReduceFlashing);
            // Ping and frame rate label in online matches (a testing aid while online lag is being measured).
            // Stops menu drift and embers, shake, hit-stop and bouncing numbers; the time-stop becomes a fade.
            Toggle(page, "Reduce motion", 5, width, () => MotionStyle.ReduceMotion,
                () => MotionStyle.ReduceMotion = !MotionStyle.ReduceMotion);
            // Only useful in an online room (or a debug build), so it stays out of everyone else's way. The note
            // moves up into its row, so no gap is left.
            bool stats = Debug.isDebugBuild
                || (SoulBind.Online.OnlineSession.Instance != null && SoulBind.Online.OnlineSession.Instance.InSession);
            if (stats)
                Toggle(page, "Connection stats", 6, width, () => NetLag.ShowOverlay,
                    () => NetLag.ShowOverlay = !NetLag.ShowOverlay);
            Note(page, stats ? 7 : 6, width, () => BoardView.ColorVision switch
            {
                BoardView.ColorVisionMode.Protanopia =>
                    "Blue movement, yellow selection, and orange attack targets. Also recolors special tiles, player markers, and queue counters.",
                BoardView.ColorVisionMode.Deuteranopia =>
                    "Blue and cyan movement, pale yellow selection, and rust attack targets. Also recolors special tiles, player markers, and queue counters.",
                BoardView.ColorVisionMode.Tritanopia =>
                    "Teal and mint movement, pale pink selection, and rose attack targets. Also recolors special tiles, player markers, and queue counters.",
                _ => "Uses the original colors for board markers, special tiles, player indicators, and queue counters.",
            });
        }

        private void Choice(RectTransform page, string name, int row, float width, Func<string> read, Action change,
            float rowGap = RowGap, float height = RowHeight)
        {
            float y = row * rowGap;
            RowLabel(page, name, y, height);
            TMP_Text label = Kit.Button(page, name, read(), Kit.ButtonStyle.Secondary, () =>
            {
                change();
                Refresh();
            }, Kit.Readable(17f));
            Kit.At((RectTransform)label.transform.parent, LabelWidth + 12f, y, width - LabelWidth - 12f, height);
            _refresh.Add(() => label.text = read());
        }

        // An on/off row drawn as a switch: a pill track with a knob, gold when on. The whole value area is the button.
        private void Toggle(RectTransform page, string name, int row, float width, Func<bool> read, Action change)
        {
            float y = row * RowGap;
            RowLabel(page, name, y, RowHeight);
            float x = LabelWidth + 12f;
            RectTransform area = Kit.At(Kit.Box(page, name + "Switch", Color.clear, Color.clear, 8f), x, y, width - x, RowHeight);
            Image areaImage = area.GetComponent<Image>();
            areaImage.raycastTarget = true;
            Button button = area.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = areaImage;
            SoulBind.Managers.UiSounds.ButtonSound.Attach(button);
            button.onClick.AddListener(() =>
            {
                change();
                Refresh();
            });

            const float trackWidth = 64f, trackHeight = 32f, knob = 24f;
            RectTransform track = Kit.At(Kit.Box(area, "Track", Kit.SwitchOff, Kit.Line, trackHeight / 2f, 2f),
                0f, (RowHeight - trackHeight) / 2f, trackWidth, trackHeight);
            Image trackImage = track.GetComponent<Image>();
            trackImage.raycastTarget = false;
            RectTransform knobRect = Kit.Circle(track, "Knob", knob, Kit.SwitchKnobOff, Color.clear);
            Image knobImage = knobRect.GetComponent<Image>();
            knobImage.raycastTarget = false;
            TMP_Text state = Kit.Label(area, "State", "", Kit.Readable(17f), Kit.InterSemiBold, Kit.Soft, TextAlignmentOptions.Left);
            Kit.At(state.rectTransform, trackWidth + 14f, 0f, 120f, RowHeight);

            _refresh.Add(() =>
            {
                bool on = read();
                trackImage.color = on ? Kit.Gold : Kit.SwitchOff;
                knobImage.color = on ? Kit.GoldBright : Kit.SwitchKnobOff;
                float inset = (trackHeight - knob) / 2f;
                Kit.At(knobRect, on ? trackWidth - knob - inset : inset, inset, knob, knob);
                state.text = OnOff(on);
            });
        }

        private void Range(RectTransform page, string name, int row, float width, Func<float> read, Action<float> change,
            float min = 0f, float max = 1f)
        {
            float y = row * RowGap;
            RowLabel(page, name, y);
            Slider slider = BuildSlider(page, name + "Slider", LabelWidth + 12f,
                y + RowHeight / 2f - 8f, width - LabelWidth - 82f);
            slider.minValue = min;
            slider.maxValue = max;
            TMP_Text value = Kit.Label(page, name + "Value", "", Kit.Readable(17f), Kit.InterSemiBold, Kit.Text, TextAlignmentOptions.Right);
            Kit.At(value.rectTransform, width - 64f, y, 64f, RowHeight);
            slider.onValueChanged.AddListener(v =>
            {
                change(v);
                ShowPercent(value, read());
            });
            _refresh.Add(() =>
            {
                slider.SetValueWithoutNotify(read());
                ShowPercent(value, read());
            });
        }

        private void Note(RectTransform page, int row, float width, Func<string> read)
        {
            TMP_Text note = Kit.Label(page, "Help", "", Kit.Readable(16f), Kit.Inter, Kit.Soft, TextAlignmentOptions.TopLeft);
            note.textWrappingMode = TextWrappingModes.Normal;
            Kit.At(note.rectTransform, 0f, row * RowGap + NoteGap, width, NoteHeight);
            _refresh.Add(() => note.text = read());
        }

        private void OnEnable() => Refresh();

        private void Refresh()
        {
            foreach (Action refresh in _refresh)
                refresh();
        }

        private void OnDisable()
        {
            CancelBinding();
            GameAudio.Save();
            PlayerPrefs.Save(); // the Screen shake slider and Reduce flashing only write the value
        }

        // Names the condition, not just the mode, so players who don't know the Greek terms can still pick.
        private static string ColorVisionName(BoardView.ColorVisionMode mode) => mode switch
        {
            BoardView.ColorVisionMode.Protanopia => "Red-weak (protanopia)",
            BoardView.ColorVisionMode.Deuteranopia => "Green-weak (deuteranopia)",
            BoardView.ColorVisionMode.Tritanopia => "Blue-weak (tritanopia)",
            _ => "Off",
        };

        private static string OnOff(bool enabled) => enabled ? "On" : "Off";

        private static void ShowPercent(TMP_Text label, float value) =>
            label.SetText("{0}%", Mathf.RoundToInt(value * 100f));

        private static void RowLabel(RectTransform root, string name, float y, float height = RowHeight)
        {
            TMP_Text label = Kit.Label(root, name + "Label", name, Kit.Readable(17f), Kit.InterSemiBold, Kit.Soft, TextAlignmentOptions.Left);
            Kit.At(label.rectTransform, 0f, y, LabelWidth, height);
        }

        // A gold bar with a round handle, 0 to 1.
        private static Slider BuildSlider(RectTransform root, string name, float x, float y, float width)
        {
            RectTransform track = Kit.At(Kit.Box(root, name, Kit.Inset, Kit.Line, 8f), x, y, width, 16f);
            Slider slider = track.gameObject.AddComponent<Slider>();

            // An invisible 56 tall strip over the track is the real touch target: a 16 px bar is too thin for a
            // thumb. It sits first so the fill and handle draw above it, and its taps bubble up to the Slider.
            RectTransform hit = Kit.Stretch(Kit.CreateRect("Hit", track));
            hit.offsetMin = new Vector2(-8f, -20f);
            hit.offsetMax = new Vector2(8f, 20f);
            Image hitImage = hit.gameObject.AddComponent<Image>();
            hitImage.color = Color.clear;
            hitImage.raycastTarget = true;

            RectTransform fillArea = Kit.Stretch(Kit.CreateRect("Fill Area", track));
            RectTransform fill = Kit.Stretch(Kit.Box(fillArea, "Fill", Kit.Gold, Color.clear, 8f));
            fill.GetComponent<Image>().raycastTarget = false;

            // The handle area is inset by half a handle, so the handle never pokes past the ends.
            RectTransform handleArea = Kit.Stretch(Kit.CreateRect("Handle Area", track));
            handleArea.offsetMin = new Vector2(18f, 0f);
            handleArea.offsetMax = new Vector2(-18f, 0f);
            RectTransform handle = Kit.Circle(handleArea, "Handle", 36f, Kit.GoldBright, Kit.GoldLine, 2f);
            handle.sizeDelta = new Vector2(36f, 20f); // 16 tall track + 20 = a 36 px circle

            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            return slider;
        }
    }

    /// <summary>The settings rows in a box over the match, opened from the in-game Menu.</summary>
    public sealed class SettingsPopup : MonoBehaviour
    {
        private const float DialogWidth = 700f;
        private const float DialogScale = 1.25f;
        private const float PanelTop = 92f;
        private const float CloseTop = PanelTop + SettingsPanel.ContentHeight + 24f;
        private const float CloseHeight = 52f;
        private const float DialogHeight = CloseTop + CloseHeight + 32f;
        private RectTransform _box;

        /// <summary>Opens the popup on this canvas (made the first time).</summary>
        public static void Open(Transform canvasRoot)
        {
            if (canvasRoot == null)
                return;
            Transform existing = canvasRoot.Find("SettingsPopup");
            GameObject popup = existing != null ? existing.gameObject : Create(canvasRoot);
            // A popup just built is already active, so count it as closed.
            if (existing == null || !existing.gameObject.activeSelf)
                SoulBind.Managers.UiSounds.PopupOpen();
            popup.SetActive(true);
            popup.transform.SetAsLastSibling();
        }

        // Builds the in-match Settings popup once.
        private static GameObject Create(Transform canvasRoot)
        {
            // A dim layer over everything; tapping outside the box closes it.
            RectTransform dim = Kit.Stretch(Kit.CreateRect("SettingsPopup", canvasRoot));
            Image shade = dim.gameObject.AddComponent<Image>();
            shade.color = Kit.Scrim;
            UiKit.OnTop(dim.gameObject, 510); // above the help popup too
            SettingsPopup popup = dim.gameObject.AddComponent<SettingsPopup>();
            Button outside = dim.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(popup.Close);

            RectTransform box = Kit.Box(dim, "Box", Kit.Panel, Kit.Line, 14f, 2f);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(DialogWidth, DialogHeight);
            popup._box = box;
            popup.FitDialog();

            // Takes the taps inside the box, or they would pass up to the dim layer and close it.
            Button inside = box.gameObject.AddComponent<Button>();
            inside.transition = Selectable.Transition.None;
            inside.navigation = new Navigation { mode = Navigation.Mode.None };

            TMP_Text title = Kit.Label(box, "Title", "Settings", 32f, Kit.Display, Kit.Title);
            Kit.At(title.rectTransform, 0f, 22f, DialogWidth, 44f);

            SettingsPanel.Build(box, 40f, PanelTop, DialogWidth - 80f);

            TMP_Text close = Kit.Button(box, "Close", "Close", Kit.ButtonStyle.Primary, popup.Close, 20f);
            Kit.At((RectTransform)close.transform.parent, (DialogWidth - 200f) * 0.5f, CloseTop, 200f, CloseHeight);
            SoulBind.Managers.UiSounds.Mute(close.transform.parent.GetComponent<Button>()); // Close plays its own sound
            return dim.gameObject;
        }

        private void OnRectTransformDimensionsChange() => FitDialog();

        private void FitDialog()
        {
            if (_box == null)
                return;
            Rect area = ((RectTransform)transform).rect;
            if (area.width <= 0f || area.height <= 0f)
                return;
            float fit = Mathf.Min(area.width / DialogWidth, area.height / DialogHeight) * 0.92f;
            _box.localScale = Vector3.one * Mathf.Min(DialogScale, fit);
        }

        // Hides the popup.
        private void Close()
        {
            if (gameObject.activeSelf)
                SoulBind.Managers.UiSounds.PopupClose();
            gameObject.SetActive(false);
        }
    }
}
