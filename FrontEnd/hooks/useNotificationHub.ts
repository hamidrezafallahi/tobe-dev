"use client";

import type { HubConnection } from "@microsoft/signalr";
import { useEffect, useRef } from "react";

export type LiveNotification = { title: string; body: string; url: string };

const HUB_URL = "/hubs/notifications";
const RECONNECT_DELAYS_MS = [0, 2000, 5000, 10000];
const RETRY_MS = 30000;

/**
 * Tells an open page the moment a notification is saved for the signed-in user. `onCaughtUp` runs when the page
 * comes back from a dropped connection or from the background, since a phone suspends the socket there and the
 * server keeps no replay.
 */
export function useNotificationHub(
  enabled: boolean,
  onNotification: (notification: LiveNotification) => void,
  onCaughtUp: () => void
) {
  const onNotificationRef = useRef(onNotification);
  const onCaughtUpRef = useRef(onCaughtUp);
  useEffect(() => {
    onNotificationRef.current = onNotification;
    onCaughtUpRef.current = onCaughtUp;
  }, [onNotification, onCaughtUp]);

  useEffect(() => {
    if (!enabled) return;

    let stopped = false;
    let connection: HubConnection | null = null;
    let retryTimer: number | undefined;

    const scheduleStart = () => {
      if (stopped) return;
      window.clearTimeout(retryTimer);
      retryTimer = window.setTimeout(() => void start(), RETRY_MS);
    };

    const start = async () => {
      if (stopped || !connection) return;
      try {
        await connection.start();
      } catch {
        scheduleStart();
      }
    };

    const onReturn = () => {
      if (document.visibilityState !== "visible") return;
      onCaughtUpRef.current();
      if (connection?.state === "Disconnected") {
        window.clearTimeout(retryTimer);
        void start();
      }
    };
    window.addEventListener("online", onReturn);
    document.addEventListener("visibilitychange", onReturn);

    // Loaded on demand: only signed-in users need SignalR, public pages stay light.
    void import("@microsoft/signalr").then(({ HubConnectionBuilder, LogLevel }) => {
      if (stopped) return;
      connection = new HubConnectionBuilder()
        .withUrl(HUB_URL, {
          accessTokenFactory: async () => {
            const res = await fetch("/auth/ws-token", { credentials: "include" });
            if (!res.ok) throw new Error("ws-token failed");
            const data = (await res.json()) as { token?: string };
            return data.token ?? "";
          },
        })
        .withAutomaticReconnect({
          nextRetryDelayInMilliseconds: (ctx) => RECONNECT_DELAYS_MS[ctx.previousRetryCount] ?? RETRY_MS,
        })
        .configureLogging(LogLevel.None)
        .build();

      connection.on("NotificationCreated", (notification: LiveNotification) => onNotificationRef.current(notification));
      connection.onreconnected(() => onCaughtUpRef.current());
      connection.onclose(scheduleStart);
      void start();
    });

    return () => {
      stopped = true;
      window.clearTimeout(retryTimer);
      window.removeEventListener("online", onReturn);
      document.removeEventListener("visibilitychange", onReturn);
      void connection?.stop().catch(() => undefined);
    };
  }, [enabled]);
}
