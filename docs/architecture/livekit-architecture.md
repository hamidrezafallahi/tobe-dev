# Classroom media: legacy mesh and LiveKit SFU

Status: LiveKit provider implemented in tobe-dev behind `Media__Provider` (default `legacy`).
Production config is prepared, inactive, in tobe-prod (`docs/operations/livekit-*.md` there).
Pinned versions: `livekit-client` 2.23.0 (frontend), `livekit/livekit-server:v1.13.10` (dev and prod).

## 1. What the classroom used before (audit, master 846bfcf)

| Area | Finding |
|------|---------|
| Topology | Full **P2P mesh**. `hooks/useWebRtcMesh.ts` creates one `RTCPeerConnection` per remote participant: N−1 per browser, N(N−1)/2 in a class (45 for 10 people). Every browser encodes and uploads its camera N−1 times. No SFU, no MCU. |
| Signaling | SignalR hub `/hubs/classroom` (`ClassroomHub.SendSignal`): offer/answer/ICE relayed to one target connection, "perfect negotiation" (polite = larger connection id). |
| ICE | `GET /api/LiveSessions/ice-servers` → Google STUN + coturn `turn:<ip>:3478` with a static long-term username/password (`WebRtc__Turn__*`), fetched in `PreJoin`. TURN/UDP and TURN/TCP on 3478; no TURN/TLS (`--no-tls --no-dtls`). Relay ports 49160–49200/udp. coturn serves only the classroom mesh. |
| Media | `getUserMedia` 1280×720@24 + echo cancellation / noise suppression / AGC; mute = `track.enabled=false` (tracks stay attached so SDP keeps sendrecv). Screen share replaces the camera track on every sender (`replaceTrack`), `contentHint="detail"`, 15 fps. No simulcast, no bitrate caps. |
| Devices | Mic/camera/speaker picked in `PreJoin`; output routing (headset / small / large speaker / muted) via `setSinkId`, iOS audio session and an Android input "nudge". No in-room device switching. |
| Permissions | Teacher grants each student audio/video (`SetMediaPermission`, `LiveSessionParticipant.HasAudio/HasVideo`); the browser enforces it by disabling tracks — the server never sees media. |
| Reconnect | SignalR auto-reconnect + `JoinRoom` again; per-peer ICE restart after 1.5 s grace, 3 attempts (`lib/iceRestartPolicy.ts`). |
| Breakouts | Hub filters the roster and signaling by group, so cross-group peer connections are never built. |
| Telemetry | Every 5 s: inbound packet loss + candidate-pair RTT per peer → `ReportSessionQuality` (developer page) and the top-bar "good/fair/poor". |
| Recording | Metadata only on master (`StartRecording`/`StopRecording`); the in-browser recorder lives on `feat/classroom-fixes`. |

## 2. Target architecture

```
Next.js (existing UI)                ASP.NET Core (authority)                LiveKit SFU (media only)
  PreJoin ── GET media-provider ───▶  Media__Provider (legacy|livekit)
  LiveRoom ─ SignalR JoinRoom ─────▶  membership, admission, roles, roster
           ─ POST {id}/livekit-token ▶ checks → short JWT (room, identity, rights)
           ─ WSS signaling + WebRTC media ─────────────────────────────────▶  forwards, simulcast, congestion control
                                      SetMediaPermission / MuteAll / Kick / Close
                                      └─ Twirp RoomService (server→server) ─▶ UpdateParticipant / RemoveParticipant / DeleteRoom
```

- The **SignalR hub stays the source of truth** for who is in the class (admission, waiting room, kicks, breakouts,
  hands, chat, board, tools). LiveKit only carries audio/video.
- The browser receives media only for users that the hub roster shows (autoSubscribe off, subscriptions follow the
  roster), so breakout groups keep hearing only their own group.

## 3. Provider switch

`Media__Provider` on the backend (`legacy` default, `livekit`). The frontend asks `GET /api/LiveSessions/media-provider`
during pre-join and keeps the answer for the visit (`PreJoinReady.mediaProvider`), so:

