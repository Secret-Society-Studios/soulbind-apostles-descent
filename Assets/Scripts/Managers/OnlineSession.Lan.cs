using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using SoulBind.Core;
using SoulBind.Managers;
using SoulBind.Utility;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulBind.Online
{
    public sealed partial class OnlineSession
    {
        private const ushort LanPort = 7777;
        private const string LanProfileMessage = "SoulBind.LanProfile";
        private const string LanLobbyMessage = "SoulBind.LanLobby";
        private const int LanProfileLimit = 160;
        private const int LanLobbyLimit = 1024;
        private const int LanPortraitLength = 32;
        private readonly SortedDictionary<ulong, RoomPlayer> _lanPlayers = new();
        private readonly Dictionary<ulong, float> _lanNextEdit = new();
        private bool _lanActive;
        private bool _lanJoining;
        private string _lanAddress;
        private string _lanJoinError;
        private int _lanSeats;

        public bool IsLan => _lanActive;
        private bool LanLocalPlayer(out RoomPlayer player) =>
            _lanPlayers.TryGetValue(NetworkManager.Singleton.LocalClientId, out player);

        public string HostLan(int seats)
        {
            string address = FindLanAddress();
            if (address == null)
                return "Connect to Wi-Fi or Ethernet before hosting a LAN room.";

            string error = PrepareLan(address, true);
            if (error != null)
                return error;
            _lanSeats = Mathf.Clamp(seats, 2, GameConstants.MaxPlayers);
            NetworkManager network = NetworkManager.Singleton;
            network.ConnectionApprovalCallback += ApproveLanPlayer;
            if (!network.StartHost())
            {
                Leave();
                return "Couldn't host on UDP port 7777. Check whether another room is already running.";
            }

            network.CustomMessagingManager.RegisterNamedMessageHandler(LanProfileMessage, ReceiveLanProfile);
            AfterEntering();
            return null;
        }

        public async Task<string> JoinLanAsync(string address)
        {
            address = (address ?? string.Empty).Trim();
            if (!IPAddress.TryParse(address, out IPAddress ip) || ip.AddressFamily != AddressFamily.InterNetwork
                || ip.ToString() != address || ip.GetAddressBytes()[0] == 0 || ip.GetAddressBytes()[0] >= 224)
                return "Enter the host's IPv4 address, such as 192.168.1.20.";

            string error = PrepareLan(address, false);
            if (error != null)
                return error;
            NetworkManager network = NetworkManager.Singleton;
            _lanJoining = true;
            _lanJoinError = null;
            if (!network.StartClient())
            {
                Leave();
                return "Couldn't start the LAN connection. Try again.";
            }

            network.CustomMessagingManager.RegisterNamedMessageHandler(LanLobbyMessage, ReceiveLanLobby);
            float deadline = Time.realtimeSinceStartup + 12f;
            while (_lanActive && _lanJoinError == null && !LanLocalPlayer(out _) && Time.realtimeSinceStartup < deadline)
                await Task.Delay(100);

            _lanJoining = false;
            if (!_lanActive || !network.IsConnectedClient || !LanLocalPlayer(out _))
            {
                error = _lanJoinError ?? "Couldn't reach the host. Check the address and connect both devices to the same network.";
                Leave();
                return error;
            }

            MatchSettings.SetOnline(GameConstants.MaxPlayers);
            AfterEntering();
            return null;
        }

        private string PrepareLan(string address, bool host)
        {
            EnsureNetworkManager();
            NetworkManager network = NetworkManager.Singleton;
            if (_leaving || InSession || _lanJoining || network.IsListening || network.ShutdownInProgress)
                return "Wait for the previous room to close, then try again.";

            var transport = (UnityTransport)network.NetworkConfig.NetworkTransport;
            transport.SetConnectionData(true, host ? "127.0.0.1" : address, LanPort, host ? "0.0.0.0" : null);
            network.NetworkConfig.ConnectionApproval = true;
            using var writer = new FastBufferWriter(LanProfileLimit, Allocator.Temp);
            writer.WriteValueSafe((int)BuildInfo.ProtocolVersion);
            WriteLanProfile(writer, PlayerNames.LocalName, ApostleColors.LocalChoice, host, ProfilePortraits.Selected);
            network.NetworkConfig.ConnectionData = writer.ToArray();
            _lanAddress = address;
            _lanActive = true;
            return null;
        }

        private static string FindLanAddress()
        {
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces()
                    .Where(adapter => (adapter.OperationalStatus == OperationalStatus.Up
                            || adapter.OperationalStatus == OperationalStatus.Unknown)
                        && adapter.NetworkInterfaceType != NetworkInterfaceType.Loopback
                        && adapter.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                    .OrderByDescending(adapter => adapter.NetworkInterfaceType == NetworkInterfaceType.Wireless80211
                        || adapter.Name.StartsWith("wlan", StringComparison.OrdinalIgnoreCase))
                    .ThenByDescending(adapter => adapter.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
                    .SelectMany(adapter => adapter.GetIPProperties().UnicastAddresses)
                    .Select(entry => entry.Address)
                    .FirstOrDefault(address => address.AddressFamily == AddressFamily.InterNetwork
                        && !IPAddress.IsLoopback(address) && !address.Equals(IPAddress.Any))?.ToString();
            }
            catch (Exception e) when (e is NetworkInformationException || e is SocketException || e is NotSupportedException)
            {
                return null;
            }
        }

        private void ApproveLanPlayer(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            if (IsStarting || MatchStarted)
            {
                response.Reason = "This LAN match has already started.";
                return;
            }
            if (_lanPlayers.Count >= GameConstants.MaxPlayers)
            {
                response.Reason = "This LAN room is full.";
                return;
            }
            if (request.Payload == null || request.Payload.Length < sizeof(int) || request.Payload.Length > LanProfileLimit)
            {
                response.Reason = "Couldn't read the LAN join request.";
                return;
            }

            using var reader = new FastBufferReader(request.Payload, Allocator.Temp);
            reader.ReadValueSafe(out int protocol);
            if (protocol != BuildInfo.ProtocolVersion)
            {
                response.Reason = VersionMismatchMessage;
                return;
            }
            if (!TryReadLanProfile(reader, out RoomPlayer profile) || reader.Position != reader.Length)
            {
                response.Reason = "Couldn't read the LAN join request.";
                return;
            }

            ulong id = request.ClientNetworkId;
            bool host = id == NetworkManager.ServerClientId;
            int color = LanColorAvailable(id, profile.Color) ? profile.Color
                : Enumerable.Range(0, SeatColors.Count).First(candidate => LanColorAvailable(id, candidate));
            _lanPlayers[id] = new RoomPlayer(profile.Name, color, host, host, host, profile.Portrait);
            response.Approved = true;
            response.CreatePlayerObject = false;
        }

        private bool LanColorAvailable(ulong id, int color) => color >= 0 && color < SeatColors.Count
            && !_lanPlayers.Any(player => player.Key != id && player.Value.Color == color);

        private static void WriteLanProfile(FastBufferWriter writer, string name, int color, bool ready, string portrait)
        {
            writer.WriteValueSafe(name);
            writer.WriteValueSafe(color);
            writer.WriteValueSafe(ready);
            writer.WriteValueSafe(portrait);
        }

        private static bool TryReadLanProfile(FastBufferReader reader, out RoomPlayer player)
        {
            player = default;
            try
            {
                if (!TryReadLanString(reader, PlayerNames.MaxLength, out string name))
                    return false;
                reader.ReadValueSafe(out int color);
                reader.ReadValueSafe(out bool ready);
                if (!TryReadLanString(reader, LanPortraitLength, out string portrait))
                    return false;
                if (portrait != ProfilePortraits.CustomId && !ProfilePortraits.IsKnown(portrait))
                    portrait = string.Empty;
                player = new RoomPlayer(PlayerNames.Clean(name), color, false, false, ready, portrait);
                return true;
            }
            catch (OverflowException)
            {
                return false;
            }
        }

        private static bool TryReadLanString(FastBufferReader reader, int maxLength, out string value)
        {
            value = string.Empty;
            if (!reader.TryBeginRead(sizeof(uint)))
                return false;
            int position = reader.Position;
            reader.ReadValueSafe(out uint length);
            if (length > maxLength || length * sizeof(char) > reader.Length - reader.Position)
                return false;
            reader.Seek(position);
            reader.ReadValueSafe(out value);
            return true;
        }

        private void ReceiveLanProfile(ulong id, FastBufferReader reader)
        {
            if (!IsHost || MatchStarted || IsStarting || reader.Length > LanProfileLimit
                || !_lobbyConnections.Contains(id) || !_lanPlayers.ContainsKey(id))
                return;
            float now = Time.unscaledTime;
            if (_lanNextEdit.TryGetValue(id, out float next) && now < next)
                return;
            _lanNextEdit[id] = now + 0.1f;
            if (TryReadLanProfile(reader, out RoomPlayer profile) && reader.Position == reader.Length)
                ApplyLanProfile(id, profile);
        }

        private void ApplyLanProfile(ulong id, RoomPlayer profile)
        {
            RoomPlayer previous = _lanPlayers[id];
            int color = LanColorAvailable(id, profile.Color) ? profile.Color : previous.Color;
            _lanPlayers[id] = new RoomPlayer(previous.Name, color, previous.IsHost, previous.IsYou,
                previous.IsHost || profile.IsReady, profile.Portrait);
            BroadcastLanLobby();
        }

        private void SendLanProfile(int color, bool ready)
        {
            NetworkManager network = NetworkManager.Singleton;
            string portrait = ProfilePortraits.Selected;
            if (IsHost)
            {
                ApplyLanProfile(network.LocalClientId, new RoomPlayer("", color, true, true, ready, portrait));
                return;
            }

            using var writer = new FastBufferWriter(LanProfileLimit, Allocator.Temp);
            WriteLanProfile(writer, PlayerNames.LocalName, color, ready, portrait);
            network.CustomMessagingManager.SendNamedMessage(LanProfileMessage, NetworkManager.ServerClientId, writer);
        }

        private void BroadcastLanLobby()
        {
            if (!IsHost || MatchStarted || IsStarting)
                return;
            NetworkManager network = NetworkManager.Singleton;
            if (network.ShutdownInProgress || !network.IsListening || network.CustomMessagingManager == null)
                return;
            using var writer = new FastBufferWriter(LanLobbyLimit, Allocator.Temp);
            writer.WriteValueSafe(Mathf.Max(_lanSeats, _lanPlayers.Count));
            writer.WriteValueSafe(_lanPlayers.Count);
            foreach (var entry in _lanPlayers)
            {
                RoomPlayer player = entry.Value;
                writer.WriteValueSafe(entry.Key);
                WriteLanProfile(writer, player.Name, player.Color, player.IsReady, player.Portrait);
            }
            foreach (ulong id in _lobbyConnections)
                network.CustomMessagingManager.SendNamedMessage(LanLobbyMessage, id, writer);
        }

        private void ReceiveLanLobby(ulong sender, FastBufferReader reader)
        {
            if (!IsLan || IsHost || sender != NetworkManager.ServerClientId
                || reader.Length < 2 * sizeof(int) || reader.Length > LanLobbyLimit)
                return;
            reader.ReadValueSafe(out int seats);
            reader.ReadValueSafe(out int count);
            if (seats < 2 || seats > GameConstants.MaxPlayers || count < 1 || count > seats)
                return;

            var players = new SortedDictionary<ulong, RoomPlayer>();
            ulong localId = NetworkManager.Singleton.LocalClientId;
            for (int i = 0; i < count; i++)
            {
                if (!reader.TryBeginRead(sizeof(ulong)))
                    return;
                reader.ReadValueSafe(out ulong id);
                if (players.ContainsKey(id) || !TryReadLanProfile(reader, out RoomPlayer profile)
                    || profile.Color < 0 || profile.Color >= SeatColors.Count)
                    return;
                players.Add(id, new RoomPlayer(profile.Name, profile.Color, id == NetworkManager.ServerClientId,
                    id == localId, profile.IsReady, profile.Portrait));
            }

            if (reader.Position != reader.Length || !players.ContainsKey(localId)
                || !players.ContainsKey(NetworkManager.ServerClientId))
                return;
            _lanSeats = seats;
            _lanPlayers.Clear();
            foreach (var entry in players)
                _lanPlayers.Add(entry.Key, entry.Value);
        }

        private string StartLanMatch(string gameSceneName, int seats, int turnSeconds)
        {
            NetworkManager network = NetworkManager.Singleton;
            IsStarting = true;
            MatchSettings.SetOnline(Mathf.Max(seats, PlayerCount), turnSeconds);
            try
            {
                SceneEventProgressStatus status = network.SceneManager.LoadScene(gameSceneName, LoadSceneMode.Single);
                if (status == SceneEventProgressStatus.Started)
                    return null;
                IsStarting = false;
                return $"Couldn't load '{gameSceneName}' ({status}).";
            }
            catch (Exception e)
            {
                IsStarting = false;
                Debug.LogWarning("OnlineSession: couldn't start LAN match: " + e.Message);
                return "Couldn't start the match. Try again.";
            }
        }

        private void ClearLan(NetworkManager network)
        {
            _lanActive = false;
            _lanJoining = false;
            _lanPlayers.Clear();
            _lanNextEdit.Clear();
            _lanAddress = null;
            if (network == null)
                return;
            network.ConnectionApprovalCallback -= ApproveLanPlayer;
            network.NetworkConfig.ConnectionApproval = false;
            network.NetworkConfig.ConnectionData = Array.Empty<byte>();
            network.CustomMessagingManager?.UnregisterNamedMessageHandler(LanLobbyMessage);
            network.CustomMessagingManager?.UnregisterNamedMessageHandler(LanProfileMessage);
        }
    }
}
