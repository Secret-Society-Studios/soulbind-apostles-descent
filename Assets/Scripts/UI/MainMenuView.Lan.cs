using SoulBind.Online;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    public sealed partial class MainMenuView
    {
        private GameObject _lanScreen;
        private TMP_Text _lanStatus;
        private TMP_InputField _lanAddressField;
        private Button _lanJoinButton;
        private Button _lanHostButton;

        private void OpenLan()
        {
            if (_busy)
                return;
            _lanStatus.text = string.Empty;
            ShowScreen(Screen.Lan);
        }

        private void BackFromLan()
        {
            if (!_busy)
                ShowScreen(Screen.Online);
        }

        private void HostLan()
        {
            if (_busy)
                return;
            string error = OnlineSession.GetOrCreate().HostLan(_players);
            _lanStatus.text = error ?? string.Empty;
            if (error == null)
                ShowScreen(Screen.Lobby);
        }

        private async void JoinLan()
        {
            if (_busy)
                return;
            _busy = true;
            _lanStatus.text = "Connecting to the host...";
            _lanHostButton.interactable = false;
            _lanJoinButton.interactable = false;
            string error = await OnlineSession.GetOrCreate().JoinLanAsync(_lanAddressField.text);
            if (this == null)
                return;
            _busy = false;
            _lanHostButton.interactable = true;
            _lanJoinButton.interactable = true;
            _lanStatus.text = error ?? string.Empty;
            if (error == null)
                ShowScreen(Screen.Lobby);
        }

        private void BuildLan()
        {
            RectTransform frame = Kit.CreateFrame(_root, "LanScreen");
            _lanScreen = frame.gameObject;
            BuildBackButton(frame, BackFromLan);
            TMP_Text title = Kit.Label(frame, "Title", "Local Network", 44f, Kit.Display, Kit.Title,
                TextAlignmentOptions.Left);
            Kit.At(title.rectTransform, 128f, 44f, 880f, 52f);

            RectTransform panel = BuildCard(frame, "LanPanel", 320f, 640f, "Play on LAN",
                "Connect everyone to the same Wi-Fi or local network.");
            TMP_Text host = Kit.Button(panel, "HostLan", "Host LAN Room", Kit.ButtonStyle.Primary, HostLan, 20f,
                distinguishMenuStyles: true);
            _lanHostButton = host.GetComponentInParent<Button>();
            Kit.At((RectTransform)_lanHostButton.transform, 32f, 132f, 576f, 58f);

            Kit.Divider(panel, 32f, 226f, 576f);
            TMP_Text label = Kit.Label(panel, "HostAddressLabel", "Host IPv4 address", 17f, Kit.Inter, Kit.Text,
                TextAlignmentOptions.Left);
            Kit.At(label.rectTransform, 32f, 256f, 576f, 26f);
            _lanAddressField = CreateInputField(panel, "HostAddress", "192.168.1.20", 21f, Kit.Inter, 0f);
            _lanAddressField.characterLimit = 15;
            _lanAddressField.keyboardType = TouchScreenKeyboardType.NumbersAndPunctuation;
            _lanAddressField.onValidateInput = (string _, int __, char c) => c == '.' || (c >= '0' && c <= '9') ? c : '\0';
            Kit.At((RectTransform)_lanAddressField.transform, 32f, 292f, 372f, 54f);

            TMP_Text join = Kit.Button(panel, "JoinLan", "Join LAN Room", Kit.ButtonStyle.Secondary, JoinLan, 18f,
                distinguishMenuStyles: true);
            _lanJoinButton = join.GetComponentInParent<Button>();
            Kit.At((RectTransform)_lanJoinButton.transform, 418f, 292f, 190f, 54f);
            _lanStatus = Kit.Label(panel, "Status", "", 16f, Kit.Inter, Kit.Gold, TextAlignmentOptions.TopLeft);
            Kit.At(_lanStatus.rectTransform, 32f, 369f, 576f, 66f);
        }
    }
}
