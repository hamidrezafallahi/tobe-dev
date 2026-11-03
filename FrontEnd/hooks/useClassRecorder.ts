"use client";

import { useCallback, useEffect, useRef, useState } from "react";

import { browserApiBaseUrl } from "@lib/api";

export type RecorderPhase = "idle" | "starting" | "recording" | "stopping";

/** Best first; Chrome/Edge record WebM, Safari MP4. */
const MIME_CANDIDATES = [
  "video/webm;codecs=vp9,opus",
  "video/webm;codecs=vp8,opus",
  "video/webm",
  "video/mp4;codecs=avc1.42E01F,mp4a.40.2",
  "video/mp4",
];
/** One part every few seconds: a closed tab or a crash loses at most this much. */
const CHUNK_MS = 4000;
const VIDEO_BPS = 4_000_000;
const AUDIO_BPS = 128_000;
/** Retries for one part (about two minutes in all) before the recording stops with what was saved. */
const RETRY_DELAYS_MS = [1000, 2000, 4000, 8000, 15000, 30000, 30000, 30000];
/** How often the mix picks up media the teacher starts or stops for the class. */
const MIX_SYNC_MS = 2000;

/** Sound of the media played for the whole class (SyncedMedia marks its element). Chrome/Edge only. */
const mediaCaptures = new WeakMap<HTMLMediaElement, MediaStream>();
function classMediaAudioTracks(): MediaStreamTrack[] {
  const tracks: MediaStreamTrack[] = [];
  for (const el of document.querySelectorAll<HTMLMediaElement>("[data-classroom-media]")) {
    const capture = (el as HTMLMediaElement & { captureStream?: () => MediaStream }).captureStream;
    if (typeof capture !== "function") continue;
    try {
      let s = mediaCaptures.get(el);
      if (!s) {
        s = capture.call(el);
        mediaCaptures.set(el, s);
      }
      tracks.push(...s.getAudioTracks());
    } catch {
      /* not capturable */
    }
  }
  return tracks;
}

export function classRecordingSupported() {
  return typeof window !== "undefined" && typeof MediaRecorder !== "undefined" && Boolean(navigator.mediaDevices?.getDisplayMedia);
}

const wait = (ms: number) => new Promise((r) => window.setTimeout(r, ms));

async function call<T>(path: string, init: RequestInit): Promise<{ ok: boolean; status: number; data?: T; error?: string | null }> {
  try {
    const res = await fetch(`${browserApiBaseUrl}/${path}`, { credentials: "include", ...init });
    const body = (await res.json().catch(() => null)) as { isSuccess?: boolean; data?: T; error?: string | null } | null;
    return { ok: res.ok && body?.isSuccess !== false, status: res.status, data: body?.data, error: body?.error };
  } catch {
    return { ok: false, status: 0 };
  }
}

/**
 * Records the class as the teacher sees it: the class tab (Chrome/Edge offer "this tab" first) at 1080p/30 and
 * about 4 Mbps. Sound is mixed in the browser from the teacher's mic, every participant's stream and the class
 * media. The tab's own sound is not used: participants and class media play through elements routed with
 * setSinkId, which Chrome's tab capture leaves out. Parts upload while recording, in order; the server keeps
 * everything that arrived even if the tab is closed.
 */
