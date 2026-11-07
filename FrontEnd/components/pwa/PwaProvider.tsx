"use client";

import { usePathname } from "next/navigation";
import { useCallback, useEffect } from "react";

import { useToast } from "@components/ui/overlay";
import { useNotificationHub, type LiveNotification } from "@hooks/useNotificationHub";
import { askOnArrival, isDeliveringToThisDevice, syncPush } from "@lib/push";
import { apiService } from "@services/apiService";
import { useAppDispatch, useAppSelector } from "@store/index";
import { useAuthReady } from "@store/provider";

/** Lives in the root layout, so one connection survives page changes: a page of its own would reconnect on each. */
export default function PwaProvider() {
  const dispatch = useAppDispatch();
  const toast = useToast();
  const ready = useAuthReady();
  const { isAuthenticated, role } = useAppSelector((s) => s.auth);
  const signedIn = ready && isAuthenticated && role !== "Guest";
  const pathname = usePathname();
  // Only the dashboard: not over someone reading the public site, and never in the middle of a live class.
  const inDashboard = pathname?.startsWith("/dashboard") ?? false;

  const refreshNotifications = useCallback(() => {
    dispatch(
      apiService.util.invalidateTags([
        { type: "session", id: "shell-notifs" },
        { type: "session", id: "ann-mine" },
      ])
    );
  }, [dispatch]);

  useEffect(() => {
    if (!("serviceWorker" in navigator)) return;
    // updateViaCache "none": a new sw.js reaches users on their next visit, whatever a cache in between holds.
    navigator.serviceWorker.register("/sw.js", { scope: "/", updateViaCache: "none" }).catch(() => undefined);

    const onMessage = (event: MessageEvent<{ type?: string }>) => {
      if (event.data?.type === "notification-received") refreshNotifications();
    };
    navigator.serviceWorker.addEventListener("message", onMessage);
    return () => navigator.serviceWorker.removeEventListener("message", onMessage);
  }, [refreshNotifications]);

  useEffect(() => {
    if (signedIn) void syncPush();
  }, [signedIn]);

  useEffect(() => {
    if (signedIn && inDashboard) void askOnArrival();
  }, [signedIn, inDashboard]);

  const onNotification = useCallback(
    (notification: LiveNotification) => {
      refreshNotifications();
      // A subscribed device gets the native notification from the service worker; one toast is enough otherwise.
      if (!isDeliveringToThisDevice()) toast(`${notification.title}: ${notification.body}`);
    },
    [refreshNotifications, toast]
  );

  useNotificationHub(signedIn, onNotification, refreshNotifications);
  return null;
}
