"use client";

import { useEffect, useRef, useState, type Ref } from "react";

import type { LibraryItem } from "@models/index";
import { applyMediaSink, playMediaElement } from "@lib/classroomAudio";
import type { LibraryPlaybackState } from "@hooks/useClassroomHub";
import type { AudioOutputMode } from "@lib/audioOutputRoute";

const SKIP_SECONDS = 10;

function formatClock(seconds: number): string {
  if (!Number.isFinite(seconds) || seconds < 0) return "0:00";
  const total = Math.floor(seconds);
  const minutes = Math.floor(total / 60);
  const rest = total % 60;
  return `${minutes}:${rest.toString().padStart(2, "0")}`;
}

function clampTime(position: number, duration: number): number {
  const safe = Number.isFinite(position) ? Math.max(0, position) : 0;
  if (!Number.isFinite(duration) || duration <= 0) return safe;
  return Math.min(safe, duration);
}

function readDuration(media: HTMLMediaElement) {
  return Number.isFinite(media.duration) ? media.duration : 0;
}

function SeekToolbar({
  interactive,
  paused,
  currentTime,
  duration,
  onTogglePlay,
  onSkipBack,
  onSkipForward,
  onSeekInput,
  onSeekCommit,
}: {
  interactive: boolean;
  paused: boolean;
  currentTime: number;
  duration: number;
  onTogglePlay: () => void;
  onSkipBack: () => void;
  onSkipForward: () => void;
  onSeekInput: (position: number) => void;
  onSeekCommit: () => void;
}) {
  const max = duration > 0 ? duration : 0;
  const value = clampTime(currentTime, max);

  return (
    <div className="space-y-2" dir="ltr">
      {interactive ? (
        <div className="flex items-center justify-center gap-2">
          <button
            type="button"
            data-testid="media-skip-back"
            className="min-h-11 rounded-lg bg-white/10 px-3 text-sm text-white hover:bg-white/20"
            aria-label={`عقب رفتن ${SKIP_SECONDS} ثانیه`}
            onClick={onSkipBack}
          >
            −{SKIP_SECONDS} ث
          </button>
          <button
            type="button"
            data-testid="media-toggle-play"
            className="min-h-11 min-w-11 rounded-lg bg-teal-600 px-4 text-sm text-white hover:bg-teal-500"
            aria-label={paused ? "پخش" : "توقف"}
            onClick={onTogglePlay}
          >
            {paused ? "پخش" : "توقف"}
          </button>
          <button
            type="button"
            data-testid="media-skip-forward"
            className="min-h-11 rounded-lg bg-white/10 px-3 text-sm text-white hover:bg-white/20"
            aria-label={`جلو رفتن ${SKIP_SECONDS} ثانیه`}
            onClick={onSkipForward}
          >
            +{SKIP_SECONDS} ث
          </button>
        </div>
      ) : null}
      <div className="flex items-center gap-2">
        <span className="w-10 shrink-0 text-left font-mono text-xs text-slate-300">
          {formatClock(value)}
        </span>
        <input
          type="range"
          data-testid="media-seek"
          className="h-11 w-full cursor-pointer accent-teal-400 disabled:cursor-not-allowed"
          min={0}
          max={max > 0 ? max : 0}
          step={0.1}
          value={value}
          disabled={!interactive || max <= 0}
          aria-label="موقعیت پخش"
          onChange={(e) => onSeekInput(Number(e.currentTarget.value))}
          onPointerUp={onSeekCommit}
          onKeyUp={onSeekCommit}
          onBlur={onSeekCommit}
        />
        <span className="w-10 shrink-0 text-right font-mono text-xs text-slate-300">
          {formatClock(max)}
        </span>
      </div>
    </div>
  );
}

type MediaPlayerProps = {
  item: LibraryItem | null;
  canControl?: boolean;
  synchronized?: boolean;
  playback?: LibraryPlaybackState | null;
  audioSinkId?: string | null;
  audioOutputMode?: AudioOutputMode;
  onPlaybackChange?: (action: LibraryPlaybackState["action"], position: number) => void;
};

export default function MediaPlayer(props: MediaPlayerProps) {
  return <MediaPlayerView key={props.item?.id ?? "empty"} {...props} />;
}

