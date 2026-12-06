using System.Text;
using SoulBind.Managers;
using SoulBind.Utility;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    /// <summary>
    /// A small connection label in the bottom-left corner of an online match (the top-left holds your HUD
    /// art and the right side is full of buttons). A player who joined sees the round trip to the host and the last action's round trip; the
    /// host sees its worst player's ping and its own frame rate. Tap it for a short list. It exists to
    /// measure the "latency is huge" reports, so it can be switched off in Settings (Accessibility).
    /// MatchHud creates it for online matches only.
    /// </summary>
    public sealed class NetStatsView : MonoBehaviour
    {
        private const float RefreshSeconds = 0.25f;
        private const float GoodPing = 120f;
        private const float FairPing = 250f;
        private const float GoodFps = 55f;
        private const float FairFps = 40f;
        private const float SmoothFactor = 0.3f;   // how fast the shown ping follows new readings

        private RectTransform _root;
        private GameObject _panel;
        private TMP_Text _text;
        private float _fontSize;
        private float _width;
        private float _nextRefresh;
        private float _smoothedPing = -1f;
        private bool _expanded;
        private readonly StringBuilder _builder = new StringBuilder(256);

        /// <summary>Creates the label on the HUD.</summary>
        public static NetStatsView Create(RectTransform hudRoot, bool phone)
        {
            Canvas canvas = hudRoot.GetComponentInParent<Canvas>();
            // Stay right of a camera notch, and off the rounded corners on a phone.
            float inset = canvas != null ? Screen.safeArea.xMin / Mathf.Max(0.01f, canvas.rootCanvas.scaleFactor) : 0f;
            // Smaller than the usual phone minimum on purpose: it is a debug readout, not game text, and the
            // user asked for it to take less room beside the hand.
            float fontSize = phone ? 18f : 14f;
            float width = phone ? 300f : 240f;

            // Off the bottom gesture bar too.
            float bottomInset = canvas != null ? Screen.safeArea.yMin / Mathf.Max(0.01f, canvas.rootCanvas.scaleFactor) : 0f;

            NetLag.ResetSession();
            // Bottom-left, out of the way of your HUD art at the top-left. Pinned by its bottom edge, so the
            // tapped-open list grows upward instead of off the screen.
            RectTransform root = Kit.CreateRect("NetStats", hudRoot);
            root.anchorMin = root.anchorMax = root.pivot = Vector2.zero;
            root.anchoredPosition = new Vector2(14f + inset + (phone ? 24f : 0f), 8f + bottomInset);
            root.sizeDelta = new Vector2(width, fontSize * 2.6f);
            NetStatsView view = root.gameObject.AddComponent<NetStatsView>();
            view._root = root;
            view._fontSize = fontSize;
            view._width = width;
            view.Build();
            return view;
        }

        private void Build()
        {
            RectTransform box = Kit.Stretch(Kit.Box(_root, "Panel", Kit.ShadeBlack, Kit.Line, 8f));
            _panel = box.gameObject;
            Image image = box.GetComponent<Image>();
            image.raycastTarget = true; // taps open the list
            Button button = _panel.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(Toggle);

            _text = Kit.Label(box, "Text", "", _fontSize, Kit.Display, Kit.Soft, TextAlignmentOptions.TopLeft);
            _text.textWrappingMode = TextWrappingModes.NoWrap;
            _text.overflowMode = TextOverflowModes.Overflow;
            _text.richText = true;
            Kit.Stretch(_text.rectTransform, 8f);
            // Above the HUD controls (100): on an equal order Unity may draw either one first.
            Kit.OnTop(_root.gameObject, 125);
        }

        private void Toggle()
        {
            _expanded = !_expanded;
            _nextRefresh = 0f;
        }

        private void Update()
        {
            if (!NetLag.ShowOverlay)
            {
                if (_panel.activeSelf)
                    _panel.SetActive(false);
                return;
            }
            if (!_panel.activeSelf)
                _panel.SetActive(true);
            if (Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + RefreshSeconds;
            Refresh();
        }

        private void Refresh()
        {
            NetworkManager network = NetworkManager.Singleton;
            _builder.Clear();
            int lines;
            if (network == null || !network.IsListening)
                lines = AppendLine("NOT CONNECTED", Kit.PingPoor);
            else if (network.IsServer)
                lines = BuildHost(network);
            else
                lines = BuildClient();

            _text.text = _builder.ToString();
            float height = lines * _fontSize * 1.3f + 16f;
            _root.sizeDelta = new Vector2(_width, height);
        }

        // ---------- Host ----------

        private int BuildHost(NetworkManager network)
        {
            float worst = -1f;
            var clients = network.ConnectedClientsIds;
            for (int i = 0; i < clients.Count; i++)
            {
                if (clients[i] == NetworkManager.ServerClientId)
                    continue;
                worst = Mathf.Max(worst, NetLag.PingTo(clients[i]));
            }
            Smooth(worst);

            int lines = 0;
            lines += AppendLine(_smoothedPing >= 0f ? "PING worst " + Mathf.RoundToInt(_smoothedPing) + " ms " + PingWord(_smoothedPing) : "PING --",
                _smoothedPing >= 0f ? PingColor(_smoothedPing) : Kit.Soft);
            if (NetLag.HostFps > 0f)
                lines += AppendLine("HOST " + Mathf.RoundToInt(NetLag.HostFps) + " fps " + FpsWord(NetLag.HostFps), FpsColor(NetLag.HostFps));
            if (!_expanded)
                return lines;

            for (int i = 0; i < clients.Count; i++)
            {
                ulong id = clients[i];
                if (id == NetworkManager.ServerClientId)
                    continue;
                float ping = NetLag.PingTo(id);
                lines += AppendLine(PlayerLabel(id) + " " + (ping >= 0f ? Mathf.RoundToInt(ping) + " ms " + PingWord(ping) : "--"),
                    ping >= 0f ? PingColor(ping) : Kit.Soft);
            }
            return lines;
        }

        // The seat and name of a player, or "Client N" before seats are handed out.
        private static string PlayerLabel(ulong clientId)
        {
            if (NetLag.HostSeats != null && NetLag.HostSeats.TryGetValue(clientId, out int seat))
            {
                string name = PlayerNames.Get(seat);
                if (name != null && name.Length > 10)
                    name = name.Substring(0, 10);
                return "#" + seat + " " + name;
            }
            return "Client " + clientId;
        }

        // ---------- Player who joined ----------

        private int BuildClient()
        {
            Smooth(NetLag.PingTo(NetworkManager.ServerClientId));
            int lines = AppendLine(_smoothedPing >= 0f ? "PING " + Mathf.RoundToInt(_smoothedPing) + " ms" : "PING --",
                _smoothedPing >= 0f ? PingColor(_smoothedPing) : Kit.Soft);
            if (NetLag.LastActionMs >= 0f)
                lines += AppendLine("last action " + Mathf.RoundToInt(NetLag.LastActionMs) + " ms", Kit.Soft);
            if (!_expanded)
                return lines;

            if (NetLag.AverageActionMs >= 0f)
                lines += AppendLine("avg action " + Mathf.RoundToInt(NetLag.AverageActionMs) + " ms (" + NetLag.ActionSamples + ")", Kit.Soft);
            lines += AppendLine("snapshots " + NetLag.SnapshotsPerSecond.ToString("0.0") + "/s", Kit.Soft);
            return lines;
        }

        // ---------- Helpers ----------

        // Follows the readings gently so the number does not flicker.
        private void Smooth(float reading)
        {
            if (reading < 0f)
                return;
            _smoothedPing = _smoothedPing < 0f ? reading : Mathf.Lerp(_smoothedPing, reading, SmoothFactor);
        }

        private int AppendLine(string text, Color color)
        {
            if (_builder.Length > 0)
                _builder.Append('\n');
            _builder.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(color)).Append('>').Append(text).Append("</color>");
            return 1;
        }

        // A word beside the colour, so good, fair and poor do not rely on green, yellow and red alone.
        private static string PingWord(float ms) => ms < GoodPing ? "OK" : ms < FairPing ? "FAIR" : "POOR";

        private static string FpsWord(float fps) => fps >= GoodFps ? "OK" : fps >= FairFps ? "FAIR" : "POOR";

        private static Color PingColor(float ms) => ms < GoodPing ? Kit.PingGood : ms < FairPing ? Kit.PingFair : Kit.PingPoor;

        private static Color FpsColor(float fps) => fps >= GoodFps ? Kit.PingGood : fps >= FairFps ? Kit.PingFair : Kit.PingPoor;
    }
}
