"use client";

import { useEffect, useRef } from "react";

import { Icon } from "@components/ui/kit";
import type { LibraryPlaybackState } from "@hooks/useClassroomHub";
import type { AudioOutputMode } from "@lib/audioOutputRoute";
import { applyMediaSink, playMediaElement } from "@lib/classroomAudio";
import type { LibraryItem } from "@models/index";

/**
 * Library media on the stage. With `synchronized`, the teacher's play/pause/seek is mirrored to everyone
 * (SetClassroomMediaPlayback); students cannot drive the shared timeline.
 */
export default function SyncedMedia({
  item,
  canControl,
  synchronized,
  playback,
  audioSinkId,
  audioOutputMode = "headset",
  onPlaybackChange,
  onClose,
  closeLabel,
}: {
  item: LibraryItem;
  canControl: boolean;
  synchronized: boolean;
  playback?: LibraryPlaybackState | null;
  audioSinkId?: string | null;
  audioOutputMode?: AudioOutputMode;
  onPlaybackChange?: (action: LibraryPlaybackState["action"], position: number) => void;
  onClose?: () => void;
  closeLabel?: string;
}) {
  const mediaRef = useRef<HTMLMediaElement | null>(null);
  const applyingRemote = useRef(false);

  useEffect(() => {
    if (!mediaRef.current || audioSinkId == null) return;
    void applyMediaSink(mediaRef.current, audioSinkId);
  }, [audioSinkId, item.fileUrl, audioOutputMode]);

  useEffect(() => {
    const media = mediaRef.current;
    if (!media || !playback) return;
    applyingRemote.current = true;
    if (Math.abs(media.currentTime - playback.position) > 0.35) media.currentTime = playback.position;
    if (playback.action === "play") playMediaElement(media);
    if (playback.action === "pause") media.pause();
    window.setTimeout(() => {
      applyingRemote.current = false;
    }, 0);
  }, [playback]);

  function notify(action: LibraryPlaybackState["action"]) {
    if (canControl && !applyingRemote.current) onPlaybackChange?.(action, mediaRef.current?.currentTime ?? 0);
  }

  const locked = synchronized && !canControl;
  const common = {
    controls: !locked,
    "data-classroom-media": synchronized ? "true" : undefined,
    src: item.fileUrl,
    dir: "ltr" as const,
    muted: audioOutputMode === "muted",
    onPlay: () => synchronized && notify("play"),
    onPause: () => synchronized && notify("pause"),
    onSeeking: () => synchronized && notify("seek"),
    style: locked ? { pointerEvents: "none" as const } : undefined,
  };

  return (
    <div className="board" style={{ display: "flex", flexDirection: "column", background: "var(--tile)", color: "var(--stext)" }}>
      <div className="row gap-s" style={{ padding: "12px 16px" }}>
        <Icon name={item.mediaType === "audio" ? "audio" : item.mediaType === "video" ? "play" : "file"} />
        <b className="lat ltr grow" style={{ textAlign: "start", whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
          {item.title}
        </b>
        {synchronized ? (
          <span className="rchip" style={{ background: "var(--tile-2)" }}>
            <span className="lv" />
            {canControl ? "برای همه پخش می‌شود" : "استاد پخش می‌کند"}
          </span>
        ) : null}
        {onClose ? (
          <button type="button" className="btn sm onnavy" onClick={onClose}>
            {closeLabel ?? "بستن"}
          </button>
        ) : null}
      </div>
      <div style={{ flex: 1, minHeight: 0, display: "grid", placeItems: "center", padding: 16 }}>
        {item.mediaType === "audio" ? (
          <div className="col gap-m" style={{ width: "min(560px,100%)", alignItems: "center" }}>
            <span className="ico l" style={{ width: 72, height: 72, borderRadius: "50%", background: "var(--tile-2)", color: "var(--teal-l)" }}>
              <Icon name="audio" size="l" />
            </span>
            <audio ref={mediaRef as React.RefObject<HTMLAudioElement>} {...common} style={{ ...common.style, width: "100%" }} />
            {locked ? <span className="xs" style={{ color: "var(--smuted)" }}>پخش، توقف و جابه‌جایی را استاد کنترل می‌کند.</span> : null}
          </div>
        ) : item.mediaType === "video" ? (
          <video ref={mediaRef as React.RefObject<HTMLVideoElement>} playsInline {...common} style={{ ...common.style, maxWidth: "100%", maxHeight: "100%", borderRadius: 12, background: "#000" }} />
        ) : item.mediaType === "pdf" ? (
          <iframe title={item.title} src={item.fileUrl} style={{ width: "100%", height: "100%", border: 0, borderRadius: 12, background: "#fff" }} />
        ) : (
          <a className="btn pri" href={item.fileUrl} target="_blank" rel="noopener noreferrer">
            <Icon name="download" size="s" />
            دانلود {item.title}
          </a>
        )}
      </div>
    </div>
  );
}
