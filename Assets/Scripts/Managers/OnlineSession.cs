using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SoulBind.Core;
using SoulBind.Managers;
using SoulBind.Utility;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulBind.Online
{
    /// <summary>
    /// The online room, from Host or Join in the main menu until a player leaves. Hosting creates a
    /// session with a join code (Unity Lobby) and a Relay connection, so players can join from any
    /// network without opening ports; joining uses the code. The session starts Netcode for
    /// GameObjects by itself: the host as host, everyone else as a client.
    ///
    /// It lives on its own object that survives scene changes, and creates the NetworkManager the
    /// first time it is needed, so no scene needs one placed by hand.
    /// The main menu scene must be the first scene in the Build Settings.
    /// </summary>
    public sealed partial class OnlineSession : MonoBehaviour
    {
        /// <summary>The room, or null when there is none.</summary>
        public static OnlineSession Instance { get; private set; }

        /// <summary>Why the last room ended unexpectedly (shown once by the menu), or null.</summary>
        public static string LastMessage { get; set; }

        private ISession _session;
        private bool _leaving;
        private bool _listening;
        private int _seatSaves;
        private readonly HashSet<ulong> _lobbyConnections = new HashSet<ulong>();

        public bool InSession => _session != null || (IsLan && !_lanJoining);
        public bool IsHost => IsLan ? NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost : _session != null && _session.IsHost;
        public string Code => IsLan ? _lanAddress : _session != null ? _session.Code : string.Empty;
        public string Name => IsLan ? "LAN room" : _session != null ? _session.Name : string.Empty;
        public bool IsStarting { get; private set; }
        public const int RoomNameLimit = 32;

        public bool EveryoneConnected
        {
            get
            {
                NetworkManager network = NetworkManager.Singleton;
                return IsHost && network != null && network.IsHost && network.IsListening
                    && _lobbyConnections.Count + 1 == (IsLan ? _lanPlayers.Count : _session.Players.Count)
                    && _lobbyConnections.Count + 1 == network.ConnectedClientsIds.Count;
            }
        }

        /// <summary>
        /// One player in the room, for the lobby screen. Name is
        /// the name they typed on their device ("" if none).
        /// </summary>
        public readonly struct RoomPlayer
        {
            public readonly string Name;
            public readonly int Color; // the palette colour they picked, or SeatColors.None
            public readonly bool IsHost;
            public readonly bool IsYou;
            public readonly bool IsReady;
            // Their profile portrait id (ProfilePortraits), or "" if they didn't share one (an older build).
            public readonly string Portrait;

            public RoomPlayer(string name, int color, bool isHost, bool isYou, bool isReady, string portrait)
            {
                Name = name;
                Color = color;
                IsHost = isHost;
                IsYou = isYou;
                IsReady = isReady;
                Portrait = portrait ?? string.Empty;
            }
        }

        // Names
        // The session player property that holds the typed name.
        private const string NameKey = "name";
        private const string ReadyKey = "ready";
        // The session player property with the profile portrait id, shown on the lobby's seat cards. Lobby only:
        // it is not sent into the match, so the match protocol is unchanged.
        // "custom" (the player's own uploaded photo) is shared as that id only: no image data goes online, and the
        // lobby shows it just on its owner's own seat (see MainMenuView.ShowSeat).
        private const string PortraitKey = "portrait";
        // The session player property that holds the picked colour.
        private const string ColorKey = "color";
        private const string ColorRequestKey = "colorRequest";
        private const string ColorSeatPrefix = "avatar_";
        private readonly Dictionary<string, int> _reservedColors = new Dictionary<string, int>();
        private readonly Dictionary<string, string> _processedColorRequests = new Dictionary<string, string>();
        private readonly List<string> _departedColorOwners = new List<string>();
        private bool _savingColors;
        private bool _colorsDirty;
        private float _nextColorCheck;

        // Only the host grants colours. Existing assignments are reserved before processing requests.
        private async void Update()
        {
            if (!IsHost || MatchStarted || IsStarting || _savingColors || Time.unscaledTime < _nextColorCheck)
                return;
            _nextColorCheck = Time.unscaledTime + 0.5f;
            ISession session = _session;
            _savingColors = true;
            try
            {
                _departedColorOwners.Clear();
                foreach (string owner in _reservedColors.Keys)
                {
                    bool present = false;
                    foreach (IReadOnlyPlayer player in session.Players)
                        present |= player.Id == owner;
                    if (!present)
                        _departedColorOwners.Add(owner);
                }
                foreach (string owner in _departedColorOwners)
                {
                    _reservedColors.Remove(owner);
                    _processedColorRequests.Remove(owner);
                }

                IHostSession host = session.AsHost();
                foreach (IReadOnlyPlayer player in session.Players)
                {
                    bool fresh = !_reservedColors.TryGetValue(player.Id, out int assigned);
                    int wanted = SeatColors.None;
                    if (player.Properties.TryGetValue(ColorKey, out PlayerProperty choice))
                        wanted = int.TryParse(choice.Value, out int parsed) ? parsed : SeatColors.None;
                    if (fresh)
                    {
                        assigned = wanted;
                        if (!SeatColors.TryReserve(_reservedColors, player.Id, assigned))
                        {
                            for (assigned = 0; assigned < SeatColors.Count; assigned++)
                                if (SeatColors.TryReserve(_reservedColors, player.Id, assigned))
                                    break;
                        }
                        if (assigned >= SeatColors.Count)
                            continue;
                        _reservedColors[player.Id] = assigned;
                    }
                    string token = player.Properties.TryGetValue(ColorRequestKey, out PlayerProperty request)
                        ? request.Value ?? string.Empty : string.Empty;
                    if (token.Length > 64)
                        continue;
                    bool changed = !_processedColorRequests.TryGetValue(player.Id, out string seen) || token != seen;
                    if (!fresh && !changed)
                        continue;
                    if (!fresh)
                        SeatColors.TryReserve(_reservedColors, player.Id, wanted);
                    _processedColorRequests[player.Id] = token;
                    host.SetProperty(ColorSeatPrefix + player.Id,
                        new SessionProperty(token + "|" + _reservedColors[player.Id], VisibilityPropertyOptions.Member));
                    _colorsDirty = true;
                }
                if (_colorsDirty)
                {
                    await host.SavePropertiesAsync();
                    if (_session == session)
                        _colorsDirty = false;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("OnlineSession: couldn't reserve avatar colours: " + e.Message);
            }
            finally
            {
                _savingColors = false;
            }
        }

        private static bool TryAssignedColor(ISession session, string playerId, out int color, out string token)
        {
            color = SeatColors.None;
            token = string.Empty;
            if (session.Properties == null || !session.Properties.TryGetValue(ColorSeatPrefix + playerId, out SessionProperty property))
                return false;
            string value = property.Value ?? string.Empty;
            int split = value.IndexOf('|');
            if (split < 0 || !int.TryParse(value.Substring(split + 1), out color) || color < 0 || color >= SeatColors.Count)
                return false;
            token = value.Substring(0, split);
            return true;
        }

        /// <summary>A player can keep their own colour, but cannot request another player's reservation.</summary>
        public bool CanPickAvatarColor(int color)
        {
            if (IsLan)
                return !MatchStarted && !IsStarting && LanColorAvailable(NetworkManager.Singleton.LocalClientId, color);
            if (_session == null || MatchStarted || color < 0 || color >= SeatColors.Count)
                return false;
            foreach (IReadOnlyPlayer player in _session.Players)
            {
                if (!TryAssignedColor(_session, player.Id, out int assigned, out _))
                    return false; // Wait for the host to seat newcomers first.
                if (player.Id != _session.CurrentPlayer.Id && assigned == color)
                    return false;
            }
            return true;
        }

        public int LocalAvatarColor => IsLan && LanLocalPlayer(out RoomPlayer player) ? player.Color
            : _session != null && _session.CurrentPlayer != null
                && TryAssignedColor(_session, _session.CurrentPlayer.Id, out int color, out _) ? color : ApostleColors.LocalChoice;

        // This device's name, packed as a property for the room.
        private static Dictionary<string, PlayerProperty> NameProperty()
        {
            var name = new PlayerProperty(PlayerNames.LocalName, VisibilityPropertyOptions.Member);
            var color = new PlayerProperty(ApostleColors.LocalChoice.ToString(), VisibilityPropertyOptions.Member);
            return new Dictionary<string, PlayerProperty>
            {
                { NameKey, name},
                { ColorKey, color},
                { PortraitKey, new PlayerProperty(ProfilePortraits.Selected, VisibilityPropertyOptions.Member) },
            };
        }

        /// <summary>A room anyone can see in the Play Online list.</summary>
        public readonly struct RoomInfo
        {
            public readonly string Id;
            public readonly string Name;
            public readonly int Players;
            public readonly int MaxPlayers;
            // True when the host runs another protocol version (or an older build with no version at all).
            public readonly bool VersionMismatch;

            public RoomInfo(string id, string name, int players, int maxPlayers, bool versionMismatch = false)
            {
                Id = id;
                Name = name;
                Players = players;
                MaxPlayers = maxPlayers;
                VersionMismatch = versionMismatch;
            }
        }

        /// <summary>True once the match scene has loaded for this room.</summary>
        public bool MatchStarted { get; private set; }

        /// <summary>Players in the room, the host included.</summary>
        public int PlayerCount
        {
            get
            {
                if (IsLan)
                    return _lanPlayers.Count;
                if (_session == null)
                    return 0;
                int count = _session.Players != null ? _session.Players.Count : 1;
                NetworkManager network = NetworkManager.Singleton;
                if (IsHost && network != null && network.IsListening)
                    count = Mathf.Max(count, network.ConnectedClientsIds.Count);
                return count;
            }
        }

        // The one session object, created on first use and kept across scenes.
        public static OnlineSession GetOrCreate()
        {
            if (Instance != null)
                return Instance;
            var go = new GameObject("OnlineSession");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<OnlineSession>();
            return Instance;
        }

        /// <summary>Leaves the room if there is one. Safe to call at any time.</summary>
        public static void LeaveIfActive()
        {
            if (Instance != null && Instance.InSession)
                Instance.Leave();
        }

        // ---------- Host / Join ----------

        private const string NoInternetMessage = "No internet connection. Check your Wi-Fi or mobile data.";

        // Checked before sign-in so a player with no signal gets the answer at once instead of waiting
        // for a service timeout. It only says "no network at all", so a bad connection still goes through.
        private static bool IsOffline => Application.internetReachability == NetworkReachability.NotReachable;

        /// <summary>
        /// Turns a service exception into one short line of advice for the player. It matches on the
        /// typed error codes the Unity services give (LobbyExceptionReason, SessionError, CommonErrorCodes)
        /// and walks the inner exceptions, because the session layer can wrap the lobby's error. The raw
        /// text stays in the log, written by the caller.
        /// </summary>
        public static string FriendlyError(Exception e, string action)
        {
            if (IsOffline)
                return NoInternetMessage;

            for (Exception x = e; x != null; x = x.InnerException)
            {
                if (x is LobbyServiceException lobby)
                {
                    switch (lobby.Reason)
                    {
                        case LobbyExceptionReason.LobbyFull:
                            return "That room is full.";
                        case LobbyExceptionReason.LobbyLocked:
                            return "That match has already started.";
                        case LobbyExceptionReason.LobbyNotFound:
                        case LobbyExceptionReason.InvalidJoinCode:
                        case LobbyExceptionReason.EntityNotFound:
                            return "No room has that code. Check it and try again.";
                        case LobbyExceptionReason.RequestTimeOut:
                            return "The connection timed out. Check your internet and try again.";
                        case LobbyExceptionReason.LobbyVersionDoesNotMatch:
                            return "This room runs a different version. Update the game.";
                    }
                }
                if (x is SessionException session)
                {
                    switch (session.Error)
                    {
                        case SessionError.SessionNotFound:
                        case SessionError.SessionDeleted:
                        case SessionError.InvalidSessionIdentifier:
                            return "That room is gone, or the code is wrong.";
                        case SessionError.RateLimitExceeded:
                            return "Too many tries. Wait a moment and try again.";
                        case SessionError.NotAuthorized:
                        case SessionError.Forbidden:
                            return "Online play isn't available right now. Please try again later.";
                    }
                }
                if (x is RequestFailedException request)
                {
                    switch (request.ErrorCode)
                    {
                        case CommonErrorCodes.TransportError:
                        case CommonErrorCodes.Timeout:
                            return "The connection failed. Check your internet and try again.";
                        case CommonErrorCodes.ServiceUnavailable:
                            return "The online service is busy right now. Try again in a minute.";
                        case CommonErrorCodes.TooManyRequests:
                            return "Too many tries. Wait a moment and try again.";
                        case CommonErrorCodes.NotFound:
                            return "No room has that code. Check it and try again.";
                    }
                }
                if (x is TimeoutException || x is System.Net.Sockets.SocketException || x is System.Net.WebException)
                    return "The connection failed. Check your internet and try again.";
            }
            return $"Couldn't {action}. Please try again.";
        }

        /// <summary>
        /// Creates a room. A public room shows in everyone's room list; a private one
        /// can only be joined with its code. Returns null when it worked, or what went wrong.
        /// </summary>
        public async Task<string> HostAsync(bool isPrivate, string name)
        {
            if (IsOffline)
                return NoInternetMessage;
            try
            {
                await SignInAsync();
                EnsureNetworkManager();
                SessionOptions options = new SessionOptions
                {
                    Name = RoomName(name),
                    MaxPlayers = GameConstants.MaxPlayers,
                    IsPrivate = isPrivate,
                    PlayerProperties = NameProperty(),
                    // Public, so the room list (and a joiner by code) can read it before taking a seat.
                    SessionProperties = new Dictionary<string, SessionProperty>
                    {
                        [ProtocolKey] = new SessionProperty(BuildInfo.ProtocolVersion.ToString(), VisibilityPropertyOptions.Public),
                    },
                }.WithRelayNetwork();
                _session = await MultiplayerService.Instance.CreateSessionAsync(options);
                AfterEntering();
                Debug.Log($"OnlineSession: hosting room {_session.Code}.");
                return null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"OnlineSession: create room failed: {e}");
                return FriendlyError(e, "create a room");
            }
        }

        /// <summary>Joins a room by its code. Returns null when it worked, or a message saying what went wrong.</summary>
        public async Task<string> JoinAsync(string code)
        {
            code = code != null ? code.Trim().ToUpperInvariant() : string.Empty;
            if (code.Length == 0)
                return "Type the room code first.";
            if (IsOffline)
                return NoInternetMessage;
            try
            {
                await SignInAsync();
                EnsureNetworkManager();
                var options = new JoinSessionOptions { PlayerProperties = NameProperty() };
                _session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code, options);
                string refused = await RefuseIfMismatchedAsync();
                if (refused != null)
                    return refused;
                MatchSettings.SetOnline(GameConstants.MaxPlayers); // the host sends the real seat count
                AfterEntering();
                Debug.Log($"OnlineSession: joined room {code}.");
                return null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"OnlineSession: join failed: {e}");
                return FriendlyError(e, "join the room");
            }
        }

        /// <summary>Joins a room picked from the room list. Returns null when it worked, or what went wrong.</summary>
        public async Task<string> JoinByIdAsync(string id)
        {
            if (string.IsNullOrEmpty(id))
                return "Pick a room first.";
            if (IsOffline)
                return NoInternetMessage;
            if (MismatchedRooms.Contains(id))
                return VersionMismatchMessage;
            try
            {
                await SignInAsync();
                EnsureNetworkManager();
                var options = new JoinSessionOptions { PlayerProperties = NameProperty() };
                _session = await MultiplayerService.Instance.JoinSessionByIdAsync(id, options);
                string refused = await RefuseIfMismatchedAsync();
                if (refused != null)
                    return refused;
                MatchSettings.SetOnline(GameConstants.MaxPlayers); // the host sends the real seat count
                AfterEntering();
                Debug.Log($"OnlineSession: joined room {_session.Code}.");
                return null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"OnlineSession: join failed: {e}");
                return FriendlyError(e, "join the room");
            }
        }

        /// <summary>
        /// Fills rooms with the public rooms that have a free seat and haven't started.
        /// Returns null when it worked, or what went wrong.
        /// </summary>
        public static async Task<string> FindRoomsAsync(List<RoomInfo> rooms)
        {
            rooms.Clear();
            MismatchedRooms.Clear();
            if (IsOffline)
                return NoInternetMessage;
            try
            {
                await SignInAsync();
                QuerySessionsResults results =
                    await MultiplayerService.Instance.QuerySessionsAsync(new QuerySessionsOptions());
                foreach (ISessionInfo info in results.Sessions)
                {
                    if (info.IsLocked || info.HasPassword || info.AvailableSlots <= 0)
                        continue;
                    int players = info.MaxPlayers - info.AvailableSlots;
                    bool mismatched = !SameProtocol(info.Properties);
                    if (mismatched)
                        MismatchedRooms.Add(info.Id);
                    rooms.Add(new RoomInfo(info.Id, info.Name, players, info.MaxPlayers, mismatched));
                }
                return null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"OnlineSession: room list failed: {e}");
                return FriendlyError(e, "load the rooms");
            }
        }

        /// <summary>Fills players with everyone in this room and the names they typed.</summary>
        public void GetRoomPlayers(List<RoomPlayer> players)
        {
            players.Clear();
            if (IsLan)
            {
                players.AddRange(_lanPlayers.Values);
                return;
            }
            if (_session == null || _session.Players == null)
                return;
            string me = _session.CurrentPlayer != null ? _session.CurrentPlayer.Id : null;
            foreach (IReadOnlyPlayer player in _session.Players)
            {
                string name = string.Empty;
                if (player.Properties != null
                    && player.Properties.TryGetValue(NameKey, out PlayerProperty property)
                    && property != null)
                    name = property.Value ?? string.Empty;
                int color = SeatColors.None;
                if (player.Properties != null
                    && player.Properties.TryGetValue(ColorKey, out PlayerProperty picked)
                    && picked != null
                    && int.TryParse(picked.Value, out int parsed))
                    color = parsed;
                bool isHost = player.Id == _session.Host;
                if (TryAssignedColor(_session, player.Id, out int assigned, out _))
                {
                    color = assigned;
                    if (player.Id == me && ApostleColors.LocalChoice != color)
                        ApostleColors.LocalChoice = color;
                }
                string portrait = player.Properties != null
                    && player.Properties.TryGetValue(PortraitKey, out PlayerProperty shared) && shared != null
                    ? shared.Value : string.Empty;
                players.Add(new RoomPlayer(name, color, isHost, player.Id == me, isHost || PlayerIsReady(player),
                    portrait));
            }
        }

        private static bool PlayerIsReady(IReadOnlyPlayer player) =>
            player.Properties != null && player.Properties.TryGetValue(ReadyKey, out PlayerProperty ready)
            && ready != null && ready.Value == "1";

        public bool EveryoneReady
        {
            get
            {
                if (IsLan)
                    return _lanPlayers.Values.All(player => player.IsReady);
                if (_session == null)
                    return false;
                foreach (IReadOnlyPlayer player in _session.Players)
                    if (player.Id != _session.Host && !PlayerIsReady(player))
                        return false;
                return true;
            }
        }

        public bool LocalReady => IsLan ? LanLocalPlayer(out RoomPlayer player) && player.IsReady
            : _session != null && _session.CurrentPlayer != null && PlayerIsReady(_session.CurrentPlayer);

        /// <summary>
        /// Shares this player's profile portrait with the room after it changes (it is also sent when joining or
        /// hosting). Best effort: a failure only means the others keep seeing the old picture.
        /// </summary>
        public async void SharePortrait()
        {
            if (IsLan)
            {
                if (!MatchStarted && !IsStarting && LanLocalPlayer(out RoomPlayer local))
                    SendLanProfile(local.Color, local.IsReady);
                return;
            }
            ISession session = _session;
            if (session == null || session.CurrentPlayer == null || MatchStarted || IsStarting)
                return;
            try
            {
                session.CurrentPlayer.SetProperty(PortraitKey,
                    new PlayerProperty(ProfilePortraits.Selected, VisibilityPropertyOptions.Member));
                await session.SaveCurrentPlayerDataAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning("OnlineSession: couldn't share the portrait: " + e.Message);
            }
        }

        public async Task<string> SetReadyAsync(bool ready)
        {
            if (IsLan)
            {
                if (MatchStarted || IsStarting || IsHost || !LanLocalPlayer(out RoomPlayer local))
                    return "Readiness can only be changed before the match begins.";
                SendLanProfile(local.Color, ready);
                for (int attempt = 0; attempt < 10 && IsLan && !MatchStarted; attempt++)
                {
                    if (LocalReady == ready)
                        return null;
                    await Task.Delay(100);
                }
                return MatchStarted ? null : "Couldn't update readiness. Try again.";
            }
            ISession session = _session;
            if (session == null || session.CurrentPlayer == null || MatchStarted || IsStarting || session.IsHost)
                return "Readiness can only be changed before the match begins.";
            IPlayer player = session.CurrentPlayer;
            bool previous = PlayerIsReady(player);
            try
            {
                player.SetProperty(ReadyKey, new PlayerProperty(ready ? "1" : "0", VisibilityPropertyOptions.Member));
                await session.SaveCurrentPlayerDataAsync();
                return null;
            }
            catch (Exception e)
            {
                if (_session == session)
                    player.SetProperty(ReadyKey, new PlayerProperty(previous ? "1" : "0", VisibilityPropertyOptions.Member));
                Debug.LogWarning("OnlineSession: couldn't save readiness: " + e.Message);
                return "Couldn't update readiness. Try again.";
            }
        }

        /// <summary>Shares this player's chosen colour with the room, for hosts and guests alike.</summary>
        public async Task<string> SetAvatarColorAsync(int color)
        {
            if (IsLan)
            {
                if (!CanPickAvatarColor(color) || !LanLocalPlayer(out RoomPlayer local))
                    return "That colour is unavailable.";
                SendLanProfile(color, local.IsReady);
                for (int attempt = 0; attempt < 10 && IsLan && !MatchStarted; attempt++)
                {
                    if (LocalAvatarColor == color)
                    {
                        ApostleColors.LocalChoice = color;
                        return null;
                    }
                    await Task.Delay(100);
                }
                return "Couldn't reserve that colour. Check your seat and try again.";
            }
            ISession session = _session;
            if (session == null || session.CurrentPlayer == null || MatchStarted || IsStarting)
                return "Choose a colour before the match starts.";
            if (color < 0 || color >= SeatColors.Count)
                return "Choose a valid colour.";
            if (!CanPickAvatarColor(color))
                return "That colour is taken, or the host is still assigning colours.";

            IPlayer player = session.CurrentPlayer;
            player.Properties.TryGetValue(ColorKey, out PlayerProperty previous);
            try
            {
                string token = Guid.NewGuid().ToString("N");
                player.SetProperty(ColorKey, new PlayerProperty(color.ToString(), VisibilityPropertyOptions.Member));
                player.SetProperty(ColorRequestKey, new PlayerProperty(token, VisibilityPropertyOptions.Member));
                await session.SaveCurrentPlayerDataAsync();
                for (int attempt = 0; attempt < 50 && _session == session && !MatchStarted; attempt++)
                {
                    if (TryAssignedColor(session, player.Id, out int assigned, out string response) && response == token)
                    {
                        ApostleColors.LocalChoice = assigned;
                        return assigned == color ? null : "That colour was just taken. Your colour has been kept.";
                    }
                    await Task.Delay(200);
                }
                return "Colour confirmation is delayed. Check your seat before starting.";
            }
            catch (Exception e)
            {
                player.SetProperty(ColorKey, previous);
                Debug.LogWarning("OnlineSession: couldn't share the avatar colour: " + e.Message);
                return "Couldn't change your colour. Try again.";
            }
        }

        // The room setting with the host's BuildInfo.ProtocolVersion. Rooms from older builds lack it, so a
        // missing value counts as a different version.
        private const string ProtocolKey = "protocol";
        internal const string VersionMismatchMessage = "This room uses a different game version. Get the latest APK.";

        private static bool SameProtocol(IReadOnlyDictionary<string, SessionProperty> properties) =>
            properties != null && properties.TryGetValue(ProtocolKey, out SessionProperty property) && property != null
            && property.Value == BuildInfo.ProtocolVersion.ToString();

        // Room ids from the last list that were a different version, so joining one from the list is refused
        // before any seat is taken.
        private static readonly HashSet<string> MismatchedRooms = new HashSet<string>();

        // Domain reload is off: forget the last list on a new Play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetMismatchedRooms() => MismatchedRooms.Clear();

        // A join by code can't be checked before joining, so check once inside and step back out if it differs.
        private async Task<string> RefuseIfMismatchedAsync()
        {
            if (_session == null || SameProtocol(_session.Properties))
                return null;
            ISession session = _session;
            _session = null;
            try
            {
                await session.LeaveAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning("OnlineSession: leaving a room with another version: " + e.Message);
            }
            return VersionMismatchMessage;
        }

        // The room setting that tells players who joined how many Apostles the host picked.
        private const string SeatsKey = "seats";
        private int _savedSeats;

        /// <summary>The number of Apostles the host picked (0 until the host has set it).</summary>
        public int SeatCount
        {
            get
            {
                if (IsLan)
                    return _lanSeats;
                if (_session == null || _session.Properties == null)
                    return 0;
                if (!_session.Properties.TryGetValue(SeatsKey, out SessionProperty property) || property == null)
                    return 0;
                return int.TryParse(property.Value, out int seats) ? seats : 0;
            }
        }

        /// <summary>Host only: shares the number of Apostles with everyone in the room.</summary>
        public async void SetSeatCount(int seats)
        {
            if (IsLan)
            {
                if (IsHost && !IsStarting && !MatchStarted)
                {
                    _lanSeats = Mathf.Clamp(seats, Mathf.Max(2, PlayerCount), GameConstants.MaxPlayers);
                    BroadcastLanLobby();
                }
                return;
            }
            if (!IsHost || IsStarting || seats == _savedSeats)
                return;
            _savedSeats = seats;
            _seatSaves++;
            try
            {
                IHostSession host = _session.AsHost();
                host.SetProperty(SeatsKey, new SessionProperty(seats.ToString(), VisibilityPropertyOptions.Member));
                await host.SavePropertiesAsync();
            }
            catch (Exception e)
            {
                _savedSeats = 0; // try again on the next change
                Debug.LogWarning("OnlineSession: couldn't share the seat count: " + e.Message);
            }
            finally
            {
                _seatSaves--;
            }
        }

        private static string RoomName(string requested)
        {
            string cleaned = string.Concat((requested ?? string.Empty).Where(c => !char.IsControl(c))).Trim();
            if (cleaned.Length > 0)
            {
                int length = Mathf.Min(RoomNameLimit, cleaned.Length);
                if (char.IsHighSurrogate(cleaned[length - 1]))
                    length--;
                if (length > 0)
                    return cleaned.Substring(0, length);
            }
            string name = PlayerNames.LocalName;
            return name.Length > 0 ? $"{name}'s room" : "SoulBind room";
        }

        /// <summary>Host only: takes everyone in the room to the match scene. seats includes the bots.</summary>
        public async Task<string> StartMatchAsync(string gameSceneName, int seats, int turnSeconds)
        {
            NetworkManager network = NetworkManager.Singleton;
            if (!EveryoneConnected || network.SceneManager == null)
                return "Wait for everyone in the room to finish connecting.";
            if (!EveryoneReady)
                return "Wait for all players to mark themselves ready.";
            if (IsStarting || MatchStarted)
                return "The match is starting.";
            if (IsLan)
                return StartLanMatch(gameSceneName, seats, turnSeconds);
            if (_seatSaves > 0)
                return "Wait for the seat count to finish saving.";
            if (_savingColors || _colorsDirty)
                return "Wait for avatar colours to finish saving.";
            IHostSession host = _session.AsHost();
            bool wasLocked = host.IsLocked;
            IsStarting = true;
            bool loading = false;
            try
            {
                // Lock first, then check for anyone admitted just before the lock reached Lobby.
                host.IsLocked = true;
                await host.SavePropertiesAsync();
                await host.RefreshAsync();
                if (_session != host || network == null || network != NetworkManager.Singleton
                    || !EveryoneConnected || network.SceneManager == null)
                    return "The room changed while starting. Wait for everyone to connect and try again.";
                if (!EveryoneReady)
                    return "A player changed their readiness. Wait until everyone is ready.";
                foreach (IReadOnlyPlayer player in host.Players)
                {
                    string requested = player.Properties.TryGetValue(ColorRequestKey, out PlayerProperty request)
                        ? request.Value ?? string.Empty : string.Empty;
                    if (!TryAssignedColor(host, player.Id, out _, out string confirmed) || requested != confirmed)
                        return "Wait for everyone’s avatar colour to be confirmed.";
                }

                MatchSettings.SetOnline(Mathf.Max(seats, PlayerCount), turnSeconds);
                SceneEventProgressStatus status = network.SceneManager.LoadScene(gameSceneName, LoadSceneMode.Single);
                loading = status == SceneEventProgressStatus.Started;
                return loading ? null : $"Couldn't load '{gameSceneName}' ({status}).";
            }
            catch (Exception e)
            {
                Debug.LogWarning("OnlineSession: couldn't start the match: " + e.Message);
                return "Couldn't start the match. Try again.";
            }
            finally
            {
                if (!loading && _session == host)
                {
                    try
                    {
                        host.IsLocked = wasLocked;
                        await host.SavePropertiesAsync();
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("OnlineSession: couldn't reopen the room: " + e.Message);
                    }
                }
                if (!loading && _session == host)
                    IsStarting = false;
            }
        }

        /// <summary>Leaves the room and stops the connection.</summary>
        public async void Leave()
        {
            ISession session = _session;
            _session = null;
            MatchStarted = false;
            IsStarting = false;
            _lobbyConnections.Clear();
            _leaving = true;
            try
            {
                NetworkManager network = NetworkManager.Singleton;
                if (IsLan)
                    ClearLan(network);
                if (network != null && network.IsListening && !network.ShutdownInProgress)
                    network.Shutdown();
                if (session != null)
                    await session.LeaveAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning("OnlineSession: leaving the room: " + e.Message);
            }
            finally
            {
                _leaving = false;
            }
        }

        // ---------- Setup ----------

        private static Task _signIn;

        // Domain reload is off, so a finished or failed sign-in from the last play session must not linger.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSignIn() => _signIn = null;

        // Starts Unity Services and signs in anonymously, once. Callers that arrive while a sign-in is
        // running (host and room list at the same moment) wait for that one instead of starting a second,
        // which would throw. A failure clears it so the next try starts fresh.
        private static Task SignInAsync()
        {
            if (_signIn != null)
                return _signIn;
            Task started = RunSignInAsync();
            // Already finished (e.g. signed in already): nothing to share, and its finally has run before this line.
            if (!started.IsCompleted)
                _signIn = started;
            return started;
        }

        private static async Task RunSignInAsync()
        {
            try
            {
                await SignInCoreAsync();
            }
            finally
            {
                _signIn = null; // success is remembered by IsSignedIn; failure may be retried
            }
        }

        private static async Task SignInCoreAsync()
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
                await UnityServices.InitializeAsync();
            while (UnityServices.State == ServicesInitializationState.Initializing)
                await Task.Yield();

            if (AuthenticationService.Instance.IsSignedIn)
                return;
