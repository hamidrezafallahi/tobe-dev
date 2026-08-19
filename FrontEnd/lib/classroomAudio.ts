import {
  findAudioInputDeviceId,
  findAudioOutputDeviceId,
  supportsMediaSinkId,
  type AudioRouteMode,
} from "@lib/audioOutputRoute";

type AudioSessionLike = {
  type: string;
};

function audioSession(): AudioSessionLike | null {
  if (typeof navigator === "undefined") return null;
  const session = (navigator as Navigator & { audioSession?: AudioSessionLike })
    .audioSession;
  return session ?? null;
}

let sharedCtx: AudioContext | null = null;

function audioContextCtor(): typeof AudioContext | null {
  if (typeof window === "undefined") return null;
  return (
    window.AudioContext ||
    (window as unknown as { webkitAudioContext?: typeof AudioContext })
      .webkitAudioContext ||
    null
  );
}

function getSharedAudioContext(): AudioContext | null {
  const Ctor = audioContextCtor();
  if (!Ctor) return null;
  if (!sharedCtx || sharedCtx.state === "closed") {
    sharedCtx = new Ctor();
  }
  return sharedCtx;
}

export function supportsAudioSession(): boolean {
  return Boolean(audioSession());
}

/** iOS 16.4+: playback uses the loudspeaker; play-and-record uses the earpiece. */
export function applyPreferredAudioSession(speaker: boolean): void {
  const session = audioSession();
  if (!session) return;
  try {
    session.type = speaker ? "playback" : "play-and-record";
  } catch {
    /* older WebKit */
  }
}

export async function unlockClassroomAudio(speaker = true): Promise<void> {
  applyPreferredAudioSession(speaker);
  const ctx = getSharedAudioContext();
  if (!ctx) return;
  try {
    if (ctx.state === "suspended") await ctx.resume();
    const buffer = ctx.createBuffer(1, 1, ctx.sampleRate || 44100);
    const src = ctx.createBufferSource();
    src.buffer = buffer;
    src.connect(ctx.destination);
    src.start(0);
  } catch {
    /* autoplay / closed context */
  }
}

export async function resolveAudioSinkId(
  speaker: boolean
): Promise<string | null> {
  const mode: AudioRouteMode = speaker ? "speaker" : "earpiece";
  const matched = await findAudioOutputDeviceId(mode);
  if (matched) return matched;
  // Empty string = browser default output (loudspeaker / system default).
  return speaker ? "" : null;
}

/**
 * Samsung/Android Chrome: briefly opening the speakerphone *input* switches
 * the call audio route to the loudspeaker without replacing the real mic.
 */
export async function nudgeMobileSpeakerRoute(speaker: boolean): Promise<void> {
  if (typeof navigator === "undefined" || !navigator.mediaDevices?.getUserMedia) {
    return;
  }
  const mode: AudioRouteMode = speaker ? "speaker" : "earpiece";
  const inputId = await findAudioInputDeviceId(mode);
  if (!inputId) return;
  try {
    const poke = await navigator.mediaDevices.getUserMedia({
      audio: { deviceId: { exact: inputId } },
      video: false,
    });
    poke.getTracks().forEach((t) => t.stop());
  } catch {
    /* device label not usable */
  }
}

export async function applyMediaSink(
  el: HTMLMediaElement | null | undefined,
  sinkId: string | null
): Promise<void> {
  if (!el || sinkId == null || !supportsMediaSinkId(el)) return;
  try {
    await el.setSinkId(sinkId);
  } catch {
    /* sink not allowed until a user gesture */
  }
}

export function prepareRemoteAudioElement(el: HTMLAudioElement): void {
  el.autoplay = true;
  el.controls = false;
  el.defaultMuted = false;
  el.muted = false;
  el.volume = 1;
  el.setAttribute("playsinline", "true");
  el.setAttribute("webkit-playsinline", "true");
}

export function playMediaElement(el: HTMLMediaElement | null | undefined): void {
  if (!el) return;
  void el.play().catch(() => undefined);
}

export function playAllClassroomMedia(root: ParentNode | Document = document): void {
  root.querySelectorAll("audio, video").forEach((node) => {
    playMediaElement(node as HTMLMediaElement);
  });
}

/**
 * Keep one MediaStream per peer. Separate ontrack events must not replace
 * the previous stream (that drops audio or video).
 */
export function mergeIncomingTrack(
  existing: MediaStream | undefined,
  track: MediaStreamTrack,
  inboundStreams: readonly MediaStream[]
): MediaStream {
  const fromEvent = inboundStreams[0];
  const stream = existing ?? fromEvent ?? new MediaStream();
  const add = (next: MediaStreamTrack) => {
    if (!stream.getTracks().some((t) => t.id === next.id)) {
      stream.addTrack(next);
    }
  };
  add(track);
  fromEvent?.getTracks().forEach(add);
  return stream;
}

export function offerReceiveOptions(
  iceRestart?: boolean
): RTCOfferOptions {
  return {
    offerToReceiveAudio: true,
    offerToReceiveVideo: true,
    ...(iceRestart ? { iceRestart: true } : {}),
  };
}

export function ensureSendRecvTransceivers(pc: RTCPeerConnection): void {
  const kinds = new Set(
    pc
      .getTransceivers()
      .map((t) => t.receiver.track?.kind ?? t.sender.track?.kind)
      .filter((k): k is "audio" | "video" => k === "audio" || k === "video")
  );
  if (!kinds.has("audio")) {
    pc.addTransceiver("audio", { direction: "sendrecv" });
  }
  if (!kinds.has("video")) {
    pc.addTransceiver("video", { direction: "sendrecv" });
  }
}
