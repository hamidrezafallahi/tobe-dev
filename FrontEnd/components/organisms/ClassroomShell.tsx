"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";

import Badge from "@components/atoms/Badge";
import Button from "@components/atoms/Button";
import ChatPanel from "@components/organisms/ChatPanel";
import LibraryDrawer from "@components/organisms/LibraryDrawer";
import MediaPlayer from "@components/organisms/MediaPlayer";
import VideoGrid from "@components/organisms/VideoGrid";
import Whiteboard from "@components/organisms/Whiteboard";
import {
  SignalPayload,
  useClassroomHub,
} from "@hooks/useClassroomHub";
import { useWebRtcMesh } from "@hooks/useWebRtcMesh";
import type { LibraryItem } from "@models/index";
import { useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

const statusTone = {
  connected: "teal" as const,
  connecting: "amber" as const,
  reconnecting: "amber" as const,
  disconnected: "muted" as const,
  error: "danger" as const,
};

const statusLabel = {
  connected: "متصل",
  connecting: "در حال اتصال…",
  reconnecting: "اتصال مجدد…",
  disconnected: "قطع",
  error: "خطا",
};

export default function ClassroomShell({ sessionId }: { sessionId: string }) {
  const { user, role } = useAppSelector((s) => s.auth);
  const isTeacher =
    role === "Teacher" || role === "Director" || role === "Staff";
  const localUserId = user?.id || "anonymous";
  const [libraryOpen, setLibraryOpen] = useState(false);
  const [sessionOpen, setSessionOpen] = useState(true);
  const [canPublishAudio, setCanPublishAudio] = useState(isTeacher);
  const [canPublishVideo, setCanPublishVideo] = useState(isTeacher);

  const sendSignalRef = useRef<(payload: SignalPayload) => Promise<void>>(
    async () => undefined
  );

  const stableSendSignal = useCallback(async (payload: SignalPayload) => {
    await sendSignalRef.current(payload);
  }, []);

  const {
    localStream,
    remotes,
    startLocalMedia,
    handleSignal,
    callPeer,
    setPeerPermission,
    removePeer,
  } = useWebRtcMesh({
    localUserId,
    isTeacher,
    sendSignal: stableSendSignal,
    canPublishAudio,
    canPublishVideo,
  });

  const onPeerJoined = useCallback(
    (userId: string, userName: string) => {
      void callPeer(userId, userName);
    },
    [callPeer]
  );

  const onPeerLeft = useCallback(
    (userId: string) => {
      removePeer(userId);
    },
    [removePeer]
  );

  const hub = useClassroomHub({
    sessionId,
    enabled: true,
    onSignal: (payload) => {
      if (payload.type === "permission" && payload.toUserId === localUserId) {
        setCanPublishAudio(Boolean(payload.canAudio));
        setCanPublishVideo(Boolean(payload.canVideo));
      }
      void handleSignal(payload);
    },
    onPeerJoined,
    onPeerLeft,
  });

  useEffect(() => {
    sendSignalRef.current = async (payload) => {
      await hub.sendSignal(payload);
    };
  }, [hub.sendSignal]);

  useEffect(() => {
    void startLocalMedia().catch((err) => {
      console.error("getUserMedia failed", err);
    });
  }, [startLocalMedia]);

  const { data: libraryData } = useGetData<LibraryItem[]>({
    url: "Library",
  });

  const libraryItems = useMemo(
    () => (Array.isArray(libraryData?.data) ? libraryData.data : []),
    [libraryData]
  );

  async function toggleSession() {
    if (sessionOpen) {
      await hub.closeSession();
      setSessionOpen(false);
    } else {
      await hub.openSession();
      setSessionOpen(true);
    }
  }

  return (
    <div className="min-h-screen bg-[var(--classroom-bg)] text-slate-100">
      <header className="flex flex-wrap items-center justify-between gap-3 border-b border-white/10 px-4 py-3">
        <div>
          <h1 className="font-[family-name:var(--font-display)] text-lg font-semibold">
            کلاس آنلاین
          </h1>
          <p className="text-xs text-slate-400">جلسه {sessionId}</p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Badge tone={statusTone[hub.status]}>
            {statusLabel[hub.status]}
          </Badge>
          <Button
            size="sm"
            variant="outline"
            onClick={() => setLibraryOpen(true)}
          >
            کتابخانه
          </Button>
          {isTeacher ? (
            <Button
              size="sm"
              variant={sessionOpen ? "danger" : "primary"}
              onClick={toggleSession}
            >
              {sessionOpen ? "بستن جلسه" : "باز کردن جلسه"}
            </Button>
          ) : null}
        </div>
      </header>

      <div className="mx-auto grid max-w-[1400px] gap-4 p-4 lg:grid-cols-[1.6fr_0.9fr]">
        <section className="space-y-4">
          <VideoGrid
            localStream={localStream}
            remotes={remotes}
            isTeacher={isTeacher}
            onTogglePermission={setPeerPermission}
            localLabel={user?.fullName || "شما"}
          />
          {hub.sharedLibraryItem ? (
            <div className="rounded-xl border border-white/10 bg-[#0f1b28] p-3">
              <p className="mb-2 text-sm text-teal-200">رسانه اشتراک‌گذاری‌شده</p>
              <MediaPlayer item={hub.sharedLibraryItem} />
            </div>
          ) : null}
        </section>

        <aside className="grid gap-4">
          <ChatPanel
            messages={hub.messages}
            onSend={hub.sendChat}
            disabled={hub.status !== "connected"}
          />
          <Whiteboard
            canEdit={Boolean(role)}
            remotePayload={hub.whiteboardPayload}
            onBroadcast={hub.broadcastWhiteboard}
          />
        </aside>
      </div>

      <LibraryDrawer
        open={libraryOpen}
        onClose={() => setLibraryOpen(false)}
        items={libraryItems}
        onShare={(item) => {
          void hub.shareLibrary(item);
          setLibraryOpen(false);
        }}
      />
    </div>
  );
}
