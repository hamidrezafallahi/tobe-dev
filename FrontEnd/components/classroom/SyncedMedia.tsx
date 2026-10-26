"use client";

import { useEffect, useRef, useState } from "react";

import { Icon } from "@components/ui/kit";
import type { LibraryPlaybackState } from "@hooks/useClassroomHub";
import type { AudioOutputMode } from "@lib/audioOutputRoute";
import { applyMediaSink, playMediaElement } from "@lib/classroomAudio";
import type { LibraryItem } from "@models/index";

/** Shown instead of a player when this browser cannot decode the file (e.g. some MKV/AVI/WMA). */
function Unplayable({ item }: { item: LibraryItem }) {
  return (
    <div className="col gap-s" style={{ alignItems: "center", textAlign: "center", maxWidth: 420 }}>
      <span className="sm">این قالب در مرورگر شما پخش نمی‌شود.</span>
      <a className="btn pri sm" href={item.fileUrl} target="_blank" rel="noopener noreferrer">
        <Icon name="download" size="s" />
        دانلود و پخش در دستگاه
      </a>
    </div>
  );
}

/**
 * Library media on the stage. With `synchronized`, the teacher's play/pause/seek is mirrored to everyone
 * (SetClassroomMediaPlayback); students cannot drive the shared timeline. Without it, everyone plays
 * the file on their own device with their own controls.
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
  const [failedUrl, setFailedUrl] = useState<string | null>(null);
  const failed = failedUrl === item.fileUrl;

  useEffect(() => {
    if (!mediaRef.current || audioSinkId == null) return;
    void applyMediaSink(mediaRef.current, audioSinkId);
  }, [audioSinkId, item.fileUrl, audioOutputMode]);

  useEffect(() => {
    const media = mediaRef.current;
    if (!media || !playback || !synchronized) return;
    applyingRemote.current = true;
    if (Math.abs(media.currentTime - playback.position) > 0.35) media.currentTime = playback.position;
    if (playback.action === "play") playMediaElement(media);
    if (playback.action === "pause") media.pause();
    window.setTimeout(() => {
      applyingRemote.current = false;
    }, 0);
  }, [playback, synchronized]);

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
    onError: () => setFailedUrl(item.fileUrl),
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
        ) : item.mediaType === "audio" || item.mediaType === "video" ? (
          <span className="rchip" style={{ background: "var(--tile-2)" }}>
            هر کس برای خودش پخش می‌کند
          </span>
        ) : null}
        {onClose ? (
          <button type="button" className="btn sm onnavy" onClick={onClose}>
            {closeLabel ?? "بستن"}
          </button>
        ) : null}
      </div>
      <div style={{ flex: 1, minHeight: 0, display: "grid", placeItems: "center", padding: 16 }}>
        {failed ? (
          <Unplayable item={item} />
        ) : item.mediaType === "audio" ? (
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

/** A file someone plays only for themselves, from the Files panel: own controls, nothing is shared. */
export function PersonalPlayer({
  item,
  audioSinkId,
  muted,
  onClose,
}: {
  item: LibraryItem;
  audioSinkId?: string | null;
  muted?: boolean;
  onClose: () => void;
}) {
  const mediaRef = useRef<HTMLMediaElement | null>(null);
  const [failedUrl, setFailedUrl] = useState<string | null>(null);
  const failed = failedUrl === item.fileUrl;

  useEffect(() => {
    if (!mediaRef.current || audioSinkId == null) return;
    void applyMediaSink(mediaRef.current, audioSinkId);
  }, [audioSinkId, item.fileUrl]);

  const common = {
    controls: true,
    autoPlay: true,
    src: item.fileUrl,
    dir: "ltr" as const,
    muted,
    onError: () => setFailedUrl(item.fileUrl),
  };

  return (
    <div className="card s col gap-s" style={{ background: "var(--tile)", color: "var(--stext)", borderColor: "transparent" }}>
      <div className="row gap-s">
        <Icon name={item.mediaType === "audio" ? "audio" : "play"} size="s" />
        <b className="sm lat ltr grow" style={{ textAlign: "start", whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
          {item.title}
        </b>
        <span className="xs" style={{ color: "var(--smuted)" }}>فقط برای شما</span>
        <button type="button" className="btn xs ic onnavy" onClick={onClose} aria-label="بستن پخش">
          <Icon name="x" size="s" />
        </button>
      </div>
      {failed ? (
        <Unplayable item={item} />
      ) : item.mediaType === "audio" ? (
        <audio ref={mediaRef as React.RefObject<HTMLAudioElement>} {...common} style={{ width: "100%" }} />
      ) : (
        <video ref={mediaRef as React.RefObject<HTMLVideoElement>} playsInline {...common} style={{ width: "100%", maxHeight: 220, borderRadius: 10, background: "#000" }} />
      )}
    </div>
  );
}
