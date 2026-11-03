"use client";

import {
  useCallback,
  useEffect,
  useRef,
  useState,
} from 'react';

import type {
  RoomPeer,
  SignalEnvelope,
} from '@hooks/useClassroomHub';
import type { AudioOutputMode } from '@lib/audioOutputRoute';
import {
  applyPreferredAudioSession,
  findSenderForKind,
  mergeIncomingTrack,
  nudgeMobileAudioRoute,
  resolveAudioSinkId,
  supportsAudioSession,
  unlockClassroomAudio,
} from '@lib/classroomAudio';
import { sameUserId } from "@lib/classroomMediaPermission";
import {
  canAttemptIceRestart,
  ICE_DISCONNECT_GRACE_MS,
  shouldRunIceRestartAfterGrace,
} from '@lib/iceRestartPolicy';
import {
  buildPeerQualitySample,
  extractInboundCounters,
  type RtpCounters,
  type SessionQualityPeerSample,
} from '@lib/sessionQualityStats';

const ICE_SERVERS: RTCIceServer[] = [
  { urls: "stun:stun.l.google.com:19302" },
  { urls: "stun:stun1.l.google.com:19302" },
];

const MAX_PEERS = 12; // teacher + students; room cap is typically 10

/**
 * Always attach local tracks so the SDP has sendrecv m-lines. Permission and
 * dock toggles are enforced with track.enabled — skipping attach until grant
 * leaves recvonly m-lines and later renegotiation often fails (Safari/glare).
 */
async function attachLocalTracks(
  pc: RTCPeerConnection,
  local: MediaStream | null,
  screenTrack?: MediaStreamTrack | null
) {
  if (!local) return;
  for (const localTrack of local.getTracks()) {
    // While screen sharing, the video sender carries the screen instead of the camera.
    const track = localTrack.kind === "video" && screenTrack && screenTrack.readyState === "live" ? screenTrack : localTrack;
    const sender = findSenderForKind(pc, track.kind);
    if (sender) {
      if (sender.track?.id !== track.id) {
        await sender.replaceTrack(track);
      }
    } else {
      pc.addTrack(track, local);
    }
  }
}

function applyTrackEnabled(
  local: MediaStream | null,
  canAudio: boolean,
  canVideo: boolean,
  micOn: boolean,
  camOn: boolean
) {
  local?.getAudioTracks().forEach((t) => {
    t.enabled = canAudio && micOn;
  });
  local?.getVideoTracks().forEach((t) => {
    t.enabled = canVideo && camOn;
  });
}

export type PeerLinkState = "connecting" | "connected" | "reconnecting" | "failed";

export type RemotePeer = {
  connectionId: string;
  userId: number;
  userName: string;
  stream?: MediaStream;
  audioEnabled: boolean;
  videoEnabled: boolean;
  /** P070 — AV link health for reconnect UX */
  linkState: PeerLinkState;
};

type UseWebRtcMeshOptions = {
  selfConnectionId: string | null;
  sendSignal: (
    targetConnectionId: string,
    payload: SignalEnvelope["payload"]
  ) => void | Promise<void>;
  iceServers?: RTCIceServer[];
};

function mediaConstraints(): MediaStreamConstraints {
  return {
    audio: {
      echoCancellation: true,
      noiseSuppression: true,
      autoGainControl: true,
      channelCount: 1,
    },
    video: {
      width: { ideal: 1280 },
      height: { ideal: 720 },
      frameRate: { ideal: 24, max: 30 },
      facingMode: "user",
    },
  };
}

function errorName(err: unknown): string {
  if (err && typeof err === "object" && "name" in err) {
    return String((err as { name: string }).name);
  }
  return "";
}

/** Local/dev fallback when OS has no cam/mic — still produces live A/V tracks for WebRTC. */
function createSimulatedMediaStream(label: string): MediaStream {
  const canvas = document.createElement("canvas");
  canvas.width = 640;
  canvas.height = 360;
  const ctx = canvas.getContext("2d");
  if (!ctx) throw new Error("canvas unsupported");

  let frame = 0;
  const paint = () => {
    frame += 1;
    ctx.fillStyle = "#0f172a";
    ctx.fillRect(0, 0, canvas.width, canvas.height);
    ctx.fillStyle = "#0d9488";
    ctx.beginPath();
    ctx.arc(
      320 + Math.sin(frame / 18) * 36,
      170,
      52,
      0,
      Math.PI * 2
    );
    ctx.fill();
    ctx.fillStyle = "#e2e8f0";
    ctx.font = "18px sans-serif";
    ctx.fillText(label || "شما", 20, 36);
    ctx.fillText("شبیه‌سازی — بدون دستگاه واقعی", 20, 62);
  };
  paint();
  const timer = window.setInterval(paint, 1000 / 15);
  const videoTrack = canvas.captureStream(15).getVideoTracks()[0];
  videoTrack.addEventListener("ended", () => window.clearInterval(timer));

  const AudioContextCtor =
    window.AudioContext ||
    (window as unknown as { webkitAudioContext: typeof AudioContext })
      .webkitAudioContext;
  const audioCtx = new AudioContextCtor();
  const oscillator = audioCtx.createOscillator();
  const gain = audioCtx.createGain();
  // Near-silent so peers still get an audio transceiver without noise
  gain.gain.value = 0.00001;
  oscillator.connect(gain);
  const dest = audioCtx.createMediaStreamDestination();
  gain.connect(dest);
  oscillator.frequency.value = 220;
  oscillator.start();
  const audioTrack = dest.stream.getAudioTracks()[0];
  const cleanupAudio = () => {
    try {
      oscillator.stop();
    } catch {
      // already stopped
    }
    void audioCtx.close();
  };
  audioTrack.addEventListener("ended", cleanupAudio);

  return new MediaStream([videoTrack, audioTrack]);
}