function MediaPlayerView({
  item,
  canControl = false,
  synchronized = false,
  playback,
  audioSinkId,
  audioOutputMode = "headset",
  onPlaybackChange,
}: MediaPlayerProps) {
  const mediaRef = useRef<HTMLMediaElement | null>(null);
  const applyingRemoteRef = useRef(false);
  const seekingLocallyRef = useRef(false);
  const [currentTime, setCurrentTime] = useState(0);
  const [duration, setDuration] = useState(0);
  const [paused, setPaused] = useState(true);

  const interactive = !synchronized || canControl;

  useEffect(() => {
    if (!mediaRef.current || audioSinkId == null) return;
    void applyMediaSink(mediaRef.current, audioSinkId);
  }, [audioSinkId, item?.fileUrl, audioOutputMode]);

  useEffect(() => {
    const media = mediaRef.current;
    if (!media || !playback || seekingLocallyRef.current) return;
    applyingRemoteRef.current = true;
    const next = clampTime(playback.position, media.duration);
    if (Math.abs(media.currentTime - next) > 0.35) {
      media.currentTime = next;
    }
    setCurrentTime(next);
    if (playback.action === "play") playMediaElement(media);
    if (playback.action === "pause") media.pause();
    window.setTimeout(() => {
      applyingRemoteRef.current = false;
    }, 0);
  }, [playback]);

  function notify(action: LibraryPlaybackState["action"], position?: number) {
    if (canControl && !applyingRemoteRef.current) {
      onPlaybackChange?.(
        action,
        position ?? mediaRef.current?.currentTime ?? 0
      );
    }
  }

  function applyLocalSeek(position: number, commit: boolean) {
    const media = mediaRef.current;
    if (!media || !interactive) return;
    seekingLocallyRef.current = true;
    const next = clampTime(position, readDuration(media));
    media.currentTime = next;
    setCurrentTime(next);
    if (commit && synchronized) {
      notify("seek", next);
    }
    if (commit) {
      window.setTimeout(() => {
        seekingLocallyRef.current = false;
      }, 0);
    }
  }

  function skipBy(delta: number) {
    applyLocalSeek((mediaRef.current?.currentTime ?? 0) + delta, true);
  }

  function togglePlay() {
    const media = mediaRef.current;
    if (!media || !interactive) return;
    if (media.paused) playMediaElement(media);
    else media.pause();
  }

  const seekToolbar = (
    <SeekToolbar
      interactive={interactive}
      paused={paused}
      currentTime={currentTime}
      duration={duration}
      onTogglePlay={togglePlay}
      onSkipBack={() => skipBy(-SKIP_SECONDS)}
      onSkipForward={() => skipBy(SKIP_SECONDS)}
      onSeekInput={(position) => applyLocalSeek(position, false)}
      onSeekCommit={() => applyLocalSeek(mediaRef.current?.currentTime ?? currentTime, true)}
    />
  );

  const mediaEvents = {
    onLoadedMetadata: () => {
      const media = mediaRef.current;
      if (!media) return;
      setDuration(readDuration(media));
      setCurrentTime(media.currentTime);
    },
    onDurationChange: () => {
      const media = mediaRef.current;
      if (media) setDuration(readDuration(media));
    },
    onTimeUpdate: () => {
      if (seekingLocallyRef.current) return;
      const media = mediaRef.current;
      if (media) setCurrentTime(media.currentTime);
    },
    onPlay: () => {
      setPaused(false);
      if (synchronized) notify("play");
    },
    onPause: () => {
      setPaused(true);
      if (synchronized) notify("pause");
    },
    onSeeked: () => {
      const media = mediaRef.current;
      if (media) setCurrentTime(media.currentTime);
      if (synchronized && interactive && !seekingLocallyRef.current) {
        notify("seek");
      }
    },
  };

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
      <div className="relative rounded-xl border border-white/10 bg-[#0f1b28] p-4">
        <p className="mb-3 text-sm text-white">{item.title}</p>
        <audio
          key={item.fileUrl}
          ref={mediaRef as Ref<HTMLAudioElement>}
          data-classroom-media={synchronized ? "true" : undefined}
          className="sr-only"
          src={item.fileUrl}
          preload="metadata"
          aria-hidden="true"
          muted={audioOutputMode === "muted"}
          {...mediaEvents}
        />
        {seekToolbar}
      </div>
    );
  }

  if (item.mediaType === "video") {
    return (
      <div className="space-y-2">
        <video
          key={item.fileUrl}
          ref={mediaRef as Ref<HTMLVideoElement>}
          controls={interactive}
          data-classroom-media={synchronized ? "true" : undefined}
          className={`w-full rounded-xl border border-white/10 bg-black ${
            synchronized && !canControl ? "pointer-events-none" : ""
          }`}
          src={item.fileUrl}
          preload="metadata"
          playsInline
          dir="ltr"
          muted={audioOutputMode === "muted"}
          {...mediaEvents}
        />
        {interactive ? (
          <div className="flex items-center justify-center gap-2 rounded-lg bg-[#0f1b28] p-2" dir="ltr">
            <button
              type="button"
              data-testid="media-skip-back"
              className="min-h-11 rounded-lg bg-white/10 px-3 text-sm text-white hover:bg-white/20"
              aria-label={`عقب رفتن ${SKIP_SECONDS} ثانیه`}
              onClick={() => skipBy(-SKIP_SECONDS)}
            >
              −{SKIP_SECONDS} ث
            </button>
            <button
              type="button"
              data-testid="media-skip-forward"
              className="min-h-11 rounded-lg bg-white/10 px-3 text-sm text-white hover:bg-white/20"
              aria-label={`جلو رفتن ${SKIP_SECONDS} ثانیه`}
              onClick={() => skipBy(SKIP_SECONDS)}
            >
              +{SKIP_SECONDS} ث
            </button>
          </div>
        ) : null}
      </div>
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
