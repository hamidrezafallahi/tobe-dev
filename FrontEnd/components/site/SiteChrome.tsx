"use client";

import { createContext, useContext, type ReactNode } from "react";

import type { AnnouncementBar } from "@models/siteContent";

const AnnouncementCtx = createContext<AnnouncementBar | null>(null);

/**
 * Hands the announcement bar the root layout loaded on the server to the public header (a client component),
 * so the strip is in the first HTML instead of popping in after load.
 */
export function SiteChromeProvider({ announcement, children }: { announcement: AnnouncementBar | null; children: ReactNode }) {
  return <AnnouncementCtx.Provider value={announcement}>{children}</AnnouncementCtx.Provider>;
}

export function useSiteAnnouncement() {
  return useContext(AnnouncementCtx);
}
