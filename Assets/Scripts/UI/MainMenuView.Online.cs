using System.Collections.Generic;
using SoulBind.Managers;
using SoulBind.Online;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    // The Play Online screen: Open Rooms is the main panel (the open public rooms, plus a box to
    // join with a friend's code), and Host a Room sits beside it (Public or Private, Create Room).
    // The number of Apostles is picked afterwards, in the Lobby's Match panel.
    public sealed partial class MainMenuView
    {
        // Open rooms listed at once. More than this show as "and N more".
        private const int MaxRoomRows = 4;
        // Seconds between room list refreshes while the screen is open (Lobby has rate limits).
        private const float RoomRefreshSeconds = 6f;

        private sealed class RoomRow
        {
            public GameObject Root;
            public TMP_Text Name;
            public TMP_Text Players;
            public TMP_Text JoinLabel;
            public Button Button;
        }

        private GameObject _onlineScreen;
        private TMP_Text _playingAs;
        private TMP_Text[] _privacy;
        private TMP_Text _privacyHint;
        private TMP_InputField _codeField;
        private TMP_InputField _roomNameField;
        private TMP_Text _onlineStatus;
        // Create Room and Join, locked with a "...ing" label while a request is out, so nobody double-taps
        // into two rooms. _hostStatus is the message line under Create Room.
        private Button _createButton;
        private Button _joinButton;
        private TMP_Text _hostStatus;
        private const string CreateText = "Create Room";
        private const string JoinText = "Join";
        private RectTransform _joiningIndicator;
        private readonly Image[] _joiningDots = new Image[3];
        private TMP_Text _roomListInfo;
        private readonly RoomRow[] _roomRows = new RoomRow[MaxRoomRows];
        private readonly List<OnlineSession.RoomInfo> _rooms = new List<OnlineSession.RoomInfo>(16);
        private bool _privateRoom;
        private bool _refreshing;
        private float _nextRoomRefresh;

        // ---------- Actions ----------

        // Opening the online screen shows the saved name and lists rooms straight away.
        private void OnOpenOnline()
        {
            ShowProfileName();
            ShowPrivacy();
            _nextRoomRefresh = 0f; // refresh now
        }

        // Picks a private (code only) or open (listed) room.
        private void PickPrivacy(bool isPrivate)
        {
            _privateRoom = isPrivate;
            ShowPrivacy();
        }

        // Lights the chosen privacy option and explains it.
        private void ShowPrivacy()
        {
            ShowSegment(_privacy, _privateRoom);
            _privacyHint.text = _privateRoom
                ? "Only people with the code can join. Bots fill empty seats."
                : "Anyone can join from Open Rooms. Bots fill empty seats.";
        }

        // Shows a message on the Join card, and on the main screen in case it is open.
        private void ShowOnlineStatus(string text)
        {
            _onlineStatus.text = string.IsNullOrEmpty(text) ? "Not connected yet" : text;
            _mainStatus.text = text ?? string.Empty;
        }

        // Locks or unlocks Create Room and Join. The button that was pressed says what is happening.
        private void SetOnlineBusy(bool busy, bool creating)
        {
            if (_createButton != null)
            {
                _createButton.interactable = !busy;
                TMP_Text label = TextOutline.FindLabel(_createButton);
                if (label != null)
                    label.text = busy && creating ? "Creating..." : CreateText;
            }
            if (_joinButton != null)
            {
                _joinButton.interactable = !busy;
                TMP_Text label = TextOutline.FindLabel(_joinButton);
                if (label != null)
                    label.text = busy && !creating ? "Joining..." : JoinText;
            }
        }

        // Creates a room and moves on to the lobby; one request at a time.
        private async void HostOnline()
        {
            if (_busy)
                return;
            _busy = true;
            SetOnlineBusy(true, creating: true);
            if (_hostStatus != null)
                _hostStatus.text = "Creating a room...";
            ShowOnlineStatus("Creating a room...");
            string error = await OnlineSession.GetOrCreate().HostAsync(_privateRoom, _roomNameField.text);
            _busy = false;
            if (this == null)
                return; // the menu closed meanwhile
            SetOnlineBusy(false, creating: true);
            if (_hostStatus != null)
                _hostStatus.text = error ?? string.Empty;
            ShowOnlineStatus(error);
            if (error == null)
                OnlineSession.Instance.SetSeatCount(_players);
        }

        // Joins the room whose code was typed.
        private async void JoinOnline()
        {
            if (_busy)
                return;
            _busy = true;
            SetOnlineBusy(true, creating: false);
            _joiningIndicator.gameObject.SetActive(true);
            ShowOnlineStatus("Joining...");
            string error = await OnlineSession.GetOrCreate().JoinAsync(_codeField.text);
            _busy = false;
            if (this == null)
                return;
            SetOnlineBusy(false, creating: false);
            _joiningIndicator.gameObject.SetActive(false);
            ShowOnlineStatus(error);
        }

        // Joins a room picked from the open room list.
        private async void JoinListedRoom(int row)
        {
            if (_busy || row >= _rooms.Count)
                return;
            _busy = true;
            SetOnlineBusy(true, creating: false);
            _joiningIndicator.gameObject.SetActive(true);
            ShowOnlineStatus($"Joining {_rooms[row].Name}...");
            string error = await OnlineSession.GetOrCreate().JoinByIdAsync(_rooms[row].Id);
            _busy = false;
            if (this == null)
                return;
            SetOnlineBusy(false, creating: false);
            _joiningIndicator.gameObject.SetActive(false);
            ShowOnlineStatus(error);
            if (error != null)
                _nextRoomRefresh = 0f; // the room may be full or gone now
        }

        // ---------- Room list ----------

        // Called every frame on this screen; asks the server only every few seconds.
        private void UpdateRoomList()
        {
            if (_joiningIndicator.gameObject.activeSelf)
            {
                int lit = Mathf.FloorToInt(Time.unscaledTime * 5f) % _joiningDots.Length;
                for (int i = 0; i < _joiningDots.Length; i++)
                    _joiningDots[i].color = !GraphicsQuality.AnimateUi || i == lit ? Kit.GoldBright : Kit.BronzeLine;
            }
            if (_refreshing || _busy || Time.unscaledTime < _nextRoomRefresh)
                return;
            RefreshRooms();
        }

        // Asks the Lobby service for open rooms, at most once per RoomRefreshSeconds.
        private async void RefreshRooms()
        {
            _refreshing = true;
            _nextRoomRefresh = Time.unscaledTime + RoomRefreshSeconds;
            if (_rooms.Count == 0)
                _roomListInfo.text = "Looking for rooms...";
            string error = await OnlineSession.FindRoomsAsync(_rooms);
            _refreshing = false;
            if (this == null)
                return;
            ShowRooms(error);
        }

        // Fills the room rows, or shows why the list could not load.
        private void ShowRooms(string error)
        {
            for (int i = 0; i < _roomRows.Length; i++)
            {
                RoomRow row = _roomRows[i];
                bool used = error == null && i < _rooms.Count;
                row.Root.SetActive(used);
                if (!used)
                    continue;
                OnlineSession.RoomInfo room = _rooms[i];
                row.Name.text = room.Name;
                row.Players.text = $"{room.Players}/{room.MaxPlayers}";
                // A room from another build can't be joined: grey it and say why, instead of failing on tap.
                row.Button.interactable = !room.VersionMismatch;
                row.JoinLabel.text = room.VersionMismatch ? "Different version" : "Join";
                row.Name.color = room.VersionMismatch ? Kit.Muted : Kit.Text;
            }

            if (error != null)
                _roomListInfo.text = error;
            else if (_rooms.Count == 0)
                _roomListInfo.text = "No open rooms right now. Host one, or join with a code.";
            else if (_rooms.Count > MaxRoomRows)
                _roomListInfo.text = $"and {_rooms.Count - MaxRoomRows} more...";
            else
                _roomListInfo.text = string.Empty;
            // The note sits under the rows when there are some, in their place when there are none.
            float y = RowsTop + Mathf.Min(_rooms.Count, MaxRoomRows) * RowStep;
            Kit.At(_roomListInfo.rectTransform, 32f, error == null ? y : RowsTop, RoomsWidth - 64f, 36f);
        }

        // ---------- Layout ----------

        // The Open Rooms panel and its list, in design pixels.
        private const float RoomsWidth = 776f;
        private const float RowsTop = 226f;
        private const float RowStep = 54f;

        // Builds the online screen once: host, join and the open room list.
        private void BuildOnline()
        {
            RectTransform frame = Kit.CreateFrame(_root, "OnlineScreen");
            _onlineScreen = frame.gameObject;
            BuildBackButton(frame, () => ShowScreen(Screen.Main));

            TMP_Text title = Kit.Label(frame, "Title", "Multiplayer", 44f, Kit.Display, Kit.Title,
                TextAlignmentOptions.Left);
            Kit.At(title.rectTransform, 128f, 44f, 500f, 52f);
            _playingAs = Kit.Label(frame, "PlayingAs", "", Kit.Readable(14f), Kit.Inter, Kit.Muted, TextAlignmentOptions.Right);
            Kit.At(_playingAs.rectTransform, 636f, 44f, 386f, 52f);
            TMP_Text lan = Kit.Button(frame, "Lan", "Local Network", Kit.ButtonStyle.Secondary, OpenLan, 18f,
                distinguishMenuStyles: true);
            Kit.At((RectTransform)lan.transform.parent, 1038f, 44f, 186f, 52f);

            BuildRoomsCard(frame);
            BuildHostCard(frame);
        }

        // Builds one boxed card with a heading and a sub line.
        private static RectTransform BuildCard(RectTransform frame, string name, float x, float width,
            string heading, string sub)
        {
            RectTransform card = Kit.Box(frame, name, Kit.Panel, Kit.GoldLine, 14f);
            Kit.At(card, x, 140f, width, 492f);
            TMP_Text title = Kit.Label(card, "Heading", heading, 26f, Kit.Display, Kit.Title,
                TextAlignmentOptions.Left);
            Kit.At(title.rectTransform, 32f, 28f, width - 64f, 36f);
            TMP_Text hint = Kit.Label(card, "Sub", sub, Kit.Readable(14f), Kit.Inter, Kit.Muted, TextAlignmentOptions.TopLeft);
            Kit.At(hint.rectTransform, 32f, 64f, width - 64f, 42f);
            return card;
        }

        // The main panel: the open rooms, with a code box at the top for private rooms.
        private void BuildRoomsCard(RectTransform frame)
        {
            RectTransform card = BuildCard(frame, "RoomsCard", 56f, RoomsWidth, "Open Rooms",
                "Pick a room, or type a friend's code.");
            TMP_Text refresh = Kit.Button(card, "Refresh", "Refresh", Kit.ButtonStyle.Secondary,
                () => _nextRoomRefresh = 0f, Kit.Readable(15f), 8f, distinguishMenuStyles: true);
            Kit.At((RectTransform)refresh.transform.parent, RoomsWidth - 144f, 27f, 112f, 42f);

            // Join with a code.
            _codeField = CreateInputField(card, "Code", "ROOM CODE", 26f, Kit.Display, 3f);
            _codeField.lineType = TMP_InputField.LineType.SingleLine;
            _codeField.textComponent.enableAutoSizing = true;
            _codeField.textComponent.fontSizeMin = 16f;
            _codeField.textComponent.fontSizeMax = 26f;
            Kit.At((RectTransform)_codeField.transform, 32f, 104f, 300f, 56f);
            _codeField.onSubmit.AddListener(_ => JoinOnline());
            TMP_Text join = Kit.Button(card, "Join", JoinText, Kit.ButtonStyle.Primary, JoinOnline, 19f,
                distinguishMenuStyles: true);
            Kit.At((RectTransform)join.transform.parent, 344f, 104f, 140f, 56f);
            _joinButton = join.transform.parent.GetComponent<Button>();

            // The connection line: what is happening, or what went wrong.
            _joiningIndicator = Kit.At(Kit.CreateRect("JoiningIndicator", card), 502f, 128f, 32f, 8f);
            for (int i = 0; i < _joiningDots.Length; i++)
            {
                RectTransform dot = Kit.Circle(_joiningIndicator, "Dot" + i, 7f, Kit.GoldBright, Color.clear);
                Kit.At(dot, i * 11f, 0f, 7f, 7f);
                _joiningDots[i] = dot.GetComponent<Image>();
                _joiningDots[i].raycastTarget = false;
            }
            _joiningIndicator.gameObject.SetActive(false);
            _onlineStatus = Kit.Label(card, "Status", "Not connected yet", Kit.Readable(13f), Kit.Inter, Kit.Soft,
                TextAlignmentOptions.Left);
            Kit.At(_onlineStatus.rectTransform, 542f, 104f, RoomsWidth - 574f, 56f);
            _onlineStatus.overflowMode = TextOverflowModes.Ellipsis;
            _onlineStatus.richText = false;

            Kit.Divider(card, 32f, 178f, RoomsWidth - 64f);
            TMP_Text room = Kit.Label(card, "RoomHeader", "ROOM", Kit.Readable(12f), Kit.InterBold, Kit.Muted,
                TextAlignmentOptions.Left);
            Kit.At(room.rectTransform, 48f, 189f, 200f, 26f);
            room.characterSpacing = 4f;
            TMP_Text players = Kit.Label(card, "PlayersHeader", "PLAYERS", Kit.Readable(12f), Kit.InterBold, Kit.Muted);
            Kit.At(players.rectTransform, 433f, 189f, 130f, 26f);
            players.characterSpacing = 4f;

            for (int i = 0; i < MaxRoomRows; i++)
                _roomRows[i] = CreateRoomRow(card, i, RowsTop + i * RowStep);
            _roomListInfo = Kit.Label(card, "RoomsInfo", "", Kit.Readable(13f), Kit.Inter, Kit.Muted);
            _roomListInfo.fontStyle = FontStyles.Italic;
            Kit.At(_roomListInfo.rectTransform, 32f, RowsTop, RoomsWidth - 64f, 36f);
        }

        // Beside the rooms: make your own. The number of Apostles is set in the Lobby.
        private void BuildHostCard(RectTransform frame)
        {
            const float width = 368f;
            RectTransform card = BuildCard(frame, "HostCard", 856f, width, "Host a Room",
                "Set seats and the timer in the lobby.");

            TMP_Text type = Kit.Label(card, "TypeLabel", "Room visibility", Kit.Readable(15f), Kit.InterSemiBold, Kit.Soft,
                TextAlignmentOptions.Left);
            Kit.At(type.rectTransform, 32f, 126f, width - 64f, 30f);
            _privacy = BuildSegmented(card, 32f, 160f, width - 64f, "Public", "Private", PickPrivacy);
            _privacyHint = Kit.Label(card, "TypeHint", "", Kit.Readable(13f), Kit.Inter, Kit.Muted, TextAlignmentOptions.TopLeft);
            Kit.At(_privacyHint.rectTransform, 32f, 224f, width - 64f, 68f);

            _roomNameField = CreateInputField(card, "RoomName", "Room name (optional)", 18f, Kit.Inter, 0f);
            _roomNameField.lineType = TMP_InputField.LineType.SingleLine;
            _roomNameField.characterLimit = OnlineSession.RoomNameLimit;
            _roomNameField.onValidateInput = null;
            _roomNameField.richText = false;
            Kit.At((RectTransform)_roomNameField.transform, 32f, 296f, width - 64f, 54f);
            _roomNameField.onSubmit.AddListener(_ => HostOnline());

            TMP_Text create = Kit.Button(card, "Create", CreateText, Kit.ButtonStyle.Primary, HostOnline, 20f,
                distinguishMenuStyles: true);
            Kit.At((RectTransform)create.transform.parent, 32f, 400f, width - 64f, 60f);
            _createButton = create.transform.parent.GetComponent<Button>();
            // Just above the button, so "Creating a room..." and any error show where the player is looking
            // (the old status line is on the Open Rooms card, far away).
            _hostStatus = Kit.Label(card, "HostStatus", "", Application.isMobilePlatform ? 26f : 20f, Kit.Inter,
                Kit.Soft, TextAlignmentOptions.Center);
            Kit.At(_hostStatus.rectTransform, 32f, 356f, width - 64f, 38f); // between the name field and the button
            _hostStatus.textWrappingMode = TextWrappingModes.NoWrap;
            _hostStatus.enableAutoSizing = true;
            _hostStatus.fontSizeMin = Kit.MinText;
            _hostStatus.fontSizeMax = Application.isMobilePlatform ? 26f : 20f;
            _hostStatus.richText = false;
        }

        // One open room: its name, how full it is, and Join. The whole row is the button.
        private RoomRow CreateRoomRow(RectTransform card, int index, float y)
        {
            TMP_Text join = Kit.Button(card, "Room" + index, "Join", Kit.ButtonStyle.Secondary,
                () => JoinListedRoom(index), Kit.Readable(15f), 8f, distinguishMenuStyles: true);
            var rect = (RectTransform)join.transform.parent;
            Kit.At(rect, 32f, y, RoomsWidth - 64f, 46f);
            join.alignment = TextAlignmentOptions.Right;
            join.rectTransform.offsetMax = new Vector2(-18f, 0f);

            TMP_Text name = Kit.Label(rect, "Name", "", Kit.Readable(16f), Kit.InterSemiBold, Kit.Text,
                TextAlignmentOptions.Left);
            Kit.At(name.rectTransform, 16f, 0f, 400f, 46f);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.overflowMode = TextOverflowModes.Ellipsis;
            name.richText = false;
            TMP_Text players = Kit.Label(rect, "Players", "", Kit.Readable(15f), Kit.Inter, Kit.Muted);
            Kit.At(players.rectTransform, 448f, 0f, 100f, 46f);

            rect.gameObject.SetActive(false);
            return new RoomRow { Root = rect.gameObject, Name = name, Players = players,
                JoinLabel = join, Button = rect.GetComponent<Button>() };
        }
    }
}
