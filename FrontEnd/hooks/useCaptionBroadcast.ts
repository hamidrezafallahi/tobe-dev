"use client";

import { useEffect, useRef, useState } from "react";

type Recognition = {
  lang: string;
  continuous: boolean;
  interimResults: boolean;
  start: () => void;
  stop: () => void;
  onresult: ((e: { resultIndex: number; results: ArrayLike<ArrayLike<{ transcript: string }> & { isFinal: boolean }> }) => void) | null;
  onend: (() => void) | null;
  onerror: ((e: { error: string }) => void) | null;
};

function recognitionCtor(): (new () => Recognition) | null {
  if (typeof window === "undefined") return null;
  const w = window as unknown as { SpeechRecognition?: new () => Recognition; webkitSpeechRecognition?: new () => Recognition };
  return w.SpeechRecognition ?? w.webkitSpeechRecognition ?? null;
}

export function captionsSupported() {
  return recognitionCtor() !== null;
}

/**
 * Teacher-side live captions: the browser's speech recognition (English) turns the teacher's voice into
 * text lines that are sent to the class. Interim results are throttled; recognition restarts after pauses.
 */
export function useCaptionBroadcast(enabled: boolean, send: (text: string, isFinal: boolean) => void) {
  const [error, setError] = useState<string | null>(null);
  const sendRef = useRef(send);
  sendRef.current = send;

  useEffect(() => {
    if (!enabled) return;
    const Ctor = recognitionCtor();
    if (!Ctor) {
      setError("مرورگر شما زیرنویس زنده را پشتیبانی نمی‌کند (Chrome یا Edge را امتحان کنید).");
      return;
    }
    setError(null);
    let stopped = false;
    let lastInterim = 0;
    const rec = new Ctor();
    rec.lang = "en-US";
    rec.continuous = true;
    rec.interimResults = true;
    rec.onresult = (e) => {
      for (let i = e.resultIndex; i < e.results.length; i++) {
        const r = e.results[i];
        const text = r[0]?.transcript?.trim();
        if (!text) continue;
        if (r.isFinal) sendRef.current(text, true);
        else if (Date.now() - lastInterim > 700) {
          lastInterim = Date.now();
          sendRef.current(text, false);
        }
      }
    };
    rec.onerror = (e) => {
      if (e.error === "not-allowed" || e.error === "service-not-allowed") {
        stopped = true;
        setError("اجازهٔ تشخیص گفتار داده نشد.");
      }
    };
    rec.onend = () => {
      if (!stopped) {
        try {
          rec.start();
        } catch {
          /* already started */
        }
      }
    };
    try {
      rec.start();
    } catch {
      /* ignore */
    }
    return () => {
      stopped = true;
      rec.onend = null;
      try {
        rec.stop();
      } catch {
        /* ignore */
      }
    };
  }, [enabled]);

  return { error };
}
