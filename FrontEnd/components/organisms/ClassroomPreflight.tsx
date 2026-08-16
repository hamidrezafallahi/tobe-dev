"use client";

import { useEffect, useRef, useState } from "react";

export type IceServerConfig = {
  urls: string | string[];
  username?: string;
  credential?: string;
};

export type ClassroomPreflightReady = {
  iceServers: RTCIceServer[];
  /** Live tracks held for the classroom — do not stop until leave. */
  mediaStream: MediaStream | null;
};

type ClassroomPreflightProps = {
  onReady: (result: ClassroomPreflightReady) => void;
};

function mapIceServers(raw: IceServerConfig[] | undefined): RTCIceServer[] {
  if (!Array.isArray(raw) || raw.length === 0) {
    return [
      { urls: "stun:stun.l.google.com:19302" },
      { urls: "stun:stun1.l.google.com:19302" },
    ];
  }
  return raw.map((s) => ({
    urls: s.urls,
    username: s.username || undefined,
    credential: s.credential || undefined,
  }));
}

/**
 * Acquires cam/mic when possible and enters class.
 * Never blocks on device errors — soft-fails with mediaStream: null
 * so WebRTC can use simulated tracks without showing a device-error screen.
 */
export default function ClassroomPreflight({ onReady }: ClassroomPreflightProps) {
  const [status, setStatus] = useState("در حال آماده‌سازی دستگاه…");
  const onReadyRef = useRef(onReady);
  onReadyRef.current = onReady;

  useEffect(() => {
    let cancelled = false;

    async function loadIceServers(): Promise<RTCIceServer[]> {
      try {
        const res = await fetch("/auth/bff/LiveSessions/ice-servers", {
          credentials: "include",
        });
        if (res.ok) {
          const json = (await res.json()) as {
            data?: { iceServers?: IceServerConfig[] };
          };
          return mapIceServers(json.data?.iceServers);
        }
      } catch {
        // STUN fallback
      }
      return mapIceServers(undefined);
    }

    async function enter() {
      setStatus("در حال دریافت مجوز دوربین و میکروفون…");
      let mediaStream: MediaStream | null = null;

      try {
        // Keep tracks alive so this tab holds devices until classroom takes over.
        mediaStream = await navigator.mediaDevices.getUserMedia({
          audio: true,
          video: true,
        });
        // Enter muted / cam-off; user enables from controls.
        mediaStream.getTracks().forEach((t) => {
          t.enabled = false;
        });
        if (!cancelled) setStatus("دستگاه آماده است — ورود به کلاس…");
      } catch {
        // Soft-fail: never show device-error UI; classroom will simulate if needed.
        mediaStream = null;
        if (!cancelled) setStatus("ورود به کلاس…");
      }

      const iceServers = await loadIceServers();
      if (cancelled) {
        mediaStream?.getTracks().forEach((t) => t.stop());
        return;
      }

      onReadyRef.current({ iceServers, mediaStream });
    }

    void enter();

    return () => {
      cancelled = true;
    };
  }, []);

  return (
    <div className="flex min-h-screen items-center justify-center bg-[#0b0f14] px-3 py-6 text-slate-100 sm:px-4">
      <div className="w-full max-w-md space-y-4 rounded-2xl border border-white/10 bg-[#111827] p-4 sm:p-6">
        <h1 className="text-xl font-semibold">ورود به کلاس</h1>
        <p className="text-sm text-slate-400">{status}</p>
        <div
          className="h-1.5 w-full overflow-hidden rounded-full bg-white/10"
          aria-hidden
        >
          <div className="h-full w-1/2 animate-pulse rounded-full bg-teal-500/80" />
        </div>
      </div>
    </div>
  );
}
