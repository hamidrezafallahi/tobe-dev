"use client";

import { useCallback, useEffect, useRef, useState, type SyntheticEvent } from "react";

import { Icon } from "@components/ui/kit";
import type { LibraryPlaybackState } from "@hooks/useClassroomHub";
import type { AudioOutputMode } from "@lib/audioOutputRoute";
import { applyMediaSink, playMediaElement } from "@lib/classroomAudio";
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

/** Waits between quiet reloads after a dropped connection; the last one repeats for as long as it takes. */
const RELOAD_DELAYS_MS = [1000, 2000, 4000, 8000, 15000];

type SourceState = { url: string; attempt: number; failure: LoadFailure | null; refreshed: boolean; reloading: boolean };

/**
 * Media elements report every failed load as "format not supported", even a 401/403/404. On error,
 * ask the server what happened, refresh an expired session and try once more; only a file the server
 * did deliver is called an unsupported format. A dropped connection or a busy server is never shown as
 * an error: the player reloads quietly, again and again, and picks up where the class is.
 */
function useMediaSource(url: string) {
  const fresh: SourceState = { url, attempt: 0, failure: null, refreshed: false, reloading: false };
  const [state, setState] = useState<SourceState>(fresh);
  const current = state.url === url ? state : fresh;
  const src = current.attempt ? `${url}${url.includes("?") ? "&" : "?"}attempt=${current.attempt}` : url;
  const timer = useRef<number | undefined>(undefined);
  useEffect(() => () => window.clearTimeout(timer.current), []);

  function reload(after: number, patch: Partial<SourceState> = {}) {
    window.clearTimeout(timer.current);
    setState({ ...current, ...patch, failure: null, reloading: after > 0 });
    timer.current = window.setTimeout(
      () => setState((s) => (s.url === url ? { ...s, attempt: s.attempt + 1, failure: null, reloading: false } : s)),
      after
    );
  }
  const reloadLater = () => reload(RELOAD_DELAYS_MS[Math.min(current.attempt, RELOAD_DELAYS_MS.length - 1)]);

  async function onError(code: number | undefined) {
    if (code === 1 || code === 2) {
      // MEDIA_ERR_ABORTED / MEDIA_ERR_NETWORK: the download was cut.
      reloadLater();
      return;
    }
    const { status, tokenRejected } = await probeStatus(url);
    const delivered = status >= 200 && status < 300;
    if (status === 0 || status === 408 || status === 429 || status >= 500) {
      reloadLater();
      return;
    }
    // A session that can no longer be renewed goes to the login page, not to an "expired" note on the player.
    const signedIn = hasSessionFlag();
    if (!current.refreshed && (delivered || status === 400 || status === 401)) {
      if (!delivered && (await refreshSession()) === "ended") {
        void endSession(signedIn);
        return;
      }
      reload(0, { refreshed: true });
      return;
    }
    if (tokenRejected) void endSession(signedIn);
    const kind = delivered ? "format" : status === 401 ? "auth" : status === 403 ? "forbidden" : status === 404 ? "missing" : "other";
    setState({ ...current, failure: { kind, status }, reloading: false });
  }

  const retry = () => reload(0);
  return {
    src,
    failure: current.failure,
    reloading: current.reloading,
    onError: (e: SyntheticEvent<HTMLMediaElement>) => void onError(e.currentTarget.error?.code),
    retry,
  };
}

/** Where the class media is now: the last action's position plus how long it has been running since it arrived. */
function livePosition(p: LibraryPlaybackState): number {
  const playing = p.playing ?? p.action === "play";
  return p.position + (playing && p.receivedAt ? (Date.now() - p.receivedAt) / 1000 : 0);
}

function seekTo(media: HTMLMediaElement, position: number, tolerance: number) {
  if (Math.abs(media.currentTime - position) <= tolerance) return;
  try {
    media.currentTime = position;
  } catch {
    /* not seekable yet: loadedmetadata follows again */
  }
}

/** A student this far behind the class (after buffering) is moved to where the class is. */
const DRIFT_SECONDS = 1.5;

/**
 * Shown instead of a player when the file could not be loaded or this browser cannot decode it. A file the
 * server is still converting for every device gets a "being prepared" note: the player reloads on its own
 * when the copy is ready (LibraryPlaybackReady changes the source).
 */
