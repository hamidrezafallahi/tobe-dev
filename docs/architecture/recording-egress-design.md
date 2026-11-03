# Class recording on the server (LiveKit Egress) — design

Status: **design only, not implemented.** Recording is switched off in production (`Recordings__Mode=off`, the
default): the teacher's "ضبط جلسه" button is visible but disabled, and says the server needs more CPU and RAM.
Read with [livekit-architecture.md](livekit-architecture.md).

## 1. Where recording stands today

| Mode (`Recordings__Mode`) | What happens | Server cost |
|---|---|---|
| `off` (default) | Button disabled with the reason; `POST /LiveSessions/{id}/recordings` answers 409. | none |
| `browser` | The teacher's browser records the class tab and uploads 4-second parts (`hooks/useClassRecorder.ts`). Sound is mixed in the browser from the teacher's mic, every participant's stream and the class media. Chrome/Edge on a computer only (phones cannot capture the screen). | disk only |
| `egress` (this design) | LiveKit records the room on the server. Works whatever device the teacher uses, keeps recording if the teacher leaves. | **~3–4 vCPU + 2–4 GB RAM per class being recorded** (section 6) |

### What stops a recording today (all modes that exist)

| Event | Result |
|---|---|
| Teacher presses stop | Last part sent, recording finished (Available). |
| Teacher leaves with the leave button | `leave()` stops the recorder first — same as stop. |
| Teacher closes the tab / navigates away | `pagehide` sends `finish` with `keepalive`, so the server ends it at once with what arrived. |
| Browser crash, laptop sleeps, connection lost | No part for 3 minutes (`LiveSessionAutoClose.RecorderSilence`; the browser retries a part for ~2 min) → the minute sweep ends it with what arrived and tells the room (`RecordingChanged`), so students stop seeing "recording". |
| Teacher starts a new recording | The open one is ended first. |
| Class closed by the teacher, or auto-closed 15 min after its end | Open recording ended with what arrived. |

A browser recording cannot continue after the teacher's page is gone — the page is the recorder. Recording
"until the end of the class" needs the recorder to be on the server: that is Egress.

## 2. Prerequisite: classes must run on LiveKit

Egress records **LiveKit rooms**. With the legacy mesh (`Media__Provider=legacy`, today's production setting)
audio and video go browser-to-browser and never pass through a server, so there is nothing to record. Order:

1. Turn LiveKit on (tobe-prod: `LIVEKIT_ENABLED=true`, `MEDIA_PROVIDER=livekit`, runbook
   `docs/operations/livekit-deployment.md`) and run classes on it for a while.
2. Add Redis + Egress (section 5), then `Recordings__Mode=egress`.

LiveKit is implemented **once** in the code (`hooks/useLiveKitMedia.ts`, `Application/Common/LiveKit/*`,
`Infrastructure/Services/LiveKit/*`, `LiveSessionMediaController`) next to the older mesh (`hooks/useWebRtcMesh.ts`);
`Media__Provider` picks one of the two per visit. The production deployment for it is prepared and inactive in
tobe-prod (`docker-compose.livekit.yml`, loaded only when `LIVEKIT_ENABLED=true`).

## 3. Lifecycle ("standard scenario")

```
teacher: ضبط جلسه ─▶ POST /LiveSessions/{id}/recordings ─▶ backend: mode egress?
                                                             ├─ StartRoomCompositeEgress(room, layout, file → /recordings/{session}/{guid}.mp4)
                                                             ├─ SessionRecording(Pending, EgressId) + LiveSession.StartRecording
                                                             └─ RecordingChanged → everyone sees the red mark
LiveKit egress ── webhook egress_started / egress_updated / egress_ended ─▶ POST /api/LiveKit/webhook (signed JWT)
                                                             └─ egress_ended: size, duration, status → SessionRecording.Finish / FinishAbandoned
```

The recording belongs to the **class**, not to the teacher's browser:

| Event | Egress mode behaviour |
|---|---|
| Teacher presses stop (or a director, from the dashboard) | `StopEgress(egressId)`; the file is complete when `egress_ended` arrives. |
| Teacher leaves, closes the tab, loses the connection, switches phone | **Recording continues.** The red mark stays on for everyone, because it is true. The teacher sees it again on rejoining and can stop it. |
| Class closed by the teacher | `StopEgress` before `DeleteRoom`. |
| Class time over (auto-close sweep, end + 15 min) | `StopEgress`, then close — so a forgotten recording ends with the class at the latest. |
| Nobody left in the room for 10 minutes | Sweep calls `StopEgress` (a teacher who forgot and everyone left early does not record an empty room until the end). |
| Hard cap: 4 hours or 8 GB (`SessionRecording.MaxDurationSeconds/MaxSizeBytes`) | Sweep calls `StopEgress`. |
| Egress fails (crash, out of CPU, disk full) | `egress_ended` with an error → Finish with what was written (or Failed); the room is told; the teacher sees "ضبط قطع شد". |
| API restarts mid-recording | On start, Pending recordings with an `EgressId` are reconciled with `ListEgress` (still running → keep; ended → finish). |
| Webhook lost | The minute sweep also asks `ListEgress` for Pending recordings older than 2 minutes without an update. |

## 4. Backend changes

| Piece | Change |
|---|---|
| `RecordingOptions` | Add `Egress = "egress"`; `Current` returns it only when LiveKit is the active provider, otherwise `off` (logged). |
| `SessionRecording` | Add `EgressId` (nullable, indexed); migration. `MimeType` `video/mp4`. |
| `ILiveKitEgressService` (Infrastructure) | Twirp `livekit.Egress/StartRoomCompositeEgress`, `StopEgress`, `ListEgress`, signed like the existing RoomService client. |
| `StartRecordingFileCommandHandler` | In egress mode: start egress instead of creating an upload file; chunk endpoint answers 409. |
| `FinishRecordingFileCommandHandler` | In egress mode: `StopEgress`, return Pending until the webhook finishes it. |
| `POST /api/LiveKit/webhook` | Verify the `Authorization` JWT (API key/secret, body SHA-256), handle `egress_*`, idempotent. |
| `LiveSessionAutoClose` | Stop egress before closing; empty-room and hard-cap rules; reconcile. |
| Close / auto-close | `StopEgress` before `DeleteRoom`. |

Files are written by the Egress container into the **same recordings volume** the API already streams from
(`Recordings__Directory`), so the dashboard page, access checks, range streaming and delete stay as they are.

## 5. What the recording shows

LiveKit's built-in layouts (`grid`, `speaker`) show cameras, screen share and mix **everyone's audio** — but the
whiteboard, the shared file and the agenda are not LiveKit tracks (they travel over SignalR), so they would be
missing. Two steps:

1. **First release:** built-in `speaker` layout. Voices of all participants + cameras + screen share.
2. **Then:** a custom template page (`/classroom/recorder`, `customBaseUrl`): joins as a hidden, receive-only
   "recorder" participant (LiveKit subscribe-only token + a SignalR connection that is not shown in the roster),
   renders the stage like the teacher's screen — board, shared media (its sound is captured by Egress from the
   page), tiles — and calls `START_RECORDING` when ready. Same components as the room, no controls.

