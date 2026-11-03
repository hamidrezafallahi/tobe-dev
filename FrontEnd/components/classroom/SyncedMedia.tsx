"use client";

import { useEffect, useRef, useState } from "react";

import { Icon } from "@components/ui/kit";
import type { LibraryPlaybackState } from "@hooks/useClassroomHub";
import type { AudioOutputMode } from "@lib/audioOutputRoute";
import { applyMediaSink, playMediaElement } from "@lib/classroomAudio";
import { fa } from "@lib/fa";
import { endSession, hasSessionFlag, isTokenRejected, refreshSession } from "@lib/session";
import { isPreparingPlayback, type LibraryItem } from "@models/index";

type LoadFailure = { kind: "format" | "auth" | "forbidden" | "missing" | "other"; status: number };

/** HTTP status of the file's first byte (0 when the request itself failed) and whether the API refused the token. */
async function probeStatus(url: string): Promise<{ status: number; tokenRejected: boolean }> {
  try {
    const res = await fetch(url, { headers: { Range: "bytes=0-0" }, credentials: "include", cache: "no-store" });
    void res.body?.cancel();
    return { status: res.status, tokenRejected: isTokenRejected(res.status, res.headers) };
  } catch {
    return { status: 0, tokenRejected: false };
  }
}

/**
 * Media elements report every failed load as "format not supported", even a 401/403/404. On error,
 * ask the server what happened, refresh an expired session and try once more; only a file the server
 * did deliver is called an unsupported format.
 */
function useMediaSource(url: string) {
  const [state, setState] = useState({ url, attempt: 0, failure: null as LoadFailure | null });
  const current = state.url === url ? state : { url, attempt: 0, failure: null };
  const src = current.attempt ? `${url}${url.includes("?") ? "&" : "?"}attempt=${current.attempt}` : url;

  async function onError() {
    const { status, tokenRejected } = await probeStatus(url);
    const delivered = status >= 200 && status < 300;
    // A session that can no longer be renewed goes to the login page, not to an "expired" note on the player.
    const signedIn = hasSessionFlag();
    if (current.attempt === 0 && (delivered || status === 400 || status === 401)) {
      if (!delivered && (await refreshSession()) === "ended") {
        void endSession(signedIn);
        return;
      }
      setState({ url, attempt: 1, failure: null });
      return;
    }
    if (tokenRejected) void endSession(signedIn);
    const kind = delivered ? "format" : status === 401 ? "auth" : status === 403 ? "forbidden" : status === 404 ? "missing" : "other";
    setState({ url, attempt: current.attempt, failure: { kind, status } });
  }

  const retry = () => setState({ url, attempt: current.attempt + 1, failure: null });
  return { src, failure: current.failure, onError: () => void onError(), retry };
}

/**
 * Shown instead of a player when the file could not be loaded or this browser cannot decode it. A file the
 * server is still converting for every device gets a "being prepared" note: the player reloads on its own
 * when the copy is ready (LibraryPlaybackReady changes the source).
 */
function LoadProblem({ item, failure, onRetry }: { item: LibraryItem; failure: LoadFailure; onRetry: () => void }) {
  if (failure.kind === "format" && isPreparingPlayback(item))
    return (
      <div className="col gap-s" role="status" style={{ alignItems: "center", textAlign: "center", maxWidth: 420 }}>
        <span className="lv" />
        <span className="sm">این فایل در حال آماده‌سازی برای پخش روی همهٔ دستگاه‌هاست؛ به‌محض آماده شدن، خودکار پخش می‌شود.</span>
      </div>
    );
  const text =
    failure.kind === "format"
      ? "این فایل روی این دستگاه پخش نشد."
      : failure.kind === "auth"
        ? "نشست شما تمام شده است؛ صفحه را تازه کنید یا دوباره وارد شوید."
        : failure.kind === "forbidden"
          ? "اجازهٔ باز کردن این فایل را ندارید."
          : failure.kind === "missing"
            ? "فایل روی سرور پیدا نشد؛ ممکن است حذف شده باشد."
            : failure.status
              ? `فایل از سرور دریافت نشد (خطای ${fa(failure.status)}).`
              : "فایل دریافت نشد؛ اتصال اینترنت را بررسی کنید.";
  return (
    <div className="col gap-s" role="alert" style={{ alignItems: "center", textAlign: "center", maxWidth: 420 }}>
      <span className="sm">{text}</span>
      {failure.kind === "format" ? (
        <a className="btn pri sm" href={item.fileUrl} target="_blank" rel="noopener noreferrer">
          <Icon name="download" size="s" />
          دانلود و پخش در دستگاه
        </a>
      ) : (
        <button type="button" className="btn pri sm" onClick={onRetry}>
          تلاش دوباره
        </button>
      )}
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
  audioOutputMode = "auto",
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
  const source = useMediaSource(item.playUrl ?? item.fileUrl);

  useEffect(() => {
    if (!mediaRef.current || audioSinkId == null) return;
    void applyMediaSink(mediaRef.current, audioSinkId);
  }, [audioSinkId, source.src, source.failure, audioOutputMode]);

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
    src: source.src,
    dir: "ltr" as const,
    muted: audioOutputMode === "muted",
    onPlay: () => synchronized && notify("play"),
    onPause: () => synchronized && notify("pause"),
    onSeeking: () => synchronized && notify("seek"),
    onError: source.onError,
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
        {source.failure ? (
          <LoadProblem item={item} failure={source.failure} onRetry={source.retry} />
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
  const source = useMediaSource(item.playUrl ?? item.fileUrl);

  useEffect(() => {
    if (!mediaRef.current || audioSinkId == null) return;
    void applyMediaSink(mediaRef.current, audioSinkId);
  }, [audioSinkId, source.src, source.failure]);

  const common = {
    controls: true,
    autoPlay: true,
    src: source.src,
    dir: "ltr" as const,
    muted,
    onError: source.onError,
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
      {source.failure ? (
        <LoadProblem item={item} failure={source.failure} onRetry={source.retry} />
      ) : item.mediaType === "audio" ? (
        <audio ref={mediaRef as React.RefObject<HTMLAudioElement>} {...common} style={{ width: "100%" }} />
      ) : (
        <video ref={mediaRef as React.RefObject<HTMLVideoElement>} playsInline {...common} style={{ width: "100%", maxHeight: 220, borderRadius: 10, background: "#000" }} />
      )}
    </div>
  );
}
