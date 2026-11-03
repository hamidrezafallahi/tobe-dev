/** Android Chrome exposes speaker/earpiece as audioinput labels; selecting them also routes playback. */

export type AudioRouteMode = "speaker" | "earpiece" | "headset";
/** "auto" = the device's own default: a connected headset, otherwise the main loudspeaker. */
export type AudioOutputMode =
  | "auto"
  | "headset"
  | "smallSpeaker"
  | "largeSpeaker"
  | "muted";

const SPEAKER_RE =
  /speakerphone|\bspeaker\b|loudspeaker|بلندگو|اسپیکر/i;
const EARPIECE_RE =
  /earpiece|headset earpiece|ear piece|receiver|گوشی|هندزفری گوشی/i;
/** Wired, USB and Bluetooth headphones (Android "Wired headset" / "Bluetooth headset", Windows "Headphones"). */
const HEADSET_RE =
  /headset|headphone|earphone|earbud|airpods|buds|bluetooth|\bwired\b|\busb\b|هدفون|هدست|هندزفری/i;

export function classifyAudioInputLabel(label: string): AudioRouteMode | null {
  const t = label.trim();
  if (!t) return null;
  if (SPEAKER_RE.test(t) && !EARPIECE_RE.test(t)) return "speaker";
  if (EARPIECE_RE.test(t)) return "earpiece";
  if (HEADSET_RE.test(t)) return "headset";
  return null;
}

export function classifyAudioOutputLabel(label: string): AudioRouteMode | null {
  return classifyAudioInputLabel(label);
}

export async function findAudioInputDeviceId(
  mode: AudioRouteMode
): Promise<string | null> {
  if (!navigator.mediaDevices?.enumerateDevices) return null;
  const devices = await navigator.mediaDevices.enumerateDevices();
  const match = devices.find(
    (d) =>
      d.kind === "audioinput" &&
      d.deviceId &&
      classifyAudioInputLabel(d.label) === mode
  );
  return match?.deviceId ?? null;
}

export async function findAudioOutputDeviceId(
  mode: AudioRouteMode
): Promise<string | null> {
  if (!navigator.mediaDevices?.enumerateDevices) return null;
  const devices = await navigator.mediaDevices.enumerateDevices();
  const match = devices.find(
    (d) =>
      d.kind === "audiooutput" &&
      d.deviceId &&
      classifyAudioOutputLabel(d.label) === mode
  );
  return match?.deviceId ?? null;
}

export function supportsMediaSinkId(
  el?: HTMLMediaElement | null
): el is HTMLMediaElement & {
  setSinkId: (id: string) => Promise<void>;
} {
  const target = el ?? (typeof HTMLMediaElement !== "undefined" ? HTMLMediaElement.prototype : null);
  return Boolean(target && typeof (target as HTMLMediaElement & { setSinkId?: unknown }).setSinkId === "function");
}

const STORAGE_KEY = "classroom.audioRoute";

export function readStoredAudioMode(defaultValue: AudioOutputMode = "auto"): AudioOutputMode {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (
      raw === "auto" ||
      raw === "headset" ||
      raw === "smallSpeaker" ||
      raw === "largeSpeaker" ||
      raw === "muted"
    ) {
      return raw;
    }
  } catch {
    /* ignore */
  }
  return defaultValue;
}

export function writeStoredAudioMode(mode: AudioOutputMode): void {
  try {
    localStorage.setItem(STORAGE_KEY, mode);
  } catch {
    /* ignore */
  }
}