## 6. Resources ("CPU and RAM")

Room composite Egress runs headless Chrome + GStreamer and encodes H.264 in real time:

- **~3–4 vCPU and 2–4 GB RAM per class being recorded at the same time** (720p30). LiveKit's Egress refuses a
  request when its CPU budget is used up (`cpu_cost.room_composite_cpu_cost`, default 3 CPUs), so an undersized host
  fails the recording instead of degrading the live class — but on the same host it competes with the SFU and API.
- Recommended: a separate small VM for Egress (4 vCPU / 8 GB for one recording at a time, 8 vCPU / 16 GB for two),
  or enlarge the current server by that much per simultaneous recording.
- Redis (small, ~100 MB) is required between LiveKit server and Egress.
- Disk: 720p30 at ~3 Mbps ≈ **1.4 GB per hour** of class. A 90-minute class ≈ 2 GB.
- Chrome needs `shm_size: 1gb` (or `--disable-dev-shm-usage`) and `cap_add: SYS_ADMIN` for its sandbox.

Numbers are from LiveKit's Egress documentation and must be confirmed with a load test on the real host.

## 7. Turning it on

1. Add the CPU/RAM (or the Egress VM) — section 6.
2. LiveKit live for classes (section 2).
3. tobe-prod: `redis` + `livekit/egress` (pinned version and digest) in `docker-compose.livekit.yml`, `redis:` in
   `livekit.prod.yaml`, egress `ws_url`/`api_key`/`api_secret`, output volume = recordings volume, webhook URL
   `https://<api>/api/LiveKit/webhook` in `livekit.prod.yaml`.
4. Implement sections 4–5 (tests: webhook signature, lifecycle table, reconcile).
5. `Recordings__Mode=egress` → the button turns on by itself (the client reads `recordingMode` from the room state).

## 8. Class media and LiveKit

Shared audio/video is a file every student's browser plays itself, in step with the teacher. What keeps it free of
errors on phones (implemented, `components/classroom/SyncedMedia.tsx`):

- the server makes an H.264/AAC MP4 copy of every upload that plays everywhere (ffmpeg, `LibraryPlaybackHostedService`);
- a file whose conversion failed cannot be played for the class (only the teacher is told why);
- while a copy is being made, students see "being prepared" and the player starts by itself when it is ready;
- a browser that blocks sound without a tap gets a "شنیدن/دیدن فایل استاد" button instead of a silent player;
- a dropped connection or a busy server reloads quietly (1→15 s, unlimited) and resumes where the class is;
- late joiners, reloads and students left behind by buffering are moved to the teacher's moment
  (the server advances the position while playing; a seek keeps play/pause).

With LiveKit on, two further options exist; neither is needed for the cases above:

| Option | How | For | Against |
|---|---|---|---|
| Teacher publishes the file as a track | `captureStream()` of the teacher's player → `publishTrack` (screen-share source) | Students receive it like a voice — no download, no format/autoplay differences; Egress records it with no custom template | Re-encoded at the teacher's upload speed; Chrome/Edge/Firefox teacher only; not with the mesh (N uploads) |
| LiveKit Ingress (URL input) | Server pulls the MP4 and publishes it into the room | No teacher bandwidth; one copy for all | Another transcoding service (CPU); pause/seek = stop and restart at an offset |

Recommendation: keep file playback as the default; add "publish as a track" as the fallback for a file that will
not convert, once LiveKit is live.
