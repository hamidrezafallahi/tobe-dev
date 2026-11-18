"use client";

import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from "@microsoft/signalr";
import { useCallback, useEffect, useRef, useState } from "react";

import { libraryDownloadUrl, libraryPlayUrl, type LibraryItem } from "@models/index";
import type { WhiteboardOp } from "@lib/whiteboard";
import {
  readMediaPermissionPayload,
  readMediaRequestPayload,
  sameUserId,
  type MediaAvRequest,
} from "@lib/classroomMediaPermission";
import { errorText, failureFromHub } from "@lib/errors";
import { peerSurvivesLeave, readUserLeftPayload } from "@lib/classroomRoster";
import { markClassroomKicked, wasClassroomKicked } from "@lib/classroomKick";

export type ConnectionStatus =
  | "disconnected"
  | "connecting"
  | "connected"
  | "reconnecting"
  | "error";

export type RoomPeer = {
  connectionId: string;
  userId: number;
  fullName: string;
  handRaised?: boolean;
  breakoutGroup?: number | null;
  hasAudio?: boolean;
  hasVideo?: boolean;
  requestedAudio?: boolean;
  requestedVideo?: boolean;
};

export type WaitingParticipant = {
  connectionId: string;
  userId: number;
  fullName: string;
};

export type RoomState = {
  sessionId: number;
  roomCode?: string;
  teacherUserId: number;
  selfConnectionId: string;
  selfUserId: number;
  selfIsTeacher?: boolean;
  selfHasAudio?: boolean;
  selfHasVideo?: boolean;
  selfRequestedAudio?: boolean;
  selfRequestedVideo?: boolean;
  peers: RoomPeer[];
  maxParticipants: number;
  participantCount: number;
  lockJoin?: boolean;
  selfHandRaised?: boolean;
  waitingRoomEnabled?: boolean;
  awaitingAdmission?: boolean;
  waitingParticipants?: WaitingParticipant[];
  breakoutActive?: boolean;
  selfBreakoutGroup?: number | null;
  recordingStatus?: string;
  recordingStartedAt?: string | null;
  recordingEndedAt?: string | null;
  recordingPath?: string | null;
  recordingFailureReason?: string | null;
  /** Recordings__Mode on the server: "off" shows the record button disabled with the reason. */
  recordingMode?: string;
};

export type SignalEnvelope = {
  fromConnectionId: string;
  payload: {
    type: "offer" | "answer" | "ice-candidate";
    sdp?: string;
    candidate?: RTCIceCandidateInit;
  };
};

export type ChatMessageDto = {
  id: number;
  liveSessionId: number;
  userId: number;
  userName: string;
  body: string;
  sentAt: string;
  isHidden?: boolean;
};

export type LibraryPlaybackState = {
  action: "play" | "pause" | "seek";
  position: number;
  revision: number;
  /** Class media: whether it runs after this action (a seek keeps the play/pause before it). */
  playing?: boolean;
  /** This device's clock when the state arrived, so the live position needs no clock agreement with the teacher. */
  receivedAt?: number;
};

type UseClassroomHubOptions = {
  sessionId: string;
  enabled?: boolean;
  onSignal: (msg: SignalEnvelope) => void;
  onPeerJoined?: (peer: RoomPeer) => void;
  onPeerLeft?: (connectionId: string, userId?: number) => void;
  onRoomState?: (state: RoomState) => void;
  onMediaPermissionChanged?: (userId: number, hasAudio: boolean, hasVideo: boolean) => void;
  onMediaPermissionRequested?: (userId: number, audio: boolean, video: boolean) => void;
  onKicked?: () => void;
  onJoinDenied?: () => void;
};

/** SignalR's own reconnect: quick first tries, then every RETRY_CONNECT_MS for as long as the page is open. */
const RECONNECT_DELAYS_MS = [0, 1000, 2000, 5000];
const RETRY_CONNECT_MS = 5000;

function resolveHubUrl() {
  const envUrl = process.env.NEXT_PUBLIC_SIGNALR_HUB_URL?.trim();
  if (envUrl) return envUrl;
  if (typeof window !== "undefined") return "/hubs/classroom";
  return "http://localhost:8080/hubs/classroom";
}

