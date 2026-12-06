# Online latency: measuring first

Status: measuring tools built (2026-11-29), not compiled or tested in Play mode yet. No fix beyond the host frame rate has been made on purpose: measure, then fix.

## Symptom

Players report "the latency is huge" in online matches. The game is host-authoritative: a player's
action goes to the host as an RPC, the host applies it to the only real `Match`, then sends each
player a snapshot. So one action costs: player to host, host's next frame, host to player (and the
host's frame rate adds to every one of these steps).

## What was added

| Piece | File | What it does |
|---|---|---|
| Measurements | `Assets/Scripts/Managers/NetLag.cs` | Ping (`UnityTransport.GetCurrentRtt`), action round trip, snapshots per second, host fps, log lines |
| Overlay | `Assets/Scripts/UI/NetStatsView.cs` | Small label, created by `MatchHud` in online matches only. **Bottom-left** since 2026-11-30 (it was top-left, where its tapped-open list went behind your HUD art). Pinned by its bottom edge so the list grows upward, kept off the notch and gesture bar by the safe area. Sort order 125 (was 100). Shrunk the same day at the user's request: text 18 px on phones / 14 elsewhere (was 26 / 20), width 300 / 240 (was 440 / 340), below the 26 px phone minimum on purpose since it is a debug readout |
| Setting | `SettingsPanel.cs` (Accessibility, "Connection stats") | PlayerPrefs `showNetStats`, default ON while diagnosing |
| Host frame rate | `GraphicsQuality.SetHosting` (called from `NetworkMatch`) | 60 fps on Low while hosting |
| Hooks | `MatchController.Submit` / `ReceiveSnapshot`, `NetworkMatch` | Start and stop the timers |

## How testers read the overlay

Top-left corner, under no button. Tap it for the detail list; tap again to close.

- **Player who joined:** `PING 142 ms` is the smoothed round trip to the host (green under 120, amber under 250, red above). `last action 380 ms` is how long the latest action took to come back as a newer snapshot. Detail: average action time with the sample count, and snapshots received per second.
- **Host:** `PING worst 90 ms` is the worst ping among connected players. `HOST 58 fps` is the host's smoothed frame rate (green 55 and up, amber 40 and up, red below). Detail: one line per player with seat, name and ping.

Reading it: a high PING means the network (Relay, mobile data, distance). A good PING but a long
`last action` means the host is slow to react (low HOST fps, or heavy work in a command). A good ping and a good last action but "it feels slow" points at the screen itself: nothing shows until the snapshot arrives (see next steps).

The ping comes from the reliable pipeline's last measured round trip. It updates when reliable
messages are acknowledged, so it can look old in a quiet moment, and it includes the other side's
frame delay (acks leave when the other side runs its frame).

`last action` is an estimate: the first snapshot newer than the one held when the action was sent
answers it. Another player's change arriving first can make it a little short. One action is timed
at a time (the oldest), and a timing is dropped after 10 s.

## Log lines to ask testers for

Search the player log (`Player.log` on Windows, `adb logcat -s Unity` on Android) for `[NetLag]`:

- `[NetLag] Move round trip 812 ms (ping 140 ms)` : client, only when over 400 ms.
- `[NetLag] host handled PlayCard from client 2 in 73 ms` : host, only when handling took over 50 ms (receive to snapshots queued; the send itself happens at the end of the frame).
- `[NetLag] host frame rate is low: 31 fps (players wait for it)` : host, at most once a second, while under 40 fps and a match runs.

## Host frame rate change

`GraphicsQuality` capped Low at 30 fps (phones) or every second vSync (desktop). The host handles
commands and sends snapshots once per frame, so a 30 fps host adds 33 ms or more to every player's
action. While a device hosts an online match on the Low tier it now runs at `targetFrameRate` 60 with vSync off; leaving the match restores the normal setting. Medium and High already run at 60 or the screen's refresh. Cost: more battery and heat on a Low phone that hosts. If that matters, show a hint in the host lobby later.

## Netcode settings (found, not changed)

`OnlineSession.EnsureNetworkManager` builds a `NetworkConfig` with only the transport and scene management set, so everything else is the default:

- `TickRate` is 30. It was **not changed**. In NGO 2.x RPCs are not tied to the tick: messages are queued and sent at the end of every frame (`ProcessSendQueues`), and the transport is polled every frame. TickRate only drives `NetworkTime` / `ServerTime` (used for the start countdown and the timer sample) and NetworkVariable/NetworkTransform updates, which this game does not use. Raising it would not make RPCs faster, so there is nothing to gain.
- No setting batches or delays RPC sends beyond that once-per-frame flush. Unreliable `TimerRpc` every 0.25 s and reliable snapshots are unaffected by it.
- Reliable RPCs ride the reliable-sequenced pipeline: one lost packet holds back everything behind it until it is resent. On bad mobile networks this can look like a long pause. The numbers above will show it as a sudden high `last action` with a normal ping.

## Spawn lockout (status)

Already in `NetworkMatch.Update` since commit 1b501f8: the host waits for the scene load and each player's `ClientReady` with a matching protocol version, shows a countdown (5 s), cancels it when someone drops or is late, kicks a player who times out, and locks the room at start. Joining a match in progress (mid-match rejoin) is not supported.

## Next steps (after the numbers are in)

1. **Optimistic client feedback:** show the result of a move or card on the player's own screen at once, then confirm or roll back from the snapshot. This hides most network delay for the acting player.
2. **Batched pre-move commits:** send a staged queue as one command batch instead of one RPC per step (needs a protocol change, so raise `BuildInfo.ProtocolVersion`).
3. If hosts are slow: look at what runs on the host's frame after a command (`AfterMatchChange`, snapshot capture for every player).
4. If pings are high on Relay: check the Relay region the host allocates.
5. Remove or hide the overlay by default once the lag is understood (the setting stays).
