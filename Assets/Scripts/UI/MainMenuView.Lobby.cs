using System.Collections.Generic;
using System.Text;
using SoulBind.Core;
using SoulBind.Online;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    // The Lobby from the design: the room code with Copy, a card for each seat (players who joined,
    // then open seats that bots will take), and the Match panel with Start Match and Leave room.
    public sealed partial class MainMenuView
    {
        // Seconds between re-reading who is in the room (names and count).
        private const float LobbyRefreshSeconds = 0.5f;

        private sealed class SeatCard
        {
            public GameObject Root;
            public Image Fill;
            public Image Border;
            public Image Ring;
            public Image RingBorder;
            public Image Portrait;
            public TMP_Text Initial;
            public Image Disc;
            public TMP_Text Name;
            public TMP_Text Role;
            public Image TagFill;
            public TMP_Text Tag;
        }

        private GameObject _lobbyScreen;
        private TMP_Text _lobbyCodeLabel;
        private TMP_Text _lobbyCode;
        private TMP_Text _lobbyName;
        private TMP_Text _copyLabel;
        private TMP_Text _seatsTaken;
        private TMP_Text _seatsHint;
        private TMP_Text _lobbyApostles;
        private GameObject _lobbyStepper;
        private TMP_Text _lobbyBots;
        private TMP_Text _lobbyHost;
        private GameObject _lobbyTimerOptions;
        private int _onlineTurnSeconds = 40;
        private static readonly int[] OnlineTurnDurations = { 30, 40, 60 };
        private readonly TMP_Text[] _lobbyTimerChoices = new TMP_Text[OnlineTurnDurations.Length];
        private TMP_Text _lobbyHint;
        private TMP_Text _lobbyStatus;
        private Button _startButton;
        private TMP_Text _readyLabel;
        private Button _readyButton;
        private bool _savingReady;
        private readonly SeatCard[] _seatCards = new SeatCard[GameConstants.MaxPlayers];
        private readonly List<OnlineSession.RoomPlayer> _roomPlayers = new List<OnlineSession.RoomPlayer>(6);
        private readonly int[] _wantedColors = new int[SeatColors.Count];
        private readonly int[] _seatColors = new int[SeatColors.Count];
        private readonly StringBuilder _lobbyKey = new StringBuilder(128);
        private string _shownLobby = string.Empty;
        private float _nextLobbyRead;
        private bool _savingLobbyColor;
        private bool _lastRoomWasLan;

        // ---------- Actions ----------

        private async void PickLobbyColor(int color)
        {
            OnlineSession session = OnlineSession.Instance;
            if (_savingLobbyColor || session == null || !session.InSession || session.MatchStarted || session.IsStarting)
                return;
            _savingLobbyColor = true;
            foreach (Button button in _avatarColorButtons)
                button.interactable = false;
            _avatarSaveStatus.text = "Saving colour...";
            string error = await session.SetAvatarColorAsync(color);
            if (this == null)
                return;
            _savingLobbyColor = false;
            foreach (Button button in _avatarColorButtons)
                button.interactable = true;
            if (OnlineSession.Instance != session || !session.InSession || session.MatchStarted)
                return;
            _avatarSaveStatus.text = error ?? string.Empty;
            ShowAvatarColor();
            ShowLobby(session, true);
        }

        // Host only: starts the match with the chosen number of seats.
        private async void StartOnline()
        {
            OnlineSession session = OnlineSession.Instance;
            if (session == null || !session.IsHost || session.IsStarting || _savingLobbyColor)
                return;
            _lobbyStatus.text = "Starting...";
            _startButton.interactable = false;
            string error = await session.StartMatchAsync(gameSceneName, _players, _onlineTurnSeconds);
            if (this != null && session.InSession && error != null)
            {
                _lobbyStatus.text = error;
                ShowLobby(session, true);
            }
        }

        // Leaves the room and goes back to the online screen.
        private void LeaveRoom()
        {
            OnlineSession.LeaveIfActive();
            if (_lastRoomWasLan)
            {
                _lanStatus.text = string.Empty;
                ShowScreen(Screen.Lan);
                return;
            }
            ShowOnlineStatus(string.Empty);
            ShowScreen(Screen.Online);
        }

        // Host only: changes the seat count, never below the players already in.
        private void ChangeSeats(int delta)
        {
            OnlineSession session = OnlineSession.Instance;
            if (session != null && session.IsStarting)
                return;
            int min = Mathf.Max(2, session != null ? session.PlayerCount : 1);
            _players = Mathf.Clamp(_players + delta, min, GameConstants.MaxPlayers);
            if (session != null && session.IsHost)
                session.SetSeatCount(_players);
            _nextLobbyRead = 0f;
        }

        // Copies the room code to the clipboard.
        private void CopyCode()
        {
            OnlineSession session = OnlineSession.Instance;
            if (session == null)
                return;
            GUIUtility.systemCopyBuffer = session.Code;
            _copyLabel.text = "Copied";
        }

        // ---------- Showing the room ----------

        // Called every frame in the room. Reads the room twice a second and only redraws on a change.
        private bool _seatAnnounced;
        private bool _waitingAnnounced;

        private void ShowLobby(OnlineSession session, bool force)
        {
            if (session == null || !session.InSession)
                return;
            _lastRoomWasLan = session.IsLan;
            if (!force && Time.unscaledTime < _nextLobbyRead)
                return;
            _nextLobbyRead = Time.unscaledTime + LobbyRefreshSeconds;
            if (!_seatAnnounced)
            {
                _seatAnnounced = true;
                Managers.Narrator.Say(Managers.NarratorLine.ChooseSeat);
            }

            session.GetRoomPlayers(_roomPlayers);
            int joined = Mathf.Max(session.PlayerCount, _roomPlayers.Count);
            if (session.IsHost && !session.IsStarting && _players < joined)
            {
                _players = Mathf.Min(joined, GameConstants.MaxPlayers);
                    session.SetSeatCount(_players);
            }
            // Players who joined learn the seat count from the host's room settings.
            int seats = session.IsHost ? _players : Mathf.Max(joined, session.SeatCount);

            // The host waits for the rest of the table: said once, so it never nags while seats fill.
            if (!_waitingAnnounced && session.IsHost && !session.IsStarting && joined < seats)
            {
                _waitingAnnounced = true;
                Managers.Narrator.Say(Managers.NarratorLine.WaitingForApostles);
            }

            // Skip the redraw when nothing that is shown has changed.
            _lobbyKey.Clear();
            _lobbyKey.Append(session.Code).Append('|').Append(session.Name).Append('|').Append(seats)
                .Append('|').Append(joined).Append('|').Append(session.EveryoneConnected).Append('|').Append(session.IsStarting)
                .Append('|').Append(_savingReady);
            for (int i = 0; i < _roomPlayers.Count; i++)
                _lobbyKey.Append('|').Append(_roomPlayers[i].Name).Append(_roomPlayers[i].IsHost ? '*' : '-')
                    .Append(_roomPlayers[i].Color).Append(_roomPlayers[i].IsReady).Append(_roomPlayers[i].Portrait);
            if (!force && _lobbyKey.Length == _shownLobby.Length && KeyMatches())
                return;
            _shownLobby = _lobbyKey.ToString();

            DrawLobby(session, seats, joined);
        }

        // True when the lobby on screen already matches the latest room state.
        private bool KeyMatches()
        {
            for (int i = 0; i < _lobbyKey.Length; i++)
            {
                if (_lobbyKey[i] != _shownLobby[i])
                    return false;
            }
            return true;
        }

        // Redraws the seat cards, the code and the start button for the room.
        private void DrawLobby(OnlineSession session, int seats, int joined)
        {
            bool host = session.IsHost;
            bool connected = session.EveryoneConnected;
            int bots = Mathf.Max(0, seats - joined);
            _lobbyCodeLabel.text = session.IsLan ? "HOST ADDRESS" : "ROOM CODE";
            _lobbyCode.text = session.Code;
            _lobbyName.text = session.Name;
            _copyLabel.text = "Copy";
            _seatsTaken.text = $"{joined} of {seats} seats taken";
            _seatsHint.text = host
                ? connected ? session.EveryoneReady ? "Everyone is ready" : "Waiting for players to ready up"
                    : "Waiting for players to finish connecting"
                : session.LocalReady ? "Waiting for the host to start the match" : "Select Ready when you're set";

            // The same sharing out the host does when the match starts.
            for (int i = 0; i < _wantedColors.Length; i++)
                _wantedColors[i] = i < _roomPlayers.Count ? _roomPlayers[i].Color : SeatColors.None;
            SeatColors.Resolve(_wantedColors, _seatColors);

            for (int i = 0; i < _seatCards.Length; i++)
                ShowSeat(_seatCards[i], i, seats);

            _lobbyApostles.text = seats.ToString();
            _lobbyStepper.SetActive(host);
            // Between the host's ‹ › buttons, or at the right edge like the other rows.
            _lobbyApostles.alignment = host ? TextAlignmentOptions.Center : TextAlignmentOptions.Right;
            if (host)
                Kit.At(_lobbyApostles.rectTransform, 226f, 58f, 30f, 48f);
            else
                Kit.At(_lobbyApostles.rectTransform, 154f, 70f, 150f, 22f);
            _lobbyBots.text = bots == 0 ? "None" : $"{bots} (open seats)";
            _lobbyHost.text = HostName();
            _lobbyTimerOptions.SetActive(host);
            _startButton.gameObject.SetActive(host);
            _startButton.interactable = connected && session.EveryoneReady && !session.IsStarting;
            _readyButton.gameObject.SetActive(!host);
            _readyButton.interactable = !_savingReady && !session.IsStarting && !session.MatchStarted;
            _readyLabel.text = _savingReady ? "Saving…" : session.LocalReady ? "Unready" : "Ready";
            _lobbyHint.text = host
                ? session.IsLan ? "Share the host address with players on your network." : "Share the code to invite players."
                : "The host starts the match.";
        }

        // One seat card: a player who joined (in join order), or an open seat a bot will take.
        private void ShowSeat(SeatCard card, int index, int seats)
        {
            bool shown = index < seats;
            card.Root.SetActive(shown);
            if (!shown)
                return;

            Color colour = ApostleColors.Palette(_seatColors[index]);
            bool open = index >= _roomPlayers.Count;
            // With panel art, fill and frame stay untinted. Tinting the frame bronze (or the fill grey for open
            // seats) darkened one layer's face but not the other, so the fill read as a box inside the frame.
            // Open seats are told apart by their name, the empty portrait and the BOT tag instead.
            bool art = Kit.PanelArt != null;
            card.Fill.color = art ? Color.white : (open ? Kit.OpenFill : Kit.Panel);
            card.Border.color = art ? Color.white : Kit.BronzeLine;
            // Always a dark well with a thin border in the seat colour. Filling a player's square with their colour
            // left an 8-unit band around the portrait that read as a thick frame next to the open seats' thin one.
            card.Ring.color = Kit.Inset;
            card.RingBorder.color = colour;
            card.Role.color = Kit.Soft;
            UiSkin skin = UiSkin.Current;
            // The player's own profile portrait when they shared a known one; otherwise the colour's picture.
            string shared = !open ? _roomPlayers[index].Portrait : string.Empty;
            Sprite portrait = !open && ProfilePortraits.IsKnown(shared) ? ProfilePortraits.Load(shared) : null;
            // "custom" is shared as-is, but the photo file only exists on its owner's device. IsKnown is false for it,
            // so other players' "custom" seats use the seat colour's picture; only your own seat shows your photo.
            if (!open && shared == ProfilePortraits.CustomId && _roomPlayers[index].IsYou)
                portrait = ProfilePortraits.Load(ProfilePortraits.CustomId);
            if (portrait == null && !open && skin != null)
                portrait = skin.GetApostlePortrait(_seatColors[index]);
            card.Portrait.sprite = portrait;
            card.Portrait.enabled = portrait != null;
            // No portrait: the seat-colour disc with the seat number. An open seat's disc is dimmed so it reads as empty.
            bool disc = portrait == null;
            card.Disc.gameObject.SetActive(disc);
            colour.a = open ? 0.45f : 1f;
            card.Disc.color = colour;
            card.Initial.text = (index + 1).ToString();
            card.Initial.color = Kit.Background;

            if (open)
            {
                card.Name.text = "Open seat";
                card.Role.text = $"Apostle {index + 1} · waiting for a player";
                ShowTag(card, "BOT", Kit.OpenFill, Kit.Muted);
                return;
            }

            OnlineSession.RoomPlayer player = _roomPlayers[index];
            string name = player.Name.Length > 0 ? player.Name : $"Apostle {index + 1}";
            card.Name.text = name;
            string role = $"Apostle {index + 1}";
            if (player.IsHost)
                role += " · Host";
            if (player.IsYou)
                role += " · You";
            card.Role.text = role;
            if (player.IsHost)
                ShowTag(card, "HOST", Kit.Gold, Kit.PlayText);
            else
                ShowTag(card, player.IsReady ? "READY" : "JOINED", player.IsReady ? Kit.ReadyFill : Kit.OpenFill,
                    player.IsReady ? Kit.ReadyText : Kit.Muted);
        }

        // Sets a seat card's tag, such as HOST or BOT.
        private static void ShowTag(SeatCard card, string text, Color fill, Color ink)
        {
            card.Tag.text = text;
            card.Tag.color = ink;
            card.TagFill.color = fill;
        }

        // The host's name, or "You" when this player hosts.
        private string HostName()
        {
            for (int i = 0; i < _roomPlayers.Count; i++)
            {
                if (!_roomPlayers[i].IsHost)
                    continue;
                if (_roomPlayers[i].IsYou)
                    return "You";
                return _roomPlayers[i].Name.Length > 0 ? _roomPlayers[i].Name : "Apostle 1";
            }
            return "-";
        }

        // ---------- Layout ----------

        // Builds the lobby screen once.
        private void BuildLobby()
        {
            RectTransform frame = Kit.CreateFrame(_root, "LobbyScreen");
            _lobbyScreen = frame.gameObject;
            BuildBackButton(frame, LeaveRoom);

            _lobbyCodeLabel = Kit.Label(frame, "CodeLabel", "ROOM CODE", Kit.Readable(13f), Kit.Inter, Kit.Muted,
                TextAlignmentOptions.Left);
            Kit.At(_lobbyCodeLabel.rectTransform, 128f, 34f, 300f, 24f);
            _lobbyCodeLabel.characterSpacing = 12f;
            _lobbyCode = Kit.Label(frame, "Code", "", 44f, Kit.DisplayHeavy, Kit.Title, TextAlignmentOptions.Left);
            Kit.At(_lobbyCode.rectTransform, 128f, 56f, 270f, 54f);
            _lobbyCode.characterSpacing = 2f;
            _lobbyCode.enableAutoSizing = true;
            _lobbyCode.fontSizeMin = 18f;
            _lobbyCode.fontSizeMax = 44f;
            _lobbyCode.textWrappingMode = TextWrappingModes.NoWrap;
            _lobbyCode.overflowMode = TextOverflowModes.Ellipsis;
            _copyLabel = Kit.Button(frame, "Copy", "Copy", Kit.ButtonStyle.Secondary, CopyCode, Kit.Readable(16f), 8f,
                distinguishMenuStyles: true);
            Kit.At((RectTransform)_copyLabel.transform.parent, 408f, 62f, 100f, 44f);
            _lobbyName = Kit.Label(frame, "RoomName", "", 19f, Kit.Display, Kit.Text, TextAlignmentOptions.Left);
            Kit.At(_lobbyName.rectTransform, 128f, 111f, 575f, 27f);
            _lobbyName.richText = false;
            _lobbyName.textWrappingMode = TextWrappingModes.NoWrap;
            _lobbyName.overflowMode = TextOverflowModes.Ellipsis;

            _seatsTaken = Kit.Label(frame, "SeatsTaken", "", 22f, Kit.Display, Kit.Text, TextAlignmentOptions.Right);
            Kit.At(_seatsTaken.rectTransform, 724f, 46f, 500f, 30f);
            _seatsHint = Kit.Label(frame, "SeatsHint", "", Kit.Readable(13f), Kit.Inter, Kit.Muted, TextAlignmentOptions.Right);
            Kit.At(_seatsHint.rectTransform, 664f, 80f, 560f, 28f);
            _seatsHint.textWrappingMode = TextWrappingModes.NoWrap;
            _seatsHint.overflowMode = TextOverflowModes.Ellipsis;

            // Seats: two columns, three rows.
            for (int i = 0; i < _seatCards.Length; i++)
            {
                float x = 56f + (i % 2) * (387f + 16f);
                float y = 150f + (i / 2) * (140f + 16f);
                _seatCards[i] = CreateSeatCard(frame, i, x, y);
            }

            BuildMatchPanel(frame);
            BuildLobbyColors(frame);
            _readyLabel = Kit.Button(frame, "Ready", "Ready", Kit.ButtonStyle.Primary, ToggleLobbyReady, 18f,
                distinguishMenuStyles: true);
            _readyButton = _readyLabel.GetComponentInParent<Button>();
            Kit.At((RectTransform)_readyButton.transform, 278f, 622f, 205f, 50f);
            _lobbyScreen.SetActive(false);
        }

        private async void ToggleLobbyReady()
        {
            OnlineSession session = OnlineSession.Instance;
            if (_savingReady || session == null)
                return;
            _savingReady = true;
            _readyButton.interactable = false;
            try
            {
                string error = await session.SetReadyAsync(!session.LocalReady);
                if (this != null && error != null)
                    _lobbyStatus.text = error;
            }
            finally
            {
                _savingReady = false;
                if (this != null && OnlineSession.Instance == session && session.InSession)
                    ShowLobby(session, true);
            }
        }

        // Every player can change their own preference without leaving the room.
        private void BuildLobbyColors(RectTransform frame)
        {
            TMP_Text avatar = Kit.Button(frame, "Avatar", "Avatar", Kit.ButtonStyle.Secondary,
                () => ShowScreen(Screen.Avatar), 18f, distinguishMenuStyles: true);
            // Icon only, square, like the main menu's footer tiles. The word stays as the fallback with no icon.
            Sprite icon = UiSkin.Current != null ? UiSkin.Current.MenuAvatarIcon : null;
            // Built exactly like the in-game icon buttons (Chat, Re-center, Menu): the same art and the same framed
            // icon share. It is made bigger by sizing the button (96, the phone size of those buttons), not by
            // stretching the icon over the frame, which looked cramped.
            RectTransform avatarButton = (RectTransform)avatar.transform.parent;
            Kit.At(avatarButton, 56f, icon != null ? 614f : 622f, icon != null ? 96f : 205f, icon != null ? 96f : 50f);
            if (icon != null)
            {
                Kit.AddButtonIcon(avatar, icon, true, framed: true);
                // Keep the frame at the menu's usual 3x pixels: fitted to a 96-tall button the art was drawn at
                // 6x and the frame looked far too thick.
                PixelArtFit fit = avatarButton.GetComponent<PixelArtFit>();
                if (fit != null)
                {
                    fit.MaxPixelScale = Kit.MenuPixelScale;
                    fit.Apply();
                }
                // With the frame capped at 3x it is only ~12 units thick, so the standard 28% icon inset left a wide
                // empty ring. 16% keeps a small gap inside the frame and makes the icon about 65 units.
                RectTransform iconRect = avatarButton.Find("Icon") as RectTransform;
                if (iconRect != null)
                {
                    iconRect.anchorMin = new Vector2(0.16f, 0.16f);
                    iconRect.anchorMax = new Vector2(0.84f, 0.84f);
                }
            }
        }

        // Builds one seat card.
        private SeatCard CreateSeatCard(RectTransform frame, int index, float x, float y)
        {
            RectTransform rect = Kit.Box(frame, "Seat" + (index + 1), Kit.Panel, Kit.BronzeLine, 14f, 2f);
            Kit.At(rect, x, y, 387f, 140f);
            var card = new SeatCard
            {
                Root = rect.gameObject,
                Fill = rect.GetComponent<Image>(),
                Border = rect.Find("Border").GetComponent<Image>()
            };

            // A square portrait frame (the user asked for square, not a circle), in the seat's colour.
            RectTransform ring = Kit.Box(rect, "Ring", Color.white, Color.white, 4f, 3f);
            Kit.At(ring, 22f, 38f, 64f, 64f);
            card.Ring = ring.GetComponent<Image>();
            card.RingBorder = ring.Find("Border").GetComponent<Image>();
            // Fills the square inside its 3-unit border.
            RectTransform portrait = Kit.At(Kit.CreateRect("Portrait", ring), 4f, 4f, 56f, 56f);
            card.Portrait = portrait.gameObject.AddComponent<UnityEngine.UI.Image>();
            card.Portrait.preserveAspect = true;
            card.Portrait.raycastTarget = false;
            // No portrait: a disc in the seat's colour with the seat number on it (never a bare white shape).
            RectTransform disc = Kit.Circle(ring, "Disc", 48f, Color.white, Color.clear, 0f);
            Kit.At(disc, 8f, 8f, 48f, 48f);
            card.Disc = disc.GetComponent<Image>();
            card.Disc.raycastTarget = false;
            card.Initial = Kit.Label(disc, "Initial", "", 26f, Kit.Display, Kit.Background);
            Kit.Stretch(card.Initial.rectTransform);

            card.Name = Kit.Label(rect, "Name", "", 18f, Kit.InterBold, Kit.Text, TextAlignmentOptions.Left);
            Kit.At(card.Name.rectTransform, 104f, 39f, 165f, 30f);
            card.Name.textWrappingMode = TextWrappingModes.NoWrap;
            card.Name.overflowMode = TextOverflowModes.Ellipsis;
            card.Role = Kit.Label(rect, "Role", "", Kit.Readable(13f), Kit.Inter, Kit.Muted, TextAlignmentOptions.Left);
            Kit.At(card.Role.rectTransform, 104f, 84f, 270f, 48f);

            RectTransform tag = Kit.Box(rect, "Tag", Kit.OpenFill, Color.clear, 6f);
            Kit.At(tag, 275f, 28f, 100f, 48f); // 48 tall like the other touch-sized pieces; the card is 140 tall
            card.TagFill = tag.GetComponent<Image>();
            card.TagFill.raycastTarget = false;
            card.Tag = Kit.Label(tag, "Text", "", Kit.Readable(12f), Kit.InterBold, Kit.Muted);
            Kit.Stretch(card.Tag.rectTransform);
            card.Tag.characterSpacing = 6f;

            rect.GetComponent<Image>().raycastTarget = false;
            return card;
        }

        // Builds the match settings panel on the right.
        private void BuildMatchPanel(RectTransform frame)
        {
            RectTransform panel = Kit.Box(frame, "MatchPanel", Kit.Panel, Kit.GoldLine, 14f);
            Kit.At(panel, 894f, 150f, 330f, 486f);

            TMP_Text title = Kit.Label(panel, "Title", "Match", 26f, Kit.Display, Kit.Title, TextAlignmentOptions.Left);
            Kit.At(title.rectTransform, 26f, 24f, 278f, 30f);

            _lobbyApostles = InfoRow(panel, "Apostles", 70f);
            // The host can still change the number of Apostles here.
            RectTransform stepper = Kit.At(Kit.CreateRect("Stepper", panel), 0f, 0f, 330f, 486f);
            _lobbyStepper = stepper.gameObject;
            TMP_Text fewer = Kit.Button(stepper, "Fewer", "‹", Kit.ButtonStyle.Secondary, () => ChangeSeats(-1), 20f, 6f,
                distinguishMenuStyles: true);
            Kit.At((RectTransform)fewer.transform.parent, 178f, 58f, 48f, 48f);
            TMP_Text more = Kit.Button(stepper, "More", "›", Kit.ButtonStyle.Secondary, () => ChangeSeats(1), 20f, 6f,
                distinguishMenuStyles: true);
            Kit.At((RectTransform)more.transform.parent, 256f, 58f, 48f, 48f);

            _lobbyBots = InfoRow(panel, "Bots", 108f);
            _lobbyHost = InfoRow(panel, "Host", 142f);
            TMP_Text version = InfoRow(panel, "Version", 176f);
            version.text = "v" + Application.version;

            Kit.Divider(panel, 26f, 214f, 278f);
            RectTransform timer = Kit.At(Kit.CreateRect("TimerOptions", panel), 26f, 220f, 278f, 36f);
            _lobbyTimerOptions = timer.gameObject;
            TMP_Text timerLabel = Kit.Label(timer, "Label", "Timer", Kit.Readable(15f), Kit.Inter, Kit.Muted, TextAlignmentOptions.Left);
            Kit.At(timerLabel.rectTransform, 0f, 0f, 104f, 36f);
            for (int i = 0; i < OnlineTurnDurations.Length; i++)
            {
                int seconds = OnlineTurnDurations[i];
                TMP_Text choice = Kit.Button(timer, $"Timer{seconds}", $"{seconds}s", Kit.ButtonStyle.Secondary,
                    () => SelectOnlineTurnSeconds(seconds), Kit.Readable(15f), distinguishMenuStyles: true);
                Kit.At((RectTransform)choice.transform.parent, 104f + 60f * i, 0f, 54f, 36f);
                _lobbyTimerChoices[i] = choice;
            }
            SelectOnlineTurnSeconds(_onlineTurnSeconds);
            _lobbyHint = Kit.Label(panel, "Hint", "", Kit.Readable(13f), Kit.Inter, Kit.Muted, TextAlignmentOptions.TopLeft);
            Kit.At(_lobbyHint.rectTransform, 26f, 258f, 278f, 44f);
            _lobbyStatus = Kit.Label(panel, "Status", "", Kit.Readable(13f), Kit.Inter, Kit.Gold, TextAlignmentOptions.Left);
            Kit.At(_lobbyStatus.rectTransform, 26f, 304f, 278f, 42f);
            _lobbyStatus.overflowMode = TextOverflowModes.Ellipsis;

            TMP_Text start = Kit.Button(panel, "Start", "Start Match", Kit.ButtonStyle.Primary, StartOnline, 21f,
                distinguishMenuStyles: true);
            Kit.At((RectTransform)start.transform.parent, 26f, 350f, 278f, 60f);
            _startButton = start.transform.parent.GetComponent<Button>();
            TMP_Text leave = Kit.Button(panel, "Leave", "Leave room", Kit.ButtonStyle.Secondary, LeaveRoom, Kit.Readable(15f),
                distinguishMenuStyles: true);
            Kit.At((RectTransform)leave.transform.parent, 26f, 422f, 278f, 48f);
        }

        private void SelectOnlineTurnSeconds(int seconds)
        {
            _onlineTurnSeconds = seconds;
            for (int i = 0; i < _lobbyTimerChoices.Length; i++)
            {
                TMP_Text choice = _lobbyTimerChoices[i];
                bool picked = OnlineTurnDurations[i] == seconds;
                Kit.StyleButton(choice.transform.parent.GetComponent<UnityEngine.UI.Button>(),
                    picked ? Kit.ButtonStyle.Primary : Kit.ButtonStyle.Secondary, distinguishMenuStyles: true);
                choice.color = picked ? Kit.GoldBright : Kit.Text;
            }
        }

        // "Label ........ value" across the panel. Returns the value's text.
        private static TMP_Text InfoRow(RectTransform panel, string label, float y)
        {
            TMP_Text name = Kit.Label(panel, label + "Label", label, Kit.Readable(15f), Kit.Inter, Kit.Muted,
                TextAlignmentOptions.Left);
            Kit.At(name.rectTransform, 26f, y, 110f, 26f);
            TMP_Text value = Kit.Label(panel, label, "", Kit.Readable(15f), Kit.InterSemiBold, Kit.Text,
                TextAlignmentOptions.Right);
            Kit.At(value.rectTransform, 110f, y, 194f, 26f);
            value.textWrappingMode = TextWrappingModes.NoWrap;
            value.overflowMode = TextOverflowModes.Ellipsis;
            return value;
        }
    }
}