#if UNITY_EDITOR
            // Multiplayer Play Mode runs several players on one computer. A different profile for each
            // gives each one its own anonymous player, or they could not join each other's rooms.
            AuthenticationService.Instance.SwitchProfile("e" + Guid.NewGuid().ToString("N").Substring(0, 12));
#endif
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        // A NetworkManager with a Unity Transport, made once and kept for the whole run.
        private void EnsureNetworkManager()
        {
            if (NetworkManager.Singleton == null)
            {
                var go = new GameObject("NetworkManager");
                go.SetActive(false); // configure before NetworkManager wakes up
                UnityTransport transport = go.AddComponent<UnityTransport>();
                NetworkManager network = go.AddComponent<NetworkManager>();
                network.NetworkConfig = new NetworkConfig
                {
                    NetworkTransport = transport,
                    EnableSceneManagement = true,
                };
                DontDestroyOnLoad(go);
                go.SetActive(true);
            }

            if (!_listening && NetworkManager.Singleton != null)
            {
                NetworkManager network = NetworkManager.Singleton;
                network.OnClientStopped += OnNetworkStopped;
                network.OnClientConnectedCallback += OnLobbyClientConnected;
                network.OnClientDisconnectCallback += OnLobbyClientDisconnected;
                _listening = true;
            }
        }

        private void OnLobbyClientConnected(ulong clientId)
        {
            if (clientId != NetworkManager.ServerClientId && NetworkManager.Singleton.IsServer)
            {
                _lobbyConnections.Add(clientId);
                if (IsLan)
                    BroadcastLanLobby();
            }
        }

        private void OnLobbyClientDisconnected(ulong clientId)
        {
            _lobbyConnections.Remove(clientId);
            if (IsLan && IsHost && clientId != NetworkManager.ServerClientId && _lanPlayers.Remove(clientId))
            {
                _lanNextEdit.Remove(clientId);
                BroadcastLanLobby();
            }
        }

        // Resets the session state after hosting or joining, ready for the match scene.
        private void AfterEntering()
        {
            _reservedColors.Clear();
            _processedColorRequests.Clear();
            _colorsDirty = false;
            _nextColorCheck = 0f;
            MatchStarted = false;
            IsStarting = false;
            _savedSeats = 0;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            if (NetworkManager.Singleton != null && !NetworkManager.Singleton.IsListening)
                Debug.LogWarning("OnlineSession: the room exists but Netcode did not start. Check that Relay and Lobby are " + "enabled for this project in the Unity Cloud dashboard.");
        }

        // The menu is scene 0; any other scene is the match.
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (InSession && scene.buildIndex != 0)
            {
                MatchStarted = true;
                IsStarting = false;
            }
        }

        // The connection ended without this player leaving: the host left, or the network dropped.
        private void OnNetworkStopped(bool wasHost)
        {
            if (_leaving || (!InSession && !_lanJoining))
                return;

            // The host may have said why (a different game version, too many messages).
            string reason = NetworkManager.Singleton != null ? NetworkManager.Singleton.DisconnectReason : null;
            if (_lanJoining)
            {
                _lanJoinError = !string.IsNullOrEmpty(reason) ? reason
                    : "Couldn't reach the host. Check the address and connect both devices to the same network.";
                return;
            }
            LastMessage = !string.IsNullOrEmpty(reason) ? reason : IsLan
                ? "The LAN room closed or the connection was lost." : StoppedMessage(wasHost);
            Debug.LogWarning("OnlineSession: " + LastMessage);
            Leave();
            if (SceneManager.GetActiveScene().buildIndex != 0)
            {
                // A dropped host or connection isn't this player's fault, so the match is neither a loss now
                // nor on the next launch.
                PlayerProfile.ClearMatchInProgress();
                SceneManager.LoadScene(0);
            }
        }

        // Netcode doesn't say why a client's link ended, and no host-left message is sent, so this goes by what the
        // device can see: with no internet the link certainly dropped on our side; with internet and a clean stop
        // the host most likely closed the room. Wording stays honest about the second case.
        private static string StoppedMessage(bool wasHost)
        {
            if (wasHost)
                return "The online room was closed.";
            if (Application.internetReachability == NetworkReachability.NotReachable)
                return "Lost the connection to the host. Check your internet.";
            return "The host left the match, or their connection dropped.";
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_listening && NetworkManager.Singleton != null)
            {
                NetworkManager network = NetworkManager.Singleton;
                network.OnClientStopped -= OnNetworkStopped;
                network.OnClientConnectedCallback -= OnLobbyClientConnected;
                network.OnClientDisconnectCallback -= OnLobbyClientDisconnected;
            }
            if (Instance == this)
                Instance = null;
        }
    }
}