- switching back is a backend env change + container recreate, no new frontend image;
- `livekit` with incomplete settings (URL not ws/wss, empty key, secret < 32 chars) **falls back to legacy** and logs an error;
- everyone in one class must use the same provider → change it only while no session is open
  (`GET /api/LiveSessions/active` empty). A client that joined before a switch keeps its provider until it reloads.

## 4. Backend (ASP.NET Core, .NET 10)

| Piece | File |
|-------|------|
| Options `Media`, `LiveKit` | `Application/Common/Settings/MediaOptions.cs` |
| Grants, naming, resolver, interfaces | `Application/Common/LiveKit/LiveKitAccess.cs` |
| Token query (authorization) | `Application/Handler/QueryHandler/LiveSessionsLiveKitQueryHandlers.cs` |
| Room sync + MediatR behaviours | `Application/Handler/Shared/LiveSessionsLiveKitShared.cs` |
| JWT signing, Twirp client, DI | `Infrastructure/Services/LiveKit/*` |
| Endpoints | `Api/Controllers/LiveSessionMediaController.cs` |
| Registration | `Program.cs` (`AddLiveKitMedia`), `ClassroomHub.MuteAll` (one sync call) |

**SDK choice.** No official LiveKit server SDK exists for .NET; the community package `Livekit.Server.Sdk.Dotnet`
(1.2.x, releases almost daily in Nov 2026) was not added. A LiveKit token is an HS256 JWT; it is signed with
`Microsoft.IdentityModel.JsonWebTokens` (already referenced through `System.IdentityModel.Tokens.Jwt` 8.22.0), and the three
room calls are plain Twirp/JSON over `HttpClient`. No new backend dependency.

**`POST /api/LiveSessions/{id}/livekit-token`** (`[Authorize]`, `[GuestAccess]`, `Cache-Control: no-store`)

1. existing JWT authentication (same middleware as every API call);
2. provider must be `livekit` (else 409);
3. session exists (404) and is `Open` (409);
4. the caller has a present, admitted, not-kicked `LiveSessionParticipant` row — i.e. already passed `JoinRoom`
   (waiting room → 403 "Waiting for teacher admission");
5. membership re-checked with the join rule (`JoinLiveSessionCommandHandler.CanJoinAv`: class/session teacher, active
   enrollment, public-link pass, director/developer);
