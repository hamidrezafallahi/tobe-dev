import type { RoomPeer, SignalEnvelope } from "@hooks/useClassroomHub";
import type { RemotePeer } from "@hooks/useWebRtcMesh";
import type { AudioOutputMode } from "@lib/audioOutputRoute";
import type { ConnectionHealth } from "@lib/media/telemetry";
import type { SessionQualityPeerSample } from "@lib/sessionQualityStats";

/** legacy = browser-to-browser mesh over SignalR; livekit = self-hosted LiveKit SFU. */
export type MediaProvider = "legacy" | "livekit";

/**
 * A remote participant as the classroom draws it. `observeVideo` (LiveKit only) lets a tile report its size
 * and visibility, so adaptive stream sends each tile only the resolution it shows and pauses hidden ones.
 */
export type MediaRemote = RemotePeer & {
  observeVideo?: (el: HTMLVideoElement) => () => void;
};

export type ClassroomMediaOptions = {
  sessionId: string;
  selfConnectionId: string | null;
  sendSignal: (targetConnectionId: string, payload: SignalEnvelope["payload"]) => void | Promise<void>;
  iceServers?: RTCIceServer[];
};

/**
 * What the classroom needs from its media layer. Both providers implement it, so ClassroomRoom does not
 * know whether tracks travel peer-to-peer or through the SFU. Signaling members are no-ops for LiveKit.
 */
export type ClassroomMedia = {
  localStream: MediaStream | null;
  remotes: MediaRemote[];
  micOn: boolean;
  camOn: boolean;
  audioOutputMode: AudioOutputMode;
  speakerOn: boolean;
  audioSinkId: string | null;
  speakerHint: string | null;
  mediaError: string | null;
  usingSimulatedMedia: boolean;
  isRecoveringAv: boolean;
  hasIceFailure: boolean;
  startLocalMedia: (preflightStream?: MediaStream | null) => Promise<MediaStream | null>;
  handleSignal: (msg: SignalEnvelope) => Promise<void>;
  callPeer: (peer: RoomPeer) => Promise<void>;
  removePeer: (connectionId: string, userId?: number) => void;
  syncPeers: (peers: Array<{ connectionId: string; userId: number; fullName: string; hasAudio?: boolean; hasVideo?: boolean }>) => void;
  toggleMic: () => void;
  toggleCam: () => void;
  toggleSpeaker: () => void;
  setSpeakerMode: (mode: AudioOutputMode) => void;
  setMicEnabled: (enabled: boolean) => void;
  setCamEnabled: (enabled: boolean) => void;
  setPublishPermission: (audio: boolean, video: boolean) => void;
  setPeerMediaByUserId: (userId: number, audioEnabled: boolean, videoEnabled?: boolean) => void;
  stopAll: () => void;
  setSelfId: (id: string | null) => void;
  collectQualitySamples: () => Promise<SessionQualityPeerSample[]>;
  screenStream: MediaStream | null;
  screenSharing: boolean;
  startScreenShare: () => Promise<boolean>;
  stopScreenShare: () => Promise<void>;
  /** LiveKit only: healthy / degraded / poor / reconnecting / disconnected. */
  connectionHealth?: ConnectionHealth;
  /**
   * LiveKit only: the class file the media bot plays into the room (Media__SharedPlayback=server), its picture
   * and sound in one stream; null while none is playing or it has not arrived yet.
   */
  serverMediaStream?: MediaStream | null;
  /** LiveKit only: switch the microphone or camera without leaving the class. */
  switchDevice?: (kind: "audioinput" | "videoinput", deviceId: string) => Promise<boolean>;
};

type ApiEnvelope<T> = { data?: T };

/** Which provider the backend wants (Media__Provider). Anything unexpected keeps the legacy mesh. */
export async function fetchMediaProvider(): Promise<MediaProvider> {
  try {
    const res = await fetch("/auth/bff/LiveSessions/media-provider", { credentials: "include", cache: "no-store" });
    if (!res.ok) return "legacy";
    const json = (await res.json()) as ApiEnvelope<{ provider?: string }>;
    return json.data?.provider === "livekit" ? "livekit" : "legacy";
  } catch {
    return "legacy";
  }
}

export type LiveKitConnection = {
  serverUrl: string;
  token: string;
  roomName: string;
  identity: string;
  expiresAtUtc: string;
  canPublish: boolean;
  canPublishSources: string[];
};

export class LiveKitTokenError extends Error {
  readonly status: number;

  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}

/** A short-lived join token from the backend; it decides the room, identity and rights. */
export async function fetchLiveKitConnection(sessionId: string): Promise<LiveKitConnection> {
  const res = await fetch(`/auth/bff/LiveSessions/${encodeURIComponent(sessionId)}/livekit-token`, {
    method: "POST",
    credentials: "include",
    cache: "no-store",
  });
  const json = (await res.json().catch(() => ({}))) as ApiEnvelope<LiveKitConnection> & { error?: string };
  if (!res.ok || !json.data?.token) throw new LiveKitTokenError(res.status, json.error ?? `livekit-token ${res.status}`);
  return json.data;
}
