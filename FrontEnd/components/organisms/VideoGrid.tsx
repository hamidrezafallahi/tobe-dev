"use client";

import { useEffect, useMemo, useRef } from "react";

import type { RemotePeer } from "@hooks/useWebRtcMesh";

function VideoTile({
  stream,
  label,
  muted,
  mirrored,
  isLocal,
  micOff,
  camOff,
}: {
  stream?: MediaStream;
  label: string;
  muted?: boolean;
  mirrored?: boolean;
  isLocal?: boolean;
  micOff?: boolean;
  camOff?: boolean;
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

  const showAvatar = camOff || !stream || stream.getVideoTracks().every((t) => !t.enabled);

  return (
    <div className="group relative aspect-video overflow-hidden rounded-2xl bg-[#1a1a1a] shadow-lg ring-1 ring-white/10">
      <video
        ref={videoRef}
        className={`h-full w-full object-cover ${mirrored ? "scale-x-[-1]" : ""} ${
          showAvatar ? "opacity-0" : "opacity-100"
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
}: {
  localStream: MediaStream | null;
  remotes: RemotePeer[];
  localLabel: string;
  localMicOn: boolean;
  localCamOn: boolean;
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
      />
      {remotes.map((r) => (
        <VideoTile
          key={r.connectionId}
          stream={r.stream}
          label={r.userName}
          muted={false}
          micOff={!r.audioEnabled}
          camOff={!r.videoEnabled}
        />
      ))}
    </div>
  );
}
