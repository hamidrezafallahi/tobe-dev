"use client";

import { useLiveKitMedia } from "@hooks/useLiveKitMedia";
import { useWebRtcMesh } from "@hooks/useWebRtcMesh";
import type { ClassroomMedia, ClassroomMediaOptions, MediaProvider } from "@lib/media/classroomMedia";

/**
 * The classroom's media layer: the legacy mesh or LiveKit, chosen by the backend before joining
 * (Media__Provider). The provider never changes while a room is mounted (ClassroomRoom keys the live room
 * by it), so the same hook runs on every render.
 */
export function useClassroomMedia(provider: MediaProvider, options: ClassroomMediaOptions): ClassroomMedia {
  const useProvider = provider === "livekit" ? useLiveKitMedia : useWebRtcMesh;
  return useProvider(options);
}
