"use client";

import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from "@microsoft/signalr";
import { useCallback, useEffect, useRef, useState } from "react";

import type { LibraryItem } from "@models/index";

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
};

export type RoomState = {
  sessionId: number;
  roomCode?: string;
  teacherUserId: number;
  selfConnectionId: string;
  selfUserId: number;
  peers: RoomPeer[];
  maxParticipants: number;
  participantCount: number;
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
};

type UseClassroomHubOptions = {
  sessionId: string;
  enabled?: boolean;
  onSignal: (msg: SignalEnvelope) => void;
  onPeerJoined?: (peer: RoomPeer) => void;
  onPeerLeft?: (connectionId: string, userId?: number) => void;
  onRoomState?: (state: RoomState) => void;
  onMediaPermissionChanged?: (userId: number, hasAudio: boolean, hasVideo: boolean) => void;
  onKicked?: () => void;
};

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
  onKicked,
}: UseClassroomHubOptions) {
  const [status, setStatus] = useState<ConnectionStatus>("disconnected");
  const [messages, setMessages] = useState<ChatMessageDto[]>([]);
  const [whiteboardPayload, setWhiteboardPayload] = useState<string | null>(null);
  const [sharedLibraryItem, setSharedLibraryItem] = useState<LibraryItem | null>(null);
  const [roomState, setRoomState] = useState<RoomState | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const connectionRef = useRef<HubConnection | null>(null);

  const onSignalRef = useRef(onSignal);
  const onPeerJoinedRef = useRef(onPeerJoined);
  const onPeerLeftRef = useRef(onPeerLeft);
  const onRoomStateRef = useRef(onRoomState);
  const onMediaPermissionChangedRef = useRef(onMediaPermissionChanged);
  const onKickedRef = useRef(onKicked);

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
    onKickedRef.current = onKicked;
  }, [onKicked]);

  useEffect(() => {
    if (!enabled || !sessionId) return;
    const numericId = Number(sessionId);
    if (!Number.isFinite(numericId)) {
      setStatus("error");
      setErrorMessage("شناسه جلسه نامعتبر است");
      return;
    }

    let cancelled = false;
    let connection: HubConnection | null = null;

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
        .withAutomaticReconnect([0, 1000, 2000, 5000, 10000])
        .configureLogging(quietLogger)
        .build();

      connectionRef.current = connection;

      connection.on("Signal", (msg: SignalEnvelope) => {
        onSignalRef.current(msg);
      });

      connection.on("ChatMessage", (msg: ChatMessageDto) => {
        setMessages((prev) => [...prev, msg]);
      });

      connection.on("WhiteboardOps", (ops: unknown) => {
        setWhiteboardPayload(
          typeof ops === "string" ? ops : JSON.stringify(ops)
        );
      });

      connection.on("LibraryShared", (item: Record<string, unknown>) => {
        setSharedLibraryItem({
          id: String(item.Id ?? item.id ?? ""),
          title: String(item.Title ?? item.title ?? "Shared"),
          mediaType: String(
            item.MediaType ?? item.mediaType ?? "other"
          ).toLowerCase() as LibraryItem["mediaType"],
          fileUrl: String(item.FilePath ?? item.filePath ?? item.fileUrl ?? ""),
        });
      });

      connection.on(
        "UserJoined",
        (peer: { userId: number; fullName: string; connectionId: string }) => {
          onPeerJoinedRef.current?.({
            connectionId: peer.connectionId,
            userId: peer.userId,
            fullName: peer.fullName,
          });
        }
      );

      connection.on(
        "UserLeft",
        (payload: { userId?: number; connectionId?: string }) => {
          if (payload.connectionId) {
            onPeerLeftRef.current?.(payload.connectionId, payload.userId);
          }
        }
      );

      connection.on("RoomState", (state: RoomState) => {
        setRoomState(state);
        onRoomStateRef.current?.(state);
      });

      connection.on(
        "MediaPermissionChanged",
        (payload: { userId: number; hasAudio: boolean; hasVideo: boolean }) => {
          onMediaPermissionChangedRef.current?.(
            payload.userId,
            payload.hasAudio,
            payload.hasVideo
          );
        }
      );

      connection.on("Kicked", () => {
        onKickedRef.current?.();
      });

      connection.onreconnecting(() => setStatus("reconnecting"));
      connection.onreconnected(async () => {
        setStatus("connected");
        try {
          await connection?.invoke("JoinRoom", numericId);
        } catch (err) {
          console.warn("rejoin failed", err);
        }
      });
      connection.onclose(() => {
        if (!cancelled) setStatus("disconnected");
      });

      void (async () => {
        try {
          setStatus("connecting");
          setErrorMessage(null);
          await connection!.start();
          if (cancelled) {
            await connection!.stop().catch(() => undefined);
            return;
          }
          await connection!.invoke("JoinRoom", numericId);
          if (!cancelled) setStatus("connected");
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
          console.warn("SignalR connect error", err);
          setStatus("error");
          setErrorMessage(msg || "خطا در اتصال به کلاس");
        }
      })();
    }, 50);

    return () => {
      cancelled = true;
      window.clearTimeout(startTimer);
      const conn = connection ?? connectionRef.current;
      if (connectionRef.current === conn) {
        connectionRef.current = null;
      }
      if (conn) {
        void conn.stop().catch(() => undefined);
      }
    };
  }, [sessionId, enabled]);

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

  const sendChat = useCallback(
    (text: string) => invokeSafe("SendChat", text),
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

  const shareLibrary = useCallback(
    (item: LibraryItem) =>
      invokeSafe("ShareLibraryItem", Number(item.id)),
    [invokeSafe]
  );

  const muteAll = useCallback(() => invokeSafe("MuteAll"), [invokeSafe]);

  const setMediaPermission = useCallback(
    (userId: number, audio: boolean, video: boolean) =>
      invokeSafe("SetMediaPermission", userId, audio, video),
    [invokeSafe]
  );

  const leaveRoom = useCallback(async () => {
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
    messages,
    whiteboardPayload,
    sharedLibraryItem,
    roomState,
    sendSignal,
    sendChat,
    broadcastWhiteboard,
    shareLibrary,
    muteAll,
    setMediaPermission,
    leaveRoom,
  };
}