export function useClassroomHub({
  sessionId,
  enabled = true,
  onSignal,
  onPeerJoined,
  onPeerLeft,
  onRoomState,
  onMediaPermissionChanged,
  onMediaPermissionRequested,
  onKicked,
  onJoinDenied,
}: UseClassroomHubOptions) {
  const [status, setStatus] = useState<ConnectionStatus>(enabled ? "connecting" : "disconnected");
  // Bumping this re-runs the connect effect: a fresh connection + JoinRoom, same as a page reload.
  const [connectAttempt, setConnectAttempt] = useState(0);
  const leftRef = useRef(false);
  const [messages, setMessages] = useState<ChatMessageDto[]>([]);
  const [whiteboardOps, setWhiteboardOps] = useState<WhiteboardOp[]>([]);
  const [sharedLibraryItem, setSharedLibraryItem] = useState<LibraryItem | null>(null);
  const [classroomMediaItem, setClassroomMediaItem] = useState<LibraryItem | null>(null);
  const [classroomMediaPlayback, setClassroomMediaPlayback] = useState<LibraryPlaybackState | null>(null);
  const [libraryPlayback, setLibraryPlayback] = useState<LibraryPlaybackState | null>(null);
  const [roomState, setRoomState] = useState<RoomState | null>(null);
  const [handRaisedByUserId, setHandRaisedByUserId] = useState<Record<number, boolean>>({});
  const [avRequestByUserId, setAvRequestByUserId] = useState<
    Record<number, MediaAvRequest>
  >({});
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [hubConnection, setHubConnection] = useState<HubConnection | null>(null);
  const connectionRef = useRef<HubConnection | null>(null);
  const kickedRef = useRef(false);
  const departedUsersRef = useRef(new Set<number>());
  const selfUserIdRef = useRef(0);

  const onSignalRef = useRef(onSignal);
  const onPeerJoinedRef = useRef(onPeerJoined);
  const onPeerLeftRef = useRef(onPeerLeft);
  const onRoomStateRef = useRef(onRoomState);
  const onMediaPermissionChangedRef = useRef(onMediaPermissionChanged);
  const onMediaPermissionRequestedRef = useRef(onMediaPermissionRequested);
  const onKickedRef = useRef(onKicked);
  const onJoinDeniedRef = useRef(onJoinDenied);

  useEffect(() => {
    onSignalRef.current = onSignal;
  }, [onSignal]);
  useEffect(() => {
    onPeerJoinedRef.current = onPeerJoined;
  }, [onPeerJoined]);
  useEffect(() => {
    onPeerLeftRef.current = onPeerLeft;
  }, [onPeerLeft]);
  useEffect(() => {
    onRoomStateRef.current = onRoomState;
  }, [onRoomState]);
  useEffect(() => {
    onMediaPermissionChangedRef.current = onMediaPermissionChanged;
  }, [onMediaPermissionChanged]);
  useEffect(() => {
    onMediaPermissionRequestedRef.current = onMediaPermissionRequested;
  }, [onMediaPermissionRequested]);
  useEffect(() => {
    onKickedRef.current = onKicked;
  }, [onKicked]);
  useEffect(() => {
    onJoinDeniedRef.current = onJoinDenied;
  }, [onJoinDenied]);

  useEffect(() => {
    if (!enabled || !sessionId) return;
    if (wasClassroomKicked(sessionId)) {
      kickedRef.current = true;
      onKickedRef.current?.();
      return;
    }
    kickedRef.current = false;
    departedUsersRef.current.clear();
    const numericId = Number(sessionId);
    if (!Number.isFinite(numericId)) {
      setStatus("error");
      setErrorMessage("شناسه جلسه نامعتبر است");
      return;
    }

    let cancelled = false;
    let connection: HubConnection | null = null;
    let retryTimer: number | undefined;
    leftRef.current = false;

    // The page stays open, so never give up: a dropped phone network or a
    // backgrounded tab must not leave the user locked out of their class.
    const scheduleRetry = () => {
      if (cancelled || kickedRef.current || leftRef.current) return;
      window.clearTimeout(retryTimer);
      retryTimer = window.setTimeout(() => setConnectAttempt((n) => n + 1), RETRY_CONNECT_MS);
    };
    const retryNow = () => {
      if (cancelled || kickedRef.current || leftRef.current) return;
      if (connection && connection.state !== HubConnectionState.Disconnected) return;
      window.clearTimeout(retryTimer);
      setConnectAttempt((n) => n + 1);
    };
    const onVisible = () => {
      if (document.visibilityState === "visible") retryNow();
    };
    window.addEventListener("online", retryNow);
    document.addEventListener("visibilitychange", onVisible);

    // Defer start so React Strict Mode's first mount cleanup cancels the timer
    // before negotiation begins (avoids "stopped during negotiation" noise).
    const startTimer = window.setTimeout(() => {
      if (cancelled) return;

      const quietLogger = {
        log(level: LogLevel, message: string) {
          if (/stopped during negotiation|canceled|cancelled|AbortError/i.test(message)) {
            return;
          }
          if (level >= LogLevel.Error) {
            console.warn(`[SignalR] ${message}`);
          }
        },
      };

      connection = new HubConnectionBuilder()
        .withUrl(resolveHubUrl(), {
          accessTokenFactory: async () => {
            const res = await fetch("/auth/ws-token", { credentials: "include" });
            if (!res.ok) throw new Error("ws-token failed");
            const data = await res.json();
            return (data.token as string) || "";
          },
        })
        .withAutomaticReconnect({
          nextRetryDelayInMilliseconds: (ctx) => RECONNECT_DELAYS_MS[ctx.previousRetryCount] ?? RETRY_CONNECT_MS,
        })
        .configureLogging(quietLogger)
        .build();

      connectionRef.current = connection;
      setHubConnection(connection);

      connection.on("Signal", (msg: SignalEnvelope) => {
        onSignalRef.current(normalizeSignalEnvelope(msg));
      });

      connection.on("ChatMessage", (msg: ChatMessageDto) => {
        setMessages((prev) => (prev.some((m) => m.id === msg.id) ? prev : [...prev, msg]));
      });

      // Sent on every (re)join: the session's saved chat, so a newcomer sees what was said before.
      connection.on("ChatHistory", (history: ChatMessageDto[] | null) => {
        const saved = Array.isArray(history) ? history : [];
        setMessages((prev) => {
          const byId = new Map<number, ChatMessageDto>();
          for (const m of saved) byId.set(m.id, m);
          for (const m of prev) if (!byId.has(m.id) && m.id > (saved[saved.length - 1]?.id ?? 0)) byId.set(m.id, m);
          return [...byId.values()].sort((a, b) => a.id - b.id);
        });
      });

      connection.on(
        "ChatMessageHidden",
        (payload: { id: number; isHidden?: boolean }) => {
          setMessages((prev) =>
            prev.map((m) =>
              m.id === payload.id ? { ...m, isHidden: true, body: "" } : m
            )
          );
        }
      );

      connection.on("ChatMessageDeleted", (payload: { id: number }) => {
        setMessages((prev) => prev.filter((m) => m.id !== payload.id));
      });

      connection.on("WhiteboardOps", (ops: unknown) => {
        try {
          const parsed =
            typeof ops === "string"
              ? (JSON.parse(ops) as WhiteboardOp)
              : (ops as WhiteboardOp);
          setWhiteboardOps((prev) => [...prev, parsed]);
        } catch {
          // ignore malformed
        }
      });

      connection.on("WhiteboardState", (state: WhiteboardOp) => {
        setWhiteboardOps((prev) => [
          ...prev,
          {
            ...state,
            __snapshot: true,
            text: state.text ?? state.data ?? "",
          },
        ]);
      });

      connection.on("LibraryShared", (item: Record<string, unknown>) => {
        setSharedLibraryItem(mapSharedLibraryItem(item));
      });

      connection.on("LibraryShareState", (item: Record<string, unknown> | null) => {
        if (!item) {
          setSharedLibraryItem(null);
          return;
        }
        setSharedLibraryItem(mapSharedLibraryItem(item));
      });

      connection.on("LibraryShareCleared", () => {
        setSharedLibraryItem(null);
        setLibraryPlayback(null);
      });

      connection.on("ClassroomMediaStarted", (item: Record<string, unknown>) => {
        setSharedLibraryItem(null);
        setLibraryPlayback(null);
        setClassroomMediaItem(mapSharedLibraryItem(item));
      });
      connection.on("LibraryPlaybackReady", (payload: { id?: number; playbackStatus?: string }) => {
        const id = String(payload?.id ?? "");
        const status = payload?.playbackStatus ?? "Ready";
        setClassroomMediaItem((prev) => withPlaybackStatus(prev, id, status));
        setSharedLibraryItem((prev) => withPlaybackStatus(prev, id, status));
      });
      connection.on("ClassroomMediaStopped", () => {
        setClassroomMediaItem(null);
        setClassroomMediaPlayback(null);
      });
      connection.on("ClassroomMediaPlaybackState", (state: LibraryPlaybackState) => {
        setClassroomMediaPlayback({
          ...state,
          position: Number(state.position) || 0,
          playing: typeof state.playing === "boolean" ? state.playing : state.action === "play",
          receivedAt: Date.now(),
        });
      });

      connection.on("LibraryPlaybackState", (state: LibraryPlaybackState) => {
        setLibraryPlayback({
          action: state.action,
          position: Number(state.position) || 0,
          revision: Number(state.revision) || Date.now(),
        });
      });

      connection.on(
        "UserJoined",
        (peer: Record<string, unknown>) => {
          const normalized = normalizePeer(peer);
          if (!normalized.connectionId || normalized.userId <= 0) return;
          departedUsersRef.current.delete(normalized.userId);
          setRoomState((prev) => {
            if (!prev) return prev;
            const exists = prev.peers.some(
              (row) =>
                row.connectionId === normalized.connectionId ||
                sameUserId(row.userId, normalized.userId)
            );
            if (exists) {
              const merged = prev.peers.map((row) =>
                  row.connectionId === normalized.connectionId ||
                  sameUserId(row.userId, normalized.userId)
                    ? {
                        ...row,
                        connectionId: normalized.connectionId || row.connectionId,
                        fullName: normalized.fullName || row.fullName,
                        // The join carries the current permission (on by default, off once the teacher turned it off).
                        hasAudio: normalized.hasAudio === true,
                        hasVideo: normalized.hasVideo === true,
                        requestedAudio:
                          row.requestedAudio === true ||
                          normalized.requestedAudio === true,
                        requestedVideo:
                          row.requestedVideo === true ||
                          normalized.requestedVideo === true,
                      }
                    : row
              );
              const seen = new Set<number>();
              return {
                ...prev,
                peers: merged.filter((row) => {
                  if (row.userId <= 0) return true;
                  if (seen.has(row.userId)) return false;
                  seen.add(row.userId);
                  return true;
                }),
              };
            }
            return {
              ...prev,
              peers: [...prev.peers, normalized],
              participantCount: prev.participantCount + 1,
            };
          });
          onPeerJoinedRef.current?.(normalized);
        }
      );

      connection.on(
        "UserLeft",
        (payload: Record<string, unknown>) => {
          const left = readUserLeftPayload(payload);
          if (
            left.kicked &&
            sameUserId(left.userId, selfUserIdRef.current)
          ) {
            leaveBecauseKicked(
              connection,
              sessionId,
              kickedRef,
              onKickedRef,
              setStatus
            );
            return;
          }
          if (left.userId > 0) {
            departedUsersRef.current.add(left.userId);
            setRoomState((prev) => {
              if (!prev) return prev;
              const remaining = prev.peers.filter((peer) =>
                peerSurvivesLeave(peer, left.userId, left.connectionId)
              );
              const removed = remaining.length !== prev.peers.length;
              return {
                ...prev,
                peers: remaining,
                participantCount: removed
                  ? Math.max(0, prev.participantCount - 1)
                  : prev.participantCount,
              };
            });
            setHandRaisedByUserId((prev) => {
              const next = { ...prev };
              delete next[left.userId];
              return next;
            });
            setAvRequestByUserId((prev) =>
              removeAvRequest(prev, left.userId)
            );
          } else if (left.connectionId) {
            setRoomState((prev) =>
              prev
                ? {
                    ...prev,
                    peers: prev.peers.filter(
                      (peer) => peer.connectionId !== left.connectionId
                    ),
                  }
                : prev
            );
          }
          onPeerLeftRef.current?.(
            left.connectionId,
            left.connectionId ? undefined : left.userId > 0 ? left.userId : undefined
          );
        }
      );

      connection.on("RoomState", (state: RoomState) => {
        const normalized = normalizeRoomState(state);
        selfUserIdRef.current = normalized.selfUserId;
        normalized.peers = normalized.peers.filter(
          (peer) =>
            ![...departedUsersRef.current].some((id) =>
              sameUserId(id, peer.userId)
            )
        );
        setRoomState(normalized);
        const map: Record<number, boolean> = {};
        if (normalized.selfHandRaised) map[normalized.selfUserId] = true;
        for (const peer of normalized.peers ?? []) {
          if (peer.handRaised) map[peer.userId] = true;
        }
        setHandRaisedByUserId(map);
        const requests: Record<number, MediaAvRequest> = {};
        if (normalized.selfRequestedAudio || normalized.selfRequestedVideo) {
          requests[normalized.selfUserId] = {
            userId: normalized.selfUserId,
            audio: Boolean(normalized.selfRequestedAudio),
            video: Boolean(normalized.selfRequestedVideo),
            fullName: "",
          };
        }
        for (const peer of normalized.peers ?? []) {
          if (peer.requestedAudio || peer.requestedVideo) {
            requests[peer.userId] = {
              userId: peer.userId,
              audio: Boolean(peer.requestedAudio),
              video: Boolean(peer.requestedVideo),
              fullName: peer.fullName,
            };
          }
        }
        const knownIds = new Set<number>([
          normalized.selfUserId,
          ...(normalized.peers ?? []).map((peer) => peer.userId),
        ]);
        setAvRequestByUserId((prev) => {
          const next = { ...requests };
          for (const [id, req] of Object.entries(prev)) {
            const uid = Number(id);
            if (
              (req.audio || req.video) &&
              uid > 0 &&
              !knownIds.has(uid) &&
              !next[uid] &&
              ![...departedUsersRef.current].some((id) => sameUserId(id, uid))
            ) {
              next[uid] = req;
            }
          }
          return next;
        });
        onRoomStateRef.current?.(normalized);
      });

      connection.on(
        "BreakoutChanged",
        (payload: { active?: boolean }) => {
          setRoomState((prev) =>
            prev
              ? {
                  ...prev,
                  breakoutActive: Boolean(payload.active),
                  selfBreakoutGroup: payload.active
                    ? prev.selfBreakoutGroup
                    : null,
                }
              : prev
          );
        }
      );

      connection.on(
        "RecordingChanged",
        (payload: {
          recordingStatus?: string;
          recordingStartedAt?: string | null;
          recordingEndedAt?: string | null;
          recordingPath?: string | null;
          recordingFailureReason?: string | null;
        }) => {
          setRoomState((prev) =>
            prev
              ? {
                  ...prev,
                  recordingStatus: payload.recordingStatus ?? prev.recordingStatus,
                  recordingStartedAt:
                    payload.recordingStartedAt ?? prev.recordingStartedAt,
                  recordingEndedAt:
                    payload.recordingEndedAt ?? prev.recordingEndedAt,
                  recordingPath: payload.recordingPath ?? prev.recordingPath,
                  recordingFailureReason:
                    payload.recordingFailureReason ??
                    prev.recordingFailureReason,
                }
              : prev
          );
        }
      );

      connection.on(
        "MediaPermissionChanged",
        (payload: Record<string, unknown>) => {
          const media = readMediaPermissionPayload(payload);
          setAvRequestByUserId((prev) =>
            removeAvRequest(prev, media.userId)
          );
          setRoomState((prev) => {
            if (!prev) return prev;
            const forSelf = sameUserId(prev.selfUserId, media.userId);
            return {
              ...prev,
              selfHasAudio: forSelf ? media.hasAudio : prev.selfHasAudio,
              selfHasVideo: forSelf ? media.hasVideo : prev.selfHasVideo,
              selfRequestedAudio: forSelf ? false : prev.selfRequestedAudio,
              selfRequestedVideo: forSelf ? false : prev.selfRequestedVideo,
              peers: prev.peers.map((p) =>
                sameUserId(p.userId, media.userId)
                  ? {
                      ...p,
                      hasAudio: media.hasAudio,
                      hasVideo: media.hasVideo,
                      requestedAudio: false,
                      requestedVideo: false,
                    }
                  : p
              ),
            };
          });
          onMediaPermissionChangedRef.current?.(
            media.userId,
            media.hasAudio,
            media.hasVideo
          );
        }
      );

      connection.on(
        "MediaPermissionRequested",
        (payload: Record<string, unknown>) => {
          const req = readMediaRequestPayload(payload);
          if (req.userId <= 0) return;
          const pending = req.audio || req.video;
          setAvRequestByUserId((prev) => {
            if (!pending) return removeAvRequest(prev, req.userId);
            return { ...prev, [req.userId]: req };
          });
          setRoomState((prev) => applyMediaRequestToRoom(prev, req));
          onMediaPermissionRequestedRef.current?.(
            req.userId,
            req.audio,
            req.video
          );
        }
      );

      connection.on("Kicked", () => {
        leaveBecauseKicked(
          connection,
          sessionId,
          kickedRef,
          onKickedRef,
          setStatus
        );
      });

      connection.on("JoinDenied", () => {
        onJoinDeniedRef.current?.();
      });

      connection.on(
        "LockJoinChanged",
        (payload: { lockJoin: boolean; sessionId: number }) => {
          setRoomState((prev) =>
            prev ? { ...prev, lockJoin: payload.lockJoin } : prev
          );
        }
      );

      connection.on(
        "WaitingRoomChanged",
        (payload: { waitingRoomEnabled: boolean; sessionId: number }) => {
          setRoomState((prev) =>
            prev
              ? { ...prev, waitingRoomEnabled: payload.waitingRoomEnabled }
              : prev
          );
        }
      );

      connection.on(
        "WaitingParticipant",
        (payload: WaitingParticipant) => {
          setRoomState((prev) => {
            if (!prev) return prev;
            const list = prev.waitingParticipants ?? [];
            if (list.some((w) => w.userId === payload.userId)) return prev;
            return {
              ...prev,
              waitingParticipants: [...list, payload],
            };
          });
        }
      );

      connection.on(
        "WaitingParticipantLeft",
        (payload: { userId: number; connectionId?: string | null }) => {
          setRoomState((prev) => {
            if (!prev?.waitingParticipants) return prev;
            return {
              ...prev,
              waitingParticipants: prev.waitingParticipants.filter(
                (w) => w.userId !== payload.userId
              ),
            };
          });
        }
      );

      connection.on(
        "HandStateChanged",
        (payload: {
          userId: number;
          handRaised: boolean;
          acknowledgedByTeacher?: boolean;
        }) => {
          setHandRaisedByUserId((prev) => {
            const next = { ...prev };
            if (payload.handRaised) next[payload.userId] = true;
            else delete next[payload.userId];
            return next;
          });
          setRoomState((prev) => {
            if (!prev) return prev;
            return {
              ...prev,
              selfHandRaised:
                prev.selfUserId === payload.userId
                  ? payload.handRaised
                  : prev.selfHandRaised,
              peers: prev.peers.map((p) =>
                p.userId === payload.userId
                  ? { ...p, handRaised: payload.handRaised }
                  : p
              ),
            };
          });
        }
      );

      connection.onreconnecting(() => setStatus("reconnecting"));
      connection.onreconnected(async () => {
        if (kickedRef.current) return;
        try {
          await connection?.invoke("JoinRoom", numericId);
          setErrorMessage(null);
          setStatus("connected");
        } catch (err) {
          const failure = failureFromHub(err);
          if (failure.code?.startsWith("you_were_removed")) {
            leaveBecauseKicked(
              connection,
              sessionId,
              kickedRef,
              onKickedRef,
              setStatus
            );
            return;
          }
          console.warn("rejoin failed", err);
          setStatus("error");
          setErrorMessage(errorText(failure));
        }
      });
      connection.onclose(() => {
        if (cancelled) return;
        setStatus("disconnected");
        scheduleRetry();
      });

      void (async () => {
        let started = false;
        try {
          setStatus("connecting");
          await connection!.start();
          started = true;
          if (cancelled) {
            await connection!.stop().catch(() => undefined);
            return;
          }
          await connection!.invoke("JoinRoom", numericId);
          if (!cancelled) {
            setErrorMessage(null);
            setStatus("connected");
          }
        } catch (err) {
          if (cancelled) return;
          const name = err instanceof Error ? err.name : "";
          const msg = err instanceof Error ? err.message : String(err);
          if (
            name === "AbortError" ||
            /stopped during negotiation|canceled|cancelled/i.test(msg)
          ) {
            return;
          }
          if (!started) {
            // Could not reach the server (offline, server restarting): keep trying.
            setStatus("disconnected");
            scheduleRetry();
            return;
          }
          console.warn("SignalR connect error", err);
          setStatus("error");
          setErrorMessage(errorText(failureFromHub(err)));
        }
      })();
    }, 50);

    return () => {
      cancelled = true;
      window.clearTimeout(startTimer);
      window.clearTimeout(retryTimer);
      window.removeEventListener("online", retryNow);
      document.removeEventListener("visibilitychange", onVisible);
      const conn = connection ?? connectionRef.current;
      if (connectionRef.current === conn) {
        connectionRef.current = null;
      }
      setHubConnection(null);
      if (conn) {
        void conn.stop().catch(() => undefined);
      }
    };
  }, [sessionId, enabled, connectAttempt]);

  /** Drop the current hub connection and join the room again on a fresh one. */
  const reconnect = useCallback(() => {
    if (kickedRef.current || leftRef.current) return;
    setErrorMessage(null);
    setConnectAttempt((n) => n + 1);
  }, []);

  const invokeSafe = useCallback(
    async (method: string, ...args: unknown[]) => {
      const conn = connectionRef.current;
      if (!conn || conn.state !== HubConnectionState.Connected) return;
      await conn.invoke(method, ...args);
    },
    []
  );

  const sendSignal = useCallback(
    (targetConnectionId: string, payload: SignalEnvelope["payload"]) =>
      invokeSafe("SendSignal", targetConnectionId, payload),
    [invokeSafe]
  );

  const sendChat = useCallback(async (text: string) => {
    const conn = connectionRef.current;
    if (!conn || conn.state !== HubConnectionState.Connected) return;
    try {
      await conn.invoke("SendChat", text);
    } catch (err) {
      setErrorMessage(errorText(failureFromHub(err)));
    }
  }, []);

  const hideChatMessage = useCallback(
    (messageId: number) => invokeSafe("HideChatMessage", messageId),
    [invokeSafe]
  );

  const deleteChatMessage = useCallback(
    (messageId: number) => invokeSafe("DeleteChatMessage", messageId),
    [invokeSafe]
  );

  const broadcastWhiteboard = useCallback(
    (payload: string) => {
      try {
        const ops = JSON.parse(payload);
        return invokeSafe("BroadcastWhiteboard", ops);
      } catch {
        return invokeSafe("BroadcastWhiteboard", payload);
      }
    },
    [invokeSafe]
  );

  const clearWhiteboard = useCallback(
    () => invokeSafe("ClearWhiteboard"),
    [invokeSafe]
  );

  const shareLibrary = useCallback(
    (item: LibraryItem) =>
      invokeSafe("ShareLibraryItem", Number(item.id)),
    [invokeSafe]
  );

  const startClassroomMedia = useCallback(
    (item: LibraryItem) => invokeSafe("StartClassroomMedia", Number(item.id)),
    [invokeSafe]
  );
  const stopClassroomMedia = useCallback(
    () => {
      setClassroomMediaPlayback(null);
      return invokeSafe("StopClassroomMedia");
    },
    [invokeSafe]
  );
  const setClassroomMediaPlaybackState = useCallback(
    (action: LibraryPlaybackState["action"], position: number) =>
      invokeSafe("SetClassroomMediaPlayback", action, position, Date.now()),
    [invokeSafe]
  );

  const clearSharedLibrary = useCallback(
    () => invokeSafe("ClearSharedLibrary"),
    [invokeSafe]
  );

  const setLibraryPlaybackState = useCallback(
    (action: LibraryPlaybackState["action"], position: number) =>
      invokeSafe("SetLibraryPlayback", action, position, Date.now()),
    [invokeSafe]
  );

  const reportSessionQuality = useCallback(
    (
      peerConnectionId: string,
      peerUserId: number,
      packetLossPercent: number,
      packetsLost: number,
      packetsReceived: number,
      rttMs: number | null
    ) =>
      invokeSafe(
        "ReportSessionQuality",
        peerConnectionId,
        peerUserId,
        packetLossPercent,
        packetsLost,
        packetsReceived,
        rttMs
      ),
    [invokeSafe]
  );

  const muteAll = useCallback(() => invokeSafe("MuteAll"), [invokeSafe]);

  const setMediaPermission = useCallback(
    (userId: number, audio: boolean, video: boolean) =>
      invokeSafe("SetMediaPermission", userId, audio, video),
    [invokeSafe]
  );

  const requestMedia = useCallback(
    (audio: boolean, video: boolean) => invokeSafe("RequestMedia", audio, video),
    [invokeSafe]
  );

  const kick = useCallback(
    (userId: number) => invokeSafe("Kick", userId),
    [invokeSafe]
  );

  const setLockJoin = useCallback(
    (locked: boolean) => invokeSafe("SetLockJoin", locked),
    [invokeSafe]
  );

  const unlockJoin = useCallback(() => invokeSafe("UnlockJoin"), [invokeSafe]);

  const setWaitingRoom = useCallback(
    (enabled: boolean) => invokeSafe("SetWaitingRoom", enabled),
    [invokeSafe]
  );
  const admitWaiting = useCallback(
    (userId: number) => invokeSafe("AdmitWaiting", userId),
    [invokeSafe]
  );
  const denyWaiting = useCallback(
    (userId: number) => invokeSafe("DenyWaiting", userId),
    [invokeSafe]
  );

  const raiseHand = useCallback(() => invokeSafe("RaiseHand"), [invokeSafe]);
  const lowerHand = useCallback(() => invokeSafe("LowerHand"), [invokeSafe]);
  const acknowledgeHand = useCallback(
    (userId: number) => invokeSafe("AcknowledgeHand", userId),
    [invokeSafe]
  );

  const startBreakout = useCallback(
    () => invokeSafe("StartBreakout"),
    [invokeSafe]
  );
  const endBreakout = useCallback(
    () => invokeSafe("EndBreakout"),
    [invokeSafe]
  );

  const startRecording = useCallback(
    () => invokeSafe("StartRecording"),
    [invokeSafe]
  );
  const stopRecording = useCallback(
    (failed = false, path?: string | null, failureReason?: string | null) =>
      invokeSafe("StopRecording", failed, path ?? null, failureReason ?? null),
    [invokeSafe]
  );

  const leaveRoom = useCallback(async () => {
    leftRef.current = true;
    const conn = connectionRef.current;
    if (!conn) return;
    try {
      await conn.invoke("LeaveRoom");
    } catch {
      // ignore
    }
    await conn.stop().catch(() => undefined);
    setStatus("disconnected");
  }, []);

  return {
    status,
    errorMessage,
    hubConnection,
    invoke: invokeSafe,
    messages,
    whiteboardOps,
    sharedLibraryItem,
    classroomMediaItem,
    classroomMediaPlayback,
    libraryPlayback,
    roomState,
    handRaisedByUserId,
    avRequestByUserId,
    sendSignal,
    sendChat,
    hideChatMessage,
    deleteChatMessage,
    broadcastWhiteboard,
    clearWhiteboard,
    shareLibrary,
    startClassroomMedia,
    stopClassroomMedia,
    setClassroomMediaPlaybackState,
    clearSharedLibrary,
    setLibraryPlaybackState,
    reportSessionQuality,
    muteAll,
    setMediaPermission,
    requestMedia,
    kick,
    setLockJoin,
    unlockJoin,
    setWaitingRoom,
    admitWaiting,
    denyWaiting,
    raiseHand,
    lowerHand,
    acknowledgeHand,
    startBreakout,
    endBreakout,
    startRecording,
    stopRecording,
    leaveRoom,
    reconnect,
  };
}

