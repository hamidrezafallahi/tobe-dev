"use client";

import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from "@microsoft/signalr";
import { useCallback, useEffect, useRef, useState } from "react";

import { serverOrigin } from "@lib/api";
import type { ChatMessage, LibraryItem } from "@models/index";

export type ConnectionStatus =
  | "disconnected"
  | "connecting"
  | "connected"
  | "reconnecting"
  | "error";

export type SignalPayload = {
  fromUserId: string;
  toUserId?: string;
  type: "offer" | "answer" | "ice-candidate" | "permission";
  sdp?: string;
  candidate?: string;
  canAudio?: boolean;
  canVideo?: boolean;
};

type UseClassroomHubOptions = {
  sessionId: string;
  enabled?: boolean;
  onSignal: (payload: SignalPayload) => void;
  onPeerJoined?: (userId: string, userName: string) => void;
  onPeerLeft?: (userId: string) => void;
};

function resolveHubUrl() {
  const envUrl = process.env.NEXT_PUBLIC_SIGNALR_HUB_URL?.trim();
  if (envUrl) return envUrl;
  // Browser: prefer same-origin reverse proxy path; fallback to public site + hub.
  if (typeof window !== "undefined") {
    return "/hubs/classroom";
  }
  return `${serverOrigin}/hubs/classroom`;
}

export function useClassroomHub({
  sessionId,
  enabled = true,
  onSignal,
  onPeerJoined,
  onPeerLeft,
}: UseClassroomHubOptions) {
  const [status, setStatus] = useState<ConnectionStatus>("disconnected");
  const [messages, setMessages] = useState<ChatMessage[]>([]);
  const [whiteboardPayload, setWhiteboardPayload] = useState<string | null>(
    null
  );
  const [sharedLibraryItem, setSharedLibraryItem] =
    useState<LibraryItem | null>(null);
  const connectionRef = useRef<HubConnection | null>(null);
  const onSignalRef = useRef(onSignal);
  const onPeerJoinedRef = useRef(onPeerJoined);
  const onPeerLeftRef = useRef(onPeerLeft);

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
    if (!enabled || !sessionId) return;

    let cancelled = false;
    const connection = new HubConnectionBuilder()
      .withUrl(resolveHubUrl(), {
        accessTokenFactory: async () => {
          const res = await fetch("/auth/ws-token", { credentials: "include" });
          if (!res.ok) throw new Error("ws-token failed");
          const data = await res.json();
          return data.token as string;
        },
      })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Information)
      .build();

    connectionRef.current = connection;

    connection.on("Signal", (payload: SignalPayload) => {
      onSignalRef.current(payload);
    });
    connection.on("ChatMessage", (msg: ChatMessage) => {
      setMessages((prev) => [...prev, msg]);
    });
    connection.on("BroadcastWhiteboard", (payload: string) => {
      setWhiteboardPayload(payload);
    });
    connection.on("LibraryShared", (item: LibraryItem) => {
      setSharedLibraryItem(item);
    });
    connection.on("PeerJoined", (userId: string, userName: string) => {
      onPeerJoinedRef.current?.(userId, userName);
    });
    connection.on("PeerLeft", (userId: string) => {
      onPeerLeftRef.current?.(userId);
    });

    connection.onreconnecting(() => setStatus("reconnecting"));
    connection.onreconnected(() => setStatus("connected"));
    connection.onclose(() => setStatus("disconnected"));

    (async () => {
      try {
        setStatus("connecting");
        await connection.start();
        if (cancelled) return;
        await connection.invoke("JoinSession", sessionId);
        setStatus("connected");
      } catch (err) {
        console.error("SignalR connect error", err);
        if (!cancelled) setStatus("error");
      }
    })();

    return () => {
      cancelled = true;
      connection.stop().catch(() => undefined);
      connectionRef.current = null;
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
    (payload: SignalPayload) => invokeSafe("SendSignal", sessionId, payload),
    [invokeSafe, sessionId]
  );

  const sendChat = useCallback(
    (text: string) => invokeSafe("SendChat", sessionId, text),
    [invokeSafe, sessionId]
  );

  const broadcastWhiteboard = useCallback(
    (payload: string) =>
      invokeSafe("BroadcastWhiteboard", sessionId, payload),
    [invokeSafe, sessionId]
  );

  const shareLibrary = useCallback(
    (item: LibraryItem) => invokeSafe("ShareLibrary", sessionId, item),
    [invokeSafe, sessionId]
  );

  const openSession = useCallback(
    () => invokeSafe("OpenSession", sessionId),
    [invokeSafe, sessionId]
  );

  const closeSession = useCallback(
    () => invokeSafe("CloseSession", sessionId),
    [invokeSafe, sessionId]
  );

  return {
    status,
    messages,
    whiteboardPayload,
    sharedLibraryItem,
    sendSignal,
    sendChat,
    broadcastWhiteboard,
    shareLibrary,
    openSession,
    closeSession,
  };
}
