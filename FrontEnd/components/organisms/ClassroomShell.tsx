"use client";

import { useRouter } from "next/navigation";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";

import Button from "@components/atoms/Button";
import ClassroomPreflight from "@components/organisms/ClassroomPreflight";
import ChatPanel from "@components/organisms/ChatPanel";
import LibraryDrawer from "@components/organisms/LibraryDrawer";
import MediaPlayer from "@components/organisms/MediaPlayer";
import VideoGrid from "@components/organisms/VideoGrid";
import Whiteboard from "@components/organisms/Whiteboard";
import {
  RoomPeer,
  RoomState,
  SignalEnvelope,
  useClassroomHub,
} from "@hooks/useClassroomHub";
import { formatRoomOccupancyFa, isRoomFull } from "@lib/roomCapacity";
import { useWebRtcMesh } from "@hooks/useWebRtcMesh";
import type { ChatMessage, LibraryItem } from "@models/index";
import { useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type ActiveLiveSession = {
  id: number;
  classId: number;
  status: string;
};

function ControlButton({
  active,
  danger,
  soft,
  disabled,
  onClick,
  label,
  children,
}: {
  active?: boolean;
  danger?: boolean;
  soft?: boolean;
  disabled?: boolean;
  onClick: () => void;
  label: string;
  children: React.ReactNode;
}) {
  let tone = "bg-white/15 hover:bg-white/25 text-white";
  if (danger) tone = "bg-red-600 hover:bg-red-500 text-white";
  else if (soft)
    tone = active
      ? "bg-teal-600 hover:bg-teal-500 text-white"
      : "bg-white/15 hover:bg-white/25 text-white";
  else if (!active) tone = "bg-red-600/90 hover:bg-red-500 text-white";

  return (
    <button
      type="button"
      title={label}
      aria-label={label}
      disabled={disabled}
      onClick={onClick}
      className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-full shadow-lg transition sm:h-11 sm:w-11 ${tone} ${
        disabled ? "cursor-not-allowed opacity-40" : ""
      }`}
    >
      {children}
    </button>
  );
}

function MoreMenuItem({
  active,
  label,
  onClick,
  children,
}: {
  active?: boolean;
  label: string;
  onClick: () => void;
  children: React.ReactNode;
}) {
  return (
    <button
      type="button"
      role="menuitem"
      title={label}
      aria-label={label}
      onClick={onClick}
      className={`flex flex-col items-center gap-1 rounded-xl px-1.5 py-2 text-[10px] transition ${
        active
          ? "bg-teal-600/90 text-white"
          : "bg-white/5 text-slate-200 hover:bg-white/10"
      }`}
    >
      <span className="flex h-9 w-9 items-center justify-center rounded-full bg-black/20">
        {children}
      </span>
      <span className="max-w-full truncate">{label}</span>
    </button>
  );
}

type AvRow = {
  userId: number;
  name: string;
  isSelf: boolean;
  hasAudio: boolean;
  hasVideo: boolean;
  requested: boolean;
};

function TeacherAvBar({
  focused,
  roster,
  onGrant,
}: {
  focused: AvRow | null;
  roster: AvRow[];
  onGrant: (userId: number, audio: boolean, video: boolean) => void;
}) {
  return (
    <section className="rounded-2xl border border-teal-500/30 bg-teal-950/40 p-3">
      {focused ? (
        <div className="mb-3">
          <p className="text-sm font-medium text-teal-100">
            دسترسی {focused.name}
          </p>
          <p className="mt-1 text-xs text-slate-400">
            {focused.requested
              ? "این دانشجو درخواست صدا/تصویر داده است."
              : `صدا: ${focused.hasAudio ? "فعال" : "قطع"} · تصویر: ${focused.hasVideo ? "فعال" : "قطع"}`}
          </p>
          <div className="mt-2 flex flex-wrap gap-2">
            {focused.requested ? (
              <button
                type="button"
                className="min-h-11 rounded-lg bg-sky-600 px-3 py-2 text-xs font-medium text-white"
                onClick={() => onGrant(focused.userId, true, true)}
              >
                تأیید درخواست
              </button>
            ) : null}
            <button
              type="button"
              className={`min-h-11 rounded-lg px-3 py-2 text-xs font-medium ${
                focused.hasAudio
                  ? "bg-emerald-600 text-white"
                  : "bg-white/10 text-slate-200"
              }`}
              onClick={() =>
                onGrant(focused.userId, !focused.hasAudio, focused.hasVideo)
              }
            >
              {focused.hasAudio ? "قطع صدا" : "اجازه صدا"}
            </button>
            <button
              type="button"
              className={`min-h-11 rounded-lg px-3 py-2 text-xs font-medium ${
                focused.hasVideo
                  ? "bg-emerald-600 text-white"
                  : "bg-white/10 text-slate-200"
              }`}
              onClick={() =>
                onGrant(focused.userId, focused.hasAudio, !focused.hasVideo)
              }
            >
              {focused.hasVideo ? "قطع تصویر" : "اجازه تصویر"}
            </button>
          </div>
        </div>
      ) : (
        <p className="text-sm text-slate-200">
          روی کارت یک دانشجو بزنید تا تصویرش بزرگ شود و همین‌جا دسترسی صدا و
          تصویر همان نفر را بدهید.
        </p>
      )}
      {roster.length > 0 ? (
        <ul className="space-y-2">
          {roster.map((row) => (
            <li
              key={row.userId}
              className={`flex flex-col gap-2 rounded-xl p-3 sm:flex-row sm:items-center sm:justify-between ${
                focused?.userId === row.userId ? "bg-teal-500/15" : "bg-black/25"
              }`}
            >
              <p className="truncate text-sm font-medium text-white">
                {row.name}
                {row.requested ? " · درخواست" : ""}
              </p>
              <div className="flex flex-wrap gap-2">
                <button
                  type="button"
                  className={`min-h-11 flex-1 rounded-lg px-3 py-2 text-xs font-medium sm:flex-none ${
                    row.hasAudio
                      ? "bg-emerald-600 text-white"
                      : "bg-white/10 text-slate-200"
                  }`}
                  onClick={() => onGrant(row.userId, !row.hasAudio, row.hasVideo)}
                >
                  {row.hasAudio ? "قطع صدا" : "اجازه صدا"}
                </button>
                <button
                  type="button"
                  className={`min-h-11 flex-1 rounded-lg px-3 py-2 text-xs font-medium sm:flex-none ${
                    row.hasVideo
                      ? "bg-emerald-600 text-white"
                      : "bg-white/10 text-slate-200"
                  }`}
                  onClick={() =>
                    onGrant(row.userId, row.hasAudio, !row.hasVideo)
                  }
                >
                  {row.hasVideo ? "قطع تصویر" : "اجازه تصویر"}
                </button>
              </div>
            </li>
          ))}
        </ul>
      ) : (
        <p className="mt-2 text-xs text-slate-400">
          هنوز دانشجویی وارد کلاس نشده است.
        </p>
      )}
    </section>
  );
}

export default function ClassroomShell({ sessionId }: { sessionId: string }) {
  const router = useRouter();
  const { user, role } = useAppSelector((s) => s.auth);

  const [libraryOpen, setLibraryOpen] = useState(false);
  const [sidePanel, setSidePanel] = useState<"chat" | "board" | null>(null);
  const [moreOpen, setMoreOpen] = useState(false);
  const [selfConnectionId, setSelfConnectionId] = useState<string | null>(null);
  const [spotlightUserId, setSpotlightUserId] = useState<number | null>(null);
  const avPanelRef = useRef<HTMLDivElement>(null);
  const [preflightDone, setPreflightDone] = useState(false);
  const [iceServers, setIceServers] = useState<RTCIceServer[] | undefined>();
  const moreMenuRef = useRef<HTMLDivElement>(null);

  const sendSignalRef = useRef<
    (target: string, payload: SignalEnvelope["payload"]) => Promise<void>
  >(async () => undefined);

  const stableSendSignal = useCallback(
    async (target: string, payload: SignalEnvelope["payload"]) => {
      await sendSignalRef.current(target, payload);
    },
    []
  );

  const webrtc = useWebRtcMesh({
    selfConnectionId,
    sendSignal: stableSendSignal,
    iceServers,
  });

  const onPeerJoined = useCallback(
    (peer: RoomPeer) => {
      void webrtc.callPeer(peer);
    },
    [webrtc]
  );

  const onPeerLeft = useCallback(
    (connectionId: string) => {
      webrtc.removePeer(connectionId);
    },
    [webrtc]
  );

  const onRoomState = useCallback(
    (state: RoomState) => {
      webrtc.setSelfId(state.selfConnectionId);
      setSelfConnectionId(state.selfConnectionId);
      if (state.awaitingAdmission) return;
      webrtc.syncPeers(state.peers);
    },
    [webrtc]
  );

  const onMediaPermissionChanged = useCallback(
    (userId: number, hasAudio: boolean, hasVideo: boolean) => {
      const myId = Number(user?.id);
      if (Number.isFinite(myId) && myId === userId) {
        webrtc.setPublishPermission(hasAudio, hasVideo);
      }
      webrtc.setPeerMediaByUserId(userId, hasAudio, hasVideo);
    },
    [user?.id, webrtc]
  );

  const hub = useClassroomHub({
    sessionId,
    enabled: preflightDone,
    onSignal: (msg) => {
      void webrtc.handleSignal(msg);
    },
    onPeerJoined,
    onPeerLeft,
    onRoomState,
    onMediaPermissionChanged,
    onKicked: () => {
      webrtc.stopAll();
      router.push("/dashboard");
    },
    onJoinDenied: () => {
      webrtc.stopAll();
      router.push("/dashboard");
    },
  });

  const canModerate = Boolean(
    hub.roomState &&
      (Number(hub.roomState.selfUserId) === Number(hub.roomState.teacherUserId) ||
        Number(user?.id) === Number(hub.roomState.teacherUserId))
  );
  const canPublishAudio =
    canModerate || Boolean(hub.roomState?.selfHasAudio);
  const canPublishVideo =
    canModerate || Boolean(hub.roomState?.selfHasVideo);
  const avRequested = Boolean(
    hub.roomState?.selfRequestedAudio || hub.roomState?.selfRequestedVideo
  );
  const needsAvRequest =
    !canModerate &&
    !hub.roomState?.awaitingAdmission &&
    Boolean(hub.roomState) &&
    !(canPublishAudio && canPublishVideo);

  useEffect(() => {
    webrtc.setPublishPermission(canPublishAudio, canPublishVideo);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [canPublishAudio, canPublishVideo]);

  useEffect(() => {
    sendSignalRef.current = async (target, payload) => {
      await hub.sendSignal(target, payload);
    };
  }, [hub.sendSignal]);

  useEffect(() => {
    if (hub.roomState?.selfConnectionId) {
      setSelfConnectionId(hub.roomState.selfConnectionId);
    }
  }, [hub.roomState?.selfConnectionId]);

  useEffect(() => {
    if (!moreOpen) return;
    function onPointerDown(e: MouseEvent) {
      if (
        moreMenuRef.current &&
        !moreMenuRef.current.contains(e.target as Node)
      ) {
        setMoreOpen(false);
      }
    }
    function onKey(e: KeyboardEvent) {
      if (e.key === "Escape") setMoreOpen(false);
    }
    document.addEventListener("mousedown", onPointerDown);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("mousedown", onPointerDown);
      document.removeEventListener("keydown", onKey);
    };
  }, [moreOpen]);

  useEffect(() => {
    if (hub.status !== "connected" || hub.roomState?.awaitingAdmission) return;
    const timer = window.setInterval(() => {
      void (async () => {
        const samples = await webrtc.collectQualitySamples();
        for (const s of samples) {
          void hub.reportSessionQuality(
            s.peerConnectionId,
            s.peerUserId,
            s.packetLossPercent,
            s.packetsLost,
            s.packetsReceived,
            s.rttMs
          );
        }
      })();
    }, 5000);
    return () => window.clearInterval(timer);
  }, [
    hub.status,
    hub.roomState?.awaitingAdmission,
    hub.reportSessionQuality,
    webrtc.collectQualitySamples,
  ]);

  const { data: libraryData, refetch: refetchLibrary } = useGetData<LibraryItem[]>({
    url: "Library",
  });
  const { data: activeSessionsData } = useGetData<ActiveLiveSession[]>({
    url: "LiveSessions/active",
  });

  const libraryItems = useMemo(
    () => (Array.isArray(libraryData?.data) ? libraryData.data : []),
    [libraryData]
  );
  const currentSession = useMemo(() => {
    const rows = Array.isArray(activeSessionsData?.data)
      ? activeSessionsData.data
      : [];
    return rows.find((row) => Number(row.id) === Number(sessionId)) ?? null;
  }, [activeSessionsData, sessionId]);

  const chatMessages: ChatMessage[] = useMemo(
    () =>
      hub.messages.map((m) => ({
        id: String(m.id),
        userId: String(m.userId),
        userName: m.userName,
        text: m.body,
        sentAt: m.sentAt,
        isHidden: Boolean(m.isHidden),
      })),
    [hub.messages]
  );

  async function leaveClassroom() {
    await hub.leaveRoom();
    webrtc.stopAll();
    router.push("/dashboard");
  }

  async function ensureLocalMedia() {
    if (webrtc.localStream) return webrtc.localStream;
    return webrtc.startLocalMedia();
  }

  async function toggleMic() {
    if (!canPublishAudio) return;
    const stream = await ensureLocalMedia();
    if (!stream?.getAudioTracks().length) return;
    webrtc.setMicEnabled(!webrtc.micOn);
  }

  async function toggleCam() {
    if (!canPublishVideo) return;
    const stream = await ensureLocalMedia();
    if (!stream?.getVideoTracks().length) return;
    webrtc.setCamEnabled(!webrtc.camOn);
  }

  function selectTile(userId: number) {
    const teacherId = hub.roomState?.teacherUserId;
    setSpotlightUserId((current) => {
      if (current === userId) return null;
      if (teacherId != null && userId === teacherId) return null;
      return userId;
    });
  }

  const participantCount = (hub.roomState?.participantCount ??
    webrtc.remotes.length + 1) as number;
  const maxParticipants = hub.roomState?.maxParticipants ?? 10;
  const roomFull = isRoomFull(participantCount, maxParticipants);
  const occupancyLabel = formatRoomOccupancyFa(participantCount, maxParticipants);
  const forceMuted =
    Boolean(hub.roomState) &&
    !canModerate &&
    !hub.roomState?.awaitingAdmission &&
    !canPublishAudio;
  const requestedByUserId = useMemo(() => {
    const map: Record<number, boolean> = {};
    if (hub.roomState?.selfUserId && (hub.roomState.selfRequestedAudio || hub.roomState.selfRequestedVideo)) {
      map[hub.roomState.selfUserId] = true;
    }
    for (const peer of hub.roomState?.peers ?? []) {
      if (peer.requestedAudio || peer.requestedVideo) map[peer.userId] = true;
    }
    return map;
  }, [hub.roomState]);
  const grantedByUserId = useMemo(() => {
    const map: Record<number, boolean> = {};
    if (hub.roomState?.selfUserId && (hub.roomState.selfHasAudio || hub.roomState.selfHasVideo)) {
      map[hub.roomState.selfUserId] = true;
    }
    for (const peer of hub.roomState?.peers ?? []) {
      if (peer.hasAudio || peer.hasVideo) map[peer.userId] = true;
    }
    return map;
  }, [hub.roomState]);
  const avRoster = useMemo(() => {
    const state = hub.roomState;
    const rows = new Map<
      number,
      {
        userId: number;
        name: string;
        isSelf: boolean;
        hasAudio: boolean;
        hasVideo: boolean;
        requested: boolean;
      }
    >();
    const selfId = Number(state?.selfUserId ?? user?.id);
    if (Number.isFinite(selfId) && selfId > 0) {
      rows.set(selfId, {
        userId: selfId,
        name: user?.fullName || "شما",
        isSelf: true,
        hasAudio: true,
        hasVideo: true,
        requested: false,
      });
    }
    for (const peer of state?.peers ?? []) {
      rows.set(peer.userId, {
        userId: peer.userId,
        name: peer.fullName,
        isSelf: peer.userId === selfId,
        hasAudio: Boolean(peer.hasAudio),
        hasVideo: Boolean(peer.hasVideo),
        requested: Boolean(peer.requestedAudio || peer.requestedVideo),
      });
    }
    for (const remote of webrtc.remotes) {
      const existing = rows.get(remote.userId);
      rows.set(remote.userId, {
        userId: remote.userId,
        name: existing?.name || remote.userName,
        isSelf: remote.userId === selfId,
        hasAudio: existing?.hasAudio ?? Boolean(remote.audioEnabled),
        hasVideo: existing?.hasVideo ?? Boolean(remote.videoEnabled),
        requested: existing?.requested ?? false,
      });
    }
    return [...rows.values()];
  }, [hub.roomState, user?.fullName, user?.id, webrtc.remotes]);
  const focusedStudent = useMemo(
    () =>
      avRoster.find(
        (row) => !row.isSelf && row.userId === spotlightUserId
      ) ?? null,
    [avRoster, spotlightUserId]
  );

  if (!preflightDone) {
    return (
      <ClassroomPreflight
        onReady={(servers) => {
          setIceServers(servers);
          setPreflightDone(true);
        }}
      />
    );
  }

  return (
    <div className="relative flex min-h-screen flex-col bg-[#0b0f14] text-slate-100">
      {/* Top bar */}
      <header className="z-20 flex items-center justify-between gap-3 border-b border-white/10 bg-[#111827]/90 px-4 py-3 backdrop-blur">
        <div className="min-w-0">
          <h1 className="truncate font-[family-name:var(--font-display)] text-base font-semibold md:text-lg">
            کلاس زنده
          </h1>
          <p className="text-xs text-slate-400">
            جلسه {sessionId}
            {hub.roomState?.roomCode ? ` · کد ${hub.roomState.roomCode}` : ""}
            {" · "}
            <span
              className={
                roomFull ? "font-medium text-amber-300" : undefined
              }
              title={
                roomFull
                  ? "ظرفیت اتاق تکمیل است"
                  : `ظرفیت اتاق: حداکثر ${maxParticipants} نفر`
              }
            >
              {occupancyLabel}
              {roomFull ? "" : " نفر"}
            </span>
          </p>
        </div>
        <div className="flex items-center gap-2">
          {canModerate ? (
            <Button
              size="sm"
              variant="outline"
              className="!border-teal-400/40 !text-teal-100"
              onClick={() =>
                avPanelRef.current?.scrollIntoView({
                  behavior: "smooth",
                  block: "start",
                })
              }
            >
              دسترسی‌ها
            </Button>
          ) : null}
          <span
            className={`rounded-full px-2.5 py-1 text-xs ${
              hub.status === "connected"
                ? roomFull
                  ? "bg-amber-500/20 text-amber-200"
                  : "bg-emerald-500/20 text-emerald-300"
                : hub.status === "error"
                  ? "bg-red-500/20 text-red-300"
                  : "bg-amber-500/20 text-amber-200"
            }`}
          >
            {hub.status === "connected"
              ? hub.roomState?.awaitingAdmission
                ? "در انتظار تأیید"
                : roomFull
                  ? "اتاق پر"
                : hub.roomState?.lockJoin
                  ? "متصل · Join قفل"
                  : hub.roomState?.waitingRoomEnabled
                    ? "متصل · اتاق انتظار"
                    : "متصل"
              : hub.status === "connecting"
                ? "اتصال…"
                : hub.status === "reconnecting"
                  ? "اتصال مجدد…"
                  : hub.status === "error"
                    ? "خطا"
                    : "قطع"}
          </span>
          <Button
            size="sm"
            variant="outline"
            className="!border-white/20 !text-white"
            onClick={() => setLibraryOpen(true)}
          >
            کتابخانه
          </Button>
        </div>
      </header>

      {(hub.errorMessage ||
        webrtc.mediaError ||
        webrtc.isRecoveringAv ||
        forceMuted ||
        hub.roomState?.awaitingAdmission ||
        hub.roomState?.breakoutActive ||
        hub.roomState?.recordingStatus === "Pending" ||
        hub.roomState?.recordingStatus === "Failed" ||
        roomFull) && (
        <div
          className={`px-4 py-2 text-sm ${
            hub.roomState?.awaitingAdmission &&
            !hub.errorMessage &&
            !webrtc.mediaError
              ? "bg-sky-500/20 text-sky-100"
              : roomFull &&
                  !hub.errorMessage &&
                  !webrtc.mediaError &&
                  hub.roomState?.recordingStatus !== "Pending"
                ? "bg-amber-500/25 text-amber-100"
              : hub.roomState?.recordingStatus === "Pending" &&
                  !hub.errorMessage &&
                  !webrtc.mediaError
                ? "bg-rose-500/20 text-rose-100"
              : hub.roomState?.recordingStatus === "Failed" &&
                  !hub.errorMessage &&
                  !webrtc.mediaError
                ? "bg-amber-500/20 text-amber-100"
              : hub.roomState?.breakoutActive &&
                  !hub.errorMessage &&
                  !webrtc.mediaError &&
                  !forceMuted
                ? "bg-violet-500/20 text-violet-100"
              : forceMuted && !hub.errorMessage && !webrtc.mediaError
              ? "bg-amber-500/20 text-amber-100"
              : webrtc.hasIceFailure && !hub.errorMessage
              ? "bg-red-600/20 text-red-200"
              : webrtc.isRecoveringAv && !hub.errorMessage && !webrtc.mediaError
                ? "bg-amber-500/20 text-amber-100"
                : webrtc.usingSimulatedMedia
                  ? "bg-amber-500/20 text-amber-100"
                  : "bg-red-600/20 text-red-200"
          }`}
        >
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span>
              {hub.errorMessage ||
                webrtc.mediaError ||
                (hub.roomState?.awaitingAdmission
                  ? "در اتاق انتظار هستید — منتظر تأیید معلم بمانید."
                  : roomFull
                    ? `ظرفیت اتاق تکمیل است — ${occupancyLabel}. نفر جدید نمی‌تواند Join کند.`
                  : hub.roomState?.recordingStatus === "Pending"
                    ? "ضبط جلسه در حال ثبت metadata است (Pending)."
                    : hub.roomState?.recordingStatus === "Failed"
                      ? `ضبط ناموفق: ${hub.roomState.recordingFailureReason || "Failed"}`
                  : hub.roomState?.breakoutActive
                    ? canModerate
                      ? "Breakout فعال است — شما همهٔ گروه‌ها را می‌بینید."
                      : `شما در گروه ${hub.roomState.selfBreakoutGroup ?? "—"} هستید.`
                  : forceMuted
                  ? avRequested
                    ? "درخواست صدا/تصویر ارسال شد — منتظر تأیید معلم بمانید."
                    : "برای وصل کردن صدا و تصویر، ابتدا از معلم اجازه بخواهید."
                  : webrtc.hasIceFailure
                    ? "اتصال صوتی/تصویری با یک یا چند نفر قطع ماند. اتصال شبکه/TURN را بررسی کنید."
                    : "قطع کوتاه شبکه — در حال بازیابی اتصال صوتی/تصویری…")}
            </span>
            {webrtc.mediaError && !hub.errorMessage && (canPublishAudio || canPublishVideo) ? (
              <button
                type="button"
                className="rounded-md bg-white/10 px-2 py-1 text-xs hover:bg-white/20"
                onClick={() => void webrtc.startLocalMedia()}
              >
                تلاش مجدد برای دوربین/میک
              </button>
            ) : null}
          </div>
        </div>
      )}

      {/* Main stage */}
      <div className="relative flex flex-1 overflow-hidden">
        <main className="flex flex-1 flex-col gap-3 overflow-y-auto p-3 pb-28 md:p-4 md:pb-28">
          <VideoGrid
            localStream={webrtc.localStream}
            remotes={webrtc.remotes}
            localLabel={user?.fullName || "شما"}
            localUserId={
              hub.roomState?.selfUserId ??
              (user?.id != null ? Number(user.id) : null)
            }
            teacherUserId={hub.roomState?.teacherUserId}
            spotlightUserId={spotlightUserId}
            onSelectTile={selectTile}
            localMicOn={webrtc.micOn && canPublishAudio}
            localCamOn={webrtc.camOn && canPublishVideo}
            canModerate={canModerate}
            onMutePeer={(userId) => {
              void hub.setMediaPermission(userId, false, false);
            }}
            onGrantPeerAv={(userId) => {
              void hub.setMediaPermission(userId, true, true);
            }}
            onKickPeer={(userId) => {
              if (window.confirm("این نفر از کلاس اخراج شود؟ تا باز کردن قفل Join نمی‌تواند برگردد.")) {
                void hub.kick(userId);
              }
            }}
            onAcknowledgeHand={(userId) => {
              void hub.acknowledgeHand(userId);
            }}
            handRaisedByUserId={hub.handRaisedByUserId}
            localHandRaised={Boolean(
              hub.roomState?.selfHandRaised ||
                (user?.id != null &&
                  hub.handRaisedByUserId[Number(user.id)])
            )}
            requestedByUserId={requestedByUserId}
            grantedByUserId={grantedByUserId}
            audioSinkId={webrtc.audioSinkId}
            stageFooter={
              canModerate ? (
                <div ref={avPanelRef}>
                  <TeacherAvBar
                    focused={focusedStudent}
                    roster={avRoster.filter((row) => !row.isSelf)}
                    onGrant={(userId, audio, video) =>
                      void hub.setMediaPermission(userId, audio, video)
                    }
                  />
                </div>
              ) : null
            }
          />
          {canModerate &&
          (hub.roomState?.waitingParticipants?.length ?? 0) > 0 ? (
            <div className="rounded-2xl border border-sky-500/30 bg-sky-950/40 p-3">
              <p className="mb-2 text-sm font-medium text-sky-100">
                اتاق انتظار ({hub.roomState?.waitingParticipants?.length})
              </p>
              <ul className="space-y-2">
                {hub.roomState?.waitingParticipants?.map((w) => (
                  <li
                    key={`${w.userId}-${w.connectionId}`}
                    className="flex items-center justify-between gap-2 rounded-lg bg-black/20 px-3 py-2 text-sm"
                  >
                    <span className="truncate">{w.fullName}</span>
                    <span className="flex shrink-0 gap-2">
                      <button
                        type="button"
                        className="rounded-md bg-emerald-600 px-2 py-1 text-xs hover:bg-emerald-500"
                        onClick={() => void hub.admitWaiting(w.userId)}
                      >
                        تأیید
                      </button>
                      <button
                        type="button"
                        className="rounded-md bg-white/10 px-2 py-1 text-xs hover:bg-white/20"
                        onClick={() => void hub.denyWaiting(w.userId)}
                      >
                        رد
                      </button>
                    </span>
                  </li>
                ))}
              </ul>
            </div>
          ) : null}
          {hub.sharedLibraryItem ? (
            <div className="rounded-2xl border border-white/10 bg-[#111827] p-3">
              <div className="mb-2 flex items-center justify-between gap-2">
                <p className="text-sm text-teal-200">رسانه اشتراکی</p>
                {canModerate ? (
                  <button
                    type="button"
                    className="rounded-md bg-white/10 px-2 py-1 text-xs hover:bg-white/20"
                    onClick={() => void hub.clearSharedLibrary()}
                  >
                    توقف اشتراک
                  </button>
                ) : null}
              </div>
              <MediaPlayer item={hub.sharedLibraryItem} />
            </div>
          ) : null}
        </main>

        {sidePanel ? (
          <aside className="hidden w-[340px] shrink-0 flex-col border-s border-white/10 bg-[#0f172a] lg:flex">
            <div className="flex gap-1 border-b border-white/10 p-2">
              <button
                type="button"
                className={`flex-1 rounded-lg px-2 py-1.5 text-sm ${
                  sidePanel === "chat" ? "bg-white/10" : "hover:bg-white/5"
                }`}
                onClick={() => setSidePanel("chat")}
              >
                گفتگو
              </button>
              <button
                type="button"
                className={`flex-1 rounded-lg px-2 py-1.5 text-sm ${
                  sidePanel === "board" ? "bg-white/10" : "hover:bg-white/5"
                }`}
                onClick={() => setSidePanel("board")}
              >
                وایت‌بورد
              </button>
            </div>
            <div className="min-h-0 flex-1 p-2">
              {sidePanel === "chat" ? (
                <ChatPanel
                  messages={chatMessages}
                  onSend={hub.sendChat}
                  disabled={
                    hub.status !== "connected" ||
                    Boolean(hub.roomState?.awaitingAdmission)
                  }
                  canModerate={canModerate}
                  onHide={(id) => void hub.hideChatMessage(Number(id))}
                  onDelete={(id) => void hub.deleteChatMessage(Number(id))}
                />
              ) : (
                <Whiteboard
                  canEdit={Boolean(role) && !hub.roomState?.awaitingAdmission}
                  canClear={canModerate}
                  remoteOps={hub.whiteboardOps}
                  onBroadcast={hub.broadcastWhiteboard}
                  onClear={() => void hub.clearWhiteboard()}
                />
              )}
            </div>
          </aside>
        ) : null}
      </div>

      {/* Meet-style bottom bar: primary actions + overflow "more" menu */}
      <div className="pointer-events-none fixed inset-x-0 bottom-0 z-30 flex flex-col items-center gap-2 p-2 pb-[max(0.5rem,env(safe-area-inset-bottom))] sm:p-4">
        {webrtc.speakerHint ? (
          <p className="pointer-events-none max-w-[min(24rem,calc(100vw-1rem))] rounded-full bg-black/70 px-3 py-1.5 text-center text-[11px] text-amber-100">
            {webrtc.speakerHint}
          </p>
        ) : null}

        <div ref={moreMenuRef} className="pointer-events-auto relative flex flex-col items-center">
          {moreOpen ? (
            <div
              role="menu"
              aria-label="ابزارهای بیشتر"
              className="absolute bottom-[calc(100%+0.6rem)] left-1/2 z-40 w-[min(18.5rem,calc(100vw-1.25rem))] -translate-x-1/2 rounded-2xl border border-white/10 bg-[#111827]/98 p-2 shadow-2xl backdrop-blur-md"
            >
              <div className="grid grid-cols-3 gap-1.5">
                <MoreMenuItem
                  active={sidePanel === "chat"}
                  label="گفتگو"
                  onClick={() => {
                    setSidePanel((p) => (p === "chat" ? null : "chat"));
                    setMoreOpen(false);
                  }}
                >
                  <ChatIcon />
                </MoreMenuItem>
                <MoreMenuItem
                  active={sidePanel === "board"}
                  label="وایت‌بورد"
                  onClick={() => {
                    setSidePanel((p) => (p === "board" ? null : "board"));
                    setMoreOpen(false);
                  }}
                >
                  <BoardIcon />
                </MoreMenuItem>
                {canModerate ? (
                  <MoreMenuItem
                    label="پاک کردن"
                    onClick={() => {
                      void hub.clearWhiteboard();
                      setMoreOpen(false);
                    }}
                  >
                    <ClearBoardIcon />
                  </MoreMenuItem>
                ) : null}
                {!canModerate && !hub.roomState?.awaitingAdmission ? (
                  <MoreMenuItem
                    active={Boolean(
                      hub.roomState?.selfHandRaised ||
                        (user?.id != null &&
                          hub.handRaisedByUserId[Number(user.id)])
                    )}
                    label="دست"
                    onClick={() => {
                      const raised = Boolean(
                        hub.roomState?.selfHandRaised ||
                          (user?.id != null &&
                            hub.handRaisedByUserId[Number(user.id)])
                      );
                      void (raised ? hub.lowerHand() : hub.raiseHand());
                      setMoreOpen(false);
                    }}
                  >
                    <HandIcon />
                  </MoreMenuItem>
                ) : null}
                {canModerate ? (
                  <>
                    <MoreMenuItem
                      active={Boolean(hub.roomState?.waitingRoomEnabled)}
                      label="اتاق انتظار"
                      onClick={() => {
                        void hub.setWaitingRoom(
                          !hub.roomState?.waitingRoomEnabled
                        );
                        setMoreOpen(false);
                      }}
                    >
                      <WaitingRoomIcon
                        on={Boolean(hub.roomState?.waitingRoomEnabled)}
                      />
                    </MoreMenuItem>
                    <MoreMenuItem
                      active={!hub.roomState?.lockJoin}
                      label={hub.roomState?.lockJoin ? "باز Join" : "قفل Join"}
                      onClick={() => {
                        void (hub.roomState?.lockJoin
                          ? hub.unlockJoin()
                          : hub.setLockJoin(true));
                        setMoreOpen(false);
                      }}
                    >
                      <LockIcon locked={Boolean(hub.roomState?.lockJoin)} />
                    </MoreMenuItem>
                    <MoreMenuItem
                      active
                      label="دسترسی AV"
                      onClick={() => {
                        avPanelRef.current?.scrollIntoView({
                          behavior: "smooth",
                          block: "start",
                        });
                        setMoreOpen(false);
                      }}
                    >
                      <RequestAvIcon />
                    </MoreMenuItem>
                    <MoreMenuItem
                      active
                      label="میوت همه"
                      onClick={() => {
                        void hub.muteAll();
                        setMoreOpen(false);
                      }}
                    >
                      <MuteAllIcon />
                    </MoreMenuItem>
                    <MoreMenuItem
                      active={Boolean(hub.roomState?.breakoutActive)}
                      label="Breakout"
                      onClick={() => {
                        void (hub.roomState?.breakoutActive
                          ? hub.endBreakout()
                          : hub.startBreakout());
                        setMoreOpen(false);
                      }}
                    >
                      <BreakoutIcon
                        on={Boolean(hub.roomState?.breakoutActive)}
                      />
                    </MoreMenuItem>
                    <MoreMenuItem
                      active={hub.roomState?.recordingStatus === "Pending"}
                      label={
                        hub.roomState?.recordingStatus === "Pending"
                          ? "توقف ضبط"
                          : "ضبط"
                      }
                      onClick={() => {
                        const status = hub.roomState?.recordingStatus ?? "None";
                        if (status === "Pending") {
                          void hub.stopRecording(false);
                        } else if (status === "None" || status === "Failed") {
                          void hub.startRecording();
                        }
                        setMoreOpen(false);
                      }}
                    >
                      <RecordIcon
                        on={hub.roomState?.recordingStatus === "Pending"}
                      />
                    </MoreMenuItem>
                  </>
                ) : null}
                <MoreMenuItem
                  active={libraryOpen}
                  label="کتابخانه"
                  onClick={() => {
                    setLibraryOpen(true);
                    setMoreOpen(false);
                  }}
                >
                  <LibraryIcon />
                </MoreMenuItem>
                {canModerate ? (
                  <MoreMenuItem
                    active={libraryOpen}
                    label="آپلود فایل"
                    onClick={() => {
                      setLibraryOpen(true);
                      setMoreOpen(false);
                    }}
                  >
                    <UploadIcon />
                  </MoreMenuItem>
                ) : null}
              </div>
            </div>
          ) : null}

          <div className="flex items-center justify-center gap-1.5 rounded-full border border-white/10 bg-[#111827]/95 px-2 py-1.5 shadow-2xl backdrop-blur-md sm:gap-2 sm:px-3 sm:py-2">
            <ControlButton
              active={webrtc.micOn && canPublishAudio}
              disabled={!canPublishAudio}
              onClick={() => void toggleMic()}
              label={
                canPublishAudio
                  ? webrtc.micOn
                    ? "قطع میکروفون"
                    : "وصل میکروفون"
                  : "ابتدا از معلم اجازه صدا بگیرید"
              }
            >
              {webrtc.micOn && canPublishAudio ? <MicIcon /> : <MicOffIcon />}
            </ControlButton>
            <ControlButton
              active={webrtc.camOn && canPublishVideo}
              disabled={!canPublishVideo}
              onClick={() => void toggleCam()}
              label={
                canPublishVideo
                  ? webrtc.camOn
                    ? "قطع دوربین"
                    : "وصل دوربین"
                  : "ابتدا از معلم اجازه تصویر بگیرید"
              }
            >
              {webrtc.camOn && canPublishVideo ? <CamIcon /> : <CamOffIcon />}
            </ControlButton>
            {needsAvRequest ? (
              <ControlButton
                active={avRequested}
                soft
                disabled={avRequested}
                onClick={() => void hub.requestMedia(true, true)}
                label={
                  avRequested ? "منتظر تأیید معلم" : "درخواست صدا و تصویر"
                }
              >
                <RequestAvIcon />
              </ControlButton>
            ) : null}
            <ControlButton
              active={webrtc.speakerOn}
              soft
              onClick={() => webrtc.toggleSpeaker()}
              label={
                webrtc.speakerOn
                  ? "بلندگو روشن — برای اسپیکر کوچک بزنید"
                  : "اسپیکر کوچک — برای بلندگو بزنید"
              }
            >
              {webrtc.speakerOn ? <SpeakerOnIcon /> : <SpeakerOffIcon />}
            </ControlButton>
            <ControlButton
              active={moreOpen}
              soft
              onClick={() => setMoreOpen((o) => !o)}
              label={moreOpen ? "بستن منو" : "بیشتر"}
            >
              <MoreIcon />
            </ControlButton>
            <ControlButton
              danger
              onClick={() => void leaveClassroom()}
              label="خروج"
            >
              <HangupIcon />
            </ControlButton>
          </div>
        </div>
      </div>

      {/* Mobile side panels as sheets */}
      {sidePanel && (
        <div className="fixed inset-x-0 bottom-20 z-20 max-h-[45vh] overflow-hidden rounded-t-2xl border border-white/10 bg-[#0f172a] p-2 shadow-2xl lg:hidden">
          {sidePanel === "chat" ? (
            <ChatPanel
              messages={chatMessages}
              onSend={hub.sendChat}
              disabled={
                hub.status !== "connected" ||
                Boolean(hub.roomState?.awaitingAdmission)
              }
              canModerate={canModerate}
              onHide={(id) => void hub.hideChatMessage(Number(id))}
              onDelete={(id) => void hub.deleteChatMessage(Number(id))}
            />
          ) : (
            <Whiteboard
              canEdit={Boolean(role) && !hub.roomState?.awaitingAdmission}
              canClear={canModerate}
              remoteOps={hub.whiteboardOps}
              onBroadcast={hub.broadcastWhiteboard}
              onClear={() => void hub.clearWhiteboard()}
            />
          )}
        </div>
      )}

      <LibraryDrawer
        open={libraryOpen}
        onClose={() => setLibraryOpen(false)}
        items={libraryItems}
        canShare={canModerate}
        canUpload={canModerate}
        session={currentSession}
        onUploaded={async () => {
          await refetchLibrary();
        }}
        onShare={(item) => {
          void hub.shareLibrary(item);
          setLibraryOpen(false);
        }}
      />
    </div>
  );
}

function MicIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="M12 14a3 3 0 0 0 3-3V6a3 3 0 1 0-6 0v5a3 3 0 0 0 3 3Zm5-3a5 5 0 0 1-10 0H5a7 7 0 0 0 6 6.92V21h2v-3.08A7 7 0 0 0 19 11h-2Z" />
    </svg>
  );
}
function MicOffIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="M19 11h-2a5 5 0 0 1-.3 1.7l1.5 1.5A6.9 6.9 0 0 0 19 11ZM4.3 3 3 4.3l5.1 5.1V11a3.99 3.99 0 0 0 5.6 3.64l1.5 1.5A6.96 6.96 0 0 1 5 11H3a8.96 8.96 0 0 0 7 8.72V23h2v-3.28c1.1-.25 2.12-.74 3-1.4l4.7 4.68L21 22 4.3 3ZM12 4a2 2 0 0 1 2 2v.17l-4 4V6a2 2 0 0 1 2-2Z" />
    </svg>
  );
}
function CamIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="M17 10.5V7a2 2 0 0 0-2-2H4a2 2 0 0 0-2 2v10a2 2 0 0 0 2 2h11a2 2 0 0 0 2-2v-3.5l5 4v-11l-5 4Z" />
    </svg>
  );
}
function CamOffIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="m3.3 2.1 17.8 17.8-1.4 1.4-2.1-2.1A2 2 0 0 1 15 21H4a2 2 0 0 1-2-2V7c0-.5.2-1 .5-1.3L1.9 3.5 3.3 2.1ZM17 10.5l5-4v11l-2.2-1.76L17 12.94V10.5ZM7.2 5H15a2 2 0 0 1 2 2v.17L7.2 5Z" />
    </svg>
  );
}
function RequestAvIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="M12 2a7 7 0 0 1 7 7v3.28l1.4 2.52A1 1 0 0 1 19.5 16H4.5a1 1 0 0 1-.9-1.2L5 12.28V9a7 7 0 0 1 7-7Zm0 20a3 3 0 0 0 3-3H9a3 3 0 0 0 3 3Z" />
    </svg>
  );
}
function SpeakerOnIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="M3 10v4h4l5 4V6L7 10H3Zm13.5 2a4.5 4.5 0 0 0-2.5-4v8a4.5 4.5 0 0 0 2.5-4Zm-2.5-8.5v2.1A7.5 7.5 0 0 1 21 12a7.5 7.5 0 0 1-6.99 7.4v2.1A9.5 9.5 0 0 0 23 12a9.5 9.5 0 0 0-9-8.5Z" />
    </svg>
  );
}
function SpeakerOffIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="M3 10v4h4l5 4V6L7 10H3Zm11.7.3 1.4-1.4 1.4 1.4 1.4-1.4 1.4 1.4-1.4 1.4 1.4 1.4-1.4 1.4-1.4-1.4-1.4 1.4-1.4-1.4 1.4-1.4-1.4-1.4Z" />
    </svg>
  );
}
function ChatIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="M4 4h16a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H8l-4 4V6a2 2 0 0 1 2-2Z" />
    </svg>
  );
}
function BoardIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="M3 4h18v12H3V4Zm2 2v8h14V6H5Zm5 14h4v-2h-4v2Z" />
    </svg>
  );
}
function HandIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="M13 2a1.5 1.5 0 0 0-1.5 1.5V11h-1V5.5a1.5 1.5 0 1 0-3 0V12H6V8.5a1.5 1.5 0 1 0-3 0V14c0 4.4 3.6 8 8 8s8-3.6 8-8V7.5a1.5 1.5 0 1 0-3 0V11h-1V3.5A1.5 1.5 0 0 0 13 2Z" />
    </svg>
  );
}
function MuteAllIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="M16.5 12c0-1.77-1-3.29-2.5-4.03v2.21l2.45 2.45c.03-.2.05-.41.05-.63Zm2.5 0c0 .94-.2 1.82-.54 2.64l1.51 1.51A8.8 8.8 0 0 0 21 12c0-4.28-2.99-7.86-7-8.77v2.06c2.89.86 5 3.54 5 6.71ZM4.27 3 3 4.27 7.73 9H3v6h4l5 5v-6.73l4.25 4.25c-.67.52-1.42.93-2.25 1.18v2.06a9 9 0 0 0 3.69-1.81L19.73 21 21 19.73l-9-9L4.27 3ZM12 4 9.91 6.09 12 8.18V4Z" />
    </svg>
  );
}
function LockIcon({ locked }: { locked: boolean }) {
  if (locked) {
    return (
      <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
        <path d="M12 1a5 5 0 0 0-5 5v3H6a2 2 0 0 0-2 2v10a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V11a2 2 0 0 0-2-2h-1V6a5 5 0 0 0-5-5Zm3 8H9V6a3 3 0 1 1 6 0v3Z" />
      </svg>
    );
  }
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="M12 1a5 5 0 0 0-5 5v1h2V6a3 3 0 0 1 6 0v3H6a2 2 0 0 0-2 2v10a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V11a2 2 0 0 0-2-2h-1V6a5 5 0 0 0-5-5Z" />
    </svg>
  );
}
function WaitingRoomIcon({ on }: { on: boolean }) {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      {on ? (
        <path d="M12 2a10 10 0 1 0 10 10A10 10 0 0 0 12 2Zm1 5v4.59l3.3 3.3-1.42 1.42L11 12.41V7h2Z" />
      ) : (
        <path d="M12 4a8 8 0 1 1 0 16 8 8 0 0 1 0-16Zm1 3h-2v5.2l3.4 2.04.98-1.64L13 11.55V7Z" />
      )}
    </svg>
  );
}
function BreakoutIcon({ on }: { on: boolean }) {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path
        d="M3 4h8v16H3V4Zm10 0h8v16h-8V4Z"
        opacity={on ? 1 : 0.85}
      />
    </svg>
  );
}
function RecordIcon({ on }: { on: boolean }) {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <circle cx="12" cy="12" r={on ? 7 : 6} opacity={on ? 1 : 0.9} />
      <circle
        cx="12"
        cy="12"
        r="9"
        fill="none"
        stroke="currentColor"
        strokeWidth="2"
      />
    </svg>
  );
}
function HangupIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="M12 9c-1.6 0-3.15.25-4.6.72v3.1c0 .39-.23.74-.56.9-.98.49-1.87 1.12-2.66 1.85-.18.18-.43.28-.7.28-.28 0-.53-.11-.71-.29L.9 13.7a.99.99 0 0 1 0-1.39C3.64 9.55 7.55 8 12 8s8.36 1.55 11.1 4.3c.39.38.39 1.01 0 1.39l-1.87 1.87c-.18.18-.43.29-.71.29-.27 0-.52-.11-.7-.28a11.3 11.3 0 0 0-2.67-1.85.99.99 0 0 1-.56-.9v-3.1C15.15 9.25 13.6 9 12 9Z" />
    </svg>
  );
}
function MoreIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <circle cx="6" cy="12" r="2" />
      <circle cx="12" cy="12" r="2" />
      <circle cx="18" cy="12" r="2" />
    </svg>
  );
}
function LibraryIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="M4 4h4v16H4V4Zm6 0h4v16h-4V4Zm6 0h4v16h-4V4Z" />
    </svg>
  );
}

function UploadIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="M5 20h14v-2H5v2Zm7-16-5 5h3v6h4V9h3l-5-5Z" />
    </svg>
  );
}

function ClearBoardIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
      <path d="M5 5h14l-1.2 14.2A2 2 0 0 1 15.81 21H8.19a2 2 0 0 1-1.99-1.8L5 5Zm3-2h8l1 1h4v2H3V4h4l1-1Z" />
    </svg>
  );
}
