"use client";

import { useEffect, useRef, useState } from "react";

import { Icon } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";

const BARS = Array.from({ length: 44 }, (_, j) => 20 + Math.round(Math.abs(Math.sin(j * 1.7)) * 70));
const SPEEDS = [1, 1.25, 0.75];

/** Compact audio player with a decorative waveform, seek and speed (library items). */
export default function AudioCard({ src, autoPlay }: { src: string; autoPlay?: boolean }) {
  const { t: tr, clock, num } = useI18n();
  const ref = useRef<HTMLAudioElement>(null);
  const [playing, setPlaying] = useState(false);
  const [t, setT] = useState(0);
  const [d, setD] = useState(0);
  const [speed, setSpeed] = useState(0);

  useEffect(() => {
    const a = ref.current;
    if (!a) return;
    if (autoPlay) void a.play().catch(() => undefined);
  }, [autoPlay]);

  const progress = d ? t / d : 0;
  return (
    <div className="flex flex-col gap-2">
      <audio
        ref={ref}
        src={src}
        preload="metadata"
        onPlay={() => setPlaying(true)}
        onPause={() => setPlaying(false)}
        onTimeUpdate={(e) => setT(e.currentTarget.currentTime)}
        onLoadedMetadata={(e) => setD(e.currentTarget.duration || 0)}
      />
      <button
        type="button"
        className="wave"
        aria-label={tr("audio.seek")}
        onClick={(e) => {
          const a = ref.current;
          if (!a || !d) return;
          const rect = e.currentTarget.getBoundingClientRect();
          const rtl = getComputedStyle(e.currentTarget).direction === "rtl";
          const x = rtl ? rect.right - e.clientX : e.clientX - rect.left;
          a.currentTime = Math.max(0, Math.min(d, (x / rect.width) * d));
        }}
      >
        {BARS.map((h, j) => (
          <i key={j} className={j / BARS.length < progress ? "p" : ""} style={{ height: `${h}%` }} />
        ))}
      </button>
      <div className="flex items-center gap-2">
        <button
          type="button"
          className="btn pri sm ic"
          aria-label={playing ? tr("audio.pause") : tr("audio.play")}
          onClick={() => {
            const a = ref.current;
            if (!a) return;
            if (a.paused) void a.play().catch(() => undefined);
            else a.pause();
          }}
        >
          <Icon name={playing ? "pause" : "play"} size="s" />
        </button>
        <span className="xs tabular-nums mut">
          {clock(t)} / {clock(d)}
        </span>
        <button
          type="button"
          className="ms-auto xs mut"
          onClick={() => {
            const next = (speed + 1) % SPEEDS.length;
            setSpeed(next);
            if (ref.current) ref.current.playbackRate = SPEEDS[next];
          }}
          aria-label={tr("audio.speed")}
        >
          {tr("audio.speedValue", { value: num(SPEEDS[speed]) })}
        </button>
      </div>
    </div>
  );
}