export function useClassRecorder({
  sessionId,
  localStream,
  remoteStreams,
}: {
  sessionId: string;
  /** The teacher's own mic: never part of the tab's sound. */
  localStream: MediaStream | null;
  /** Everyone else, always mixed in directly. */
  remoteStreams: MediaStream[];
}) {
  const [phase, setPhase] = useState<RecorderPhase>("idle");
  const [startedAt, setStartedAt] = useState<number | null>(null);
  const [error, setError] = useState<string | null>(null);
  const phaseRef = useRef<RecorderPhase>("idle");
  const rec = useRef<{
    id: number;
    recorder: MediaRecorder;
    display: MediaStream;
    ctx: AudioContext;
    dest: MediaStreamAudioDestinationNode;
    sources: Map<string, MediaStreamAudioSourceNode>;
    startedAt: number;
    /** When the last part reached the server: the length of what is saved if the page closes. */
    lastSentAt: number;
    queue: Blob[];
    offset: number;
    pump: Promise<void> | null;
    broken: string | null;
  } | null>(null);
  const stopRef = useRef<(note?: string) => Promise<boolean>>(async () => false);

  const setPhaseBoth = (p: RecorderPhase) => {
    phaseRef.current = p;
    setPhase(p);
  };

  /** Keep the mix in step with who is in the room (people join and leave while recording). */
  const syncSources = useCallback(() => {
    const r = rec.current;
    if (!r) return;
    const wanted = new Map<string, MediaStreamTrack>();
    for (const t of localStream?.getAudioTracks() ?? []) wanted.set(t.id, t);
    for (const s of remoteStreams) for (const t of s.getAudioTracks()) wanted.set(t.id, t);
    for (const t of classMediaAudioTracks()) wanted.set(t.id, t);
    for (const [id, node] of r.sources) {
      if (!wanted.has(id) || wanted.get(id)!.readyState === "ended") {
        node.disconnect();
        r.sources.delete(id);
      }
    }
    for (const [id, track] of wanted) {
      if (r.sources.has(id) || track.readyState === "ended") continue;
      const node = r.ctx.createMediaStreamSource(new MediaStream([track]));
      node.connect(r.dest);
      r.sources.set(id, node);
    }
  }, [localStream, remoteStreams]);

  useEffect(() => {
    syncSources();
    if (phase !== "recording") return;
    // Class media and replaced tracks change without a new remoteStreams array.
    const t = window.setInterval(syncSources, MIX_SYNC_MS);
    return () => window.clearInterval(t);
  }, [syncSources, phase]);

  const pump = useCallback(async () => {
    const r = rec.current;
    if (!r) return;
    while (r.queue.length && !r.broken) {
      const part = r.queue[0];
      let sent = false;
      for (let attempt = 0; !sent && attempt <= RETRY_DELAYS_MS.length; attempt++) {
        if (attempt > 0) await wait(RETRY_DELAYS_MS[attempt - 1]);
        const res = await call<{ sizeBytes: number }>(`LiveSessions/${sessionId}/recordings/${r.id}/chunk?offset=${r.offset}`, {
          method: "PUT",
          headers: { "Content-Type": "application/octet-stream" },
          body: part,
        });
        if (res.ok && res.data) {
          r.offset = res.data.sizeBytes;
          r.lastSentAt = Date.now();
          sent = true;
        } else if (res.status === 401 || res.status === 403 || res.status === 404 || res.status === 409) {
          break;
        }
      }
      if (!sent) {
        r.broken = "ارسال ضبط به سرور قطع شد؛ تا همین لحظه ذخیره شده است.";
        r.queue = [];
        break;
      }
      r.queue.shift();
    }
  }, [sessionId]);

  const enqueue = useCallback(
    (blob: Blob) => {
      const r = rec.current;
      if (!r || !blob.size || r.broken) return;
      r.queue.push(blob);
      if (!r.pump)
        r.pump = pump().finally(() => {
          if (rec.current) rec.current.pump = null;
          // A part that could not be sent: stop now, keeping what reached the server.
          if (rec.current?.broken && phaseRef.current === "recording") void stopRef.current(rec.current.broken);
        });
    },
    [pump]
  );

  /** Must be called straight from a click: the browser asks which screen or tab to record. */
  const start = useCallback(async (): Promise<boolean> => {
    if (phaseRef.current !== "idle") return false;
    setError(null);
    if (!classRecordingSupported()) {
      setError("ضبط کلاس در این مرورگر ممکن نیست؛ از Chrome یا Edge روی کامپیوتر استفاده کنید.");
      return false;
    }
    setPhaseBoth("starting");
    let display: MediaStream;
    try {
      display = await navigator.mediaDevices.getDisplayMedia({
        video: { frameRate: { ideal: 30, max: 30 }, width: { ideal: 1920 }, height: { ideal: 1080 } },
        // Sound is mixed from the streams themselves (see above), so the tab's sound is not asked for.
        audio: false,
        // Chrome/Edge: offer this tab first, so the recording is the class exactly as the teacher sees it.
        preferCurrentTab: true,
        selfBrowserSurface: "include",
        surfaceSwitching: "exclude",
      } as DisplayMediaStreamOptions);
    } catch {
      setPhaseBoth("idle");
      setError("اجازهٔ ضبط صفحه داده نشد.");
      return false;
    }
    const video = display.getVideoTracks()[0];
    if (video && "contentHint" in video) video.contentHint = "detail";

    const mime = MIME_CANDIDATES.find((m) => MediaRecorder.isTypeSupported(m)) ?? "";
    const created = await call<{ recording: { id: number } }>(`LiveSessions/${sessionId}/recordings`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ mimeType: mime || "video/webm" }),
    });
    if (!created.ok || !created.data) {
      display.getTracks().forEach((t) => t.stop());
      setPhaseBoth("idle");
      setError(created.status === 403 ? "فقط استاد کلاس می‌تواند ضبط کند." : "سرور ضبط را شروع نکرد. دوباره تلاش کنید.");
      return false;
    }

    const ctx = new AudioContext();
    const dest = ctx.createMediaStreamDestination();
    const stream = new MediaStream([...display.getVideoTracks(), ...dest.stream.getAudioTracks()]);
    let recorder: MediaRecorder;
    try {
      recorder = new MediaRecorder(stream, { mimeType: mime || undefined, videoBitsPerSecond: VIDEO_BPS, audioBitsPerSecond: AUDIO_BPS });
    } catch {
      display.getTracks().forEach((t) => t.stop());
      void ctx.close();
      await call(`LiveSessions/${sessionId}/recordings/${created.data.recording.id}/finish`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ durationSeconds: 0, note: "The browser could not start recording." }),
      });
      setPhaseBoth("idle");
      setError("مرورگر نتوانست ضبط را شروع کند.");
      return false;
    }
    const now = Date.now();
    rec.current = {
      id: created.data.recording.id,
      recorder,
      display,
      ctx,
      dest,
      sources: new Map(),
      startedAt: now,
      lastSentAt: now,
      queue: [],
      offset: 0,
      pump: null,
      broken: null,
    };
    syncSources();
    void ctx.resume().catch(() => undefined);
    recorder.ondataavailable = (e) => enqueue(e.data);
    // "Stop sharing" in the browser's own bar ends the recording too.
    video?.addEventListener("ended", () => void stopRef.current());
    recorder.start(CHUNK_MS);
    setStartedAt(now);
    setPhaseBoth("recording");
    return true;
  }, [enqueue, sessionId, syncSources]);

  /** Stops, sends the last part and closes the recording on the server. True when something was saved. */
  const stop = useCallback(
    async (note?: string): Promise<boolean> => {
      const r = rec.current;
      if (!r || phaseRef.current !== "recording") return false;
      setPhaseBoth("stopping");
      if (r.recorder.state !== "inactive")
        await new Promise<void>((resolve) => {
          r.recorder.addEventListener("stop", () => resolve(), { once: true });
          r.recorder.stop();
        });
      r.display.getTracks().forEach((t) => t.stop());
      r.sources.forEach((n) => n.disconnect());
      void r.ctx.close().catch(() => undefined);
      // The last part arrives with "stop"; wait until everything queued is on the server.
      while (r.pump) await r.pump;
      const done = await call<{ recording: { status: string } }>(`LiveSessions/${sessionId}/recordings/${r.id}/finish`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ durationSeconds: Math.round((Date.now() - r.startedAt) / 1000), note: note ?? r.broken ?? null }),
      });
      rec.current = null;
      setStartedAt(null);
      setPhaseBoth("idle");
      if (note ?? r.broken) setError(note ?? r.broken);
      return done.ok && done.data?.recording.status === "Available";
    },
    [sessionId]
  );
  stopRef.current = stop;

  // Tab closed or navigated away mid-recording: end it on the server now (a keepalive request outlives the
  // page), so the room stops showing "recording". A crash or lost connection is ended by the server's sweep.
  useEffect(() => {
    const onHide = (e: PageTransitionEvent) => {
      const r = rec.current;
      if (!r || phaseRef.current !== "recording" || e.persisted) return;
      void fetch(`${browserApiBaseUrl}/LiveSessions/${sessionId}/recordings/${r.id}/finish`, {
        method: "POST",
        credentials: "include",
        keepalive: true,
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          durationSeconds: Math.max(1, Math.round((r.lastSentAt - r.startedAt) / 1000)),
          note: "The teacher closed the page while recording.",
        }),
      }).catch(() => undefined);
    };
    window.addEventListener("pagehide", onHide);
    return () => window.removeEventListener("pagehide", onHide);
  }, [sessionId]);

  // Leaving the page mid-recording: everything sent so far stays (see above for how it is ended).
  useEffect(
    () => () => {
      const r = rec.current;
      if (!r) return;
      if (r.recorder.state !== "inactive") r.recorder.stop();
      r.display.getTracks().forEach((t) => t.stop());
      void r.ctx.close().catch(() => undefined);
    },
    []
  );

  return { phase, startedAt, error, clearError: () => setError(null), start, stop };
}
