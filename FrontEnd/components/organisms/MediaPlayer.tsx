"use client";

import { useEffect, useRef } from "react";

import type { LibraryItem } from "@models/index";
import { applyMediaSink, playMediaElement } from "@lib/classroomAudio";
import type { LibraryPlaybackState } from "@hooks/useClassroomHub";
import type { AudioOutputMode } from "@lib/audioOutputRoute";

export default function MediaPlayer({
  item,
  canControl = false,
  synchronized = false,
  playback,
  audioSinkId,
  audioOutputMode = "headset",
  onPlaybackChange,
}: {
  item: LibraryItem | null;
  canControl?: boolean;
  synchronized?: boolean;
  playback?: LibraryPlaybackState | null;
  audioSinkId?: string | null;
  audioOutputMode?: AudioOutputMode;
  onPlaybackChange?: (action: LibraryPlaybackState["action"], position: number) => void;
}) {
  const mediaRef = useRef<HTMLMediaElement | null>(null);
  const applyingRemoteRef = useRef(false);

  useEffect(() => {
    if (!mediaRef.current || audioSinkId == null) return;
    void applyMediaSink(mediaRef.current, audioSinkId);
  }, [audioSinkId, item?.fileUrl, audioOutputMode]);

  useEffect(() => {
    const media = mediaRef.current;
    if (!media || !playback) return;
    applyingRemoteRef.current = true;
    if (Math.abs(media.currentTime - playback.position) > 0.35) {
      media.currentTime = playback.position;
    }
    if (playback.action === "play") playMediaElement(media);
    if (playback.action === "pause") media.pause();
    window.setTimeout(() => {
      applyingRemoteRef.current = false;
    }, 0);
  }, [playback]);

  function notify(action: LibraryPlaybackState["action"]) {
    if (canControl && !applyingRemoteRef.current) {
      onPlaybackChange?.(action, mediaRef.current?.currentTime ?? 0);
    }
  }
  if (!item) {
    return (
      <div className="flex h-48 items-center justify-center rounded-xl border border-dashed border-white/15 text-sm text-slate-400">
        رسانه‌ای انتخاب نشده
      </div>
    );
  }

  if (item.mediaType === "pdf") {
    return (
      <iframe
        title={item.title}
        src={item.fileUrl}
        className="h-[420px] w-full rounded-xl border border-white/10 bg-white"
      />
    );
  }

  if (item.mediaType === "audio") {
    return (
      <div className="rounded-xl border border-white/10 bg-[#0f1b28] p-4">
        <p className="mb-3 text-sm text-white">{item.title}</p>
        <audio
          ref={mediaRef as React.RefObject<HTMLAudioElement>}
          controls={!synchronized || canControl}
          data-classroom-media={synchronized ? "true" : undefined}
          className={`w-full ${synchronized && !canControl ? "pointer-events-none" : ""}`}
          src={item.fileUrl}
          dir="ltr"
          muted={audioOutputMode === "muted"}
          onPlay={() => synchronized && notify("play")}
          onPause={() => synchronized && notify("pause")}
          onSeeking={() => synchronized && notify("seek")}
        />
      </div>
    );
  }

  if (item.mediaType === "video") {
    return (
      <video
        ref={mediaRef as React.RefObject<HTMLVideoElement>}
        controls={!synchronized || canControl}
        data-classroom-media={synchronized ? "true" : undefined}
        className={`w-full rounded-xl border border-white/10 bg-black ${
          synchronized && !canControl ? "pointer-events-none" : ""
        }`}
        src={item.fileUrl}
        dir="ltr"
        muted={audioOutputMode === "muted"}
        onPlay={() => synchronized && notify("play")}
        onPause={() => synchronized && notify("pause")}
        onSeeking={() => synchronized && notify("seek")}
      />
    );
  }

  return (
    <a
      href={item.fileUrl}
      target="_blank"
      rel="noreferrer"
      className="text-sm text-teal-300 underline"
    >
      دانلود {item.title}
    </a>
  );
}
