import {
  findAudioInputDeviceId,
  findAudioOutputDeviceId,
  supportsMediaSinkId,
  type AudioRouteMode,
  type AudioOutputMode,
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
export function applyPreferredAudioSession(mode: AudioOutputMode): void {
  const session = audioSession();
  if (!session) return;
  try {
    session.type = mode === "largeSpeaker" ? "playback" : "play-and-record";
  } catch {
    /* older WebKit */
  }
}

export async function unlockClassroomAudio(mode: AudioOutputMode = "auto"): Promise<void> {
  applyPreferredAudioSession(mode);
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
  mode: AudioOutputMode
): Promise<string | null> {
  if (mode === "muted") return null;
  // Empty string = the OS default output, which follows a headset being plugged in or removed.
  if (mode === "smallSpeaker" || mode === "auto") return "";
  // A connected headset is picked by name: the OS default may still be the speakers.
  const matched = await findAudioOutputDeviceId(mode === "headset" ? "headset" : "speaker");
  if (matched) return matched;
  // Empty string resets setSinkId to the OS default.
  return "";
}

/**
 * Samsung/Android Chrome: briefly opening the speakerphone *input* switches
 * the call audio route to the loudspeaker without replacing the real mic.
 * The route sticks, so "headset" has to open the headset input (or, with
 * none connected, the earpiece) to take the sound off the loudspeaker again.
 */
export async function nudgeMobileAudioRoute(mode: "auto" | "smallSpeaker" | "largeSpeaker" | "headset"): Promise<void> {
  if (typeof navigator === "undefined" || !navigator.mediaDevices?.getUserMedia) {
    return;
  }
  let inputId: string | null;
  if (mode === "auto") {
    // Only Android lists the speakerphone as an input; elsewhere the OS default already applies.
    const speakerId = await findAudioInputDeviceId("speaker");
    if (!speakerId) return;
    inputId = (await findAudioInputDeviceId("headset")) ?? speakerId;
  } else {
    const route: AudioRouteMode = mode === "largeSpeaker" ? "speaker" : mode === "smallSpeaker" ? "earpiece" : "headset";
    inputId =
      (await findAudioInputDeviceId(route)) ??
      (mode === "headset" ? await findAudioInputDeviceId("earpiece") : null);
  }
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

export function trackIsReceiving(track: MediaStreamTrack): boolean {
  return track.readyState === "live" && track.enabled && !track.muted;
}

export function streamHasEnabledAudio(stream?: MediaStream | null): boolean {
  return Boolean(
    stream?.getAudioTracks().some((t) => t.readyState === "live" && t.enabled)
  );
}

export function streamHasEnabledVideo(stream?: MediaStream | null): boolean {
  return Boolean(
    stream?.getVideoTracks().some((t) => t.readyState === "live" && t.enabled)
  );
}

/**
 * Keep one MediaStream per peer. Separate ontrack events must not replace
 * the previous stream (that drops audio or video).
 *
 * Returns a new MediaStream wrapping the merged tracks so React re-binds
 * srcObject — required on Safari when audio and video arrive separately.
 */
export function mergeIncomingTrack(
  existing: MediaStream | undefined,
  track: MediaStreamTrack,
  inboundStreams: readonly MediaStream[]
): MediaStream {
  const fromEvent = inboundStreams[0];
  const source = existing ?? fromEvent ?? new MediaStream();
  const tracks: MediaStreamTrack[] = [];
  const add = (next: MediaStreamTrack) => {
    if (!tracks.some((t) => t.id === next.id)) {
      tracks.push(next);
    }
  };
  source.getTracks().forEach(add);
  add(track);
  fromEvent?.getTracks().forEach(add);
  return new MediaStream(tracks);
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

function transceiverKind(
  transceiver: RTCRtpTransceiver
): "audio" | "video" | undefined {
  const kind =
    transceiver.sender.track?.kind ?? transceiver.receiver.track?.kind;
  return kind === "audio" || kind === "video" ? kind : undefined;
}

export function ensureSendRecvTransceivers(pc: RTCPeerConnection): void {
  const kinds = new Set<"audio" | "video">();
  for (const transceiver of pc.getTransceivers()) {
    const kind = transceiverKind(transceiver);
    if (kind) kinds.add(kind);
  }
  for (const sender of pc.getSenders()) {
    if (sender.track?.kind === "audio" || sender.track?.kind === "video") {
      kinds.add(sender.track.kind);
    }
  }
  if (!kinds.has("audio")) {
    pc.addTransceiver("audio", { direction: "sendrecv" });
  }
  if (!kinds.has("video")) {
    pc.addTransceiver("video", { direction: "sendrecv" });
  }
}

export function findSenderForKind(
  pc: RTCPeerConnection,
  kind: string
): RTCRtpSender | undefined {
  const withTrack = pc.getSenders().find((s) => s.track?.kind === kind);
  if (withTrack) return withTrack;
  const byReceiver = pc
    .getTransceivers()
    .find((t) => t.receiver.track?.kind === kind)?.sender;
  if (byReceiver) return byReceiver;
  return pc.getSenders().find((s) => !s.track);
}