6. rights from the classroom rules (`LiveKitGrant.For`):
   - session/class teacher, Director, Developer, Teacher account (the UI's moderators): microphone, camera, screen_share;
   - students/guests: `microphone` if `HasAudio`, `camera` if `HasVideo`; nothing granted → `canPublish:false`;
   - everyone: `canSubscribe:true`, `canPublishData:false`, `canUpdateOwnMetadata:false`, no `roomAdmin`;
7. room `"{RoomPrefix}-ls-{sessionId}"` (default prefix `tobe`) — no names;
8. identity `p_` + 22 chars of HMAC-SHA256(api secret, `session:user`) — stable per (session, user) so a reload or a
   second tab **replaces** the old LiveKit participant (no duplicates), not reversible without the secret;
9. attribute `uid=<numeric user id>` (already visible to all participants in the hub roster) so tracks land on the right tile;
10. TTL `LiveKit__TokenTtlMinutes` (default 10, clamped 1–60). LiveKit refreshes tokens of connected participants
    itself, so a short TTL only limits how long a copied token stays usable.

Response: `{ serverUrl, token, roomName, identity, expiresAtUtc, canPublish, canPublishSources }`. The API secret and key
never leave the server (the key is only the token's `iss`).

**Keeping LiveKit in step** (server-side enforcement, no-op on legacy; failures are logged and never undo the class action):

| Classroom action | LiveKit call |
|------------------|--------------|
| `SetParticipantMediaCommand` (hub or REST) | `UpdateParticipant` with the new sources, **before** the hub broadcasts, so a granted student can publish at once |
| `MuteAll` (hub) | `UpdateParticipant` for every present participant |
| `KickParticipantCommand` | `RemoveParticipant` (the kicked user also cannot get a new token) |
| `CloseLiveSessionCommand` | `DeleteRoom` |

The server unpublishes tracks whose right was revoked; the client also stops publishing when the hub's
`MediaPermissionChanged` arrives, as before.

## 5. Frontend (Next.js 16, React 19, npm)

| Piece | File |
|-------|------|
| Contract both providers implement | `lib/media/classroomMedia.ts` (`ClassroomMedia`) |
| Provider selection | `hooks/useClassroomMedia.ts`; `ClassroomRoom` keys `LiveRoom` by provider |
| LiveKit implementation | `hooks/useLiveKitMedia.ts` |
| All LiveKit settings | `lib/media/livekitConfig.ts` |
| SDK lazy load | `lib/media/livekitTypes.ts` (the 0.6 MB SDK chunk is downloaded only in LiveKit mode) |
| Adaptive-stream tile observer | `lib/media/videoElementInfo.ts`, `Tile.observeVideo` |
| Telemetry | `lib/media/telemetry.ts` |
| Output routing (transport-independent) | `hooks/useAudioOutputRoute.ts` |
| Strings (fa/en) | `lib/i18n/dict/media.ts` |

UI and controls are unchanged: the LiveKit hook returns the same fields the mesh did (`localStream`, `remotes`,
`micOn`, `toggleMic`, `startScreenShare`, `collectQualitySamples`, …). Signaling members (`handleSignal`, `setSelfId`)
are no-ops for LiveKit.

Connection flow: hub `RoomState` (admitted) → `syncPeers` → token → `Room.connect` → subscribe to roster users →
publish local tracks (pre-join tracks are reused; mute state applied before publishing). One `Room` per mount, guarded by
an attempt counter; publish operations are serialized (`async-mutex`); local tracks are user-provided so muting never
stops the preview; `stopAll` disconnects, removes listeners and stops every capture.

Reconnection: LiveKit's own resume/full reconnect (`Reconnecting` → "recovering" notice). If it gives up, the hook
rejoins with a fresh token after 1 s, 3 s, 5 s, 10 s, then every 15 s, and immediately on `online`. After 3 failed
rejoins the existing "AV connection lost" notice shows. `DUPLICATE_IDENTITY` (class opened in another tab) stops
retrying with a message; `PARTICIPANT_REMOVED` / `ROOM_DELETED` leave the follow-up to the hub (kick / class end).

Remote tiles: one `MediaStream` per user (mic + camera, or mic + screen while sharing — same as the mesh, where the
shared screen replaced the camera), reused while track ids do not change. Audio still plays through the Tile's
`<audio>` element, so output routing, breakout muting and iOS behaviour are the same as before.

## 6. Media settings (`lib/media/livekitConfig.ts`)

Defaults checked in livekit-client 2.23.0 source (`room/defaults.ts`, `LocalParticipant.ts`):

| Setting | SDK default | Classroom | Why |
|---------|-------------|-----------|-----|
| Audio codec | Opus | Opus (not forced; SDK/browser default) | |
| Audio bitrate | 48 kbps ("music") | **32 kbps** mono | speech + pronunciation detail; lower on weak links |
| DTX / RED | on / on | on / on | DTX: silence costs ~nothing; RED: survives loss |
| Audio capture | EC+NS+AGC+voiceIsolation | EC+NS+AGC (pre-join track reused) | same browser-native processing as the mesh; no added DSP |
| Audio encoding priority | `high` (priority + networkPriority) | unchanged | the browser's allocator protects voice before video |
| Video codec | VP8 | VP8, backupCodec on | widest browser/hardware support |
| Simulcast | on | on: 320×180@15 150 kbps, 640×360@20 400 kbps, top ≤ 800 kbps @24 | each subscriber gets the layer it can take |
| Camera degradation | browser default | `maintain-framerate` | smooth motion over sharpness |
| Screen share | 1080p15 2.5 Mbps | ≤1080p @15, 1.5 Mbps + 720p@5 600 kbps layer, `contentHint=detail`, `maintain-resolution` | readable text, frames drop first |
| adaptiveStream | **off** | on (`pixelDensity: screen`, pause in background) | tiles get only the resolution they show; hidden/background video paused |
| dynacast | **off** | on | publishers stop encoding layers nobody watches |
| SVC (VP9/AV1) | — | not used | not verified on the class's Safari/low-end Android devices; can be trialled later with backupCodec VP8 |

Congestion: LiveKit's own congestion control and layer selection; no second bitrate controller. No DSCP/QoS settings.

Expected load, 10 participants all on camera: up to ~1.4 Mbps up per publisher (dynacast trims unused layers),
~1.5–4 Mbps down per subscriber in grid view, ~20–40 Mbps SFU egress per class. Not measured yet — see section 9.

## 7. Telemetry

Every 5 s (the room's existing quality poll), from `getRTCStatsReport()` of each local and subscribed track:
RTT, jitter, packets lost/received and loss ratio, available outgoing/incoming bitrate, audio and video codec,
selected candidate pair (local/remote type, UDP/TCP, relay protocol), frames received/dropped, fps, resolution,
simulcast layer + quality-limitation reason, the SFU's receiver report, LiveKit connection quality, reconnects and the
last disconnect reason. Classified as `healthy / degraded / poor / reconnecting / disconnected` (thresholds 2 %/250 ms/30 ms
and 8 %/500 ms/60 ms, same as the top bar). The per-peer loss/RTT samples still go to `ReportSessionQuality`
(developer quality page, peer = hub connection id). When someone reports lag: browser console →
`__classroomMedia.diagnostics()`. No media content, names or emails are collected.

## 8. Local development

```bash
# 1. .env (copy from .env.example): Media__Provider=livekit, LiveKit__ApiSecret=<openssl rand -base64 36>
# 2. start the SFU (profile is off by default)
docker compose -f docker-compose.dev.yml --profile livekit up -d livekit
# 3. backend in Docker uses LiveKit__ApiUrl=http://livekit:7880; with `dotnet run` leave LiveKit__ApiUrl empty
```

Dev config: `docker/livekit/livekit.dev.yaml` (UDP mux 7882, TCP 7881, signaling 7880, no TURN, advertises
`LIVEKIT_NODE_IP`, default 127.0.0.1; set the LAN IP to test from a phone). Never reuse the dev secret in production.

Checks: `dotnet test --filter FullyQualifiedName~LiveKit` (35 tests), `npm run smoke:livekit-unit`.

## 9. Known limitations / not yet verified

- **No real LiveKit media test has run yet** (no Docker on the dev machine). Verified: backend tests, build, a full-stack
  browser run of the legacy provider (2 and 5 people), and the LiveKit provider up to token + SDK + retry with the
  media server down. Opus negotiation, simulcast layers, adaptive stream, TURN and 5-person load still need a run
  against a real LiveKit server (the diagnostics above report all of them).
- Breakout isolation under LiveKit is enforced by the client's subscriptions (the token allows subscribing to the whole
  room). The mesh enforced it on the hub. Stronger isolation needs per-group rooms or server-side subscription
  permissions — a business-level change, not done here.
- No simulated camera/mic fallback in LiveKit mode: a device-less browser joins receive-only with a message.
- `switchDevice` exists in the media layer; the classroom UI still picks devices only in pre-join.
- Merging `feat/classroom-fixes`: its new audio-output "auto" mode lives inside `useWebRtcMesh`; port it to
  `useAudioOutputRoute` so both providers share it. Any new `webrtc.*` member its `ClassroomRoom` uses must be added to
  `ClassroomMedia` and `useLiveKitMedia`. The recorder can read `localStream` / `remotes[].stream` from either provider.
- `npm run lint` (`next lint`) does not exist in Next 16 and `eslint.config.mjs` crashes on `eslint-config-next` 16 — both
  already broken on master.
