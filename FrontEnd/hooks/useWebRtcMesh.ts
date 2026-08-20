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
import {
  readStoredSpeakerOn,
  writeStoredSpeakerOn,
} from '@lib/audioOutputRoute';
import {
  applyPreferredAudioSession,
  ensureSendRecvTransceivers,
  mergeIncomingTrack,
  nudgeMobileSpeakerRoute,
  offerReceiveOptions,
  resolveAudioSinkId,
  supportsAudioSession,
  unlockClassroomAudio,
} from '@lib/classroomAudio';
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

function attachAllowedLocalTracks(
  pc: RTCPeerConnection,
  local: MediaStream | null,
  canAudio: boolean,
  canVideo: boolean
) {
  if (!local) return;
  for (const track of local.getTracks()) {
    if (track.kind === "audio" && !canAudio) continue;
    if (track.kind === "video" && !canVideo) continue;
    const sender =
      pc.getSenders().find((s) => s.track?.kind === track.kind) ??
      pc.getTransceivers().find((t) => t.receiver.track?.kind === track.kind)
        ?.sender;
    if (sender) {
      if (sender.track?.id !== track.id) {
        void sender.replaceTrack(track);
      }
    } else {
      pc.addTrack(track, local);
    }
  }
}

function detachDisallowedTracks(
  pc: RTCPeerConnection,
  canAudio: boolean,
  canVideo: boolean
) {
  for (const sender of pc.getSenders()) {
    const kind = sender.track?.kind;
    if (kind === "audio" && !canAudio) {
      void sender.replaceTrack(null);
    }
    if (kind === "video" && !canVideo) {
      void sender.replaceTrack(null);
    }
  }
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
  const [speakerOn, setSpeakerOn] = useState(true);
  const [audioSinkId, setAudioSinkId] = useState<string | null>(null);
  const [speakerHint, setSpeakerHint] = useState<string | null>(null);
  const [mediaError, setMediaError] = useState<string | null>(null);
  const [usingSimulatedMedia, setUsingSimulatedMedia] = useState(false);
  const speakerOnRef = useRef(true);

  const peersRef = useRef<Map<string, RTCPeerConnection>>(new Map());
  const makingOfferRef = useRef<Map<string, boolean>>(new Map());
  const ignoreOfferRef = useRef<Map<string, boolean>>(new Map());
  const politeRef = useRef<Map<string, boolean>>(new Map());
  const iceRestartAttemptsRef = useRef<Map<string, number>>(new Map());
  const iceRestartTimersRef = useRef<Map<string, number>>(new Map());
  const iceRestartInFlightRef = useRef<Set<string>>(new Set());
  const qualityPrevRef = useRef<Map<string, RtpCounters>>(new Map());
  const remotesRef = useRef<RemotePeer[]>([]);
  const attemptIceRestartRef = useRef<(peerId: string) => Promise<void>>(
    async () => undefined
  );
  const localStreamRef = useRef<MediaStream | null>(null);
  const selfIdRef = useRef<string | null>(selfConnectionId);
  const sendSignalRef = useRef(sendSignal);
  const iceServersRef = useRef<RTCIceServer[]>(iceServers?.length ? iceServers : ICE_SERVERS);
  const canPublishAudioRef = useRef(false);
  const canPublishVideoRef = useRef(false);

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

  const applyAudioRoute = useCallback(async (speaker: boolean) => {
    speakerOnRef.current = speaker;
    setSpeakerOn(speaker);
    writeStoredSpeakerOn(speaker);
    applyPreferredAudioSession(speaker);
    await unlockClassroomAudio(speaker);
    if (localStreamRef.current) {
      await nudgeMobileSpeakerRoute(speaker);
    }

    const sinkId = await resolveAudioSinkId(speaker);
    setAudioSinkId(sinkId);

    const canSink =
      typeof HTMLMediaElement !== "undefined" &&
      typeof (
        HTMLMediaElement.prototype as HTMLMediaElement & {
          setSinkId?: unknown;
        }
      ).setSinkId === "function";

    if (speaker && sinkId === "" && !canSink && !supportsAudioSession()) {
      setSpeakerHint(
        "برای پخش از بلندگوی اصلی، دکمهٔ بلندگو را بعد از ورود یک‌بار بزنید یا از کنترل صوتی گوشی Speaker را روشن کنید."
      );
    } else {
      setSpeakerHint(null);
    }
  }, []);

  useEffect(() => {
    const preferred = readStoredSpeakerOn(true);
    speakerOnRef.current = preferred;
    void applyAudioRoute(preferred);
  }, [applyAudioRoute]);

  const toggleSpeaker = useCallback(() => {
    void applyAudioRoute(!speakerOnRef.current);
  }, [applyAudioRoute]);

  const upsertRemote = useCallback(
    (connectionId: string, patch: Partial<RemotePeer>) => {
      setRemotes((prev) => {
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

  const attemptIceRestart = useCallback(
    async (peerConnectionId: string) => {
      const pc = peersRef.current.get(peerConnectionId);
      if (!pc || pc.connectionState === "closed") return;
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
        ensureSendRecvTransceivers(pc);
        const offer = await pc.createOffer(offerReceiveOptions(true));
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
      attachAllowedLocalTracks(
        pc,
        local,
        canPublishAudioRef.current,
        canPublishVideoRef.current
      );
    }

    pc.onicecandidate = (ev) => {
      if (!ev.candidate) return;
      void sendSignalRef.current(peerConnectionId, {
        type: "ice-candidate",
        candidate: ev.candidate.toJSON(),
      });
    };

    pc.ontrack = (ev) => {
      const existing = remotesRef.current.find(
        (p) => p.connectionId === peerConnectionId
      )?.stream;
      const stream = mergeIncomingTrack(existing, ev.track, ev.streams);
      upsertRemote(peerConnectionId, { stream });
    };

    pc.onconnectionstatechange = () => {
      const state = pc.connectionState;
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

  const addLocalTracksToPeer = useCallback((pc: RTCPeerConnection) => {
    const local = localStreamRef.current;
    if (!local) return;
    attachAllowedLocalTracks(
      pc,
      local,
      canPublishAudioRef.current,
      canPublishVideoRef.current
    );
  }, []);

  const sendOffer = useCallback(
    async (peerId: string, pc: RTCPeerConnection, iceRestart = false) => {
      // Perfect-negotiation guard: only create an offer from a stable state.
      // If we're mid-negotiation (have-remote-offer / have-local-offer), the
      // peer's offer/answer will drive the state back to stable; sending our
      // own offer now would throw "Called in wrong state".
      if (pc.signalingState !== "stable") {
        console.log(
          "[webrtc] skip sendOffer to",
          peerId.slice(0, 6),
          "state",
          pc.signalingState
        );
        return;
      }
      ensureSendRecvTransceivers(pc);
      addLocalTracksToPeer(pc);
      makingOfferRef.current.set(peerId, true);
      try {
        const offer = await pc.createOffer(offerReceiveOptions(iceRestart));
        console.log(
          "[webrtc] sending offer to",
          peerId.slice(0, 6),
          "state",
          pc.signalingState
        );
        // Re-check after the async createOffer: an incoming offer may have
        // moved us off stable. If so, drop our offer (the peer's offer will
        // be answered by handleSignal) instead of throwing.
        if (pc.signalingState !== "stable") {
          console.log(
            "[webrtc] abort sendOffer to",
            peerId.slice(0, 6),
            "state now",
            pc.signalingState
          );
          return;
        }
        await pc.setLocalDescription(offer);
        await sendSignalRef.current(peerId, {
          type: "offer",
          sdp: offer.sdp,
        });
      } finally {
        makingOfferRef.current.set(peerId, false);
      }
    },
    [addLocalTracksToPeer]
  );

  const startLocalMedia = useCallback(async () => {
    const existing = localStreamRef.current;
    if (existing?.getTracks().some((t) => t.readyState === "live")) {
      void applyAudioRoute(speakerOnRef.current);
      return existing;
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

    void applyAudioRoute(speakerOnRef.current);

    for (const [peerId, pc] of peersRef.current) {
      try {
        await sendOffer(peerId, pc);
      } catch (err) {
        console.warn("renegotiate failed", err);
      }
    }

    return stream;
  }, [applyAudioRoute, sendOffer]);

  const callPeer = useCallback(
    async (peer: RoomPeer) => {
      if (!selfIdRef.current || peer.connectionId === selfIdRef.current) return;
      upsertRemote(peer.connectionId, {
        userId: peer.userId,
        userName: peer.fullName,
        audioEnabled: Boolean(peer.hasAudio),
        videoEnabled: Boolean(peer.hasVideo),
      });
      const pc = ensurePeer(peer.connectionId);
      try {
        await sendOffer(peer.connectionId, pc);
      } catch (err) {
        console.warn("callPeer offer failed", err);
      }
    },
    [ensurePeer, sendOffer, upsertRemote]
  );

  const handleSignal = useCallback(
    async (msg: SignalEnvelope) => {
      const peerId = msg.fromConnectionId;
      const selfId = selfIdRef.current;
      if (!peerId || !selfId || peerId === selfId) return;

      const payload = msg.payload;
      if (!payload?.type) return;

      const pc = ensurePeer(peerId);
      addLocalTracksToPeer(pc);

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
            "makingOffer",
            makingOfferRef.current.get(peerId),
            "polite",
            polite,
            "collision",
            offerCollision
          );

          ignoreOfferRef.current.set(peerId, !polite && offerCollision);
          if (ignoreOfferRef.current.get(peerId)) return;

          if (offerCollision && polite) {
            await Promise.all([
              pc.setLocalDescription({ type: "rollback" }),
              pc.setRemoteDescription({ type: "offer", sdp: payload.sdp }),
            ]);
          } else {
            await pc.setRemoteDescription({ type: "offer", sdp: payload.sdp });
          }

          const answer = await pc.createAnswer();
          console.log(
            "[webrtc] answering offer from",
            peerId.slice(0, 6),
            "state before setLocalDescription(answer):",
            pc.signalingState
          );
          // Guard: if the state moved off have-remote-offer (e.g. a concurrent
          // rollback/offer), skip the answer to avoid "wrong signalingState".
          if (pc.signalingState === "have-remote-offer") {
            await pc.setLocalDescription(answer);
            await sendSignalRef.current(peerId, {
              type: "answer",
              sdp: answer.sdp,
            });
          }
          return;
        }

        if (payload.type === "answer" && payload.sdp) {
          if (pc.signalingState === "have-local-offer") {
            await pc.setRemoteDescription({
              type: "answer",
              sdp: payload.sdp,
            });
          }
          return;
        }

        if (payload.type === "ice-candidate" && payload.candidate) {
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
    [addLocalTracksToPeer, ensurePeer]
  );

  const removePeer = useCallback((connectionId: string) => {
    clearIceRestartTimer(connectionId);
    const pc = peersRef.current.get(connectionId);
    pc?.close();
    peersRef.current.delete(connectionId);
    makingOfferRef.current.delete(connectionId);
    ignoreOfferRef.current.delete(connectionId);
    politeRef.current.delete(connectionId);
    iceRestartAttemptsRef.current.delete(connectionId);
    iceRestartInFlightRef.current.delete(connectionId);
    qualityPrevRef.current.delete(connectionId);
    setRemotes((prev) => prev.filter((p) => p.connectionId !== connectionId));
  }, [clearIceRestartTimer]);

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
      for (const id of [...peersRef.current.keys()]) {
        if (!allowed.has(id)) removePeer(id);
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
    localStreamRef.current?.getAudioTracks().forEach((t) => {
      t.enabled = enabled;
    });
    setMicOn(enabled);
  }, []);

  const setCamEnabled = useCallback((enabled: boolean) => {
    if (enabled && !canPublishVideoRef.current) return;
    localStreamRef.current?.getVideoTracks().forEach((t) => {
      t.enabled = enabled;
    });
    setCamOn(enabled);
  }, []);

  const setPublishPermission = useCallback(
    (audio: boolean, video: boolean) => {
      const gainedAudio = audio && !canPublishAudioRef.current;
      const gainedVideo = video && !canPublishVideoRef.current;
      canPublishAudioRef.current = audio;
      canPublishVideoRef.current = video;
      if (!audio) {
        localStreamRef.current?.getAudioTracks().forEach((t) => {
          t.enabled = false;
        });
        setMicOn(false);
      } else if (gainedAudio) {
        localStreamRef.current?.getAudioTracks().forEach((t) => {
          t.enabled = true;
        });
        setMicOn(Boolean(localStreamRef.current?.getAudioTracks().length));
      }
      if (!video) {
        localStreamRef.current?.getVideoTracks().forEach((t) => {
          t.enabled = false;
        });
        setCamOn(false);
      } else if (gainedVideo) {
        localStreamRef.current?.getVideoTracks().forEach((t) => {
          t.enabled = true;
        });
        setCamOn(Boolean(localStreamRef.current?.getVideoTracks().length));
      }
      for (const pc of peersRef.current.values()) {
        detachDisallowedTracks(pc, audio, video);
        attachAllowedLocalTracks(pc, localStreamRef.current, audio, video);
      }
      if ((gainedAudio || gainedVideo) && localStreamRef.current) {
        void (async () => {
          for (const [peerId, pc] of peersRef.current) {
            try {
              await sendOffer(peerId, pc);
            } catch (err) {
              console.warn("renegotiate after AV grant failed", err);
            }
          }
        })();
      }
    },
    [sendOffer]
  );

  const toggleMic = useCallback(() => {
    setMicEnabled(!micOn);
  }, [micOn, setMicEnabled]);

  const toggleCam = useCallback(() => {
    setCamEnabled(!camOn);
  }, [camOn, setCamEnabled]);

  const stopAll = useCallback(() => {
    for (const peerId of iceRestartTimersRef.current.keys()) {
      clearIceRestartTimer(peerId);
    }
    peersRef.current.forEach((pc) => pc.close());
    peersRef.current.clear();
    iceRestartAttemptsRef.current.clear();
    iceRestartInFlightRef.current.clear();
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
  }, []);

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
    speakerOn,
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
    setMicEnabled,
    setCamEnabled,
    setPublishPermission,
    setPeerMediaByUserId,
    stopAll,
    upsertRemote,
    setSelfId,
    collectQualitySamples,
  };
}