function leaveBecauseKicked(
  connection: HubConnection | null,
  sessionId: string,
  kickedRef: { current: boolean },
  onKickedRef: { current?: () => void },
  setStatus: (status: ConnectionStatus) => void
) {
  if (!kickedRef.current) {
    kickedRef.current = true;
    markClassroomKicked(sessionId);
    setStatus("disconnected");
    void connection?.stop();
  }
  onKickedRef.current?.();
}

function removeAvRequest(
  prev: Record<number, MediaAvRequest>,
  userId: unknown
): Record<number, MediaAvRequest> {
  let changed = false;
  const next = { ...prev };
  for (const id of Object.keys(next)) {
    if (sameUserId(id, userId)) {
      delete next[Number(id)];
      changed = true;
    }
  }
  return changed ? next : prev;
}

function applyMediaRequestToRoom(
  prev: RoomState | null,
  req: MediaAvRequest
): RoomState | null {
  if (!prev) return prev;
  const forSelf = sameUserId(prev.selfUserId, req.userId);
  return {
    ...prev,
    selfRequestedAudio: forSelf ? req.audio : prev.selfRequestedAudio,
    selfRequestedVideo: forSelf ? req.video : prev.selfRequestedVideo,
    peers: prev.peers.map((p) =>
      sameUserId(p.userId, req.userId)
        ? {
            ...p,
            requestedAudio: req.audio,
            requestedVideo: req.video,
            fullName: p.fullName || req.fullName,
          }
        : p
    ),
  };
}

