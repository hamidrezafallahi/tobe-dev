"use client";

import { useCallback, useEffect, useRef, useState } from "react";

import { readStoredAudioMode, writeStoredAudioMode, type AudioOutputMode } from "@lib/audioOutputRoute";
import {
  applyPreferredAudioSession,
  nudgeMobileAudioRoute,
  resolveAudioSinkId,
  supportsAudioSession,
  unlockClassroomAudio,
} from "@lib/classroomAudio";
import { useI18n } from "@lib/i18n/useI18n";

/**
 * Where class audio plays (headset, small/large speaker, muted). Independent of the media transport: the
 * LiveKit provider uses it as is. Same behaviour as the legacy mesh's built-in routing on master.
 * `hasLocalMedia` tells the Android route nudge whether a microphone is open.
 */
export function useAudioOutputRoute(hasLocalMedia: () => boolean) {
  const { t } = useI18n();
  // The last choice, or the headset/OS default (localStorage is read only in the browser; this hook never runs on the server).
  const [audioOutputMode, setAudioOutputMode] = useState<AudioOutputMode>(() => readStoredAudioMode());
  const [audioSinkId, setAudioSinkId] = useState<string | null>(null);
  const [speakerHint, setSpeakerHint] = useState<string | null>(null);
  const modeRef = useRef<AudioOutputMode>(audioOutputMode);
  const hasLocalMediaRef = useRef(hasLocalMedia);

  useEffect(() => {
    hasLocalMediaRef.current = hasLocalMedia;
  });

  /** Device and audio-session side of a route; the sink and hint are set once it has been resolved. */
  const routeAudio = useCallback(
    async (mode: AudioOutputMode) => {
      writeStoredAudioMode(mode);
      applyPreferredAudioSession(mode);
      await unlockClassroomAudio(mode);
      if (hasLocalMediaRef.current() && mode !== "muted") await nudgeMobileAudioRoute(mode);
      const sinkId = await resolveAudioSinkId(mode);
      if (modeRef.current !== mode) return; // a newer choice already won
      setAudioSinkId(sinkId);
      const canSink =
        typeof HTMLMediaElement !== "undefined" &&
        typeof (HTMLMediaElement.prototype as HTMLMediaElement & { setSinkId?: unknown }).setSinkId === "function";
      setSpeakerHint(mode === "largeSpeaker" && sinkId === "" && !canSink && !supportsAudioSession() ? t("media.speakerHint") : null);
    },
    [t]
  );

  const choose = useCallback(
    (mode: AudioOutputMode) => {
      modeRef.current = mode;
      setAudioOutputMode(mode);
      void routeAudio(mode);
    },
    [routeAudio]
  );

  useEffect(() => {
    void routeAudio(modeRef.current);
  }, [routeAudio]);

  /** Re-apply the current route, e.g. once the microphone is open (Android routes by input device). */
  const reapply = useCallback(() => void routeAudio(modeRef.current), [routeAudio]);
  const toggleSpeaker = useCallback(() => choose(modeRef.current === "largeSpeaker" ? "muted" : "largeSpeaker"), [choose]);

  return { audioOutputMode, audioSinkId, speakerHint, reapply, toggleSpeaker, setSpeakerMode: choose };
}
