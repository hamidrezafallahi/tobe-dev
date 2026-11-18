"use client";

import { Mutex } from "async-mutex";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import type {
  DisconnectReason,
  LocalAudioTrack,
  LocalTrack,
  LocalVideoTrack,
  Participant,
  RemoteParticipant,
  RemoteVideoTrack,
  Room,
} from "livekit-client";

import { useAudioOutputRoute } from "@hooks/useAudioOutputRoute";
import type { RoomPeer, SignalEnvelope } from "@hooks/useClassroomHub";
import { sameUserId } from "@lib/classroomMediaPermission";
import { useI18n } from "@lib/i18n/useI18n";
import {
  fetchLiveKitConnection,
  LiveKitTokenError,
  type ClassroomMedia,
  type ClassroomMediaOptions,
  type MediaRemote,
} from "@lib/media/classroomMedia";
import {
  captureAttempts,
  LIVEKIT_MEDIA,
  liveKitConnectOptions,
  liveKitPublishOptions,
  liveKitRoomOptions,
  screenCaptureConstraints,
} from "@lib/media/livekitConfig";
import { loadLiveKit, type LiveKitModule } from "@lib/media/livekitTypes";
import {
  aggregate,
  classifyHealth,
  lossPercent,
  summarizeStats,
  type ConnectionHealth,
  type InboundStats,
  type LiveKitQuality,
  type LossCounters,
  type OutboundStats,
  type TransportStats,
} from "@lib/media/telemetry";
import { VideoElementInfo } from "@lib/media/videoElementInfo";
import type { SessionQualityPeerSample } from "@lib/sessionQualityStats";

type RosterEntry = { connectionId: string; userId: number; fullName: string; hasAudio: boolean; hasVideo: boolean };

/** One remote user's LiveKit media, rebuilt from the Room after every track event. */
type RemoteView = {
  identity: string;
  stream?: MediaStream;
  /** Track ids in `stream`; the stream object is reused while they stay the same, so tiles do not re-bind. */
  signature: string;
  micLive: boolean;
  camLive: boolean;
  displayVideoSid?: string;
  observeVideo?: (el: HTMLVideoElement) => () => void;
};

/**
 * idle → connecting → connected; reconnecting while LiveKit repairs the link itself; retrying when we
 * rejoin with a fresh token; failed after several failed rejoins (still retrying); replaced when the same
 * user opened the class elsewhere; unavailable when the server says LiveKit is off; ended after leaving.
 */
type LinkState = "idle" | "connecting" | "connected" | "reconnecting" | "retrying" | "failed" | "replaced" | "unavailable" | "ended";

export type MediaDiagnostics = {
  at: string;
  provider: "livekit";
  link: LinkState;
  health: ConnectionHealth;
  localQuality: LiveKitQuality;
  reconnects: number;
  rejoins: number;
  lastDisconnectReason: string | null;
  room: string | null;
  publisher: { transport: TransportStats | null; audio: OutboundStats[]; video: OutboundStats[]; screen: OutboundStats[] };
  subscriber: {
    transport: TransportStats | null;
    participants: Array<{
      identity: string;
      userId: number;
      quality: LiveKitQuality;
      lossPct: number;
      audio: InboundStats | null;
      video: InboundStats | null;
    }>;
  };
  aggregate: { lossPct: number | null; rttMs: number | null; jitterMs: number | null };
};

declare global {
  interface Window {
    /** Support/debug: `__classroomMedia.diagnostics()` in the console when someone reports class lag. */
    __classroomMedia?: { provider: "livekit"; diagnostics: () => MediaDiagnostics | null };
  }
}

const FAILED_AFTER_REJOINS = 3;

function uidOf(p: Participant): number | null {
  const n = Number(p.attributes?.uid);
  return Number.isFinite(n) && n > 0 ? n : null;
}

/** The media bot (server playback of the class file) has no uid; the server marks it with role=media. */
function isMediaBot(p: Participant): boolean {
  return p.attributes?.role === "media";
}

function errorName(err: unknown): string {
  return err && typeof err === "object" && "name" in err ? String((err as { name: unknown }).name) : "";
}

function liveTrack(tracks: MediaStreamTrack[]): MediaStreamTrack | undefined {
  return tracks.find((t) => t.readyState === "live");
}

/**
 * LiveKit SFU media for the classroom, behind the same contract as the legacy mesh (ClassroomMedia).
 *
 * The SignalR hub stays in charge of who is in the room: its roster (syncPeers/callPeer/removePeer, already
 * filtered by admission and breakout groups) decides which LiveKit participants this browser subscribes to and
 * which tiles exist. The backend issues the LiveKit token only to admitted participants and keeps publish
 * rights in step with the teacher's grants, so the SFU enforces them as well.
 */
