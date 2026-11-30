using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.Managers;
using SoulBind.Utility;
using Unity.Netcode;
using UnityEngine;

namespace SoulBind.Online
{
    /// <summary>
    /// Connects the MatchController to the other players in an online match. It sits in the match scene
    /// on a GameObject with a NetworkObject (SoulBind > Set Up Online adds it).
    ///
    /// The host is the only one with the real Match. When everyone's match scene has loaded, it gives
    /// each player a seat (the host is Apostle 1, the others 2, 3, ... in the order they joined; bots
    /// take the remaining seats) and starts the match. After every change it sends each player a
    /// snapshot of what that player may see: their own hand, but only the size of everyone else's.
    /// Players send their actions to the host, which checks that the sender is the Apostle who acts
    /// now before applying anything.
    ///
    /// Safety on the host: a player's seat always comes from their connection, never from the message;
    /// each player may send only a few messages a second (a flood is dropped, and a long flood is
    /// disconnected); command bytes must be exactly the right size; and a player whose game version
    /// differs is turned away with a message.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkMatch : NetworkBehaviour
    {
        [SerializeField] private MatchController controller;
        [Tooltip("Minimum time allowed for clients to load the match scene. Netcode may allow longer.")]
        [SerializeField] private float maxWaitSeconds = 20f;

        private readonly Dictionary<ulong, int> _seatByClient = new Dictionary<ulong, int>(GameConstants.MaxPlayers);
        private readonly HashSet<ulong> _ready = new HashSet<ulong>();
        private readonly HashSet<ulong> _loaded = new HashSet<ulong>();
        private readonly HashSet<ulong> _disconnecting = new HashSet<ulong>();
        private readonly Dictionary<ulong, string> _nameByClient = new Dictionary<ulong, string>(GameConstants.MaxPlayers);
        private readonly Dictionary<ulong, int> _colorByClient = new Dictionary<ulong, int>(GameConstants.MaxPlayers);
        private readonly List<int> _remoteSeats = new List<int>(GameConstants.MaxPlayers);
        private readonly byte[] _commandBytes = new byte[MatchCommand.EncodedSize];
        private readonly Dictionary<ulong, Budget> _budgets = new Dictionary<ulong, Budget>(GameConstants.MaxPlayers);
        private bool _started;
        private bool _sceneLoadComplete;
        private bool _sentReady;
        private float _waited;
        private int _sequence;
        private int _lastBroadcastSequence;
        private float _nextTimerSync;
        private const double StartBufferSeconds = 5d;
        private double _startAt;
        private int _displayedStartSeconds = -1;
        private float _nextSnapshotRequest;
        private float _lastHostSignal;          // when the last host timer ping arrived (client)
        private bool _hostStalled;
        private const float HostQuietSeconds = 5f; // the host pings about 4 times a second

        public override void OnNetworkSpawn()
        {
            if (controller == null)
            {
                Debug.LogError("NetworkMatch: assign the Match Controller in the Inspector (or run SoulBind > Set Up Online).", this);
                return;
            }

            if (IsServer)
            {
                controller.MatchChanged += SendSnapshots;
                controller.DraftChanged += SendDraft;
                controller.ChatShown += SendChatToPlayers;
                controller.SeatTakenByBot += SendSeatTaken;
                NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
                NetworkManager.SceneManager.OnLoadEventCompleted += OnMatchSceneLoaded;
                NetLag.HostSeats = _seatByClient;
                // The host's frame rate adds to every player's delay, so it never runs at the Low tier's 30.
                GraphicsQuality.SetHosting(true);
            }
            else
            {
                controller.CommandSubmitted += SendCommand;
                controller.SpawnSubmitted += SendSpawn;
                controller.ChatSubmitted += SendChat;
            }
        }

        public override void OnNetworkDespawn()
        {
            GraphicsQuality.SetHosting(false);
            if (ReferenceEquals(NetLag.HostSeats, _seatByClient))
                NetLag.HostSeats = null;
            if (controller != null)
            {
                controller.MatchChanged -= SendSnapshots;
                controller.CommandSubmitted -= SendCommand;
                controller.DraftChanged -= SendDraft;
                controller.SpawnSubmitted -= SendSpawn;
                controller.ChatShown -= SendChatToPlayers;
                controller.SeatTakenByBot -= SendSeatTaken;
                controller.ChatSubmitted -= SendChat;
            }
            if (NetworkManager != null)
            {
                NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
                if (NetworkManager.SceneManager != null)
                    NetworkManager.SceneManager.OnLoadEventCompleted -= OnMatchSceneLoaded;
            }
        }

        private void OnMatchSceneLoaded(string sceneName, UnityEngine.SceneManagement.LoadSceneMode mode,
            List<ulong> completed, List<ulong> timedOut)
        {
            if (sceneName != gameObject.scene.name)
                return;

            _loaded.UnionWith(completed);
            _sceneLoadComplete = true;
        }

        // Wait for both NGO's load completion and the client's initialized MatchController.
        private void Update()
        {
            if (!IsSpawned || controller == null)
                return;
            if (!IsServer)
            {
                if (!_sentReady && controller.IsWaitingForOnlineStart)
                {
                    _sentReady = true;
                    ClientColorRpc(OnlineSession.Instance != null ? OnlineSession.Instance.LocalAvatarColor : ApostleColors.LocalChoice);
                    ClientReadyRpc(PlayerNames.LocalName, BuildInfo.ProtocolVersion);
                }
                if (controller.IsWaitingForOnlineStart && _startAt > 0d)
                    ShowStartCountdown();
                WatchHost();
                return;
            }
            if (_started)
            {
                NetLag.TrackHostFrame(Time.unscaledDeltaTime);
                if (Time.unscaledTime >= _nextTimerSync)
                    SendTimer();
                return;
            }
            if (!controller.IsWaitingForOnlineStart)
                return;

            _waited += Time.unscaledDeltaTime;
            if (!_sceneLoadComplete)
                return;
            IReadOnlyList<ulong> connected = NetworkManager.ConnectedClientsIds;
            for (int i = connected.Count - 1; i >= 0; i--)
            {
                ulong clientId = connected[i];
                if (clientId == NetworkManager.ServerClientId)
                    continue;
                if (_disconnecting.Contains(clientId))
                {
                    CancelStartCountdown();
                    return;
                }
                if (_loaded.Contains(clientId) && _ready.Contains(clientId))
                    continue;
                CancelStartCountdown();
                if (_waited >= Mathf.Max(maxWaitSeconds, NetworkManager.NetworkConfig.LoadSceneTimeOut))
                    DisconnectLoadingClient(clientId);
                return;
            }
            if (_startAt <= 0d)
            {
                _startAt = NetworkManager.ServerTime.Time + StartBufferSeconds;
                StartCountdownRpc(_startAt);
            }
            ShowStartCountdown();
            if (NetworkManager.ServerTime.Time >= _startAt)
                StartMatch();
        }

        // Client: the host's timer ping is a heartbeat (unreliable, about 4 a second, only while the match
        // runs). When it goes quiet the host is most likely backgrounded: Android freezes the whole app,
        // so the match stalls for everyone. We can't fix that from here, only tell the player why.
        private void WatchHost()
        {
            if (!controller.IsOnlineClient)
                return;
            float now = Time.unscaledTime;
            if (_lastHostSignal <= 0f)
                _lastHostSignal = now;
            bool quiet = now - _lastHostSignal > HostQuietSeconds;
            if (quiet == _hostStalled)
                return;
            _hostStalled = quiet;
            controller.SetHostStalled(quiet);
        }

        // Coming back from the background: the connection may have missed snapshots. Nothing is resent by
        // itself, but the host's timer ping carries the latest snapshot number and already makes us ask
        // for a missed one (see TimerRpc). This asks at once instead of waiting for the next ping.
        // It reuses the existing request, so the host's flood limits and checks apply and the protocol
        // version stays the same.
        private void OnApplicationPause(bool paused)
        {
            if (paused || !IsSpawned || IsServer || controller == null || !controller.IsOnlineClient)
                return;
            _lastHostSignal = Time.unscaledTime; // the quiet spell was ours, not the host's
            _nextSnapshotRequest = Time.unscaledTime + 1f;
            RequestSnapshotRpc(controller.LastReceivedSnapshotSequence);
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void StartCountdownRpc(double serverDeadline)
        {
            _startAt = serverDeadline;
            _displayedStartSeconds = -1;
            if (serverDeadline == 0d && controller.IsWaitingForOnlineStart)
                controller.ShowOnlineMessage("Waiting for every player to arrive...");
        }

        private void ShowStartCountdown()
        {
            double now = NetworkManager.ServerTime.Time;
            int seconds = Mathf.Max(0, Mathf.CeilToInt((float)(_startAt - now)));
            seconds = Mathf.Min(seconds, (int)StartBufferSeconds);
            if (_displayedStartSeconds == seconds)
                return;
            _displayedStartSeconds = seconds;
            controller.ShowOnlineMessage(seconds > 0 ? $"Match starts in {seconds}…" : "Starting match…");
        }

        private void CancelStartCountdown()
        {
            if (_startAt <= 0d)
                return;
            _startAt = 0d;
            _displayedStartSeconds = -1;
            StartCountdownRpc(0d);
            controller.ShowOnlineMessage("Waiting for every player to arrive...");
        }

        private void DisconnectLoadingClient(ulong clientId)
        {
            if (clientId == NetworkManager.ServerClientId || !NetworkManager.ConnectedClients.ContainsKey(clientId)
                || !_disconnecting.Add(clientId))
                return;
            Kick(clientId, "Timed out while loading the match scene.");
        }
        // Seats everyone who is ready, starts the match on the host and tells each client its seat.
        private void StartMatch()
        {
            _started = true;
            int seats = Mathf.Clamp(Mathf.Max(MatchSettings.PlayerCount, _ready.Count + 1), 2, GameConstants.MaxPlayers);

            // Seats in the order the players connected. The host is seat 1.
            int next = 2;
            _remoteSeats.Clear();
            foreach (ulong clientId in NetworkManager.ConnectedClientsIds)
            {
                if (clientId == NetworkManager.ServerClientId || !_ready.Contains(clientId))
                    continue;
                if (next > seats)
                {
                    AssignSeatRpc(0, 0, RpcTarget.Single(clientId, RpcTargetUse.Temp));
                    continue;
                }
                _seatByClient[clientId] = next;
                _remoteSeats.Add(next);
                next++;
            }

            // Names, once the seats exist. Bots keep "Apostle N".
            // Sent before AssignSeatRpc, so the first frame has them.
            PlayerNames.Clear();
            PlayerNames.Set(1, PlayerNames.LocalName);
            foreach (KeyValuePair<ulong, int> seat in _seatByClient)
            {
                if (_nameByClient.TryGetValue(seat.Key, out string playerName))
                    PlayerNames.Set(seat.Value, playerName);
            }
            NamesRpc(PlayerNames.Pack());

            // Colours likewise: the views are built from them when the match starts.
            int[] colors = ResolveColors();
            ApostleColors.SetSeats(colors);
            ColorsRpc(colors);

            // Seats first, so each player knows who they are before the first snapshot arrives.
            foreach (KeyValuePair<ulong, int> pair in _seatByClient)
                AssignSeatRpc(pair.Value, seats, RpcTarget.Single(pair.Key, RpcTargetUse.Temp));

            controller.StartOnlineHost(seats, _remoteSeats); // its first MatchChanged sends the snapshots
        }

        // Everyone's colour wishes, in seat order: earlier seats win a clash, bots take what is left.
        private int[] ResolveColors()
        {
            var wanted = new int[SeatColors.Count];
            for (int i = 0; i < wanted.Length; i++)
                wanted[i] = SeatColors.None;
            wanted[0] = OnlineSession.Instance != null ? OnlineSession.Instance.LocalAvatarColor : ApostleColors.LocalChoice;
            foreach (KeyValuePair<ulong, int> seat in _seatByClient)
            {
                if (_colorByClient.TryGetValue(seat.Key, out int color))
                    wanted[seat.Value - 1] = color;
            }
            var colors = new int[SeatColors.Count];
            SeatColors.Resolve(wanted, colors);
            return colors;
        }

        // ---------- Host to players ----------

        // Sends every player its own view of the match (hidden hands stay hidden).
        private void SendSnapshots()
        {
            if (controller.CurrentMatch == null)
                return;
            _sequence++;
            _lastBroadcastSequence = _sequence;
            foreach (KeyValuePair<ulong, int> pair in _seatByClient)
                SendSnapshot(pair.Key, pair.Value);
        }

        // Sends one player its view of the match.
        private void SendSnapshot(ulong clientId, int seat)
        {
            byte[] bytes = controller.CurrentMatch.CaptureSnapshot(seat, _sequence).ToBytes();
            SnapshotRpc(bytes, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        private void SendTimer()
        {
            _nextTimerSync = Time.unscaledTime + 0.25f;
            int key = controller.IsTurnTimerRunning ? TurnTimer.GetTurnKey(controller.CurrentMatch) : TurnTimer.NoTurn;
            foreach (ulong clientId in _seatByClient.Keys)
                TimerRpc(key, controller.TurnSecondsLimit, controller.TurnSecondsLeft,
                    NetworkManager.ServerTime.Time, controller.IsTimerAdvancing, _lastBroadcastSequence, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Server)]
        private void TimerRpc(int key, float limit, float left, double sampledAt, bool advancing, int sequence, RpcParams rpcParams)
        {
            if (rpcParams.Receive.SenderClientId == NetworkManager.ServerClientId)
            {
                _lastHostSignal = Time.unscaledTime;
                controller.ReceiveHostTimer(key, limit, left, sampledAt, advancing);
                if (sequence > controller.LastReceivedSnapshotSequence && Time.unscaledTime >= _nextSnapshotRequest)
                {
                    _nextSnapshotRequest = Time.unscaledTime + 1f;
                    RequestSnapshotRpc(controller.LastReceivedSnapshotSequence);
                }
            }
        }

        [Rpc(SendTo.Server)]
        private void RequestSnapshotRpc(int lastReceived, RpcParams rpcParams = default)
        {
            ulong client = rpcParams.Receive.SenderClientId;
            if (!_seatByClient.TryGetValue(client, out int seat) || !Allow(client) || !CanResync(client)
                || controller.CurrentMatch == null || lastReceived >= _lastBroadcastSequence)
                return;
            SendSnapshot(client, seat);
        }

        // Host to one client: your seat, or 0 when the match is full or already started.
        [Rpc(SendTo.SpecifiedInParams)]
        private void AssignSeatRpc(int seat, int seats, RpcParams rpcParams)
        {
            if (seat == 0)
                controller.ShowOnlineMessage("This match has already started (or is full).");
            else
                controller.StartOnlineClient(seat, seats);
        }

        // Host to one client: the latest match state.
        [Rpc(SendTo.SpecifiedInParams)]
        private void SnapshotRpc(byte[] bytes, RpcParams rpcParams)
        {
            controller.ReceiveSnapshot(bytes);
        }

        // The host and the bots pick on the host, so it sends every pick to everyone.
        private void SendDraft()
        {
            int[] data = controller.GetDraftData();
            if (data != null)
                DraftRpc(data);
        }

        // Host to everyone: the spawn picks so far.
        [Rpc(SendTo.NotServer)]
        private void DraftRpc(int[] data)
        {
            controller.ReceiveDraft(data);
        }

        // ---------- Players to host ----------

        // Client to host: the colour I picked. SeatColors ignores anything outside the palette.
        [Rpc(SendTo.Server)]
        private void ClientColorRpc(int color, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (Allow(sender))
                _colorByClient[sender] = color;
        }

        // Client to host: I am ready, with my name and protocol version.
        [Rpc(SendTo.Server)]
        private void ClientReadyRpc(string playerName, int protocol, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!Allow(sender))
                return;
            if (protocol != BuildInfo.ProtocolVersion)
            {
                Kick(sender, BuildInfo.MismatchMessage(protocol));
                return;
            }
            _nameByClient[sender] = PlayerNames.Clean(playerName);
            if (_started)
            {
                if (!_seatByClient.ContainsKey(sender))
                    Kick(sender, "This match has already started.");
                return;
            }
            _ready.Add(sender);
        }

        // Host to everyone: every seat's name.
        [Rpc(SendTo.NotServer)]
        private void NamesRpc(string packed)
        {
            PlayerNames.Unpack(packed);
        }

        // Host to everyone: every seat's colour.
        [Rpc(SendTo.NotServer)]
        private void ColorsRpc(int[] colors)
        {
            ApostleColors.SetSeats(colors);
        }

        // Packs a command into the reused buffer and sends it to the host.
        private void SendCommand(MatchCommand command)
        {
            command.Encode(_commandBytes, 0);
            SubmitCommandRpc(_commandBytes);
        }

        // Client to host: a command. The host checks the size and the seat before running it.
        [Rpc(SendTo.Server)]
        private void SubmitCommandRpc(byte[] bytes, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!_seatByClient.TryGetValue(sender, out int seat) || !Allow(sender))
                return;
            if (bytes == null || bytes.Length != MatchCommand.EncodedSize)
                return; // not something this game sends

            // Time the whole handling (apply, then the snapshots it queues) so a slow host shows in the logs.
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            string kind = bytes.Length > 0 ? ((CommandKind)bytes[0]).ToString() : "command";
            CommandResult result = controller.ApplyRemoteCommand(seat, bytes);
            NetLag.HostHandled(kind, sender, (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000d / System.Diagnostics.Stopwatch.Frequency);
            if (result != CommandResult.Applied)
            {
                // Nothing changed. A fresh snapshot puts that player's screen back in step with the host,
                // at most a few times a second, so refused actions can't make the host flood the network.
                Debug.Log($"NetworkMatch: Apostle {seat}'s action was not applied ({result}).");
                if (CanResync(sender))
                {
                    _sequence++;
                    SendSnapshot(sender, seat);
                }
            }
        }

        // Sends a spawn pick to the host.
        private void SendSpawn(HexCoord tile)
        {
            PickSpawnRpc(tile.Q, tile.R);
        }

        // The seat comes from the connection, never from the message.
        [Rpc(SendTo.Server)]
        private void PickSpawnRpc(int q, int r, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!_seatByClient.TryGetValue(sender, out int seat) || !Allow(sender))
                return;
            if (!controller.ApplyRemoteSpawn(seat, new HexCoord(q, r)))
            {
                Debug.Log($"NetworkMatch: Apostle {seat}'s starting tile was refused.");
                if (CanResync(sender))
                    SendDraft();
            }
        }

        // ---------- Quick chat ----------

        // Player: only the chat id goes to the host.
        private void SendChat(int chatId)
        {
            SubmitChatRpc((byte)chatId);
        }

        // Host: the seat comes from the connection; the controller checks the id and the spam limit.
        [Rpc(SendTo.Server)]
        private void SubmitChatRpc(byte chatId, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (_seatByClient.TryGetValue(sender, out int seat) && Allow(sender))
                controller.ReceiveRemoteChat(seat, chatId);
        }

        // Host: every message shown here (its own, a bot's or a player's) goes to all players.
        private void SendChatToPlayers(int seat, int chatId)
        {
            ChatRpc((byte)seat, (byte)chatId);
        }

        // Host to everyone: a chat line from a seat.
        [Rpc(SendTo.NotServer)]
        private void ChatRpc(byte seat, byte chatId)
        {
            controller.ShowRemoteChat(seat, chatId);
        }

        // Host: tells every player a seat now has a bot, so they can say why that Apostle plays differently.
        private void SendSeatTaken(int seat) => SeatTakenRpc((byte)seat);

        // Host to everyone: the player in this seat left and a bot plays it now.
        [Rpc(SendTo.NotServer)]
        private void SeatTakenRpc(byte seat) => controller.NoteSeatTakenByBot(seat);

        // ---------- Flood control (host) ----------

        private const float MessagesPerSecond = 8f; // a tap-walk sends about 3 a second
        private const float Burst = 16f;            // messages allowed at once after a quiet spell
        private const int DropLimit = 64;           // dropped messages before the sender is disconnected
        private const float ResyncGap = 0.25f;      // seconds between fix-up snapshots to one player

        private sealed class Budget
        {
            public float Tokens = Burst;
            public float Last;
            public float LastResync = -1f;
            public int Dropped;
        }

        // True if this player may send another message now. Each message spends a token; tokens come
        // back at MessagesPerSecond. Someone who keeps flooding is disconnected.
        private bool Allow(ulong clientId)
        {
            float now = Time.unscaledTime;
            Budget budget = GetBudget(clientId, now);
            budget.Tokens = Mathf.Min(Burst, budget.Tokens + (now - budget.Last) * MessagesPerSecond);
            budget.Last = now;
            if (budget.Tokens >= 1f)
            {
                budget.Tokens -= 1f;
                return true;
            }
            budget.Dropped++;
            if (budget.Dropped >= DropLimit)
                Kick(clientId, "Disconnected: too many messages.");
            return false;
        }

        // A client may ask for a fresh snapshot at most once per ResyncGap.
        private bool CanResync(ulong clientId)
        {
            float now = Time.unscaledTime;
            Budget budget = GetBudget(clientId, now);
            if (budget.LastResync >= 0f && now - budget.LastResync < ResyncGap)
                return false;
            budget.LastResync = now;
            return true;
        }

        // The client's message budget, created on first use.
        private Budget GetBudget(ulong clientId, float now)
        {
            if (!_budgets.TryGetValue(clientId, out Budget budget))
            {
                budget = new Budget { Last = now };
                _budgets[clientId] = budget;
            }
            return budget;
        }

        // Sends a player away with a reason their game shows on the menu. Never the host itself.
        private void Kick(ulong clientId, string reason)
        {
            if (NetworkManager == null || clientId == NetworkManager.ServerClientId)
                return;
            Debug.LogWarning($"NetworkMatch: disconnecting player {clientId}: {reason}");
            NetworkManager.DisconnectClient(clientId, reason);
        }

        // Forgets a client that left and frees its seat.
        private void OnClientDisconnected(ulong clientId)
        {
            _budgets.Remove(clientId);
            _ready.Remove(clientId);
            _loaded.Remove(clientId);
            _disconnecting.Remove(clientId);
            _nameByClient.Remove(clientId);
            _colorByClient.Remove(clientId);
            if (_seatByClient.TryGetValue(clientId, out int seat))
            {
                _seatByClient.Remove(clientId);
                controller.ReleaseSeat(seat);
            }
        }
    }
}
