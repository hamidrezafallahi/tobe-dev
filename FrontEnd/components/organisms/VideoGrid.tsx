"use client";

import { useEffect, useMemo, useRef } from "react";

import type { RemotePeer } from "@hooks/useWebRtcMesh";
import { supportsMediaSinkId } from "@lib/audioOutputRoute";

function VideoTile({
  stream,
  label,
  muted,
  mirrored,
  isLocal,
  micOff,
  camOff,
  linkState,
  canModerate,
  onMute,
  onAllowMic,
  onKick,
  handRaised,
  onAcknowledgeHand,
  audioSinkId,
}: {
  stream?: MediaStream;
  label: string;
  muted?: boolean;
  mirrored?: boolean;
  isLocal?: boolean;
  micOff?: boolean;
  camOff?: boolean;
  linkState?: RemotePeer["linkState"];
  canModerate?: boolean;
  onMute?: () => void;
  onAllowMic?: () => void;
  onKick?: () => void;
  handRaised?: boolean;
  onAcknowledgeHand?: () => void;
  /** HTMLMediaElement.setSinkId — "" = default device */
  audioSinkId?: string | null;
}) {
  const videoRef = useRef<HTMLVideoElement>(null);

  useEffect(() => {
    const el = videoRef.current;
    if (!el) return;
    if (stream && el.srcObject !== stream) {
      el.srcObject = stream;
      void el.play().catch(() => undefined);
    }
    if (!stream) {
      el.srcObject = null;
    }
  }, [stream]);

  useEffect(() => {
    const el = videoRef.current;
    if (!el || muted || isLocal || audioSinkId == null) return;
    if (!supportsMediaSinkId(el)) return;
    void el.setSinkId(audioSinkId).catch(() => undefined);
  }, [audioSinkId, muted, isLocal, stream]);

  const showAvatar =
    camOff || !stream || stream.getVideoTracks().every((t) => !t.enabled);
  const recovering = linkState === "reconnecting";
  const linkFailed = linkState === "failed";

  return (
    <div className="group relative aspect-video overflow-hidden rounded-2xl bg-[#1a1a1a] shadow-lg ring-1 ring-white/10">
      <video
        ref={videoRef}
        className={`h-full w-full object-cover ${mirrored ? "scale-x-[-1]" : ""} ${
          showAvatar
            ? "opacity-0"
            : recovering || linkFailed
              ? "opacity-60"
              : "opacity-100"
        }`}
        autoPlay
        playsInline
        muted={muted || isLocal}
      />
      {showAvatar ? (
        <div className="absolute inset-0 flex items-center justify-center bg-gradient-to-br from-[#1e293b] to-[#0f172a]">
          <div className="flex h-16 w-16 items-center justify-center rounded-full bg-teal-600/90 text-xl font-semibold text-white shadow-xl">
            {(label || "?").trim().charAt(0).toUpperCase()}
          </div>
        </div>
      ) : null}
      {recovering || linkFailed ? (
        <div className="absolute inset-x-0 top-0 bg-amber-600/85 px-2 py-1 text-center text-[11px] font-medium text-white">
          {linkFailed ? "اتصال AV قطع شد" : "در حال بازیابی AV…"}
        </div>
      ) : null}
      {handRaised ? (
        <div className="absolute start-2 top-2 z-10 rounded-full bg-amber-500 px-2 py-1 text-[11px] font-semibold text-slate-950 shadow">
          دست
        </div>
      ) : null}
      {canModerate && !isLocal ? (
        <div className="absolute end-2 top-2 z-10 flex gap-1 opacity-100 md:opacity-0 md:group-hover:opacity-100">
          {handRaised ? (
            <button
              type="button"
              title="تأیید دست"
              aria-label="تأیید دست"
              onClick={onAcknowledgeHand}
              className="rounded-full bg-amber-500/95 px-2 py-1 text-[10px] font-medium text-slate-950 shadow"
            >
              تأیید
            </button>
          ) : null}
          {micOff ? (
            <button
              type="button"
              title="اجازه میکروفون"
              aria-label="اجازه میکروفون"
              onClick={onAllowMic}
              className="rounded-full bg-emerald-600/95 px-2 py-1 text-[10px] font-medium text-white shadow"
            >
              آن‌میوت
            </button>
          ) : (
            <button
              type="button"
              title="میوت این نفر"
              aria-label="میوت این نفر"
              onClick={onMute}
              className="rounded-full bg-red-600/95 px-2 py-1 text-[10px] font-medium text-white shadow"
            >
              میوت
            </button>
          )}
          <button
            type="button"
            title="اخراج از کلاس"
            aria-label="اخراج از کلاس"
            onClick={onKick}
            className="rounded-full bg-slate-800/95 px-2 py-1 text-[10px] font-medium text-white shadow ring-1 ring-white/20"
          >
            اخراج
          </button>
        </div>
      ) : null}
      <div className="absolute inset-x-0 bottom-0 flex items-center justify-between gap-2 bg-gradient-to-t from-black/80 via-black/40 to-transparent px-3 py-2">
        <span className="truncate text-sm font-medium text-white drop-shadow">
          {label}
          {isLocal ? " (شما)" : ""}
        </span>
        <div className="flex items-center gap-1">
          {micOff ? (
            <span className="rounded-full bg-red-600/90 px-2 py-0.5 text-[10px] text-white">
              میوت
            </span>
          ) : null}
        </div>
      </div>
    </div>
  );
}