export function useLiveKitMedia({ sessionId }: ClassroomMediaOptions): ClassroomMedia {
  const { t } = useI18n();

  const [localStream, setLocalStream] = useState<MediaStream | null>(null);
  const [micOn, setMicOn] = useState(false);
  const [camOn, setCamOn] = useState(false);
  const [mediaError, setMediaError] = useState<string | null>(null);
  const [screenStream, setScreenStream] = useState<MediaStream | null>(null);
  const [roster, setRoster] = useState<RosterEntry[]>([]);
  const [remoteViews, setRemoteViews] = useState<Map<number, RemoteView>>(() => new Map());
  const [serverMediaStream, setServerMediaStream] = useState<MediaStream | null>(null);
  const serverMediaSigRef = useRef("");
  const [link, setLink] = useState<LinkState>("idle");
  const [health, setHealth] = useState<ConnectionHealth>("disconnected");

  const lkRef = useRef<LiveKitModule | null>(null);
  const roomRef = useRef<Room | null>(null);
  const activeRef = useRef(false);
  const attemptRef = useRef(0);
  const rejoinRef = useRef(0);
  const rejoinsTotalRef = useRef(0);
  const reconnectsRef = useRef(0);
  const retryTimerRef = useRef<number | undefined>(undefined);
  const lastDisconnectRef = useRef<string | null>(null);
  const rosterRef = useRef<RosterEntry[]>([]);
  const remoteViewsRef = useRef<Map<number, RemoteView>>(new Map());
  const desiredRef = useRef(new Map<string, boolean>());
  const localAudioRef = useRef<LocalAudioTrack | null>(null);
  const localVideoRef = useRef<LocalVideoTrack | null>(null);
  const screenRef = useRef<LocalVideoTrack | null>(null);
  const localStreamRef = useRef<MediaStream | null>(null);
  const canAudioRef = useRef(false);
  const canVideoRef = useRef(false);
  const micOnRef = useRef(false);
  const camOnRef = useRef(false);
  const genRef = useRef(0);
  const startRef = useRef<{ gen: number; promise: Promise<MediaStream | null> } | null>(null);
  const opLock = useRef(new Mutex());
  const statsPrevRef = useRef(new Map<string, LossCounters>());
  const localQualityRef = useRef<LiveKitQuality>("unknown");
  const diagnosticsRef = useRef<MediaDiagnostics | null>(null);
  const linkRef = useRef<LinkState>("idle");
  const tRef = useRef(t);
  useEffect(() => {
    tRef.current = t;
  }, [t]);

  const route = useAudioOutputRoute(() => Boolean(localStreamRef.current));
  const reapplyRoute = route.reapply;

  const updateLink = useCallback((next: LinkState) => {
    linkRef.current = next;
    setLink(next);
  }, []);

  /* ── Remote side: subscriptions and tiles ─────────────────────────── */

  /**
   * Subscribe exactly to the users the hub roster shows; drop everyone else (other breakout groups, left).
   * The class file played by the media bot reaches everyone, whatever group they are in.
   */
  const applySubscriptions = useCallback(() => {
    const room = roomRef.current;
    if (!room) return;
    const allowed = new Set(rosterRef.current.map((p) => p.userId));
    for (const participant of room.remoteParticipants.values()) {
      const uid = uidOf(participant);
      const want = isMediaBot(participant) || (uid != null && allowed.has(uid));
      for (const pub of participant.trackPublications.values()) {
        if (desiredRef.current.get(pub.trackSid) === want) continue;
        desiredRef.current.set(pub.trackSid, want);
        // autoSubscribe is off: a track never wanted needs no call; one being dropped does.
        if (want || pub.isSubscribed) pub.setSubscribed(want);
      }
    }
  }, []);

  /** Rebuild the per-user media views from the Room (the SDK is the source of truth). */
  const refreshRemoteViews = useCallback(() => {
    const room = roomRef.current;
    const lk = lkRef.current;
    const prev = remoteViewsRef.current;
    const next = new Map<number, RemoteView>();
    const botTracks: MediaStreamTrack[] = [];
    if (room && lk) {
      for (const participant of room.remoteParticipants.values()) {
        if (isMediaBot(participant)) {
          for (const source of [lk.Track.Source.ScreenShare, lk.Track.Source.ScreenShareAudio]) {
            const track = participant.getTrackPublication(source)?.track?.mediaStreamTrack;
            if (track) botTracks.push(track);
          }
          continue;
        }
        const uid = uidOf(participant);
        if (uid == null) continue;
        const mic = participant.getTrackPublication(lk.Track.Source.Microphone);
        const cam = participant.getTrackPublication(lk.Track.Source.Camera);
        const screen = participant.getTrackPublication(lk.Track.Source.ScreenShare);
        // The shared screen takes the tile's video, as it did in the mesh (one video per person).
        const displayPub = screen?.track ? screen : cam?.track ? cam : undefined;
        const displayVideo = displayPub?.track as RemoteVideoTrack | undefined;
        const tracks = [mic?.track?.mediaStreamTrack, displayVideo?.mediaStreamTrack].filter(
          (x): x is MediaStreamTrack => Boolean(x)
        );
        const signature = tracks.map((x) => x.id).join(",");
        const old = prev.get(uid);
        const stream =
          old && old.signature === signature ? old.stream : tracks.length ? new MediaStream(tracks) : undefined;
        const displayVideoSid = displayPub?.trackSid;
        const observeVideo =
          old && old.displayVideoSid === displayVideoSid && old.observeVideo
            ? old.observeVideo
            : displayVideo
              ? (el: HTMLVideoElement) => {
                  const info = new VideoElementInfo(el);
                  displayVideo.observeElementInfo(info);
                  return () => displayVideo.stopObservingElementInfo(info);
                }
              : undefined;
        next.set(uid, {
          identity: participant.identity,
          stream,
          signature,
          micLive: Boolean(mic?.track) && !mic?.isMuted,
          camLive: Boolean(cam?.track || screen?.track) && !(screen?.track ? screen.isMuted : cam?.isMuted),
          displayVideoSid,
          observeVideo,
        });
      }
    }
    remoteViewsRef.current = next;
    setRemoteViews(next);
    // A new MediaStream only when the bot's tracks change, so the player is not reattached on every event.
    const signature = botTracks.map((x) => x.id).join(",");
    if (signature !== serverMediaSigRef.current) {
      serverMediaSigRef.current = signature;
      setServerMediaStream(botTracks.length ? new MediaStream(botTracks) : null);
    }
  }, []);

  /* ── Local side: publish what the classroom allows ───────────────── */

  const ensurePublished = useCallback(
    async (lk: LiveKitModule, room: Room, track: LocalTrack | null, want: boolean, kind: "microphone" | "camera" | "screen") => {
      const options = liveKitPublishOptions(lk, kind);
      const lp = room.localParticipant;
      const pub = lp.getTrackPublication(options.source);
      if (pub?.track && (!want || pub.track !== track)) {
        await lp.unpublishTrack(pub.track, false);
      }
      if (want && track && lp.getTrackPublication(options.source)?.track !== track) {
        await lp.publishTrack(track, options);
      }
    },
    []
  );

  /**
   * Apply mute state first (so nothing is sent before it is allowed), then publish/unpublish to match.
   * Serialized: quick toggles and permission changes cannot interleave publish calls.
   */
  const syncPublications = useCallback(
    () =>
      opLock.current.runExclusive(async () => {
        const audio = localAudioRef.current;
        const video = localVideoRef.current;
        const wantAudio = Boolean(audio && canAudioRef.current);
        const wantVideo = Boolean(video && canVideoRef.current);
        if (audio) {
          if (wantAudio && micOnRef.current) await audio.unmute();
          else await audio.mute();
        }
        if (video) {
          if (wantVideo && camOnRef.current) await video.unmute();
          else await video.mute();
        }
        const lk = lkRef.current;
        const room = roomRef.current;
        if (!lk || !room || room.state !== lk.ConnectionState.Connected) return;
        try {
          await ensurePublished(lk, room, audio, wantAudio, "microphone");
          await ensurePublished(lk, room, video, wantVideo, "camera");
          await ensurePublished(lk, room, screenRef.current, Boolean(screenRef.current), "screen");
        } catch (err) {
          // Usually a permission the server has not granted (yet); the next grant syncs again.
          console.warn("[livekit] publish sync failed", err);
        }
      }),
    [ensurePublished]
  );

  /* ── Connection lifecycle ─────────────────────────────────────────── */

  const clearRetry = useCallback(() => {
    window.clearTimeout(retryTimerRef.current);
    retryTimerRef.current = undefined;
  }, []);

  const disposeRoom = useCallback((room: Room | null) => {
    if (!room) return;
    if (roomRef.current === room) roomRef.current = null;
    room.removeAllListeners();
    void room.disconnect(false).catch(() => undefined);
    desiredRef.current.clear();
    statsPrevRef.current.clear();
    serverMediaSigRef.current = "";
    setServerMediaStream(null);
  }, []);

  const connectRef = useRef<() => Promise<void>>(async () => undefined);

  const scheduleRejoin = useCallback(() => {
    if (!activeRef.current) return;
    clearRetry();
    const delays = LIVEKIT_MEDIA.rejoinDelaysMs;
    const delay = delays[Math.min(rejoinRef.current, delays.length - 1)];
    rejoinRef.current += 1;
    rejoinsTotalRef.current += 1;
    updateLink(rejoinRef.current > FAILED_AFTER_REJOINS ? "failed" : "retrying");
    retryTimerRef.current = window.setTimeout(() => void connectRef.current(), delay);
  }, [clearRetry, updateLink]);

  const wireRoom = useCallback(
    (lk: LiveKitModule, room: Room) => {
      const E = lk.RoomEvent;
      const onTracks = () => {
        if (roomRef.current !== room) return;
        applySubscriptions();
        refreshRemoteViews();
      };
      room
        .on(E.ParticipantConnected, onTracks)
        .on(E.ParticipantDisconnected, (p: RemoteParticipant) => {
          statsPrevRef.current.delete(p.identity);
          onTracks();
        })
        .on(E.ParticipantAttributesChanged, onTracks)
        .on(E.TrackPublished, onTracks)
        .on(E.TrackUnpublished, (pub) => {
          desiredRef.current.delete(pub.trackSid);
          onTracks();
        })
        .on(E.TrackSubscribed, onTracks)
        .on(E.TrackUnsubscribed, onTracks)
        .on(E.TrackMuted, onTracks)
        .on(E.TrackUnmuted, onTracks)
        .on(E.ConnectionQualityChanged, (quality, participant) => {
          if (participant.isLocal) localQualityRef.current = quality as LiveKitQuality;
        })
        .on(E.Reconnecting, () => {
          if (roomRef.current !== room) return;
          reconnectsRef.current += 1;
          console.info("[livekit] media link lost, reconnecting");
          updateLink("reconnecting");
          setHealth("reconnecting");
        })
        .on(E.SignalReconnecting, () => {
          if (roomRef.current !== room) return;
          updateLink("reconnecting");
          setHealth("reconnecting");
        })
        .on(E.Reconnected, () => {
          if (roomRef.current !== room) return;
          console.info("[livekit] media link restored");
          updateLink("connected");
          onTracks();
          void syncPublications();
        })
        .on(E.Disconnected, (reason?: DisconnectReason) => {
          if (roomRef.current !== room) return;
          // A connect that never completed is handled (and retried) by connect() itself.
          if (linkRef.current !== "connected" && linkRef.current !== "reconnecting") return;
          const name = reason == null ? "UNKNOWN" : (lk.DisconnectReason[reason] ?? String(reason));
          lastDisconnectRef.current = name;
          console.info("[livekit] disconnected:", name);
          disposeRoom(room);
          refreshRemoteViews();
          setHealth("disconnected");
          if (!activeRef.current || reason === lk.DisconnectReason.CLIENT_INITIATED) {
            updateLink("ended");
          } else if (reason === lk.DisconnectReason.DUPLICATE_IDENTITY) {
            // Same user joined from another tab/device: that one keeps the media.
            activeRef.current = false;
            updateLink("replaced");
            setMediaError(tRef.current("media.movedToOtherTab"));
          } else if (
            reason === lk.DisconnectReason.PARTICIPANT_REMOVED ||
            reason === lk.DisconnectReason.ROOM_DELETED
          ) {
            // Kicked or class closed: the hub delivers the matching event and the room page leaves.
            updateLink("ended");
          } else {
            scheduleRejoin();
          }
        });
    },
    [applySubscriptions, disposeRoom, refreshRemoteViews, scheduleRejoin, syncPublications, updateLink]
  );

  const connect = useCallback(async () => {
    if (!activeRef.current) return;
    const attempt = ++attemptRef.current;
    clearRetry();
    if (rejoinRef.current === 0) updateLink("connecting");
    let room: Room | null = null;
    try {
      const lk = await loadLiveKit();
      lkRef.current = lk;
      const conn = await fetchLiveKitConnection(sessionId);
      if (attempt !== attemptRef.current || !activeRef.current) return;
      room = new lk.Room(liveKitRoomOptions(lk));
      roomRef.current = room;
      wireRoom(lk, room);
      await room.connect(conn.serverUrl, conn.token, liveKitConnectOptions());
      if (attempt !== attemptRef.current || !activeRef.current) {
        disposeRoom(room);
        return;
      }
      rejoinRef.current = 0;
      localQualityRef.current = "unknown";
      updateLink("connected");
      setHealth("healthy");
      applySubscriptions();
      refreshRemoteViews();
      await syncPublications();
    } catch (err) {
      if (attempt !== attemptRef.current) return;
      disposeRoom(room);
      if (err instanceof LiveKitTokenError && err.status === 409) {
        // Provider switched off on the server while this page was open.
        activeRef.current = false;
        updateLink("unavailable");
        setMediaError(tRef.current("media.notEnabled"));
        return;
      }
      console.warn("[livekit] connect failed", err);
      scheduleRejoin();
    }
  }, [applySubscriptions, clearRetry, disposeRoom, refreshRemoteViews, scheduleRejoin, sessionId, syncPublications, updateLink, wireRoom]);

  useEffect(() => {
    connectRef.current = connect;
  }, [connect]);

  /** Start (once) when the hub says this user is admitted; later roster updates only adjust subscriptions. */
  const activate = useCallback(() => {
    if (activeRef.current) return;
    activeRef.current = true;
    rejoinRef.current = 0;
    void connectRef.current();
  }, []);

  // A dropped network comes back: rejoin now instead of waiting for the next retry.
  useEffect(() => {
    const onOnline = () => {
      if (activeRef.current && !roomRef.current) {
        clearRetry();
        void connectRef.current();
      }
    };
    window.addEventListener("online", onOnline);
    return () => window.removeEventListener("online", onOnline);
  }, [clearRetry]);

  /* ── Roster from the hub ──────────────────────────────────────────── */

  const setRosterBoth = useCallback(
    (next: RosterEntry[]) => {
      rosterRef.current = next;
      setRoster(next);
      applySubscriptions();
    },
    [applySubscriptions]
  );

  const syncPeers = useCallback<ClassroomMedia["syncPeers"]>(
    (peers) => {
      setRosterBoth(
        peers.map((p) => ({
          connectionId: p.connectionId,
          userId: p.userId,
          fullName: p.fullName,
          hasAudio: Boolean(p.hasAudio),
          hasVideo: Boolean(p.hasVideo),
        }))
      );
      activate();
    },
    [activate, setRosterBoth]
  );

  const callPeer = useCallback(
    async (peer: RoomPeer) => {
      const rest = rosterRef.current.filter((p) => p.connectionId !== peer.connectionId && !sameUserId(p.userId, peer.userId));
      setRosterBoth([
        ...rest,
        {
          connectionId: peer.connectionId,
          userId: peer.userId,
          fullName: peer.fullName,
          hasAudio: Boolean(peer.hasAudio),
          hasVideo: Boolean(peer.hasVideo),
        },
      ]);
    },
    [setRosterBoth]
  );

  const removePeer = useCallback(
    (connectionId: string, userId?: number) => {
      setRosterBoth(
        rosterRef.current.filter(
          (p) => !(connectionId && p.connectionId === connectionId) && !(userId != null && sameUserId(p.userId, userId))
        )
      );
    },
    [setRosterBoth]
  );

  const setPeerMediaByUserId = useCallback(
    (userId: number, audioEnabled: boolean, videoEnabled?: boolean) => {
      setRosterBoth(
        rosterRef.current.map((p) =>
          p.userId === userId ? { ...p, hasAudio: audioEnabled, hasVideo: videoEnabled ?? p.hasVideo } : p
        )
      );
    },
    [setRosterBoth]
  );

  /* ── Local media ──────────────────────────────────────────────────── */

  const setLocal = useCallback((audio: LocalAudioTrack | null, video: LocalVideoTrack | null) => {
    localAudioRef.current = audio;
    localVideoRef.current = video;
    const tracks = [audio?.mediaStreamTrack, video?.mediaStreamTrack].filter((x): x is MediaStreamTrack => Boolean(x));
    const stream = tracks.length ? new MediaStream(tracks) : null;
    localStreamRef.current = stream;
    setLocalStream(stream);
  }, []);

  const doStartLocalMedia = useCallback(
    async (preflight?: MediaStream | null): Promise<MediaStream | null> => {
      const gen = genRef.current;
      if (localAudioRef.current || localVideoRef.current) {
        reapplyRoute();
        await syncPublications();
        return localStreamRef.current;
      }
      const lk = await loadLiveKit();
      lkRef.current = lk;
      if (gen !== genRef.current) return null;

      let stream: MediaStream | null = null;
      if (preflight?.getTracks().some((x) => x.readyState === "live")) {
        stream = preflight;
      } else {
        setMediaError(null);
        let lastError: unknown = null;
        for (const constraints of captureAttempts()) {
          try {
            stream = await navigator.mediaDevices.getUserMedia(constraints);
            break;
          } catch (err) {
            lastError = err;
          }
        }
        if (!stream) {
          const name = errorName(lastError);
          setMediaError(
            tRef.current(
              name === "NotAllowedError" || name === "PermissionDeniedError"
                ? "media.permissionDenied"
                : name === "NotFoundError" || name === "DevicesNotFoundError" || name === "NotReadableError" || !lastError
                  ? "media.noDevice"
                  : "media.deviceUnavailable"
            )
          );
          micOnRef.current = false;
          camOnRef.current = false;
          setMicOn(false);
          setCamOn(false);
          return null;
        }
      }
      if (gen !== genRef.current) {
        if (stream !== preflight) stream.getTracks().forEach((x) => x.stop());
        return null;
      }

      const a = liveTrack(stream.getAudioTracks());
      const v = liveTrack(stream.getVideoTracks());
      micOnRef.current = canAudioRef.current && Boolean(a);
      camOnRef.current = canVideoRef.current && Boolean(v);
      setMicOn(micOnRef.current);
      setCamOn(camOnRef.current);
      setLocal(a ? new lk.LocalAudioTrack(a, undefined, true) : null, v ? new lk.LocalVideoTrack(v, undefined, true) : null);
      if (a && !v) setMediaError(tRef.current("media.micOnly"));
      if (!a && !v) setMediaError(tRef.current("media.deviceUnavailable"));
      reapplyRoute();
      await syncPublications();
      return localStreamRef.current;
    },
    [reapplyRoute, setLocal, syncPublications]
  );

  /** Single flight: React StrictMode and the room's two start effects may call this together. */
  const startLocalMedia = useCallback(
    (preflight?: MediaStream | null) => {
      const running = startRef.current;
      if (running && running.gen === genRef.current) return running.promise;
      const promise = doStartLocalMedia(preflight).finally(() => {
        if (startRef.current?.promise === promise) startRef.current = null;
      });
      startRef.current = { gen: genRef.current, promise };
      return promise;
    },
    [doStartLocalMedia]
  );

  const setMicEnabled = useCallback(
    (enabled: boolean) => {
      if (enabled && !canAudioRef.current) return;
      micOnRef.current = enabled;
      setMicOn(enabled);
      void syncPublications();
    },
    [syncPublications]
  );

  const setCamEnabled = useCallback(
    (enabled: boolean) => {
      if (enabled && !canVideoRef.current) return;
      camOnRef.current = enabled;
      setCamOn(enabled);
      void syncPublications();
    },
    [syncPublications]
  );

  const setPublishPermission = useCallback(
    (audio: boolean, video: boolean) => {
      canAudioRef.current = audio;
      canVideoRef.current = video;
      if (!audio) {
        micOnRef.current = false;
        setMicOn(false);
      }
      if (!video) {
        camOnRef.current = false;
        setCamOn(false);
      }
      void syncPublications();
    },
    [syncPublications]
  );

  const toggleMic = useCallback(() => setMicEnabled(!micOnRef.current), [setMicEnabled]);
  const toggleCam = useCallback(() => setCamEnabled(!camOnRef.current), [setCamEnabled]);

  /** Swap the microphone or camera mid-class; the published track keeps its slot (no renegotiation). */
  const switchDevice = useCallback(
    async (kind: "audioinput" | "videoinput", deviceId: string) => {
      const lk = lkRef.current;
      if (!lk) return false;
      const audio = kind === "audioinput";
      const current = audio ? localAudioRef.current : localVideoRef.current;
      let fresh: MediaStreamTrack | undefined;
      try {
        const media = await navigator.mediaDevices.getUserMedia(
          audio
            ? { audio: { ...LIVEKIT_MEDIA.audio.capture, deviceId: { exact: deviceId } }, video: false }
            : {
                audio: false,
                video: {
                  deviceId: { exact: deviceId },
                  width: { ideal: LIVEKIT_MEDIA.camera.capture.width },
                  height: { ideal: LIVEKIT_MEDIA.camera.capture.height },
                  frameRate: { ideal: LIVEKIT_MEDIA.camera.capture.frameRate },
                },
              }
        );
        fresh = media.getTracks()[0];
      } catch {
        return false;
      }
      if (!fresh) return false;
      return opLock.current.runExclusive(async () => {
        const old = current?.mediaStreamTrack;
        const published = Boolean(current && roomRef.current?.localParticipant.getTrackPublications().some((p) => p.track === current));
        if (current && published) {
          // Keeps mute state and the publication; the classroom owns (and stops) the old capture.
          await current.replaceTrack(fresh, true);
          fresh.enabled = audio ? canAudioRef.current && micOnRef.current : canVideoRef.current && camOnRef.current;
          setLocal(localAudioRef.current, localVideoRef.current);
        } else if (audio) {
          setLocal(new lk.LocalAudioTrack(fresh, undefined, true), localVideoRef.current);
        } else {
          setLocal(localAudioRef.current, new lk.LocalVideoTrack(fresh, undefined, true));
        }
        old?.stop();
        return true;
      }).then(async (ok) => {
        await syncPublications();
        return ok;
      });
    },
    [setLocal, syncPublications]
  );

  /* ── Screen share ─────────────────────────────────────────────────── */

  const stopScreenShare = useCallback(async () => {
    const screen = screenRef.current;
    screenRef.current = null;
    setScreenStream(null);
    await syncPublications();
    screen?.stop();
  }, [syncPublications]);

  const startScreenShare = useCallback(async (): Promise<boolean> => {
    if (typeof navigator === "undefined" || !navigator.mediaDevices?.getDisplayMedia) {
      setMediaError(tRef.current("media.screenUnsupported"));
      return false;
    }
    const lk = lkRef.current ?? (await loadLiveKit());
    lkRef.current = lk;
    let stream: MediaStream;
    try {
      stream = await navigator.mediaDevices.getDisplayMedia(screenCaptureConstraints());
    } catch {
      return false;
    }
    const raw = stream.getVideoTracks()[0];
    if (!raw) return false;
    try {
      raw.contentHint = LIVEKIT_MEDIA.screen.contentHint;
    } catch {
      /* optional */
    }
    const screen = new lk.LocalVideoTrack(raw, undefined, true);
    screenRef.current = screen;
    setScreenStream(stream);
    raw.addEventListener("ended", () => {
      if (screenRef.current === screen) void stopScreenShare();
    });
    await syncPublications();
    const room = roomRef.current;
    if (room && room.localParticipant.getTrackPublication(lk.Track.Source.ScreenShare)?.track !== screen) {
      // Not published (no right to share, or not connected): do not pretend to share.
      setMediaError(tRef.current("media.screenFailed"));
      await stopScreenShare();
      return false;
    }
    return true;
  }, [stopScreenShare, syncPublications]);

  /* ── Teardown ─────────────────────────────────────────────────────── */

  const stopAll = useCallback(() => {
    activeRef.current = false;
    genRef.current += 1;
    attemptRef.current += 1;
    window.clearTimeout(retryTimerRef.current);
    disposeRoom(roomRef.current);
    screenRef.current?.stop();
    screenRef.current = null;
    localAudioRef.current?.stop();
    localVideoRef.current?.stop();
    localStreamRef.current?.getTracks().forEach((x) => x.stop());
    localAudioRef.current = null;
    localVideoRef.current = null;
    localStreamRef.current = null;
    rosterRef.current = [];
    remoteViewsRef.current = new Map();
    setScreenStream(null);
    setLocalStream(null);
    setRoster([]);
    setRemoteViews(new Map());
    linkRef.current = "ended";
    setLink("ended");
    setHealth("disconnected");
  }, [disposeRoom]);

  useEffect(() => () => stopAll(), [stopAll]);

  /* ── Telemetry ────────────────────────────────────────────────────── */

  const collectQualitySamples = useCallback(async (): Promise<SessionQualityPeerSample[]> => {
    const lk = lkRef.current;
    const room = roomRef.current;
    if (!lk || !room || room.state !== lk.ConnectionState.Connected) return [];

    const samples: SessionQualityPeerSample[] = [];
    const participants: MediaDiagnostics["subscriber"]["participants"] = [];
    let subscriberTransport: TransportStats | null = null;
    const perPeer: Array<{ lossPct: number | null; rttMs: number | null; jitterMs: number | null }> = [];

    for (const participant of room.remoteParticipants.values()) {
      const uid = uidOf(participant);
      if (uid == null) continue;
      const counters: LossCounters = { packetsLost: 0, packetsReceived: 0 };
      let audioIn: InboundStats | null = null;
      let videoIn: InboundStats | null = null;
      let jitterMs: number | null = null;
      for (const pub of participant.trackPublications.values()) {
        if (!pub.isSubscribed || !pub.track) continue;
        const report = await pub.track.getRTCStatsReport().catch(() => undefined);
        if (!report) continue;
        const summary = summarizeStats(report);
        subscriberTransport ??= summary.transport;
        for (const s of summary.inbound) {
          counters.packetsLost += s.packetsLost;
          counters.packetsReceived += s.packetsReceived;
          if (s.jitterMs != null) jitterMs = Math.max(jitterMs ?? 0, s.jitterMs);
          if (s.kind === "audio") audioIn = s;
          else videoIn = s;
        }
      }
      const prev = statsPrevRef.current.get(participant.identity);
      statsPrevRef.current.set(participant.identity, counters);
      const lossPct = lossPercent(counters, prev);
      const rttMs = subscriberTransport?.rttMs ?? null;
      const rosterPeer = rosterRef.current.find((p) => p.userId === uid);
      samples.push({
        peerConnectionId: rosterPeer?.connectionId || participant.identity,
        peerUserId: uid,
        packetLossPercent: lossPct,
        packetsLost: counters.packetsLost,
        packetsReceived: counters.packetsReceived,
        rttMs,
      });
      perPeer.push({ lossPct, rttMs, jitterMs });
      participants.push({
        identity: participant.identity,
        userId: uid,
        quality: participant.connectionQuality as LiveKitQuality,
        lossPct,
        audio: audioIn,
        video: videoIn,
      });
    }

    const publisher: MediaDiagnostics["publisher"] = { transport: null, audio: [], video: [], screen: [] };
    for (const pub of room.localParticipant.trackPublications.values()) {
      if (!pub.track) continue;
      const report = await pub.track.getRTCStatsReport().catch(() => undefined);
      if (!report) continue;
      const summary = summarizeStats(report);
      publisher.transport ??= summary.transport;
      const bucket =
        pub.source === lk.Track.Source.ScreenShare ? publisher.screen : pub.kind === lk.Track.Kind.Audio ? publisher.audio : publisher.video;
      bucket.push(...summary.outbound);
      for (const out of summary.outbound) {
        perPeer.push({ lossPct: out.remoteLossPct, rttMs: out.remoteRttMs, jitterMs: out.remoteJitterMs });
      }
    }

    const totals = aggregate([...perPeer, { lossPct: null, rttMs: publisher.transport?.rttMs ?? null, jitterMs: null }]);
    const nextHealth = classifyHealth(
      { state: room.state, quality: localQualityRef.current, ...totals },
      LIVEKIT_MEDIA.telemetry
    );
    setHealth(nextHealth);
    diagnosticsRef.current = {
      at: new Date().toISOString(),
      provider: "livekit",
      link: linkRef.current,
      health: nextHealth,
      localQuality: localQualityRef.current,
      reconnects: reconnectsRef.current,
      rejoins: rejoinsTotalRef.current,
      lastDisconnectReason: lastDisconnectRef.current,
      room: room.name || null,
      publisher,
      subscriber: { transport: subscriberTransport, participants },
      aggregate: totals,
    };
    return samples;
  }, []);

  useEffect(() => {
    window.__classroomMedia = { provider: "livekit", diagnostics: () => diagnosticsRef.current };
    return () => {
      delete window.__classroomMedia;
    };
  }, []);

  /* ── Tiles: the hub roster, with LiveKit media where it exists ────── */

  const remotes = useMemo<MediaRemote[]>(
    () =>
      roster.map((peer) => {
        const view = remoteViews.get(peer.userId);
        const linkState =
          link === "reconnecting" || link === "retrying"
            ? "reconnecting"
            : link === "failed"
              ? "failed"
              : view
                ? "connected"
                : "connecting";
        return {
          connectionId: peer.connectionId,
          userId: peer.userId,
          userName: peer.fullName,
          stream: view?.stream,
          audioEnabled: view ? view.micLive : peer.hasAudio,
          videoEnabled: view ? view.camLive : peer.hasVideo,
          linkState,
          observeVideo: view?.observeVideo,
        };
      }),
    [link, remoteViews, roster]
  );

  const noopSignal = useCallback(async (msg: SignalEnvelope) => {
    void msg;
  }, []);
  const noopSelfId = useCallback((id: string | null) => {
    void id;
  }, []);

  return {
    localStream,
    remotes,
    micOn,
    camOn,
    audioOutputMode: route.audioOutputMode,
    speakerOn: route.audioOutputMode === "largeSpeaker" || route.audioOutputMode === "smallSpeaker",
    audioSinkId: route.audioSinkId,
    speakerHint: route.speakerHint,
    mediaError,
    usingSimulatedMedia: false,
    isRecoveringAv: link === "reconnecting" || link === "retrying",
    hasIceFailure: link === "failed",
    startLocalMedia,
    handleSignal: noopSignal,
    callPeer,
    removePeer,
    syncPeers,
    toggleMic,
    toggleCam,
    toggleSpeaker: route.toggleSpeaker,
    setSpeakerMode: route.setSpeakerMode,
    setMicEnabled,
    setCamEnabled,
    setPublishPermission,
    setPeerMediaByUserId,
    stopAll,
    setSelfId: noopSelfId,
    collectQualitySamples,
    screenStream,
    screenSharing: Boolean(screenStream),
    startScreenShare,
    stopScreenShare,
    connectionHealth: health,
    switchDevice,
    serverMediaStream,
  };
}
