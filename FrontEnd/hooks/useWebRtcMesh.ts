"use client";

import { useCallback, useEffect, useRef, useState } from "react";

import type { RoomPeer, SignalEnvelope } from "@hooks/useClassroomHub";

const ICE_SERVERS: RTCIceServer[] = [
  { urls: "stun:stun.l.google.com:19302" },
  { urls: "stun:stun1.l.google.com:19302" },
];

const MAX_PEERS = 9; // + local = 10

export type RemotePeer = {
  connectionId: string;
  userId: number;
  userName: string;
  stream?: MediaStream;
  audioEnabled: boolean;
  videoEnabled: boolean;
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
  const [mediaError, setMediaError] = useState<string | null>(null);
  const [usingSimulatedMedia, setUsingSimulatedMedia] = useState(false);

  const peersRef = useRef<Map<string, RTCPeerConnection>>(new Map());
  const makingOfferRef = useRef<Map<string, boolean>>(new Map());
  const ignoreOfferRef = useRef<Map<string, boolean>>(new Map());
  const politeRef = useRef<Map<string, boolean>>(new Map());
  const localStreamRef = useRef<MediaStream | null>(null);
  const selfIdRef = useRef<string | null>(selfConnectionId);
  const sendSignalRef = useRef(sendSignal);
  const iceServersRef = useRef<RTCIceServer[]>(iceServers?.length ? iceServers : ICE_SERVERS);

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
    localStreamRef.current = localStream;
  }, [localStream]);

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
            audioEnabled: patch.audioEnabled ?? true,
            videoEnabled: patch.videoEnabled ?? true,
          },
        ];
      });
    },
    []
  );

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
      for (const track of local.getTracks()) {
        pc.addTrack(track, local);
      }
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
      if (
        pc.connectionState === "failed" ||
        pc.connectionState === "closed" ||
        pc.connectionState === "disconnected"
      ) {
        // keep tile until UserLeft; ICE restart on failed
        if (pc.connectionState === "failed") {
          pc.restartIce();
        }
      }
    };

    return pc;
  }, [upsertRemote]);

  const addLocalTracksToPeer = useCallback((pc: RTCPeerConnection) => {
    const local = localStreamRef.current;
    if (!local) return;
    const senders = pc.getSenders();
    for (const track of local.getTracks()) {
      const has = senders.some((s) => s.track?.id === track.id);
      if (!has) pc.addTrack(track, local);
    }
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
      t.enabled = true;
    });
    stream.getVideoTracks().forEach((t) => {
      t.enabled = true;
    });
    setMicOn(hasAudio);
    setCamOn(hasVideo);
    if (!hasVideo && !simulated) {
      setMediaError(
        "میکروفون وصل شد؛ دوربین در دسترس نیست. می‌توانید فقط با صدا در کلاس بمانید."
      );
    }
    setLocalStream(stream);
    localStreamRef.current = stream;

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
  }, [addLocalTracksToPeer]);

  const callPeer = useCallback(
    async (peer: RoomPeer) => {
      if (!selfIdRef.current || peer.connectionId === selfIdRef.current) return;
      upsertRemote(peer.connectionId, {
        userId: peer.userId,
        userName: peer.fullName,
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
    const pc = peersRef.current.get(connectionId);
    pc?.close();
    peersRef.current.delete(connectionId);
    makingOfferRef.current.delete(connectionId);
    ignoreOfferRef.current.delete(connectionId);
    politeRef.current.delete(connectionId);
    setRemotes((prev) => prev.filter((p) => p.connectionId !== connectionId));
  }, []);

  const setMicEnabled = useCallback((enabled: boolean) => {
    localStreamRef.current?.getAudioTracks().forEach((t) => {
      t.enabled = enabled;
    });
    setMicOn(enabled);
  }, []);

  const setCamEnabled = useCallback((enabled: boolean) => {
    localStreamRef.current?.getVideoTracks().forEach((t) => {
      t.enabled = enabled;
    });
    setCamOn(enabled);
  }, []);

  const toggleMic = useCallback(() => {
    setMicEnabled(!micOn);
  }, [micOn, setMicEnabled]);

  const toggleCam = useCallback(() => {
    setCamEnabled(!camOn);
  }, [camOn, setCamEnabled]);

  const stopAll = useCallback(() => {
    peersRef.current.forEach((pc) => pc.close());
    peersRef.current.clear();
    localStreamRef.current?.getTracks().forEach((t) => t.stop());
    localStreamRef.current = null;
    setLocalStream(null);
    setRemotes([]);
  }, []);

  useEffect(() => {
    return () => {
      stopAll();
    };
  }, [stopAll]);

  const setSelfId = useCallback((id: string | null) => {
    selfIdRef.current = id;
  }, []);

  return {
    localStream,
    remotes,
    micOn,
    camOn,
    mediaError,
    usingSimulatedMedia,
    startLocalMedia,
    handleSignal,
    callPeer,
    removePeer,
    toggleMic,
    toggleCam,
    setMicEnabled,
    setCamEnabled,
    stopAll,
    upsertRemote,
    setSelfId,
  };
}
