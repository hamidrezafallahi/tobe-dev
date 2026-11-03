/*
 * Every LiveKit media setting of the classroom lives here; the hook only applies it. The numbers are
 * conservative on purpose: classes run on home Wi-Fi and mobile data, so audio comes first and video
 * steps down before it.
 *
 * Checked against livekit-client 2.23.0 defaults (src/room/defaults.ts, LocalParticipant.ts):
 *   - adaptiveStream and dynacast are OFF by default → turned on below.
 *   - simulcast ON, codec VP8, backupCodec ON, DTX ON, RED ON by default → kept.
 *   - default audio preset is "music" (48 kbps) → lowered to 32 kbps mono speech.
 *   - audio encodings get priority/networkPriority "high" by default; video gets the browser default
 *     ("low"), so the browser's own bandwidth allocator protects the voice. Nothing extra is invented.
 */
import type { LiveKitModule } from "@lib/media/livekitTypes";

export const LIVEKIT_MEDIA = {
  audio: {
    /** Browser-native processing only, same as the legacy mesh and the pre-join check. */
    capture: { echoCancellation: true, noiseSuppression: true, autoGainControl: true, channelCount: 1 },
    /** Opus mono. 32 kbps keeps pronunciation detail; DTX makes silence almost free. */
    maxBitrate: 32_000,
    dtx: true,
    /** Redundant audio (RED): survives packet loss at the cost of extra audio bitrate only while sending. */
    red: true,
  },
  camera: {
    capture: { width: 1280, height: 720, frameRate: 24 },
    /** Top simulcast layer cap; the SFU forwards a lower layer to anyone who cannot take it. */
    maxBitrate: 800_000,
    maxFramerate: 24,
    /** Lower layers: [width, height, bitrate, fps]. */
    simulcastLayers: [
      [320, 180, 150_000, 15],
      [640, 360, 400_000, 20],
    ] as const,
    /** Smooth motion over sharpness when the uplink is tight. */
    degradationPreference: "maintain-framerate" as RTCDegradationPreference,
    codec: "vp8" as const,
  },
  screen: {
    capture: { width: 1920, height: 1080, frameRate: 15 },
    maxBitrate: 1_500_000,
    maxFramerate: 15,
    /** One lower layer for weak connections: still readable text, few frames. */
    simulcastLayers: [[1280, 720, 600_000, 5]] as const,
    /** Text on slides stays sharp; frame rate drops first. */
    degradationPreference: "maintain-resolution" as RTCDegradationPreference,
    contentHint: "detail",
  },
  connect: {
    /** The classroom roster (SignalR) decides whose tracks this browser receives, e.g. breakout groups. */
    autoSubscribe: false,
    peerConnectionTimeout: 15_000,
    websocketTimeout: 15_000,
    maxRetries: 2,
  },
  /** Our own retries after LiveKit gives up on a connection (it already retries a dropped one itself). */
  rejoinDelaysMs: [1_000, 3_000, 5_000, 10_000, 15_000],
  telemetry: {
    /** One getStats round per interval; the room already polls quality every 5 s for the top bar. */
    intervalMs: 5_000,
    degraded: { lossPct: 2, rttMs: 250, jitterMs: 30 },
    poor: { lossPct: 8, rttMs: 500, jitterMs: 60 },
  },
} as const;

/** Room-wide options (adaptive stream, dynacast, capture/publish defaults) built from the table above. */
export function liveKitRoomOptions(lk: LiveKitModule) {
  const cam = LIVEKIT_MEDIA.camera;
  return {
    adaptiveStream: { pixelDensity: "screen" as const, pauseVideoInBackground: true },
    dynacast: true,
    // Local tracks belong to the classroom (preview, speaking meter); unpublishing must not stop them.
    stopLocalTrackOnUnpublish: false,
    disconnectOnPageLeave: true,
    audioCaptureDefaults: { ...LIVEKIT_MEDIA.audio.capture },
    videoCaptureDefaults: { resolution: { ...cam.capture } },
    publishDefaults: {
      audioPreset: { maxBitrate: LIVEKIT_MEDIA.audio.maxBitrate },
      dtx: LIVEKIT_MEDIA.audio.dtx,
      red: LIVEKIT_MEDIA.audio.red,
      simulcast: true,
      videoCodec: cam.codec,
      videoEncoding: { maxBitrate: cam.maxBitrate, maxFramerate: cam.maxFramerate },
      videoSimulcastLayers: cam.simulcastLayers.map(([w, h, b, f]) => new lk.VideoPreset(w, h, b, f)),
      degradationPreference: cam.degradationPreference,
      screenShareEncoding: { maxBitrate: LIVEKIT_MEDIA.screen.maxBitrate, maxFramerate: LIVEKIT_MEDIA.screen.maxFramerate },
      screenShareSimulcastLayers: LIVEKIT_MEDIA.screen.simulcastLayers.map(([w, h, b, f]) => new lk.VideoPreset(w, h, b, f)),
    },
  };
}

export function liveKitConnectOptions() {
  return { ...LIVEKIT_MEDIA.connect };
}

/** Publish options per source; anything not set here falls back to publishDefaults above. */
export function liveKitPublishOptions(lk: LiveKitModule, source: "microphone" | "camera" | "screen") {
  if (source === "microphone") return { source: lk.Track.Source.Microphone };
  if (source === "camera") return { source: lk.Track.Source.Camera };
  return {
    source: lk.Track.Source.ScreenShare,
    degradationPreference: LIVEKIT_MEDIA.screen.degradationPreference,
  };
}

/** getDisplayMedia constraints for screen sharing (no system audio, same as the legacy mesh). */
export function screenCaptureConstraints(): DisplayMediaStreamOptions {
  const s = LIVEKIT_MEDIA.screen.capture;
  return {
    video: { width: { max: s.width }, height: { max: s.height }, frameRate: { ideal: s.frameRate, max: s.frameRate } },
    audio: false,
  };
}

/** getUserMedia fallbacks when the pre-join stream is gone: full, then defaults, then audio only. */
export function captureAttempts(): MediaStreamConstraints[] {
  const a = LIVEKIT_MEDIA.audio.capture;
  const v = LIVEKIT_MEDIA.camera.capture;
  return [
    {
      audio: { ...a },
      video: { width: { ideal: v.width }, height: { ideal: v.height }, frameRate: { ideal: v.frameRate, max: 30 }, facingMode: "user" },
    },
    { audio: true, video: true },
    { audio: { echoCancellation: a.echoCancellation, noiseSuppression: a.noiseSuppression, autoGainControl: a.autoGainControl }, video: false },
    { audio: true, video: false },
  ];
}
