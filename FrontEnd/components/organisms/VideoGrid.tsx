"use client";

import { MouseEvent, ReactNode, useEffect, useMemo, useRef } from "react";

import type { RemotePeer } from "@hooks/useWebRtcMesh";
import { supportsMediaSinkId } from "@lib/audioOutputRoute";

type GridParticipant = {
  key: string;
  userId: number;
  label: string;
  stream?: MediaStream;
  isLocal: boolean;
  isTeacher: boolean;
  micOff: boolean;
  camOff: boolean;
  linkState?: RemotePeer["linkState"];
  handRaised?: boolean;
  requestedAv?: boolean;
  grantedAv?: boolean;
};

function VideoTile({
  stream,
  label,
  muted,
  mirrored,
  isLocal,
  isTeacher,
  compact,
  selected,
  micOff,
  camOff,
  linkState,
  canModerate,
  requestedAv,
  grantedAv,
  onMute,
  onGrantAv,
  onKick,
  handRaised,
  onAcknowledgeHand,
  audioSinkId,
  onSelect,
}: {
  stream?: MediaStream;
  label: string;
  muted?: boolean;
  mirrored?: boolean;
  isLocal?: boolean;
  isTeacher?: boolean;
  compact?: boolean;
  selected?: boolean;
  micOff?: boolean;
  camOff?: boolean;
  linkState?: RemotePeer["linkState"];
  canModerate?: boolean;
  requestedAv?: boolean;
  grantedAv?: boolean;
  onMute?: () => void;
  onGrantAv?: () => void;
  onKick?: () => void;
  handRaised?: boolean;
  onAcknowledgeHand?: () => void;
  audioSinkId?: string | null;
  onSelect?: () => void;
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

  function stopTileClick(e: MouseEvent) {
    e.stopPropagation();
  }

  return (
    <div
      role="button"
      tabIndex={0}
      onClick={onSelect}
      onKeyDown={(e) => {
        if (e.key === "Enter" || e.key === " ") {
          e.preventDefault();
          onSelect?.();
        }
      }}
      className={`group relative aspect-video cursor-pointer overflow-hidden rounded-2xl bg-[#1a1a1a] shadow-lg ring-1 transition ${
        selected
          ? "ring-2 ring-teal-400"
          : "ring-white/10 hover:ring-white/30"
      }`}
    >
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
          <div
            className={`flex items-center justify-center rounded-full bg-teal-600/90 font-semibold text-white shadow-xl ${
              compact ? "h-10 w-10 text-sm" : "h-16 w-16 text-xl"
            }`}
          >
            {(label || "?").trim().charAt(0).toUpperCase()}
          </div>
        </div>
      ) : null}
      {recovering || linkFailed ? (
        <div className="absolute inset-x-0 top-0 bg-amber-600/85 px-2 py-1 text-center text-[11px] font-medium text-white">
          {linkFailed ? "اتصال AV قطع شد" : "در حال بازیابی AV…"}
        </div>
      ) : null}
      <div className="absolute start-2 top-2 z-10 flex flex-wrap gap-1">
        {isTeacher ? (
          <span className="rounded-full bg-teal-500 px-2 py-0.5 text-[10px] font-semibold text-slate-950 shadow">
            معلم
          </span>
        ) : null}
        {handRaised ? (
          <span className="rounded-full bg-amber-500 px-2 py-0.5 text-[10px] font-semibold text-slate-950 shadow">
            دست
          </span>
        ) : null}
        {requestedAv ? (
          <span className="rounded-full bg-sky-500 px-2 py-0.5 text-[10px] font-semibold text-slate-950 shadow">
            درخواست AV
          </span>
        ) : null}
      </div>
      {canModerate && !isLocal ? (
        <div
          className="absolute end-2 top-2 z-10 flex gap-1 opacity-100"
          onClick={stopTileClick}
        >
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
          {requestedAv || !grantedAv ? (
            <button
              type="button"
              title="اجازه صدا و تصویر"
              aria-label="اجازه صدا و تصویر"
              onClick={onGrantAv}
              className="rounded-full bg-emerald-600/95 px-2 py-1 text-[10px] font-medium text-white shadow"
            >
              تأیید AV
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
      <div className="absolute inset-x-0 bottom-0 flex items-center justify-between gap-2 bg-gradient-to-t from-black/80 via-black/40 to-transparent px-2 py-1.5 sm:px-3 sm:py-2">
        <span
          className={`truncate font-medium text-white drop-shadow ${
            compact ? "text-[11px]" : "text-sm"
          }`}
        >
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
  localUserId,
  teacherUserId,
  spotlightUserId,
  onSelectTile,
  localMicOn,
  localCamOn,
  canModerate,
  onMutePeer,
  onGrantPeerAv,
  onKickPeer,
  onAcknowledgeHand,
  handRaisedByUserId,
  localHandRaised,
  requestedByUserId,
  grantedByUserId,
  audioSinkId,
  stageFooter,
}: {
  localStream: MediaStream | null;
  remotes: RemotePeer[];
  localLabel: string;
  localUserId?: number | null;
  teacherUserId?: number | null;
  spotlightUserId?: number | null;
  onSelectTile?: (userId: number) => void;
  localMicOn: boolean;
  localCamOn: boolean;
  canModerate?: boolean;
  onMutePeer?: (userId: number) => void;
  onGrantPeerAv?: (userId: number) => void;
  onKickPeer?: (userId: number) => void;
  onAcknowledgeHand?: (userId: number) => void;
  handRaisedByUserId?: Record<number, boolean>;
  localHandRaised?: boolean;
  requestedByUserId?: Record<number, boolean>;
  grantedByUserId?: Record<number, boolean>;
  audioSinkId?: string | null;
  stageFooter?: ReactNode;
}) {
  const participants = useMemo<GridParticipant[]>(() => {
    const selfId = Number(localUserId);
    const teacherId = Number(teacherUserId);
    const local: GridParticipant = {
      key: "local",
      userId: Number.isFinite(selfId) ? selfId : -1,
      label: localLabel,
      stream: localStream || undefined,
      isLocal: true,
      isTeacher:
        Boolean(canModerate) ||
        (Number.isFinite(selfId) && selfId === teacherId),
      micOff: !localMicOn,
      camOff: !localCamOn,
      handRaised: localHandRaised,
      requestedAv: false,
      grantedAv: true,
    };
    const others = remotes.map((r) => ({
      key: r.connectionId,
      userId: r.userId,
      label: r.userName,
      stream: r.stream,
      isLocal: false,
      isTeacher: Number.isFinite(teacherId) && r.userId === teacherId,
      micOff: !r.audioEnabled,
      camOff: !r.videoEnabled,
      linkState: r.linkState,
      handRaised: Boolean(handRaisedByUserId?.[r.userId]),
      requestedAv: Boolean(requestedByUserId?.[r.userId]),
      grantedAv: Boolean(grantedByUserId?.[r.userId]),
    }));
    return [local, ...others];
  }, [
    localCamOn,
    localHandRaised,
    localLabel,
    localMicOn,
    localStream,
    localUserId,
    remotes,
    teacherUserId,
    handRaisedByUserId,
    requestedByUserId,
    grantedByUserId,
    canModerate,
  ]);

  const stage = useMemo(() => {
    if (spotlightUserId != null) {
      const hit = participants.find((p) => p.userId === spotlightUserId);
      if (hit) return hit;
    }
    return (
      participants.find((p) => p.isTeacher) ??
      participants.find((p) => p.isLocal) ??
      participants[0]
    );
  }, [participants, spotlightUserId]);

  const strip = useMemo(
    () => participants.filter((p) => p.key !== stage?.key),
    [participants, stage?.key]
  );

  function renderTile(p: GridParticipant, compact: boolean) {
    return (
      <VideoTile
        stream={p.stream}
        label={p.label}
        muted={p.isLocal}
        mirrored={p.isLocal}
        isLocal={p.isLocal}
        isTeacher={p.isTeacher}
        compact={compact}
        selected={!compact && p.userId === spotlightUserId}
        micOff={p.micOff}
        camOff={p.camOff}
        linkState={p.linkState}
        canModerate={canModerate}
        requestedAv={p.requestedAv}
        grantedAv={p.grantedAv}
        onMute={() => onMutePeer?.(p.userId)}
        onGrantAv={() => onGrantPeerAv?.(p.userId)}
        onKick={() => onKickPeer?.(p.userId)}
        handRaised={p.handRaised}
        onAcknowledgeHand={() => onAcknowledgeHand?.(p.userId)}
        audioSinkId={audioSinkId}
        onSelect={() => onSelectTile?.(p.userId)}
      />
    );
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      {stage ? (
        <div className="mx-auto w-full max-w-4xl">
          <div className="max-h-[42vh] w-full overflow-hidden rounded-2xl sm:max-h-[52vh] lg:max-h-[58vh]">
            {renderTile(stage, false)}
          </div>
        </div>
      ) : null}
      {stageFooter ? <div className="w-full">{stageFooter}</div> : null}
      {strip.length > 0 ? (
        <div className="-mx-1 flex gap-2 overflow-x-auto overscroll-x-contain px-1 pb-1 snap-x snap-mandatory md:flex-wrap md:overflow-visible md:snap-none">
          {strip.map((p) => (
            <div
              key={p.key}
              className="w-[7.5rem] shrink-0 snap-start sm:w-36 md:w-40"
            >
              {renderTile(p, true)}
            </div>
          ))}
        </div>
      ) : null}
    </div>
  );
}