function normalizeSignalEnvelope(raw: SignalEnvelope): SignalEnvelope {
  const record = raw as SignalEnvelope & Record<string, unknown>;
  const payloadIn = (pick(record, "payload", "Payload") ?? {}) as Record<
    string,
    unknown
  >;
  const type = String(pick(payloadIn, "type", "Type") ?? "");
  return {
    fromConnectionId: String(
      pick(record, "fromConnectionId", "FromConnectionId") ?? ""
    ),
    payload: {
      type: type as SignalEnvelope["payload"]["type"],
      sdp: (pick(payloadIn, "sdp", "Sdp") as string | undefined) ?? undefined,
      candidate:
        (pick(payloadIn, "candidate", "Candidate") as
          | RTCIceCandidateInit
          | undefined) ?? undefined,
    },
  };
}

function asNumber(value: unknown): number {
  const n = Number(value);
  return Number.isFinite(n) ? n : 0;
}

function asBool(value: unknown): boolean {
  return value === true;
}

function pick(raw: Record<string, unknown>, ...keys: string[]): unknown {
  for (const key of keys) {
    if (raw[key] !== undefined && raw[key] !== null) return raw[key];
  }
  return undefined;
}

function normalizePeer(raw: Record<string, unknown>): RoomPeer {
  return {
    connectionId: String(pick(raw, "connectionId", "ConnectionId") ?? ""),
    userId: asNumber(pick(raw, "userId", "UserId")),
    fullName: String(pick(raw, "fullName", "FullName") ?? ""),
    handRaised: asBool(pick(raw, "handRaised", "HandRaised")),
    breakoutGroup: (pick(raw, "breakoutGroup", "BreakoutGroup") as
      | number
      | null
      | undefined) ?? null,
    hasAudio: asBool(pick(raw, "hasAudio", "HasAudio")),
    hasVideo: asBool(pick(raw, "hasVideo", "HasVideo")),
    requestedAudio: asBool(pick(raw, "requestedAudio", "RequestedAudio")),
    requestedVideo: asBool(pick(raw, "requestedVideo", "RequestedVideo")),
  };
}

