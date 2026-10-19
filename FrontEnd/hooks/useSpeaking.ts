"use client";

import { useEffect, useRef, useState } from "react";

type Source = { key: string; stream?: MediaStream | null };

type Meter = { analyser: AnalyserNode; source: MediaStreamAudioSourceNode; data: Uint8Array<ArrayBuffer>; trackId: string; hot: number };

const THRESHOLD = 0.045;
const TICK_MS = 150;

function audioCtor(): typeof AudioContext | null {
  if (typeof window === "undefined") return null;
  return window.AudioContext || (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext || null;
}

/**
 * Samples audio level per stream (Web Audio analysers, not routed to speakers) and reports who is speaking.
 * `selfKey` speaking time is accumulated and handed to `onSelfTalk(seconds)` every few seconds (talk-time balance).
 */
export function useSpeaking(sources: Source[], opts?: { selfKey?: string; selfMicOn?: boolean; onSelfTalk?: (seconds: number) => void }) {
  const [speaking, setSpeaking] = useState<Record<string, boolean>>({});
  const [selfLevel, setSelfLevel] = useState(0);
  const ctxRef = useRef<AudioContext | null>(null);
  const metersRef = useRef<Map<string, Meter>>(new Map());
  const talkMsRef = useRef(0);
  const optsRef = useRef(opts);
  optsRef.current = opts;

  // Keep analysers in sync with the current streams.
  useEffect(() => {
    const Ctor = audioCtor();
    if (!Ctor) return;
    if (!ctxRef.current) {
      try {
        ctxRef.current = new Ctor();
      } catch {
        return;
      }
    }
    const ctx = ctxRef.current;
    const wanted = new Map<string, MediaStreamTrack>();
    for (const s of sources) {
      const track = s.stream?.getAudioTracks().find((t) => t.readyState === "live");
      if (track) wanted.set(s.key, track);
    }
    for (const [key, meter] of metersRef.current) {
      const track = wanted.get(key);
      if (!track || track.id !== meter.trackId) {
        try {
          meter.source.disconnect();
        } catch {
          /* ignore */
        }
        metersRef.current.delete(key);
      }
    }
    for (const [key, track] of wanted) {
      if (metersRef.current.has(key)) continue;
      try {
        const source = ctx.createMediaStreamSource(new MediaStream([track]));
        const analyser = ctx.createAnalyser();
        analyser.fftSize = 512;
        analyser.smoothingTimeConstant = 0.6;
        source.connect(analyser);
        metersRef.current.set(key, { analyser, source, data: new Uint8Array(new ArrayBuffer(analyser.fftSize)), trackId: track.id, hot: 0 });
      } catch {
        /* stream without audio or cross-origin issue */
      }
    }
  }, [sources]);

  // Resume the context after a user gesture (autoplay policies).
  useEffect(() => {
    const resume = () => void ctxRef.current?.resume().catch(() => undefined);
    document.addEventListener("pointerdown", resume);
    document.addEventListener("keydown", resume);
    return () => {
      document.removeEventListener("pointerdown", resume);
      document.removeEventListener("keydown", resume);
    };
  }, []);

  useEffect(() => {
    let last = performance.now();
    let reportAt = performance.now() + 5000;
    const timer = window.setInterval(() => {
      const now = performance.now();
      const dt = now - last;
      last = now;
      const next: Record<string, boolean> = {};
      let self = 0;
      for (const [key, meter] of metersRef.current) {
        meter.analyser.getByteTimeDomainData(meter.data);
        let sum = 0;
        for (let i = 0; i < meter.data.length; i++) {
          const v = (meter.data[i] - 128) / 128;
          sum += v * v;
        }
        const rms = Math.sqrt(sum / meter.data.length);
        // Hysteresis: stay "speaking" ~450 ms after the level drops.
        meter.hot = rms > THRESHOLD ? 3 : Math.max(0, meter.hot - 1);
        next[key] = meter.hot > 0;
        if (key === optsRef.current?.selfKey) self = rms;
      }
      const o = optsRef.current;
      if (o?.selfKey && o.selfMicOn && next[o.selfKey]) talkMsRef.current += dt;
      if (now >= reportAt) {
        reportAt = now + 5000;
        const seconds = Math.floor(talkMsRef.current / 1000);
        if (seconds > 0) {
          talkMsRef.current -= seconds * 1000;
          o?.onSelfTalk?.(seconds);
        }
      }
      setSelfLevel(o?.selfMicOn ? Math.min(1, self * 8) : 0);
      setSpeaking((prev) => {
        const keys = new Set([...Object.keys(prev), ...Object.keys(next)]);
        for (const k of keys) if (Boolean(prev[k]) !== Boolean(next[k])) return next;
        return prev;
      });
    }, TICK_MS);
    return () => window.clearInterval(timer);
  }, []);

  useEffect(
    () => () => {
      for (const meter of metersRef.current.values()) {
        try {
          meter.source.disconnect();
        } catch {
          /* ignore */
        }
      }
      metersRef.current.clear();
      void ctxRef.current?.close().catch(() => undefined);
      ctxRef.current = null;
    },
    []
  );

  return { speaking, selfLevel };
}
