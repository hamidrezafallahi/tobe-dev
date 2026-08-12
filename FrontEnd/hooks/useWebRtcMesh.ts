"use client";

import { useCallback, useEffect, useRef, useState } from "react";

import type { SignalPayload } from "@hooks/useClassroomHub";
import type { RemotePeer } from "@components/organisms/VideoGrid";

const ICE_SERVERS: RTCIceServer[] = [
  { urls: "stun:stun.l.google.com:19302" },
];

const MAX_PEERS = 9;

type UseWebRtcMeshOptions = {
  localUserId: string;
  isTeacher: boolean;
  sendSignal: (payload: SignalPayload) => void | Promise<void>;
  canPublishAudio: boolean;
  canPublishVideo: boolean;
};

export function useWebRtcMesh({
  localUserId,
  isTeacher,
  sendSignal,
  canPublishAudio,
  canPublishVideo,
}: UseWebRtcMeshOptions) {
  const [localStream, setLocalStream] = useState<MediaStream | null>(null);
  const [remotes, setRemotes] = useState<RemotePeer[]>([]);
  const peersRef = useRef<Map<string, RTCPeerConnection>>(new Map());
  const localStreamRef = useRef<MediaStream | null>(null);
  const permissionsRef = useRef<
    Map<string, { canAudio: boolean; canVideo: boolean }>
  >(new Map());

  useEffect(() => {
    localStreamRef.current = localStream;
  }, [localStream]);

  const upsertRemote = useCallback(
    (peerId: string, patch: Partial<RemotePeer>) => {
      setRemotes((prev) => {
        const existing = prev.find((p) => p.peerId === peerId);
        if (existing) {
          return prev.map((p) =>
            p.peerId === peerId ? { ...p, ...patch } : p
          );
        }
        if (prev.length >= MAX_PEERS) return prev;
        return [
          ...prev,
          {
            peerId,
            userName: patch.userName || peerId,
            stream: patch.stream,
            canAudio: patch.canAudio ?? false,
            canVideo: patch.canVideo ?? false,
          },
        ];
      });
    },
    []
  );

  const ensurePeer = useCallback(
    (peerId: string) => {
      let pc = peersRef.current.get(peerId);
      if (pc) return pc;

      pc = new RTCPeerConnection({ iceServers: ICE_SERVERS });
      peersRef.current.set(peerId, pc);

      const local = localStreamRef.current;
      local?.getTracks().forEach((track) => {
        pc!.addTrack(track, local);
      });

      pc.onicecandidate = (ev) => {
        if (!ev.candidate) return;
        void sendSignal({
          fromUserId: localUserId,
          toUserId: peerId,
          type: "ice-candidate",
          candidate: JSON.stringify(ev.candidate),
        });
      };

      pc.ontrack = (ev) => {
        const stream = ev.streams[0];
        if (!stream) return;
        upsertRemote(peerId, { stream });
      };

      return pc;
    },
    [localUserId, sendSignal, upsertRemote]
  );

  const startLocalMedia = useCallback(async () => {
    const stream = await navigator.mediaDevices.getUserMedia({
      audio: true,
      video: { width: { ideal: 640 }, height: { ideal: 360 } },
    });
    stream.getAudioTracks().forEach((t) => {
      t.enabled = canPublishAudio;
    });
    stream.getVideoTracks().forEach((t) => {
      t.enabled = canPublishVideo;
    });
    setLocalStream(stream);
    localStreamRef.current = stream;
    return stream;
  }, [canPublishAudio, canPublishVideo]);

  useEffect(() => {
    localStream?.getAudioTracks().forEach((t) => {
      t.enabled = canPublishAudio;
    });
    localStream?.getVideoTracks().forEach((t) => {
      t.enabled = canPublishVideo;
    });
  }, [canPublishAudio, canPublishVideo, localStream]);

  const callPeer = useCallback(
    async (peerId: string, userName?: string) => {
      if (peerId === localUserId) return;
      upsertRemote(peerId, {
        userName: userName || peerId,
        canAudio: false,
        canVideo: false,
      });
      const pc = ensurePeer(peerId);
      const offer = await pc.createOffer();
      await pc.setLocalDescription(offer);
      await sendSignal({
        fromUserId: localUserId,
        toUserId: peerId,
        type: "offer",
        sdp: offer.sdp,
      });
    },
    [ensurePeer, localUserId, sendSignal, upsertRemote]
  );

  const handleSignal = useCallback(
    async (payload: SignalPayload) => {
      if (payload.toUserId && payload.toUserId !== localUserId) return;
      const peerId = payload.fromUserId;
      if (!peerId || peerId === localUserId) return;

      if (payload.type === "permission") {
        const canAudio = Boolean(payload.canAudio);
        const canVideo = Boolean(payload.canVideo);
        permissionsRef.current.set(peerId, { canAudio, canVideo });
        upsertRemote(peerId, { canAudio, canVideo });
        if (peerId === localUserId || payload.toUserId === localUserId) {
          localStreamRef.current?.getAudioTracks().forEach((t) => {
            t.enabled = canAudio;
          });
          localStreamRef.current?.getVideoTracks().forEach((t) => {
            t.enabled = canVideo;
          });
        }
        return;
      }

      const pc = ensurePeer(peerId);

      if (payload.type === "offer" && payload.sdp) {
        await pc.setRemoteDescription({ type: "offer", sdp: payload.sdp });
        const answer = await pc.createAnswer();
        await pc.setLocalDescription(answer);
        await sendSignal({
          fromUserId: localUserId,
          toUserId: peerId,
          type: "answer",
          sdp: answer.sdp,
        });
        return;
      }

      if (payload.type === "answer" && payload.sdp) {
        await pc.setRemoteDescription({ type: "answer", sdp: payload.sdp });
        return;
      }

      if (payload.type === "ice-candidate" && payload.candidate) {
        try {
          const candidate = JSON.parse(payload.candidate) as RTCIceCandidateInit;
          await pc.addIceCandidate(candidate);
        } catch (err) {
          console.error("ICE add failed", err);
        }
      }
    },
    [ensurePeer, localUserId, sendSignal, upsertRemote]
  );

  const setPeerPermission = useCallback(
    async (peerId: string, kind: "audio" | "video", enabled: boolean) => {
      if (!isTeacher) return;
      const current = permissionsRef.current.get(peerId) || {
        canAudio: false,
        canVideo: false,
      };
      const next = {
        canAudio: kind === "audio" ? enabled : current.canAudio,
        canVideo: kind === "video" ? enabled : current.canVideo,
      };
      permissionsRef.current.set(peerId, next);
      upsertRemote(peerId, next);
      await sendSignal({
        fromUserId: localUserId,
        toUserId: peerId,
        type: "permission",
        canAudio: next.canAudio,
        canVideo: next.canVideo,
      });
    },
    [isTeacher, localUserId, sendSignal, upsertRemote]
  );

  const removePeer = useCallback((peerId: string) => {
    const pc = peersRef.current.get(peerId);
    pc?.close();
    peersRef.current.delete(peerId);
    setRemotes((prev) => prev.filter((p) => p.peerId !== peerId));
  }, []);

  useEffect(() => {
    return () => {
      peersRef.current.forEach((pc) => pc.close());
      peersRef.current.clear();
      localStreamRef.current?.getTracks().forEach((t) => t.stop());
    };
  }, []);

  return {
    localStream,
    remotes,
    startLocalMedia,
    handleSignal,
    callPeer,
    setPeerPermission,
    removePeer,
  };
}
