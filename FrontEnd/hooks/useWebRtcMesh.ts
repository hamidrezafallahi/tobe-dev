"use client";

import { useCallback, useEffect, useRef, useState } from "react";

import type { RoomPeer, SignalEnvelope } from "@hooks/useClassroomHub";
import {
  ICE_DISCONNECT_GRACE_MS,
  canAttemptIceRestart,
  shouldRunIceRestartAfterGrace,
} from "@lib/iceRestartPolicy";
import {
  findAudioInputDeviceId,
  findAudioOutputDeviceId,
  readStoredSpeakerOn,
  writeStoredSpeakerOn,
  type AudioRouteMode,
} from "@lib/audioOutputRoute";
import {
  buildPeerQualitySample,
  extractInboundCounters,
  type RtpCounters,
  type SessionQualityPeerSample,
} from "@lib/sessionQualityStats";

const ICE_SERVERS: RTCIceServer[] = [
  { urls: "stun:stun.l.google.com:19302" },
  { urls: "stun:stun1.l.google.com:19302" },
];

const MAX_PEERS = 9; // + local = 10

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
  const [micOn, setMicOn] = useState(true);
  const [camOn, setCamOn] = useState(true);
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

  useEffect(() => {
    const preferred = readStoredSpeakerOn(true);
    setSpeakerOn(preferred);
    speakerOnRef.current = preferred;
  }, []);

  const replaceLocalAudioTrack = useCallback(async (deviceId: string) => {
    const local = localStreamRef.current;
    if (!local) return false;

    const oldTrack = local.getAudioTracks()[0];
    const wasEnabled = oldTrack?.enabled ?? micOn;

    const next = await navigator.mediaDevices.getUserMedia({
      audio: {
        deviceId: { exact: deviceId },
        echoCancellation: true,
        noiseSuppression: true,
        autoGainControl: true,
        channelCount: 1,
      },
      video: false,
    });
    const newTrack = next.getAudioTracks()[0];
    if (!newTrack) {
      next.getTracks().forEach((t) => t.stop());
      return false;
    }
    newTrack.enabled = wasEnabled;

    if (oldTrack) {
      local.removeTrack(oldTrack);
      oldTrack.stop();
    }
    local.addTrack(newTrack);

    for (const pc of peersRef.current.values()) {
      const sender = pc.getSenders().find((s) => s.track?.kind === "audio");
      if (sender) {
        await sender.replaceTrack(newTrack);
      } else {
        pc.addTrack(newTrack, local);
      }
    }

    setLocalStream(local);
    localStreamRef.current = local;
    return true;
  }, [micOn]);

  const applyAudioRoute = useCallback(
    async (speaker: boolean) => {
      const mode: AudioRouteMode = speaker ? "speaker" : "earpiece";
      speakerOnRef.current = speaker;
      setSpeakerOn(speaker);
      writeStoredSpeakerOn(speaker);
      setSpeakerHint(null);

      let routed = false;

      const inputId = await findAudioInputDeviceId(mode);
      if (inputId && localStreamRef.current?.getAudioTracks().length) {
        try {
          routed = await replaceLocalAudioTrack(inputId);
        } catch (err) {
          console.warn("audio route mic switch failed", err);
        }
      }

      const outputId = await findAudioOutputDeviceId(mode);
      if (outputId) {
        setAudioSinkId(outputId);
        routed = true;
      } else if (speaker) {
        // Empty string = browser default output (often loudspeaker / system default).
        setAudioSinkId("");
      } else {
        setAudioSinkId(null);
      }

      if (!routed && !inputId && !outputId) {
        setSpeakerHint(
          speaker
            ? "اگر صدا از گوشی می‌آید، از کنترل صوتی گوشی بلندگو را روشن کنید."
            : "روی این مرورگر سوئیچ محدود است؛ از تنظیمات صوتی گوشی استفاده کنید."
        );
      }
    },
    [replaceLocalAudioTrack]
  );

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
      const stream = ev.streams[0] || new MediaStream([ev.track]);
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

  const startLocalMedia = useCallback(async () => {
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
    stream.getAudioTracks().forEach((t) => {
      t.enabled = false;
    });
    stream.getVideoTracks().forEach((t) => {
      t.enabled = false;
    });
    setMicOn(false);
    setCamOn(false);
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

    // Prefer loudspeaker in classroom; Android Chrome routes via mic device label.
    void applyAudioRoute(speakerOnRef.current);

    for (const [peerId, pc] of peersRef.current) {
      addLocalTracksToPeer(pc);
      try {
        makingOfferRef.current.set(peerId, true);
        const offer = await pc.createOffer();
        await pc.setLocalDescription(offer);
        await sendSignalRef.current(peerId, {
          type: "offer",
          sdp: offer.sdp,
        });
      } catch (err) {
        console.warn("renegotiate failed", err);
      } finally {
        makingOfferRef.current.set(peerId, false);
      }
    }

    return stream;
  }, [addLocalTracksToPeer, applyAudioRoute]);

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
      addLocalTracksToPeer(pc);
      try {
        makingOfferRef.current.set(peer.connectionId, true);
        const offer = await pc.createOffer();
        await pc.setLocalDescription(offer);
        await sendSignalRef.current(peer.connectionId, {
          type: "offer",
          sdp: offer.sdp,
        });
      } finally {
        makingOfferRef.current.set(peer.connectionId, false);
      }
    },
    [addLocalTracksToPeer, ensurePeer, upsertRemote]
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
          await pc.setLocalDescription(answer);
          await sendSignalRef.current(peerId, {
            type: "answer",
            sdp: answer.sdp,
          });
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
      }
      if (!video) {
        localStreamRef.current?.getVideoTracks().forEach((t) => {
          t.enabled = false;
        });
        setCamOn(false);
      }
      for (const pc of peersRef.current.values()) {
        detachDisallowedTracks(pc, audio, video);
        attachAllowedLocalTracks(pc, localStreamRef.current, audio, video);
      }
      if ((gainedAudio || gainedVideo) && localStreamRef.current) {
        void (async () => {
          for (const [peerId, pc] of peersRef.current) {
            try {
              makingOfferRef.current.set(peerId, true);
              const offer = await pc.createOffer();
              await pc.setLocalDescription(offer);
              await sendSignalRef.current(peerId, {
                type: "offer",
                sdp: offer.sdp,
              });
            } catch (err) {
              console.warn("renegotiate after AV grant failed", err);
            } finally {
              makingOfferRef.current.set(peerId, false);
            }
          }
        })();
      }
    },
    []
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
