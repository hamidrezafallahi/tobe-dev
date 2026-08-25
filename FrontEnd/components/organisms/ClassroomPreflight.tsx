"use client";

import { useState } from "react";

import Button from "@components/atoms/Button";
import { unlockClassroomAudio } from "@lib/classroomAudio";

export type IceServerConfig = {
  urls: string | string[];
  username?: string;
  credential?: string;
};

export type ClassroomPreflightReady = {
  iceServers: RTCIceServer[];
  mediaStream: MediaStream | null;
};

type ClassroomPreflightProps = {
  onReady: (result: ClassroomPreflightReady) => void;
};

function errorCopy(err: unknown): { fa: string; en: string } {
  const name =
    err && typeof err === "object" && "name" in err
      ? String((err as { name: string }).name)
      : "";

  if (name === "NotAllowedError" || name === "PermissionDeniedError") {
    return {
      fa: "مجوز دوربین یا میکروفون رد شد. روی قفل کنار آدرس مرورگر اجازه دهید و دوباره تلاش کنید.",
      en: "Camera/microphone permission was denied. Allow access from the address-bar lock and retry.",
    };
  }
  if (
    name === "NotFoundError" ||
    name === "DevicesNotFoundError" ||
    name === "NotReadableError"
  ) {
    return {
      fa: "دوربین یا میکروفون پیدا نشد یا درگیر برنامهٔ دیگر است. می‌توانید با شبیه‌سازی ادامه دهید.",
      en: "No camera/microphone was found, or another app is using it. You can continue with simulated media.",
    };
  }
  return {
    fa: "بررسی دستگاه انجام نشد. مجوز مرورگر و اتصال سخت‌افزار را چک کنید.",
    en: "Device check failed. Verify browser permission and hardware connection.",
  };
}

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

export default function ClassroomPreflight({ onReady }: ClassroomPreflightProps) {
  const [checking, setChecking] = useState(false);
  const [error, setError] = useState<{ fa: string; en: string } | null>(null);
  const [previewOk, setPreviewOk] = useState(false);

  async function runCheck() {
    setChecking(true);
    setError(null);
    try {
      try {
        const preview = await navigator.mediaDevices.getUserMedia({
          audio: true,
          video: true,
        });
        setPreviewOk(true);
        await unlockClassroomAudio("headset");
        onReady({
          iceServers: await loadIceServers(),
          mediaStream: preview,
        });
        return;
      } catch (err) {
        setError(errorCopy(err));
        setPreviewOk(false);
        return;
      }
    } finally {
      setChecking(false);
    }
  }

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

  async function continueAnyway() {
    setChecking(true);
    try {
      onReady({
        iceServers: await loadIceServers(),
        mediaStream: null,
      });
    } finally {
      setChecking(false);
    }
  }

  return (
    <div className="flex min-h-screen items-center justify-center bg-[#0b0f14] px-4 text-slate-100">
      <div className="w-full max-w-md space-y-4 rounded-2xl border border-white/10 bg-[#111827] p-6">
        <h1 className="text-xl font-semibold">بررسی دستگاه قبل از ورود</h1>
        <p className="text-sm text-slate-400">
          Device check before join — mic and camera permission.
        </p>
        <ul className="list-disc space-y-1 ps-5 text-sm text-slate-300">
          <li>مجوز میکروفون و دوربین را تأیید کنید</li>
          <li>Allow microphone and camera in the browser</li>
        </ul>
        {previewOk ? (
          <p className="text-sm text-emerald-300">دستگاه آماده است / Devices ready.</p>
        ) : null}
        {error ? (
          <div className="space-y-1 rounded-lg bg-red-600/20 p-3 text-sm text-red-100">
            <p>{error.fa}</p>
            <p className="text-red-200/80">{error.en}</p>
          </div>
        ) : null}
        <div className="flex flex-col gap-2">
          <Button
            className="w-full"
            disabled={checking}
            onClick={() => void runCheck()}
          >
            {checking ? "در حال بررسی…" : "بررسی و ورود به کلاس"}
          </Button>
          {error ? (
            <Button
              variant="outline"
              className="w-full !border-white/20 !text-white"
              disabled={checking}
              onClick={() => void continueAnyway()}
            >
              ادامه بدون دستگاه واقعی / Continue anyway
            </Button>
          ) : null}
        </div>
      </div>
    </div>
  );
}
