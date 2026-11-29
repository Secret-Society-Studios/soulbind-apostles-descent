using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace SoulBind.Managers
{
    /// <summary>
    /// Measurements for "the online game feels laggy" reports. It only measures and logs; it never
    /// changes the match. Clients time how long an action takes to come back as a newer snapshot; the
    /// host times how long it spends handling a command and how fast its own frames run (the host's
    /// frame rate adds directly to every player's delay). The overlay (NetStatsView) reads the numbers
    /// and testers can send the "[NetLag]" lines from their logs.
    /// </summary>
    public static class NetLag
    {
        private const string ShowKey = "showNetStats";
        private const double SlowActionMs = 400d;   // a client round trip worth a log line
        private const double SlowHostMs = 50d;      // the host spent this long on one command
        private const double PendingGiveUpSeconds = 10d;
        private const float LowHostFps = 40f;

        // Client: the oldest action still waiting for its answer. One at a time is enough to see the delay,
        // and keeping the oldest shows the worst case when taps come in fast.
        private static bool _pending;
        private static string _pendingKind;
        private static double _pendingAt;
        private static int _pendingSequence;
        private static float _pendingPing;
        private static int _actionCount;
        private static float _actionTotalMs;
        private static float _smoothedDelta;
        private static float _nextHostFpsLog;
        private static int _snapshotCount;
        private static float _snapshotWindowStart;
        private static float _snapshotRate;

        /// <summary>Show the connection stats label in online matches (on by default while the lag is being diagnosed).</summary>
        public static bool ShowOverlay
        {
            get => PlayerPrefs.GetInt(ShowKey, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(ShowKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Client: the last action's round trip in milliseconds, or -1 before the first one.</summary>
        public static float LastActionMs { get; private set; } = -1f;

        /// <summary>Client: average round trip of the actions measured so far, or -1.</summary>
        public static float AverageActionMs => _actionCount > 0 ? _actionTotalMs / _actionCount : -1f;

        /// <summary>Client: how many actions the average is made of.</summary>
        public static int ActionSamples => _actionCount;

        /// <summary>Host: smoothed frames per second of the host's own game, or 0 before the match runs.</summary>
        public static float HostFps { get; private set; }

        /// <summary>Host: the seat of each connected player (the host's own table, read only), or null.</summary>
        public static IReadOnlyDictionary<ulong, int> HostSeats { get; set; }

        /// <summary>Client: snapshots received per second, over the last second or so.</summary>
        public static float SnapshotsPerSecond
        {
            get
            {
                RollSnapshotWindow();
                return _snapshotRate;
            }
        }

        // Domain reload is off, so start every Play with nothing left from the last one.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            ResetSession();
            HostSeats = null; // NetworkMatch sets it again when it spawns
        }

        /// <summary>Forgets every measurement (a new online match starts).</summary>
        public static void ResetSession()
        {
            _pending = false;
            _pendingKind = null;
            _actionCount = 0;
            _actionTotalMs = 0f;
            _smoothedDelta = 0f;
            _nextHostFpsLog = 0f;
            _snapshotCount = 0;
            _snapshotWindowStart = 0f;
            _snapshotRate = 0f;
            LastActionMs = -1f;
            HostFps = 0f;
        }

        /// <summary>
        /// Round trip to one connection in milliseconds from Unity Transport, or -1 when it has no number
        /// yet. On a client pass NetworkManager.ServerClientId; on the host pass the player's client id.
        /// It comes from the reliable pipeline, so it updates whenever reliable messages are acknowledged.
        /// </summary>
        public static float PingTo(ulong clientId)
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || !network.IsListening)
                return -1f;
            var transport = network.NetworkConfig != null ? network.NetworkConfig.NetworkTransport as UnityTransport : null;
            if (transport == null)
                return -1f;
            ulong rtt = transport.GetCurrentRtt(clientId);
            return rtt > 0UL ? (float)rtt : -1f;
        }

        // ---------- Client ----------

        /// <summary>Client: an action was sent to the host. lastSequence is the newest snapshot applied so far.</summary>
        public static void ActionSent(string kind, int lastSequence)
        {
            if (_pending && Time.realtimeSinceStartupAsDouble - _pendingAt < PendingGiveUpSeconds)
                return; // already timing an older one
            _pending = true;
            _pendingKind = kind;
            _pendingAt = Time.realtimeSinceStartupAsDouble;
            _pendingSequence = lastSequence;
            NetworkManager network = NetworkManager.Singleton;
            _pendingPing = network != null ? PingTo(NetworkManager.ServerClientId) : -1f;
        }

        /// <summary>
        /// Client: a snapshot was applied. The first one newer than the one we had when the action was sent
        /// answers it. (It can occasionally be another player's change, so this is an estimate.)
        /// </summary>
        public static void SnapshotApplied(int sequence)
        {
            _snapshotCount++;
            RollSnapshotWindow();
            if (!_pending || sequence <= _pendingSequence)
                return;

            _pending = false;
            double ms = (Time.realtimeSinceStartupAsDouble - _pendingAt) * 1000d;
            LastActionMs = (float)ms;
            _actionCount++;
            _actionTotalMs += (float)ms;
            if (ms > SlowActionMs)
                Debug.Log($"[NetLag] {_pendingKind} round trip {ms:0} ms (ping {FormatPing(_pendingPing)})");
        }

        private static string FormatPing(float ping) => ping >= 0f ? ping.ToString("0") + " ms" : "unknown";

        private static void RollSnapshotWindow()
        {
            float now = Time.unscaledTime;
            float elapsed = now - _snapshotWindowStart;
            if (elapsed < 1f)
                return;
            _snapshotRate = _snapshotCount / elapsed;
            _snapshotCount = 0;
            _snapshotWindowStart = now;
        }

        // ---------- Host ----------

        /// <summary>Host: call every frame while the match runs, to follow the host's frame rate.</summary>
        public static void TrackHostFrame(float unscaledDeltaTime)
        {
            if (unscaledDeltaTime <= 0f)
                return;
            // Smooth the frame time, not the rate, so one long frame is not hidden by many short ones.
            _smoothedDelta = _smoothedDelta <= 0f ? unscaledDeltaTime : Mathf.Lerp(_smoothedDelta, unscaledDeltaTime, 0.05f);
            HostFps = 1f / _smoothedDelta;
            if (HostFps < LowHostFps && Time.unscaledTime >= _nextHostFpsLog)
            {
                _nextHostFpsLog = Time.unscaledTime + 1f;
                Debug.Log($"[NetLag] host frame rate is low: {HostFps:0} fps (players wait for it)");
            }
        }

        /// <summary>Host: a command took this long to handle (receive to snapshots queued). Logged only when slow.</summary>
        public static void HostHandled(string kind, ulong clientId, double milliseconds)
        {
            if (milliseconds > SlowHostMs)
                Debug.Log($"[NetLag] host handled {kind} from client {clientId} in {milliseconds:0} ms");
        }
    }
}
