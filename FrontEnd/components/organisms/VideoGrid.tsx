"use client";

import { ReactNode, useEffect, useMemo, useRef } from "react";

import PeerAvControls from "@components/molecules/PeerAvControls";
import type { RemotePeer } from "@hooks/useWebRtcMesh";
import {
  applyMediaSink,
  playMediaElement,
  prepareRemoteAudioElement,
  streamHasEnabledAudio,
  streamHasEnabledVideo,
} from "@lib/classroomAudio";
import { supportsMediaSinkId } from "@lib/audioOutputRoute";
import type { AudioOutputMode } from "@lib/audioOutputRoute";
import { flagForUser } from "@lib/classroomMediaPermission";

type GridParticipant = {
  key: string;
  connectionId?: string;
  userId: number;
  label: string;
  stream?: MediaStream;
  isLocal: boolean;
  isTeacher: boolean;
  micOff: boolean;
  camOff: boolean;
  hasAudio: boolean;
  hasVideo: boolean;
  linkState?: RemotePeer["linkState"];
  handRaised?: boolean;
  requestedAv?: boolean;
  grantedAv?: boolean;
};

function VideoTile({
  stream,
  label,
  mirrored,
  isLocal,
  isTeacher,
  compact,
  selected,
  micOff,
  camOff,
  hasAudio,
  hasVideo,
  linkState,
  canModerate,
  requestedAv,
  needsAvRequest,
  onToggleAudio,
  onToggleVideo,
  onKick,
  onRequestAv,
  handRaised,
  onAcknowledgeHand,
  audioSinkId,
  audioOutputMode,
  onSelect,
}: {
  stream?: MediaStream;
  label: string;
  mirrored?: boolean;
  isLocal?: boolean;
  isTeacher?: boolean;
  compact?: boolean;
  selected?: boolean;
  micOff?: boolean;
  camOff?: boolean;
  hasAudio?: boolean;
  hasVideo?: boolean;
  linkState?: RemotePeer["linkState"];
  canModerate?: boolean;
  requestedAv?: boolean;
  needsAvRequest?: boolean;
  onToggleAudio?: () => void;
  onToggleVideo?: () => void;
  onKick?: () => void;
  onRequestAv?: () => void;
  handRaised?: boolean;
  onAcknowledgeHand?: () => void;
  audioSinkId?: string | null;
  audioOutputMode?: AudioOutputMode;
  onSelect?: () => void;
}) {
  const videoRef = useRef<HTMLVideoElement>(null);
  const audioRef = useRef<HTMLAudioElement>(null);

  useEffect(() => {
    const video = videoRef.current;
    const audio = audioRef.current;
    if (!video) return;

    video.playsInline = true;
    video.setAttribute("playsinline", "true");
    video.setAttribute("webkit-playsinline", "true");
    if (stream && video.srcObject !== stream) {
      video.srcObject = stream;
    }
    if (!stream) {
      video.srcObject = null;
    }

    if (isLocal) {
      video.muted = true;
      playMediaElement(video);
      return;
    }

    // Chrome/Android: optional setSinkId on a dedicated audio element.
    // iOS Safari: hidden <audio> often never plays — keep the <video> unmuted.
    const canSink = Boolean(audio && supportsMediaSinkId(audio));
    const muted = audioOutputMode === "muted";
    const muteVideo = Boolean(canSink && !muted);
    video.muted = muteVideo || muted;
    playMediaElement(video);

    if (!audio) return;
    if (canSink && !muted) {
      prepareRemoteAudioElement(audio);
      audio.muted = false;
      if (stream && audio.srcObject !== stream) {
        audio.srcObject = stream;
      }
      if (!stream) audio.srcObject = null;
      playMediaElement(audio);
    } else {
      audio.muted = true;
      audio.srcObject = null;
    }
  }, [stream, isLocal, audioOutputMode]);

  useEffect(() => {
    const audio = audioRef.current;
    if (!audio || isLocal) return;
    if (audioOutputMode === "muted") {
      audio.muted = true;
      return;
    }
    audio.muted = false;
    void applyMediaSink(audio, audioSinkId ?? null);
  }, [audioSinkId, isLocal, stream, audioOutputMode]);

  const showAvatar =
    (isLocal && camOff) ||
    !stream ||
    !streamHasEnabledVideo(stream);
  const recovering = linkState === "reconnecting";
  const linkFailed = linkState === "failed";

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
      className={`group relative cursor-pointer overflow-hidden rounded-2xl bg-[#1a1a1a] shadow-lg ring-1 transition ${
        compact ? "aspect-[4/3]" : "aspect-[3/4] sm:aspect-video"
      } ${
        selected
          ? "ring-2 ring-teal-400"
          : requestedAv && canModerate && !isLocal
            ? "ring-2 ring-sky-400"
            : "ring-white/10 hover:ring-white/30"
      }`}
    >
      <video
        ref={videoRef}
        className={`h-full w-full object-contain object-center ${mirrored ? "scale-x-[-1]" : ""} ${
          showAvatar
            ? "opacity-0"
            : recovering || linkFailed
              ? "opacity-60"
              : "opacity-100"
        }`}
        autoPlay
        playsInline
        muted={Boolean(isLocal)}
      />
      {isLocal ? null : (
        <audio
          ref={audioRef}
          className="pointer-events-none absolute start-0 top-0 h-px w-px overflow-hidden opacity-0"
          autoPlay
          playsInline
        />
      )}
      {showAvatar ? (
        <div className="absolute inset-0 flex items-center justify-center bg-gradient-to-br from-[#1e293b] to-[#0f172a]">
          <div
            className={`flex items-center justify-center rounded-full bg-teal-600/90 font-semibold text-white shadow-xl ${
              compact ? "h-12 w-12 text-base" : "h-16 w-16 text-xl"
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
          <button
            type="button"
            title="تأیید دست"
            aria-label="تأیید دست"
            onClick={(e) => {
              e.stopPropagation();
              onAcknowledgeHand?.();
            }}
            className="rounded-full bg-amber-500 px-2 py-0.5 text-[10px] font-semibold text-slate-950 shadow"
          >
            دست
          </button>
        ) : null}
        {requestedAv && canModerate && !isLocal ? (
          <span className="animate-pulse rounded-full bg-sky-500 px-2 py-0.5 text-[10px] font-semibold text-slate-950 shadow">
            درخواست صدا/تصویر
          </span>
        ) : null}
      </div>
      {requestedAv && canModerate && !isLocal ? (
        <div className="absolute inset-x-0 bottom-8 z-20 animate-pulse bg-sky-500 px-2 py-1 text-center text-[11px] font-semibold text-slate-950">
          این دانشجو اجازه صدا و تصویر می‌خواهد
        </div>
      ) : null}
      <PeerAvControls
        compact={compact}
        isLocal={isLocal}
        canModerate={canModerate}
        hasAudio={hasAudio}
        hasVideo={hasVideo}
        requestedAv={requestedAv}
        needsRequest={needsAvRequest}
        requestPending={requestedAv}
        onToggleAudio={onToggleAudio}
        onToggleVideo={onToggleVideo}
        onKick={onKick}
        onRequestAv={onRequestAv}
      />
      <div className="absolute inset-x-0 bottom-0 flex items-center justify-between gap-2 bg-gradient-to-t from-black/80 via-black/40 to-transparent px-2 py-1.5 sm:px-3 sm:py-2">
        <span
          className={`truncate font-medium text-white drop-shadow ${
            compact ? "text-xs" : "text-sm"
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
  onTogglePeerAudio,
  onTogglePeerVideo,
  onKickPeer,
  onRequestAv,
  onAcknowledgeHand,
  handRaisedByUserId,
  localHandRaised,
  requestedByUserId,
  grantedByUserId,
  audioByUserId,
  videoByUserId,
  localNeedsAvRequest,
  audioSinkId,
  audioOutputMode,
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
  onTogglePeerAudio?: (userId: number) => void;
  onTogglePeerVideo?: (userId: number) => void;
  onKickPeer?: (userId: number, connectionId?: string) => void;
  onRequestAv?: () => void;
  onAcknowledgeHand?: (userId: number) => void;
  handRaisedByUserId?: Record<number, boolean>;
  localHandRaised?: boolean;
  requestedByUserId?: Record<number, boolean>;
  grantedByUserId?: Record<number, boolean>;
  audioByUserId?: Record<number, boolean>;
  videoByUserId?: Record<number, boolean>;
  localNeedsAvRequest?: boolean;
  audioSinkId?: string | null;
  audioOutputMode?: AudioOutputMode;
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
      hasAudio: localMicOn,
      hasVideo: localCamOn,
      handRaised: localHandRaised,
      requestedAv: flagForUser(requestedByUserId, selfId),
      grantedAv: flagForUser(grantedByUserId, selfId),
    };
    const others = remotes.map((r) => ({
      key: r.connectionId,
      connectionId: r.connectionId,
      userId: r.userId,
      label: r.userName,
      stream: r.stream,
      isLocal: false,
      isTeacher: Number.isFinite(teacherId) && r.userId === teacherId,
      micOff: !streamHasEnabledAudio(r.stream),
      camOff: !streamHasEnabledVideo(r.stream),
      hasAudio: Boolean(audioByUserId?.[r.userId] ?? r.audioEnabled),
      hasVideo: Boolean(videoByUserId?.[r.userId] ?? r.videoEnabled),
      linkState: r.linkState,
      handRaised: flagForUser(handRaisedByUserId, r.userId),
      requestedAv: flagForUser(requestedByUserId, r.userId),
      grantedAv: flagForUser(grantedByUserId, r.userId),
    }));
    return [local, ...others];
  }, [
    audioByUserId,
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
    videoByUserId,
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
        mirrored={p.isLocal}
        isLocal={p.isLocal}
        isTeacher={p.isTeacher}
        compact={compact}
        selected={!compact && p.userId === spotlightUserId}
        micOff={p.micOff}
        camOff={p.camOff}
        hasAudio={p.hasAudio}
        hasVideo={p.hasVideo}
        linkState={p.linkState}
        canModerate={canModerate}
        requestedAv={p.requestedAv}
        needsAvRequest={Boolean(p.isLocal && localNeedsAvRequest)}
        onToggleAudio={() => onTogglePeerAudio?.(p.userId)}
        onToggleVideo={() => onTogglePeerVideo?.(p.userId)}
        onKick={() => onKickPeer?.(p.userId, p.connectionId)}
        onRequestAv={onRequestAv}
        handRaised={p.handRaised}
        onAcknowledgeHand={() => onAcknowledgeHand?.(p.userId)}
        audioSinkId={audioSinkId}
        audioOutputMode={audioOutputMode}
        onSelect={() => onSelectTile?.(p.userId)}
      />
    );
  }

  return (
    <div className="relative flex min-w-0 flex-col gap-3">
      {stage ? (
        <div className="mx-auto w-full max-w-3xl">
          <div className="max-h-[42vh] w-full overflow-hidden rounded-2xl sm:max-h-[52vh] lg:max-h-[58vh]">
            {renderTile(stage, false)}
          </div>
        </div>
      ) : null}
      {stageFooter ? <div className="w-full">{stageFooter}</div> : null}
      {strip.length > 0 ? (
        <div
          data-testid="participant-strip"
          className="absolute inset-x-0 bottom-2 z-10 flex min-w-0 gap-2 overflow-x-auto px-2 pb-1 [scrollbar-width:none] sm:static sm:grid sm:grid-cols-2 sm:gap-3 sm:px-1 sm:pb-2 lg:grid-cols-4 xl:grid-cols-5"
        >
          {strip.map((p) => (
            <div
              key={p.key}
              className="w-32 min-w-32 shrink-0 sm:w-full sm:min-w-0"
            >
              {renderTile(p, true)}
            </div>
          ))}
        </div>
      ) : null}
    </div>
  );
}