function LoadProblem({ item, failure, onRetry }: { item: LibraryItem; failure: LoadFailure; onRetry: () => void }) {
  if (failure.kind === "format" && isPreparingPlayback(item))
    return (
      <div className="flex flex-col gap-2" role="status" style={{ alignItems: "center", textAlign: "center", maxWidth: 420 }}>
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
              ? "فایل از سرور دریافت نشد؛ کمی بعد دوباره تلاش کنید."
              : "فایل دریافت نشد؛ اتصال اینترنت را بررسی کنید.";
  return (
    <div className="flex flex-col gap-2" role="alert" style={{ alignItems: "center", textAlign: "center", maxWidth: 420 }}>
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

type SyncedMediaProps = {
  item: LibraryItem;
  canControl: boolean;
  synchronized: boolean;
  playback?: LibraryPlaybackState | null;
  audioSinkId?: string | null;
  audioOutputMode?: AudioOutputMode;
  onPlaybackChange?: (action: LibraryPlaybackState["action"], position: number) => void;
  onClose?: () => void;
  closeLabel?: string;
  /** Server delivery: the media bot's stream from the LiveKit room (Media__SharedPlayback=server). */
  serverStream?: MediaStream | null;
};

/**
 * Library media on the stage. With `synchronized`, the teacher's play/pause/seek is mirrored to everyone
 * (SetClassroomMediaPlayback); students cannot drive the shared timeline. Without it, everyone plays
 * the file on their own device with their own controls. Class media the server plays (delivery "server")
 * is shown from the media bot's stream instead of being loaded by this browser.
 */
export default function SyncedMedia(props: SyncedMediaProps) {
  const { item, synchronized } = props;
  if (synchronized && item.delivery === "server" && (item.mediaType === "audio" || item.mediaType === "video"))
    return <ServerStreamMedia {...props} />;
  return <BrowserSyncedMedia {...props} />;
}

function formatTime(sec: number): string {
  const s = Math.max(0, Math.floor(sec));
  const h = Math.floor(s / 3600);
  const m = Math.floor((s % 3600) / 60);
  const r = String(s % 60).padStart(2, "0");
  return h ? `${h}:${String(m).padStart(2, "0")}:${r}` : `${m}:${r}`;
}

/**
 * The class file as the server plays it: one stream for everyone, from the LiveKit room. Nothing is downloaded
 * here; the teacher's button and seek bar send play/pause/seek, which the server applies to the stream.
 */
function ServerStreamMedia({
  item,
  canControl,
  playback,
  audioSinkId,
  audioOutputMode = "auto",
  onPlaybackChange,
  onClose,
  closeLabel,
  serverStream,
}: SyncedMediaProps) {
  const videoRef = useRef<HTMLVideoElement | null>(null);
  const [needsTap, setNeedsTap] = useState(false);
  const [, setTick] = useState(0);
  const [dragging, setDragging] = useState<number | null>(null);
  const duration = item.durationSec ?? 0;
  const playing = Boolean(playback && (playback.playing ?? playback.action === "play"));
  const showPicture = item.hasVideo ?? item.mediaType === "video";

  // The seek bar and the clock move while the file plays.
  useEffect(() => {
    if (!playing) return;
    const t = window.setInterval(() => setTick((n) => n + 1), 500);
    return () => window.clearInterval(t);
  }, [playing]);
  const raw = playback ? livePosition(playback) : 0;
  const position = duration ? Math.min(raw, duration) : raw;
  const ended = duration > 0 && position >= duration - 0.25;

  const start = useCallback(() => {
    const el = videoRef.current;
    if (!el) return;
    void el
      .play()
      .then(() => setNeedsTap(false))
      .catch((e: unknown) => {
        if ((e as { name?: string })?.name === "NotAllowedError") setNeedsTap(true);
      });
  }, []);

  useEffect(() => {
    const el = videoRef.current;
    if (!el) return;
    if (el.srcObject !== serverStream) el.srcObject = serverStream ?? null;
    if (serverStream) start();
  }, [serverStream, start]);

  useEffect(() => {
    if (!videoRef.current || audioSinkId == null) return;
    void applyMediaSink(videoRef.current, audioSinkId);
  }, [audioSinkId, serverStream, audioOutputMode]);

  function tapToPlay() {
    // Inside the tap, so the browser allows sound.
    playMediaElement(videoRef.current);
    setNeedsTap(false);
  }

  function togglePlay() {
    if (playing) onPlaybackChange?.("pause", position);
    else onPlaybackChange?.("play", ended ? 0 : position);
  }

  function commitSeek() {
    if (dragging == null) return;
    onPlaybackChange?.("seek", dragging);
    setDragging(null);
  }

  const status = serverStream ? null : "در حال اتصال به پخش کلاس…";
  const shown = dragging ?? position;

  return (
    <div className="board" style={{ display: "flex", flexDirection: "column", background: "var(--tile)", color: "var(--stext)" }}>
      <div className="flex items-center gap-2" style={{ padding: "12px 16px" }}>
        <Icon name={item.mediaType === "audio" ? "audio" : "play"} />
        <b className="lat ltr min-w-0 flex-1" style={{ textAlign: "start", whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
          {item.title}
        </b>
        <span className="rchip" style={{ background: "var(--tile-2)" }}>
          <span className="lv" />
          {canControl ? "برای همه پخش می‌شود" : "استاد پخش می‌کند"}
        </span>
        {onClose ? (
          <button type="button" className="btn sm onnavy" onClick={onClose}>
            {closeLabel ?? "بستن"}
          </button>
        ) : null}
      </div>
      <div style={{ flex: 1, minHeight: 0, display: "grid", placeItems: "center", padding: 16, position: "relative" }}>
        {needsTap ? (
          <button type="button" className="btn pri" onClick={tapToPlay} style={{ position: "absolute", zIndex: 2, insetInline: 0, margin: "0 auto", width: "fit-content" }}>
            <Icon name="play" size="s" />
            {item.mediaType === "audio" ? "شنیدن فایل استاد" : "دیدن فایل استاد"}
          </button>
        ) : null}
        {status ? (
          <span className="rchip" role="status" style={{ position: "absolute", top: 8, zIndex: 2, background: "rgba(5,12,20,.82)" }}>
            <span className="lv" />
            {status}
          </span>
        ) : null}
        {showPicture ? null : (
          <span className="ico l" style={{ width: 72, height: 72, borderRadius: "50%", background: "var(--tile-2)", color: "var(--teal-l)" }}>
            <Icon name="audio" size="l" />
          </span>
        )}
        {/* One element carries picture and sound; for an audio file it stays out of sight. */}
        <video
          ref={videoRef}
          data-classroom-media="true"
          playsInline
          autoPlay
          muted={audioOutputMode === "muted"}
          onLoadedMetadata={start}
          style={
            showPicture
              ? { maxWidth: "100%", maxHeight: "100%", borderRadius: 12, background: "#000" }
              : { position: "absolute", width: 1, height: 1, opacity: 0, pointerEvents: "none" }
          }
        />
      </div>
      <div className="flex items-center gap-2" dir="ltr" style={{ padding: "8px 16px 14px", alignItems: "center" }}>
        {canControl ? (
          <button
            type="button"
            className="btn sm onnavy"
            onClick={togglePlay}
            aria-label={playing ? "توقف برای همه" : "پخش برای همه"}
            title={playing ? "توقف برای همه" : "پخش برای همه"}
          >
            <Icon name={playing ? "pause" : "play"} size="s" />
          </button>
        ) : null}
        <span className="xs lat" style={{ minWidth: 44, textAlign: "center" }}>{formatTime(shown)}</span>
        <input
          type="range"
          className="min-w-0 flex-1"
          min={0}
          max={duration || 1}
          step={0.5}
          value={duration ? shown : 0}
          disabled={!canControl || !duration}
          aria-label="جابه‌جایی در فایل"
          onChange={(e) => setDragging(Number(e.currentTarget.value))}
          onPointerUp={commitSeek}
          onKeyUp={commitSeek}
          onBlur={commitSeek}
        />
        <span className="xs lat" style={{ minWidth: 44, textAlign: "center" }}>{duration ? formatTime(duration) : "--:--"}</span>
      </div>
      {canControl ? null : (
        <span className="xs" style={{ color: "var(--smuted)", padding: "0 16px 12px", textAlign: "center" }}>
          پخش، توقف و جابه‌جایی را استاد کنترل می‌کند.
        </span>
      )}
    </div>
  );
}

function BrowserSyncedMedia({
  item,
  canControl,
  synchronized,
  playback,
  audioSinkId,
  audioOutputMode = "auto",
  onPlaybackChange,
  onClose,
  closeLabel,
}: SyncedMediaProps) {
  const mediaRef = useRef<HTMLMediaElement | null>(null);
  const applyingRemote = useRef(false);
  const source = useMediaSource(item.playUrl ?? item.fileUrl);
  // The browser refused to start sound without a tap (phones, Safari): a button replaces the error it would be.
  const [needsTap, setNeedsTap] = useState(false);
  const [buffering, setBuffering] = useState(false);
  const locked = synchronized && !canControl;
  const playbackRef = useRef(playback);
  playbackRef.current = playback;

  useEffect(() => {
    if (!mediaRef.current || audioSinkId == null) return;
    void applyMediaSink(mediaRef.current, audioSinkId);
  }, [audioSinkId, source.src, source.failure, audioOutputMode]);

  /** Put this device where the teacher is: same moment, playing or paused. */
  function follow() {
    const media = mediaRef.current;
    const p = playbackRef.current;
    if (!media || !p || !synchronized) return;
    applyingRemote.current = true;
    seekTo(media, livePosition(p), 0.35);
    if (p.playing ?? p.action === "play") {
      void media
        .play()
        .then(() => setNeedsTap(false))
        .catch((e: unknown) => {
          if ((e as { name?: string })?.name === "NotAllowedError" && !canControl) setNeedsTap(true);
        });
    } else {
      media.pause();
      setNeedsTap(false);
    }
    window.setTimeout(() => {
      applyingRemote.current = false;
    }, 0);
  }

  useEffect(follow, [playback, synchronized]); // eslint-disable-line react-hooks/exhaustive-deps

  // Buffering leaves a student behind; every few seconds, catch up with the class if needed.
  useEffect(() => {
    if (!locked || !(playback?.playing ?? playback?.action === "play")) return;
    const t = window.setInterval(() => {
      const media = mediaRef.current;
      const p = playbackRef.current;
      if (media && p && !media.paused && !media.seeking) seekTo(media, livePosition(p), DRIFT_SECONDS);
    }, 5000);
    return () => window.clearInterval(t);
  }, [locked, playback]);

  function tapToPlay() {
    const media = mediaRef.current;
    if (!media) return;
    if (playbackRef.current) seekTo(media, livePosition(playbackRef.current), 0.35);
    // Called inside the tap, so the browser allows sound.
    playMediaElement(media);
    setNeedsTap(false);
  }

  function notify(action: LibraryPlaybackState["action"]) {
    if (canControl && !applyingRemote.current) onPlaybackChange?.(action, mediaRef.current?.currentTime ?? 0);
  }

  const common = {
    controls: !locked,
    "data-classroom-media": synchronized ? "true" : undefined,
    src: source.src,
    dir: "ltr" as const,
    muted: audioOutputMode === "muted",
    preload: "auto" as const,
    onPlay: () => synchronized && notify("play"),
    onPause: () => synchronized && notify("pause"),
    onSeeking: () => synchronized && notify("seek"),
    // A reloaded or late-loading file starts where the class is, not at the beginning.
    onLoadedMetadata: follow,
    onWaiting: () => setBuffering(true),
    onPlaying: () => setBuffering(false),
    onCanPlay: () => setBuffering(false),
    onError: source.onError,
    style: locked ? { pointerEvents: "none" as const } : undefined,
  };
  const status = source.reloading ? "اتصال ضعیف است؛ پخش دوباره وصل می‌شود…" : buffering && locked ? "در حال بارگذاری…" : null;

  return (
    <div className="board" style={{ display: "flex", flexDirection: "column", background: "var(--tile)", color: "var(--stext)" }}>
      <div className="flex items-center gap-2" style={{ padding: "12px 16px" }}>
        <Icon name={item.mediaType === "audio" ? "audio" : item.mediaType === "video" ? "play" : "file"} />
        <b className="lat ltr min-w-0 flex-1" style={{ textAlign: "start", whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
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
      <div style={{ flex: 1, minHeight: 0, display: "grid", placeItems: "center", padding: 16, position: "relative" }}>
        {needsTap && !source.failure ? (
          <button type="button" className="btn pri" onClick={tapToPlay} style={{ position: "absolute", zIndex: 2, insetInline: 0, margin: "0 auto", width: "fit-content" }}>
            <Icon name="play" size="s" />
            {item.mediaType === "audio" ? "شنیدن فایل استاد" : "دیدن فایل استاد"}
          </button>
        ) : null}
        {status && !source.failure ? (
          <span className="rchip" role="status" style={{ position: "absolute", top: 8, zIndex: 2, background: "rgba(5,12,20,.82)" }}>
            <span className="lv" />
            {status}
          </span>
        ) : null}
        {source.failure ? (
          <LoadProblem item={item} failure={source.failure} onRetry={source.retry} />
        ) : item.mediaType === "audio" ? (
          <div className="flex flex-col gap-4" style={{ width: "min(560px,100%)", alignItems: "center" }}>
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
  // A quiet reload restarts the file: keep the listener's place.
  const resumeAt = useRef(0);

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
    onTimeUpdate: (e: SyntheticEvent<HTMLMediaElement>) => {
      resumeAt.current = e.currentTarget.currentTime;
    },
    onLoadedMetadata: (e: SyntheticEvent<HTMLMediaElement>) => seekTo(e.currentTarget, resumeAt.current, 0.5),
    onError: source.onError,
  };

  return (
    <div className="card s flex flex-col gap-2" style={{ background: "var(--tile)", color: "var(--stext)", borderColor: "transparent" }}>
      <div className="flex items-center gap-2">
        <Icon name={item.mediaType === "audio" ? "audio" : "play"} size="s" />
        <b className="sm lat ltr min-w-0 flex-1" style={{ textAlign: "start", whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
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