function normalizeRoomState(raw: RoomState): RoomState {
  const record = raw as RoomState & Record<string, unknown>;
  const peersIn = (pick(record, "peers", "Peers") as Record<string, unknown>[] | undefined) ?? [];
  return {
    ...raw,
    sessionId: asNumber(pick(record, "sessionId", "SessionId") ?? raw.sessionId),
    roomCode: String(pick(record, "roomCode", "RoomCode") ?? raw.roomCode ?? ""),
    teacherUserId: asNumber(pick(record, "teacherUserId", "TeacherUserId") ?? raw.teacherUserId),
    selfConnectionId: String(
      pick(record, "selfConnectionId", "SelfConnectionId") ?? raw.selfConnectionId ?? ""
    ),
    selfUserId: asNumber(pick(record, "selfUserId", "SelfUserId") ?? raw.selfUserId),
    selfIsTeacher: asBool(
      pick(record, "selfIsTeacher", "SelfIsTeacher") ?? raw.selfIsTeacher
    ),
    selfHasAudio: asBool(pick(record, "selfHasAudio", "SelfHasAudio") ?? raw.selfHasAudio),
    selfHasVideo: asBool(pick(record, "selfHasVideo", "SelfHasVideo") ?? raw.selfHasVideo),
    selfRequestedAudio: asBool(
      pick(record, "selfRequestedAudio", "SelfRequestedAudio") ?? raw.selfRequestedAudio
    ),
    selfRequestedVideo: asBool(
      pick(record, "selfRequestedVideo", "SelfRequestedVideo") ?? raw.selfRequestedVideo
    ),
    peers: peersIn.map((peer) => normalizePeer(peer)),
  };
}