export default function VideoGrid({
  localStream,
  remotes,
  localLabel,
  localMicOn,
  localCamOn,
  canModerate,
  onMutePeer,
  onAllowPeerMic,
  onKickPeer,
  onAcknowledgeHand,
  handRaisedByUserId,
  localHandRaised,
  audioSinkId,
}: {
  localStream: MediaStream | null;
  remotes: RemotePeer[];
  localLabel: string;
  localMicOn: boolean;
  localCamOn: boolean;
  canModerate?: boolean;
  onMutePeer?: (userId: number) => void;
  onAllowPeerMic?: (userId: number) => void;
  onKickPeer?: (userId: number) => void;
  onAcknowledgeHand?: (userId: number) => void;
  handRaisedByUserId?: Record<number, boolean>;
  localHandRaised?: boolean;
  audioSinkId?: string | null;
}) {
  const count = remotes.length + 1;
  const gridClass = useMemo(() => {
    if (count <= 1) return "grid-cols-1 max-w-3xl mx-auto";
    if (count === 2) return "grid-cols-1 md:grid-cols-2";
    if (count <= 4) return "grid-cols-1 sm:grid-cols-2";
    if (count <= 6) return "grid-cols-2 lg:grid-cols-3";
    return "grid-cols-2 md:grid-cols-3 xl:grid-cols-4";
  }, [count]);

  return (
    <div className={`grid gap-3 ${gridClass}`}>
      <VideoTile
        stream={localStream || undefined}
        label={localLabel}
        muted
        mirrored
        isLocal
        micOff={!localMicOn}
        camOff={!localCamOn}
        handRaised={localHandRaised}
      />
      {remotes.map((r) => (
        <VideoTile
          key={r.connectionId}
          stream={r.stream}
          label={r.userName}
          muted={false}
          micOff={!r.audioEnabled}
          camOff={!r.videoEnabled}
          linkState={r.linkState}
          canModerate={canModerate}
          onMute={() => onMutePeer?.(r.userId)}
          onAllowMic={() => onAllowPeerMic?.(r.userId)}
          onKick={() => onKickPeer?.(r.userId)}
          handRaised={Boolean(handRaisedByUserId?.[r.userId])}
          onAcknowledgeHand={() => onAcknowledgeHand?.(r.userId)}
          audioSinkId={audioSinkId}
        />
      ))}
    </div>
  );
}