export function useWebRtcMesh({
  selfConnectionId,
  sendSignal,
  iceServers,
}: UseWebRtcMeshOptions) {
  const [localStream, setLocalStream] = useState<MediaStream | null>(null);
  const [remotes, setRemotes] = useState<RemotePeer[]>([]);
  const [micOn, setMicOn] = useState(false);
  const [camOn, setCamOn] = useState(false);
  // Every entry starts on the device default: a connected headset, otherwise the main loudspeaker.
  const [audioOutputMode, setAudioOutputMode] = useState<AudioOutputMode>("auto");
  const [audioSinkId, setAudioSinkId] = useState<string | null>(null);
  const [speakerHint, setSpeakerHint] = useState<string | null>(null);
  const [mediaError, setMediaError] = useState<string | null>(null);
  const [usingSimulatedMedia, setUsingSimulatedMedia] = useState(false);
  const audioOutputModeRef = useRef<AudioOutputMode>("auto");
  const removedPeerConnectionsRef = useRef(new Set<string>());

  const peersRef = useRef<Map<string, RTCPeerConnection>>(new Map());
  const makingOfferRef = useRef<Map<string, boolean>>(new Map());
  const ignoreOfferRef = useRef<Map<string, boolean>>(new Map());
  const politeRef = useRef<Map<string, boolean>>(new Map());
  const iceRestartAttemptsRef = useRef<Map<string, number>>(new Map());
  const iceRestartTimersRef = useRef<Map<string, number>>(new Map());
  const iceRestartInFlightRef = useRef<Set<string>>(new Set());
  const pendingNegotiateRef = useRef<Set<string>>(new Set());
  const pendingIceRef = useRef<Map<string, RTCIceCandidateInit[]>>(new Map());
  const pendingSignalsRef = useRef<SignalEnvelope[]>([]);
  const qualityPrevRef = useRef<Map<string, RtpCounters>>(new Map());
  const remotesRef = useRef<RemotePeer[]>([]);
  const attemptIceRestartRef = useRef<(peerId: string) => Promise<void>>(
    async () => undefined
  );
  const sendOfferRef = useRef<
    (peerId: string, pc: RTCPeerConnection, iceRestart?: boolean) => Promise<void>
  >(async () => undefined);
  const localStreamRef = useRef<MediaStream | null>(null);
  const selfIdRef = useRef<string | null>(selfConnectionId);
  const sendSignalRef = useRef(sendSignal);
  const iceServersRef = useRef<RTCIceServer[]>(iceServers?.length ? iceServers : ICE_SERVERS);
  const canPublishAudioRef = useRef(false);
  const canPublishVideoRef = useRef(false);
  const micOnRef = useRef(false);
  const camOnRef = useRef(false);
  const boundTracksRef = useRef(new WeakSet<MediaStreamTrack>());
  const screenTrackRef = useRef<MediaStreamTrack | null>(null);
  const [screenStream, setScreenStream] = useState<MediaStream | null>(null);

  useEffect(() => {
    selfIdRef.current = selfConnectionId;
  }, [selfConnectionId]);

  useEffect(() => {
    sendSignalRef.current = sendSignal;
  }, [sendSignal]);

  useEffect(() => {
    iceServersRef.current = iceServers?.length ? iceServers : ICE_SERVERS;
  }, [iceServers]);

  useEffect(() => {
    remotesRef.current = remotes;
  }, [remotes]);

  useEffect(() => {
    localStreamRef.current = localStream;
  }, [localStream]);

  useEffect(() => {
    micOnRef.current = micOn;
  }, [micOn]);

  useEffect(() => {
    camOnRef.current = camOn;
  }, [camOn]);

  const enforceLocalTrackEnabled = useCallback((track: MediaStreamTrack) => {
    const allow =
      track.kind === "video"
        ? canPublishVideoRef.current && camOnRef.current
        : canPublishAudioRef.current && micOnRef.current;
    if (track.enabled !== allow) {
      track.enabled = allow;
    }
  }, []);

  const bindLocalTrackLocks = useCallback(
    (stream: MediaStream | null) => {
      stream?.getTracks().forEach((track) => {
        enforceLocalTrackEnabled(track);
        if (boundTracksRef.current.has(track)) return;
        boundTracksRef.current.add(track);
        const lock = () => enforceLocalTrackEnabled(track);
        track.addEventListener("unmute", lock);
        track.addEventListener("mute", lock);
      });
    },
    [enforceLocalTrackEnabled]
  );

  const applyAudioRoute = useCallback(async (mode: AudioOutputMode) => {
    audioOutputModeRef.current = mode;
    setAudioOutputMode(mode);
    applyPreferredAudioSession(mode);
    await unlockClassroomAudio(mode);
    if (localStreamRef.current && mode !== "muted") {
      await nudgeMobileAudioRoute(mode);
    }

    const sinkId = await resolveAudioSinkId(mode);
    setAudioSinkId(sinkId);

    const canSink =
      typeof HTMLMediaElement !== "undefined" &&
      typeof (
        HTMLMediaElement.prototype as HTMLMediaElement & {
          setSinkId?: unknown;
        }
      ).setSinkId === "function";

    if (mode === "largeSpeaker" && sinkId === "" && !canSink && !supportsAudioSession()) {
      setSpeakerHint(
        "برای پخش از بلندگوی اصلی، دکمهٔ بلندگو را بعد از ورود یک‌بار بزنید یا از کنترل صوتی گوشی Speaker را روشن کنید."
      );
    } else {
      setSpeakerHint(null);
    }
  }, []);

  useEffect(() => {
    void applyAudioRoute("auto");
    // A headset plugged in or removed mid-class: the default route follows it (Android needs a nudge).
    const devices = navigator.mediaDevices;
    if (!devices?.addEventListener) return;
    let timer: number | undefined;
    const onDeviceChange = () => {
      // Debounced: a Bluetooth headset reports several changes while it connects.
      window.clearTimeout(timer);
      timer = window.setTimeout(() => {
        if (audioOutputModeRef.current === "auto") void applyAudioRoute("auto");
      }, 600);
    };
    devices.addEventListener("devicechange", onDeviceChange);
    return () => {
      window.clearTimeout(timer);
      devices.removeEventListener("devicechange", onDeviceChange);
    };
  }, [applyAudioRoute]);

  const toggleSpeaker = useCallback(() => {
    void applyAudioRoute(audioOutputModeRef.current === "largeSpeaker" ? "muted" : "largeSpeaker");
  }, [applyAudioRoute]);

  const setSpeakerMode = useCallback((mode: AudioOutputMode) => {
    void applyAudioRoute(mode);
  }, [applyAudioRoute]);

  const upsertRemote = useCallback(
    (connectionId: string, patch: Partial<RemotePeer>) => {
      if (!connectionId || removedPeerConnectionsRef.current.has(connectionId)) {
        return;
      }
      setRemotes((prev) => {
        if (removedPeerConnectionsRef.current.has(connectionId)) return prev;
        const existing = prev.find((p) => p.connectionId === connectionId);
        if (existing) {
          return prev.map((p) =>
            p.connectionId === connectionId ? { ...p, ...patch } : p
          );
        }
        if (prev.length >= MAX_PEERS) return prev;
        return [
          ...prev,
          {
            connectionId,
            userId: patch.userId ?? 0,
            userName: patch.userName || connectionId.slice(0, 6),
            stream: patch.stream,
            audioEnabled: patch.audioEnabled ?? false,
            videoEnabled: patch.videoEnabled ?? false,
            linkState: patch.linkState ?? "connecting",
          },
        ];
      });
    },
    []
  );

  const clearIceRestartTimer = useCallback((peerConnectionId: string) => {
    const timer = iceRestartTimersRef.current.get(peerConnectionId);
    if (timer !== undefined) {
      window.clearTimeout(timer);
      iceRestartTimersRef.current.delete(peerConnectionId);
    }
  }, []);

  const forgetConnection = useCallback((connectionId: string) => {
    if (!connectionId) return;
    removedPeerConnectionsRef.current.add(connectionId);
    clearIceRestartTimer(connectionId);
    peersRef.current.get(connectionId)?.close();
    peersRef.current.delete(connectionId);
    makingOfferRef.current.delete(connectionId);
    ignoreOfferRef.current.delete(connectionId);
    politeRef.current.delete(connectionId);
    iceRestartAttemptsRef.current.delete(connectionId);
    iceRestartInFlightRef.current.delete(connectionId);
    pendingNegotiateRef.current.delete(connectionId);
    pendingIceRef.current.delete(connectionId);
    qualityPrevRef.current.delete(connectionId);
  }, [clearIceRestartTimer]);

  const attemptIceRestart = useCallback(
    async (peerConnectionId: string) => {
      const pc = peersRef.current.get(peerConnectionId);
      if (!pc || pc.connectionState === "closed") return;
      if (removedPeerConnectionsRef.current.has(peerConnectionId)) return;
      if (iceRestartInFlightRef.current.has(peerConnectionId)) return;

      const attempts = iceRestartAttemptsRef.current.get(peerConnectionId) ?? 0;
      if (!canAttemptIceRestart(attempts)) {
        upsertRemote(peerConnectionId, { linkState: "failed" });
        return;
      }

      iceRestartInFlightRef.current.add(peerConnectionId);
      iceRestartAttemptsRef.current.set(peerConnectionId, attempts + 1);
      upsertRemote(peerConnectionId, { linkState: "reconnecting" });

      try {
        // Mark + renegotiate so both sides gather fresh ICE (TURN/STUN) candidates.
        pc.restartIce();
        makingOfferRef.current.set(peerConnectionId, true);
        await attachLocalTracks(pc, localStreamRef.current, screenTrackRef.current);
        const offer = await pc.createOffer({ iceRestart: true });
        await pc.setLocalDescription(offer);
        await sendSignalRef.current(peerConnectionId, {
          type: "offer",
          sdp: offer.sdp,
        });
      } catch (err) {
        console.warn("ICE restart failed", peerConnectionId, err);
      } finally {
        makingOfferRef.current.set(peerConnectionId, false);
        iceRestartInFlightRef.current.delete(peerConnectionId);
      }
    },
    [upsertRemote]
  );

  useEffect(() => {
    attemptIceRestartRef.current = attemptIceRestart;
  }, [attemptIceRestart]);

  const ensurePeer = useCallback((peerConnectionId: string) => {
    let pc = peersRef.current.get(peerConnectionId);
    if (pc) return pc;

    pc = new RTCPeerConnection({ iceServers: iceServersRef.current });
    peersRef.current.set(peerConnectionId, pc);

    // Polite peer = lexicographically greater connection id (stable glare rule)
    const selfId = selfIdRef.current || "";
    politeRef.current.set(
      peerConnectionId,
      selfId > peerConnectionId
    );

    const local = localStreamRef.current;
    if (local) {
      void attachLocalTracks(pc, local, screenTrackRef.current);
    }

    pc.onicecandidate = (ev) => {
      if (removedPeerConnectionsRef.current.has(peerConnectionId)) return;
      if (!ev.candidate) return;
      void sendSignalRef.current(peerConnectionId, {
        type: "ice-candidate",
        candidate: ev.candidate.toJSON(),
      });
    };

    pc.oniceconnectionstatechange = () => {
      console.log(
        "[webrtc] ice",
        peerConnectionId.slice(0, 6),
        pc.iceConnectionState,
        pc.connectionState
      );
    };

    pc.ontrack = (ev) => {
      const publish = () => {
        if (removedPeerConnectionsRef.current.has(peerConnectionId)) return;
        const existing = remotesRef.current.find(
          (p) => p.connectionId === peerConnectionId
        )?.stream;
        const stream = mergeIncomingTrack(existing, ev.track, ev.streams);
        upsertRemote(peerConnectionId, { stream });
      };
      publish();
      ev.track.addEventListener("unmute", publish);
      ev.track.addEventListener("mute", publish);
      ev.track.addEventListener("ended", publish);
    };

    pc.onsignalingstatechange = () => {
      if (pc.signalingState !== "stable") return;
      if (!pendingNegotiateRef.current.has(peerConnectionId)) return;
      // Already completed an offer/answer — a follow-up offer causes glare
      // and InvalidAccessError (m-line order) on Safari/Firefox.
      if (pc.remoteDescription) {
        pendingNegotiateRef.current.delete(peerConnectionId);
        return;
      }
      pendingNegotiateRef.current.delete(peerConnectionId);
      void sendOfferRef.current(peerConnectionId, pc);
    };

    pc.onconnectionstatechange = () => {
      if (removedPeerConnectionsRef.current.has(peerConnectionId)) return;
      const state = pc.connectionState;
      if (state === "closed") return;
      if (state === "connected") {
        clearIceRestartTimer(peerConnectionId);
        iceRestartAttemptsRef.current.set(peerConnectionId, 0);
        upsertRemote(peerConnectionId, { linkState: "connected" });
        return;
      }

      if (state === "connecting") {
        upsertRemote(peerConnectionId, { linkState: "connecting" });
        return;
      }

      // keep tile until UserLeft; recover short drops via ICE restart (P070)
      if (state === "disconnected") {
        upsertRemote(peerConnectionId, { linkState: "reconnecting" });
        clearIceRestartTimer(peerConnectionId);
        const timer = window.setTimeout(() => {
          iceRestartTimersRef.current.delete(peerConnectionId);
          if (removedPeerConnectionsRef.current.has(peerConnectionId)) return;
          const current = peersRef.current.get(peerConnectionId);
          if (
            current &&
            shouldRunIceRestartAfterGrace(current.connectionState)
          ) {
            void attemptIceRestartRef.current(peerConnectionId);
          }
        }, ICE_DISCONNECT_GRACE_MS);
        iceRestartTimersRef.current.set(peerConnectionId, timer);
        return;
      }

      if (state === "failed") {
        clearIceRestartTimer(peerConnectionId);
        void attemptIceRestartRef.current(peerConnectionId);
      }
    };

    return pc;
  }, [clearIceRestartTimer, upsertRemote]);

  const addLocalTracksToPeer = useCallback(async (pc: RTCPeerConnection) => {
    await attachLocalTracks(pc, localStreamRef.current, screenTrackRef.current);
  }, []);

  const flushPendingIce = useCallback(async (peerId: string, pc: RTCPeerConnection) => {
    const queued = pendingIceRef.current.get(peerId);
    if (!queued?.length || !pc.remoteDescription) return;
    pendingIceRef.current.delete(peerId);
    for (const candidate of queued) {
      try {
        await pc.addIceCandidate(candidate);
      } catch (err) {
        if (!ignoreOfferRef.current.get(peerId)) {
          console.error("ICE add failed", err);
        }
      }
    }
  }, []);

  /** Impolite peer (lexicographically smaller connection id) always initiates. */
  const shouldInitiateOffer = useCallback((peerId: string) => {
    const selfId = selfIdRef.current;
    if (!selfId) return false;
    return selfId < peerId;
  }, []);

  const queueInitialOffer = useCallback((peerId: string) => {
    if (!shouldInitiateOffer(peerId)) return;
    pendingNegotiateRef.current.add(peerId);
  }, [shouldInitiateOffer]);

  const sendOffer = useCallback(
    async (peerId: string, pc: RTCPeerConnection, iceRestart = false) => {
      if (!iceRestart && !shouldInitiateOffer(peerId)) {
        return;
      }
      if (!iceRestart && pc.remoteDescription) {
        pendingNegotiateRef.current.delete(peerId);
        return;
      }
      if (pc.signalingState !== "stable") {
        queueInitialOffer(peerId);
        return;
      }
      if (makingOfferRef.current.get(peerId)) {
        queueInitialOffer(peerId);
        return;
      }
      if (!localStreamRef.current) {
        queueInitialOffer(peerId);
        return;
      }
      makingOfferRef.current.set(peerId, true);
      try {
        await addLocalTracksToPeer(pc);
        if (pc.connectionState === "closed") return;
        if (!pc.getSenders().some((s) => s.track)) {
          queueInitialOffer(peerId);
          return;
        }
        // Lost the glare race while attaching tracks: remote offer already answered.
        if (!iceRestart && pc.remoteDescription) {
          pendingNegotiateRef.current.delete(peerId);
          return;
        }
        if (pc.signalingState !== "stable") {
          return;
        }
        const offer = iceRestart
          ? await pc.createOffer({ iceRestart: true })
          : await pc.createOffer();
        if (pc.signalingState !== "stable") {
          return;
        }
        if (!iceRestart && pc.remoteDescription) {
          pendingNegotiateRef.current.delete(peerId);
          return;
        }
        await pc.setLocalDescription(offer);
        console.log(
          "[webrtc] sent offer to",
          peerId.slice(0, 6),
          "tracks",
          pc.getSenders().map((s) => s.track?.kind || "empty").join(",")
        );
        await sendSignalRef.current(peerId, {
          type: "offer",
          sdp: offer.sdp,
        });
      } finally {
        makingOfferRef.current.set(peerId, false);
      }
    },
    [addLocalTracksToPeer, queueInitialOffer, shouldInitiateOffer]
  );

  useEffect(() => {
    sendOfferRef.current = sendOffer;
  }, [sendOffer]);

  const startLocalMedia = useCallback(async (preflightStream?: MediaStream | null) => {
    const existing = localStreamRef.current;
    if (existing?.getTracks().some((t) => t.readyState === "live")) {
      void applyAudioRoute(audioOutputModeRef.current);
      applyTrackEnabled(
        existing,
        canPublishAudioRef.current,
        canPublishVideoRef.current,
        micOnRef.current,
        camOnRef.current
      );
      bindLocalTrackLocks(existing);
      for (const [peerId, pc] of peersRef.current) {
        await attachLocalTracks(pc, existing, screenTrackRef.current);
        if (!pc.getSenders().some((s) => s.track)) {
          try {
            await sendOffer(peerId, pc);
          } catch (err) {
            console.warn("renegotiate failed", err);
          }
        }
      }
      return existing;
    }

    if (preflightStream?.getTracks().some((t) => t.readyState === "live")) {
      const stream = preflightStream;
      const hasAudio = stream.getAudioTracks().length > 0;
      const hasVideo = stream.getVideoTracks().length > 0;
      const allowAudio = canPublishAudioRef.current;
      const allowVideo = canPublishVideoRef.current;
      applyTrackEnabled(stream, allowAudio, allowVideo, allowAudio, allowVideo);
      micOnRef.current = allowAudio && hasAudio;
      camOnRef.current = allowVideo && hasVideo;
      setMicOn(allowAudio && hasAudio);
      setCamOn(allowVideo && hasVideo);
      setLocalStream(stream);
      localStreamRef.current = stream;
      bindLocalTrackLocks(stream);
      void applyAudioRoute(audioOutputModeRef.current);
      for (const [peerId, pc] of peersRef.current) {
        try {
          await sendOffer(peerId, pc);
        } catch (err) {
          console.warn("renegotiate failed", err);
        }
      }
      return stream;
    }

    setMediaError(null);
    setUsingSimulatedMedia(false);

    const attempts: MediaStreamConstraints[] = [
      mediaConstraints(),
      { audio: true, video: true },
      {
        audio: {
          echoCancellation: true,
          noiseSuppression: true,
          autoGainControl: true,
        },
        video: false,
      },
      { audio: true, video: false },
    ];

    let stream: MediaStream | null = null;
    let lastError: unknown = null;
    let simulated = false;

    for (const constraints of attempts) {
      try {
        stream = await navigator.mediaDevices.getUserMedia(constraints);
        break;
      } catch (err) {
        lastError = err;
      }
    }

    if (!stream) {
      const name = errorName(lastError);
      // Localhost still shows a permission prompt when a device exists.
      // NotFoundError = OS has no cam/mic → simulate tracks so class still works.
      if (
        name === "NotFoundError" ||
        name === "DevicesNotFoundError" ||
        name === "NotReadableError" ||
        !lastError
      ) {
        stream = createSimulatedMediaStream("شما");
        simulated = true;
        setUsingSimulatedMedia(true);
        setMediaError(
          "دستگاه واقعی پیدا نشد؛ از دوربین/میک شبیه‌سازی‌شده استفاده می‌شود. لوکال بودن مانع پرمیشن نیست — سخت‌افزار/درایور ویندوز را چک کنید."
        );
      } else if (name === "NotAllowedError" || name === "PermissionDeniedError") {
        setMediaError(
          "مجوز دوربین/میکروفون رد شد. روی قفل کنار آدرس مرورگر اجازه دهید و دوباره تلاش کنید."
        );
        setMicOn(false);
        setCamOn(false);
        return null;
      } else {
        setMediaError(
          "دسترسی به دوربین/میکروفون ممکن نشد. مجوز مرورگر و اتصال دستگاه را بررسی کنید."
        );
        setMicOn(false);
        setCamOn(false);
        return null;
      }
    }

    const hasAudio = stream.getAudioTracks().length > 0;
    const hasVideo = stream.getVideoTracks().length > 0;
    const allowAudio = canPublishAudioRef.current;
    const allowVideo = canPublishVideoRef.current;
    stream.getAudioTracks().forEach((t) => {
      t.enabled = allowAudio;
    });
    stream.getVideoTracks().forEach((t) => {
      t.enabled = allowVideo;
    });
    micOnRef.current = allowAudio && hasAudio;
    camOnRef.current = allowVideo && hasVideo;
    setMicOn(allowAudio && hasAudio);
    setCamOn(allowVideo && hasVideo);
    if (!hasVideo && !simulated) {
      setMediaError(
        "میکروفون وصل شد؛ دوربین در دسترس نیست. می‌توانید فقط با صدا در کلاس بمانید."
      );
    }
    if (!hasAudio && !hasVideo && !simulated) {
      setMediaError(
        "دسترسی به دوربین/میکروفون ممکن نشد. مجوز مرورگر و اتصال دستگاه را بررسی کنید."
      );
    }
    setLocalStream(stream);
    localStreamRef.current = stream;
    bindLocalTrackLocks(stream);

    void applyAudioRoute(audioOutputModeRef.current);

    for (const [peerId, pc] of peersRef.current) {
      try {
        await sendOffer(peerId, pc);
      } catch (err) {
        console.warn("renegotiate failed", err);
      }
    }

    return stream;
  }, [applyAudioRoute, bindLocalTrackLocks, sendOffer]);

  const callPeer = useCallback(
    async (peer: RoomPeer) => {
      if (!selfIdRef.current || peer.connectionId === selfIdRef.current) return;
      removedPeerConnectionsRef.current.delete(peer.connectionId);
      const staleIds = remotesRef.current
        .filter(
          (remote) =>
            remote.connectionId !== peer.connectionId &&
            sameUserId(remote.userId, peer.userId)
        )
        .map((remote) => remote.connectionId);
      for (const id of staleIds) forgetConnection(id);
      if (staleIds.length > 0) {
        setRemotes((prev) =>
          prev.filter((remote) => !staleIds.includes(remote.connectionId))
        );
      }
      upsertRemote(peer.connectionId, {
        userId: peer.userId,
        userName: peer.fullName,
        audioEnabled: Boolean(peer.hasAudio),
        videoEnabled: Boolean(peer.hasVideo),
      });
      const pc = ensurePeer(peer.connectionId);
      if (!localStreamRef.current) return;
      try {
        await sendOffer(peer.connectionId, pc);
      } catch (err) {
        console.warn("callPeer offer failed", err);
      }
    },
    [ensurePeer, forgetConnection, sendOffer, upsertRemote]
  );

  const handleSignal = useCallback(
    async (msg: SignalEnvelope) => {
      const peerId = msg.fromConnectionId;
      const selfId = selfIdRef.current;
      if (!peerId || peerId === selfId) return;
      if (!selfId) {
        pendingSignalsRef.current.push(msg);
        return;
      }

      const payload = msg.payload;
      if (!payload?.type) return;
      if (removedPeerConnectionsRef.current.has(peerId)) return;

      const pc = ensurePeer(peerId);
      await addLocalTracksToPeer(pc);

      const polite = politeRef.current.get(peerId) ?? false;

      try {
        if (payload.type === "offer" && payload.sdp) {
          const offerCollision =
            makingOfferRef.current.get(peerId) ||
            pc.signalingState !== "stable";

        console.log(
          "[webrtc] offer from",
          peerId.slice(0, 6),
          "state",
          pc.signalingState,
          "polite",
          polite,
          "collision",
          offerCollision
        );
          ignoreOfferRef.current.set(peerId, !polite && offerCollision);
          if (ignoreOfferRef.current.get(peerId)) {
            // Keep our in-flight offer. Do not queue another — that second
            // offer poisons DTLS (ice connected / connection connecting).
            pendingIceRef.current.delete(peerId);
            return;
          }

          if (offerCollision && polite) {
            await Promise.all([
              pc.setLocalDescription({ type: "rollback" }),
              pc.setRemoteDescription({ type: "offer", sdp: payload.sdp }),
            ]);
          } else {
            await pc.setRemoteDescription({ type: "offer", sdp: payload.sdp });
          }
          ignoreOfferRef.current.set(peerId, false);
          await flushPendingIce(peerId, pc);

          const answer = await pc.createAnswer();
          if (pc.signalingState === "have-remote-offer") {
            await pc.setLocalDescription(answer);
            console.log(
              "[webrtc] sent answer to",
              peerId.slice(0, 6),
              "tracks",
              pc.getSenders().map((s) => s.track?.kind || "empty").join(",")
            );
            await sendSignalRef.current(peerId, {
              type: "answer",
              sdp: answer.sdp,
            });
            pendingNegotiateRef.current.delete(peerId);
          }
          return;
        }

        if (payload.type === "answer" && payload.sdp) {
          if (pc.signalingState === "have-local-offer") {
            await pc.setRemoteDescription({
              type: "answer",
              sdp: payload.sdp,
            });
            ignoreOfferRef.current.set(peerId, false);
            await flushPendingIce(peerId, pc);
          }
          return;
        }

        if (payload.type === "ice-candidate" && payload.candidate) {
          if (!pc.remoteDescription) {
            const queued = pendingIceRef.current.get(peerId) ?? [];
            queued.push(payload.candidate);
            pendingIceRef.current.set(peerId, queued);
            return;
          }
          try {
            await pc.addIceCandidate(payload.candidate);
          } catch (err) {
            if (!ignoreOfferRef.current.get(peerId)) {
              console.error("ICE add failed", err);
            }
          }
        }
      } catch (err) {
        console.error("handleSignal error", err);
      }
    },
    [addLocalTracksToPeer, ensurePeer, flushPendingIce]
  );

  useEffect(() => {
    if (!selfConnectionId) return;
    selfIdRef.current = selfConnectionId;
    for (const peerId of peersRef.current.keys()) {
      politeRef.current.set(peerId, selfConnectionId > peerId);
    }
    const queued = pendingSignalsRef.current.splice(0);
    for (const msg of queued) {
      void handleSignal(msg);
    }
  }, [handleSignal, selfConnectionId]);

  const removePeer = useCallback((connectionId: string, userId?: number) => {
    const ids = new Set<string>();
    if (connectionId) ids.add(connectionId);
    for (const peer of remotesRef.current) {
      if (connectionId && peer.connectionId === connectionId) {
        ids.add(peer.connectionId);
      }
      if (userId != null && sameUserId(peer.userId, userId)) {
        ids.add(peer.connectionId);
      }
    }
    for (const id of ids) forgetConnection(id);
    setRemotes((prev) =>
      prev.filter((p) => {
        if (ids.has(p.connectionId)) return false;
        if (userId != null && sameUserId(p.userId, userId)) return false;
        return true;
      })
    );
  }, [forgetConnection]);

  /** P080 — keep mesh peers aligned with visibility (e.g. breakout groups). */
  const syncPeers = useCallback(
    (
      peers: Array<{
        connectionId: string;
        userId: number;
        fullName: string;
        hasAudio?: boolean;
        hasVideo?: boolean;
      }>
    ) => {
      const allowed = new Set(peers.map((p) => p.connectionId));
      const allowedUsers = new Set(peers.map((p) => p.userId));
      for (const id of [...peersRef.current.keys()]) {
        if (!allowed.has(id)) removePeer(id);
      }
      for (const remote of remotesRef.current) {
        if (!allowed.has(remote.connectionId) || !allowedUsers.has(remote.userId)) {
          removePeer(remote.connectionId, remote.userId);
        }
      }
      for (const peer of peers) {
        if (!peersRef.current.has(peer.connectionId)) {
          void callPeer(peer);
        }
      }
    },
    [callPeer, removePeer]
  );

  const setMicEnabled = useCallback((enabled: boolean) => {
    if (enabled && !canPublishAudioRef.current) return;
    micOnRef.current = enabled;
    localStreamRef.current?.getAudioTracks().forEach((t) => {
      t.enabled = enabled;
    });
    setMicOn(enabled);
    if (enabled && localStreamRef.current) {
      for (const [peerId, pc] of peersRef.current) {
        const hadTrack = Boolean(findSenderForKind(pc, "audio")?.track);
        void attachLocalTracks(pc, localStreamRef.current, screenTrackRef.current).then(() => {
          if (!hadTrack && shouldInitiateOffer(peerId)) void sendOffer(peerId, pc);
        });
      }
    }
  }, [sendOffer, shouldInitiateOffer]);

  const setCamEnabled = useCallback((enabled: boolean) => {
    if (enabled && !canPublishVideoRef.current) return;
    camOnRef.current = enabled;
    localStreamRef.current?.getVideoTracks().forEach((t) => {
      t.enabled = enabled;
    });
    setCamOn(enabled);
    if (enabled && localStreamRef.current) {
      for (const [peerId, pc] of peersRef.current) {
        const hadTrack = Boolean(findSenderForKind(pc, "video")?.track);
        void attachLocalTracks(pc, localStreamRef.current, screenTrackRef.current).then(() => {
          if (!hadTrack && shouldInitiateOffer(peerId)) void sendOffer(peerId, pc);
        });
      }
    }
  }, [sendOffer, shouldInitiateOffer]);

  const setPublishPermission = useCallback(
    (audio: boolean, video: boolean) => {
      canPublishAudioRef.current = audio;
      canPublishVideoRef.current = video;
      if (!audio) {
        localStreamRef.current?.getAudioTracks().forEach((t) => {
          t.enabled = false;
        });
        micOnRef.current = false;
        setMicOn(false);
      }
      if (!video) {
        localStreamRef.current?.getVideoTracks().forEach((t) => {
          t.enabled = false;
        });
        camOnRef.current = false;
        setCamOn(false);
      }
      applyTrackEnabled(
        localStreamRef.current,
        audio,
        video,
        micOnRef.current,
        camOnRef.current
      );
      bindLocalTrackLocks(localStreamRef.current);
      for (const pc of peersRef.current.values()) {
        const peerId = [...peersRef.current.entries()].find(([, peer]) => peer === pc)?.[0];
        const hadAudioTrack = Boolean(findSenderForKind(pc, "audio")?.track);
        const hadVideoTrack = Boolean(findSenderForKind(pc, "video")?.track);
        void attachLocalTracks(pc, localStreamRef.current, screenTrackRef.current).then(() => {
          if (peerId && ((!hadAudioTrack && audio) || (!hadVideoTrack && video))) {
            void sendOffer(peerId, pc, true);
          }
        });
      }
    },
    [bindLocalTrackLocks, sendOffer]
  );

  const toggleMic = useCallback(() => {
    setMicEnabled(!micOn);
  }, [micOn, setMicEnabled]);

  const toggleCam = useCallback(() => {
    setCamEnabled(!camOn);
  }, [camOn, setCamEnabled]);

  /** Swap the camera track for the screen on every peer link (no renegotiation when a video sender exists). */
  const stopScreenShare = useCallback(async () => {
    const track = screenTrackRef.current;
    screenTrackRef.current = null;
    setScreenStream(null);
    if (track && track.readyState === "live") track.stop();
    const camera = localStreamRef.current?.getVideoTracks()[0] ?? null;
    for (const pc of peersRef.current.values()) {
      const sender = findSenderForKind(pc, "video");
      if (sender) {
        try {
          await sender.replaceTrack(camera);
        } catch (err) {
          console.warn("restore camera after screen share failed", err);
        }
      }
    }
  }, []);

  const startScreenShare = useCallback(async (): Promise<boolean> => {
    if (typeof navigator === "undefined" || !navigator.mediaDevices?.getDisplayMedia) {
      setMediaError("مرورگر شما اشتراک صفحه را پشتیبانی نمی‌کند.");
      return false;
    }
    let stream: MediaStream;
    try {
      stream = await navigator.mediaDevices.getDisplayMedia({ video: { frameRate: { ideal: 15, max: 24 } }, audio: false });
    } catch {
      return false;
    }
    const track = stream.getVideoTracks()[0];
    if (!track) return false;
    try {
      (track as MediaStreamTrack & { contentHint?: string }).contentHint = "detail";
    } catch {
      /* optional */
    }
    screenTrackRef.current = track;
    setScreenStream(stream);
    track.addEventListener("ended", () => {
      if (screenTrackRef.current === track) void stopScreenShare();
    });
    for (const [peerId, pc] of peersRef.current) {
      const sender = findSenderForKind(pc, "video");
      try {
        if (sender) await sender.replaceTrack(track);
        else {
          pc.addTrack(track, stream);
          await sendOfferRef.current(peerId, pc);
        }
      } catch (err) {
        console.warn("screen share attach failed", err);
      }
    }
    return true;
  }, [stopScreenShare]);

  const stopAll = useCallback(() => {
    screenTrackRef.current?.stop();
    screenTrackRef.current = null;
    setScreenStream(null);
    for (const peerId of iceRestartTimersRef.current.keys()) {
      clearIceRestartTimer(peerId);
    }
    peersRef.current.forEach((pc) => pc.close());
    peersRef.current.clear();
    iceRestartAttemptsRef.current.clear();
    iceRestartInFlightRef.current.clear();
    pendingNegotiateRef.current.clear();
    pendingIceRef.current.clear();
    pendingSignalsRef.current = [];
    qualityPrevRef.current.clear();
    localStreamRef.current?.getTracks().forEach((t) => t.stop());
    localStreamRef.current = null;
    setLocalStream(null);
    setRemotes([]);
  }, [clearIceRestartTimer]);

  useEffect(() => {
    return () => {
      stopAll();
    };
  }, [stopAll]);

  const setPeerMediaByUserId = useCallback(
    (userId: number, audioEnabled: boolean, videoEnabled?: boolean) => {
      setRemotes((prev) =>
        prev.map((p) =>
          p.userId === userId
            ? {
                ...p,
                audioEnabled,
                videoEnabled: videoEnabled ?? p.videoEnabled,
              }
            : p
        )
      );
    },
    []
  );

  const setSelfId = useCallback((id: string | null) => {
    selfIdRef.current = id;
    if (!id) return;
    for (const peerId of peersRef.current.keys()) {
      politeRef.current.set(peerId, id > peerId);
    }
    const queued = pendingSignalsRef.current.splice(0);
    for (const msg of queued) {
      void handleSignal(msg);
    }
  }, [handleSignal]);

  const collectQualitySamples = useCallback(async () => {
    const samples: SessionQualityPeerSample[] = [];
    for (const [peerConnectionId, pc] of peersRef.current.entries()) {
      try {
        const report = await pc.getStats();
        const curr = extractInboundCounters(report);
        const prev = qualityPrevRef.current.get(peerConnectionId);
        const remote = remotesRef.current.find(
          (r) => r.connectionId === peerConnectionId
        );
        const peerUserId = remote?.userId ?? 0;
        samples.push(
          buildPeerQualitySample(peerConnectionId, peerUserId, prev, curr)
        );
        qualityPrevRef.current.set(peerConnectionId, curr);
      } catch {
        // ignore per-peer stats failures
      }
    }
    return samples;
  }, []);

  const isRecoveringAv = remotes.some(
    (r) => r.linkState === "reconnecting" || r.linkState === "failed"
  );
  const hasIceFailure = remotes.some((r) => r.linkState === "failed");

  return {
    localStream,
    remotes,
    micOn,
    camOn,
    audioOutputMode,
    speakerOn: audioOutputMode === "largeSpeaker" || audioOutputMode === "smallSpeaker",
    audioSinkId,
    speakerHint,
    mediaError,
    usingSimulatedMedia,
    isRecoveringAv,
    hasIceFailure,
    startLocalMedia,
    handleSignal,
    callPeer,
    removePeer,
    syncPeers,
    toggleMic,
    toggleCam,
    toggleSpeaker,
    setSpeakerMode,
    setMicEnabled,
    setCamEnabled,
    setPublishPermission,
    setPeerMediaByUserId,
    stopAll,
    upsertRemote,
    setSelfId,
    collectQualitySamples,
    screenStream,
    screenSharing: Boolean(screenStream),
    startScreenShare,
    stopScreenShare,
  };
}