function mapSharedLibraryItem(item: Record<string, unknown>): LibraryItem {
  const id = String(item.Id ?? item.id ?? "");
  const status = item.playbackStatus ?? item.PlaybackStatus;
  const playbackStatus = typeof status === "string" ? status : undefined;
  const delivery = String(item.delivery ?? item.Delivery ?? "client").toLowerCase() === "server" ? "server" : "client";
  const duration = Number(item.durationSec ?? item.DurationSec);
  const hasVideo = item.hasVideo ?? item.HasVideo;
  return {
    id,
    title: String(item.Title ?? item.title ?? "Shared"),
    mediaType: String(
      item.MediaType ?? item.mediaType ?? "other"
    ).toLowerCase() as LibraryItem["mediaType"],
    fileUrl: libraryDownloadUrl(id),
    playUrl: libraryPlayUrl(id, playbackStatus),
    playbackStatus,
    delivery,
    durationSec: Number.isFinite(duration) && duration > 0 ? duration : undefined,
    hasVideo: typeof hasVideo === "boolean" ? hasVideo : undefined,
  };
}

/** The server finished the playable copy of a file: a player showing it reloads from the new source. */
function withPlaybackStatus(item: LibraryItem | null, id: string, status: string): LibraryItem | null {
  if (!item || item.id !== id || item.playbackStatus === status) return item;
  return { ...item, playbackStatus: status, playUrl: libraryPlayUrl(id, status) };
}
