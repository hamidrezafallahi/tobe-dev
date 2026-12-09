"use client";

import { useRouter } from "next/navigation";
import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from "react";

import Board from "@components/classroom/Board";
import {
  ChatTab,
  FilesTab,
  GrammarLessonModal,
  GrammarTab,
  MAX_SESSION_FILE_BYTES,
  PeopleTab,
  REACTION_FA,
  SidePanel,
  WordsTab,
  toSessionFiles,
  type PanelKind,
  type PersonRow,
  type SessionFile,
} from "@components/classroom/Panels";
import { PinModal, type NewGrammar, type NewWord, type PinKind } from "@components/classroom/PinModal";
import PreJoin, { type PreJoinReady } from "@components/classroom/PreJoin";
import { PublicLinkModal } from "@components/classroom/PublicLink";
import Stage, { type StageLayout } from "@components/classroom/Stage";
import SyncedMedia, { PersonalPlayer } from "@components/classroom/SyncedMedia";
import Tile, { type TileModel } from "@components/classroom/Tile";
import {
  AgendaEditor,
  BreakoutSetup,
  BreakoutStudentBanner,
  BreakoutTask,
  BreakoutTeacherBar,
  CaptionBar,
  PollCard,
  PollCreator,
  ReactionsFeed,
  TimerChip,
  TimerPicker,
  useGroupsOf,
} from "@components/classroom/Tools";
import WaitingRoom from "@components/classroom/WaitingRoom";
import { Icon, avatarColor, cx } from "@components/ui/kit";
import { Modal, Sheet, useToast } from "@components/ui/overlay";
import { captionsSupported, useCaptionBroadcast } from "@hooks/useCaptionBroadcast";
import { useClassroomHub, type RoomPeer, type RoomState, type SignalEnvelope } from "@hooks/useClassroomHub";
import { classRecordingSupported, useClassRecorder } from "@hooks/useClassRecorder";
import { useClassroomTools, type ReactionKind } from "@hooks/useClassroomTools";
import { useSpeaking } from "@hooks/useSpeaking";
import { useClassroomMedia } from "@hooks/useClassroomMedia";
import { errorText, failureFromHub } from "@lib/errors";
import type { AudioOutputMode } from "@lib/audioOutputRoute";
import { unlockClassroomAudio } from "@lib/classroomAudio";
import { leaveClassroomAfterKick } from "@lib/classroomKick";
import { sameUserId, studentCanPublish } from "@lib/classroomMediaPermission";
import { isClassroomModerator } from "@lib/classroomModerator";
import { patchRemotesFromRoster } from "@lib/classroomRoster";
import { uploadWithProgress } from "@lib/uploadWithProgress";
import { clockFa, fa, timeFa } from "@lib/fa";
import { formatRoomOccupancyFa, isRoomFull } from "@lib/roomCapacity";
import { useAction, useApi } from "@lib/useApi";
import type { GrammarListItem, SessionAgenda, SessionGrammar, SessionLobby, VocabularyWord } from "@models/redesign";
import { clearSession } from "@store/authSlice";
import { useAppDispatch, useAppSelector } from "@store/index";

type IconName = Parameters<typeof Icon>[0]["name"];
type NetQuality = "good" | "fair" | "poor" | null;
type ModalKind = null | "agenda" | "poll" | "timer" | "pin" | "breakout" | "leave" | "link" | "deleteFile";

const OUTPUT_MODES: AudioOutputMode[] = ["auto", "largeSpeaker", "smallSpeaker", "headset", "muted"];
const OUTPUT_FA: Record<AudioOutputMode, string> = {
  auto: "پیش‌فرض دستگاه (هندزفری اگر وصل باشد، وگرنه بلندگو)",
  headset: "هندزفری",
  smallSpeaker: "اسپیکر کوچک (گوشی)",
  largeSpeaker: "اسپیکر بزرگ",
  muted: "قطع کامل صدا",
};
const OUTPUT_ICON: Record<AudioOutputMode, IconName> = { auto: "vol", headset: "headset", smallSpeaker: "vol", largeSpeaker: "vol", muted: "volOff" };
const REACTIONS: ReactionKind[] = ["got", "repeat", "slower", "question", "bravo"];
/** Why "record session" is disabled (Recordings__Mode=off): server-side recording needs a bigger server. */
const RECORDING_OFF_NOTE = "ضبط کلاس فعلاً غیرفعال است: برای ضبط کلاس‌ها، CPU و RAM سرور باید افزایش یابد.";

function useMedia(query: string) {
  const [match, setMatch] = useState(false);
  useEffect(() => {
    const mq = window.matchMedia(query);
    const on = () => setMatch(mq.matches);
    on();
    mq.addEventListener("change", on);
    return () => mq.removeEventListener("change", on);
  }, [query]);
  return match;
}

/** URL slug for a lesson written in class, from the Latin letters of its title (empty for a Persian title). */
function lessonSlug(title: string) {
  return title
    .toLowerCase()
    .replace(/[^a-z0-9\s-]/g, "")
    .trim()
    .replace(/\s+/g, "-")
    .replace(/-+/g, "-")
    .slice(0, 80);
}

function hubError(e: unknown) {
  return errorText(failureFromHub(e));
}

/** Control-bar button (Meet-style round key with a label under it). */
function CB({
  icon,
  label,
  text,
  tone,
  badge,
  pressed,
  disabled,
  onClick,
}: {
  icon: IconName;
  label: string;
  text: string;
  tone?: "off" | "act" | "hand";
  badge?: ReactNode;
  pressed?: boolean;
  disabled?: boolean;
  onClick: () => void;
}) {
  return (
    <button type="button" className={cx("cb", tone)} onClick={onClick} aria-label={label} title={label} aria-pressed={pressed} disabled={disabled}>
      <span className="k">
        <Icon name={icon} />
      </span>
      <span className="lb">{text}</span>
      {badge ? <span className="bd">{badge}</span> : null}
    </button>
  );
}

/** Live session clock (own ticking so the whole room does not re-render every second). */
function Elapsed({ since }: { since: string }) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const t = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(t);
  }, []);
  const s = Math.max(0, Math.floor((now - new Date(since).getTime()) / 1000));
  return (
    <span className="rchip" title="مدت کلاس">
      <span className="lv" />
      <span className="tabular-nums">{clockFa(s)}</span>
    </span>
  );
}

/** Recording length for the teacher's chip. */
function RecClock({ since }: { since: number }) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const t = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(t);
  }, []);
  return <span className="tabular-nums">{clockFa(Math.max(0, Math.floor((now - since) / 1000)))}</span>;
}

function WallClock() {
  const [now, setNow] = useState(() => new Date());
  useEffect(() => {
    const t = window.setInterval(() => setNow(new Date()), 15000);
    return () => window.clearInterval(t);
  }, []);
  return <>{timeFa(now)}</>;
}

/** Lesson agenda in the top bar; the teacher can move between steps or edit the plan. */
function AgendaBar({ agenda, canControl, onStep, onEdit }: { agenda: SessionAgenda | null; canControl: boolean; onStep: (i: number | null) => void; onEdit: () => void }) {
  const [now, setNow] = useState(() => Date.now());
  const [open, setOpen] = useState(false);
  useEffect(() => {
    const t = window.setInterval(() => setNow(Date.now()), 10000);
    return () => window.clearInterval(t);
  }, []);
  const steps = agenda?.steps ?? [];
  if (!steps.length) {
    return canControl ? (
      <button type="button" className="rchip" onClick={onEdit}>
        <Icon name="list" />
        برنامهٔ جلسه
      </button>
    ) : null;
  }
  const cur = agenda?.currentIndex ?? null;
  const step = cur != null ? steps[cur] : null;
  const started = agenda?.stepStartedAt ? new Date(agenda.stepStartedAt).getTime() : null;
  const total = step ? step.minutes * 60_000 : 0;
  const elapsed = started ? now - started : 0;
  const p = total ? Math.min(100, Math.round((elapsed / total) * 100)) : 0;
  const left = total ? Math.max(0, Math.ceil((total - elapsed) / 60_000)) : 0;
  const content = (
    <>
      <span className="segs">
        {steps.map((s, i) => (
          <i key={s.id} className={cur != null && i < cur ? "d" : i === cur ? "c" : ""} style={i === cur ? { ["--p" as string]: `${p}%` } : undefined} title={s.title} />
        ))}
      </span>
      <span style={{ whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
        {step ? (
          <>
            <b>{step.title}</b> · {total && elapsed > total ? "زمان این بخش گذشت" : `${fa(left)} دقیقه مانده`}
          </>
        ) : (
          <b>{agenda?.topic || "برنامهٔ جلسه"}</b>
        )}
      </span>
    </>
  );
  if (!canControl)
    return (
      <div className="agenda" title="برنامهٔ جلسه">
        {content}
      </div>
    );
  return (
    <div style={{ position: "relative", minWidth: 0 }}>
      <button type="button" className="agenda" onClick={() => setOpen((o) => !o)} aria-expanded={open} aria-label="مرحله‌های برنامهٔ جلسه">
        {content}
        <Icon name="chevD" size="s" />
      </button>
      {open ? (
        <div className="pop" role="menu" style={{ top: "calc(100% + 8px)", bottom: "auto", insetInlineStart: 0, translate: "none", flexDirection: "column", alignItems: "stretch", zIndex: 40 }}>
          {steps.map((s, i) => (
            <button key={s.id} type="button" role="menuitem" style={i === cur ? { background: "var(--teal-1)", color: "var(--teal-7)" } : undefined} onClick={() => { setOpen(false); onStep(i); }}>
              <span className="tabular-nums">{fa(i + 1)}.</span>
              <span className="min-w-0 flex-1" style={{ textAlign: "start" }}>{s.title}</span>
              <span className="xs mut tabular-nums">{fa(s.minutes)} دقیقه</span>
            </button>
          ))}
          {cur != null ? (
            <button type="button" role="menuitem" onClick={() => { setOpen(false); onStep(null); }}>
              <Icon name="check" size="s" />
              پایان برنامه
            </button>
          ) : null}
          <button type="button" role="menuitem" onClick={() => { setOpen(false); onEdit(); }}>
            <Icon name="edit" size="s" />
            ویرایش برنامه
          </button>
        </div>
      ) : null}
    </div>
  );
}

/** Entry point: device check first, then the live room. */
export default function ClassroomRoom({ sessionId }: { sessionId: string }) {
  const [ready, setReady] = useState<PreJoinReady | null>(null);
  if (!ready) return <PreJoin sessionId={sessionId} onReady={setReady} />;
  return <LiveRoom key={ready.mediaProvider} sessionId={sessionId} ready={ready} onRecheck={() => setReady(null)} />;
}

function LiveRoom({ sessionId, ready, onRecheck }: { sessionId: string; ready: PreJoinReady; onRecheck: () => void }) {
  const router = useRouter();
  const toast = useToast();
  const { run } = useAction();
  const { user, role } = useAppSelector((s) => s.auth);
  const dispatch = useAppDispatch();
  // Entered through the public link with only a name: no panel or summary to go back to.
  const isGuest = role === "Guest";
  const isPhone = useMedia("(max-width: 639px)");
  const { data: lobby } = useApi<SessionLobby>(`LiveSessions/${sessionId}/lobby`, { id: `lobby-${sessionId}` });

  /* ── WebRTC mesh + hub (signalling) ───────────────────────────────── */
  const [selfConnectionId, setSelfConnectionId] = useState<string | null>(null);
  const sendSignalRef = useRef<(target: string, payload: SignalEnvelope["payload"]) => Promise<void>>(async () => undefined);
  const stableSendSignal = useCallback(async (target: string, payload: SignalEnvelope["payload"]) => {
    await sendSignalRef.current(target, payload);
  }, []);
  const webrtc = useClassroomMedia(ready.mediaProvider, { sessionId, selfConnectionId, sendSignal: stableSendSignal, iceServers: ready.iceServers });
  const webrtcRef = useRef(webrtc);
  webrtcRef.current = webrtc;

  const onPeerJoined = useCallback((peer: RoomPeer) => void webrtc.callPeer(peer), [webrtc]);
  const onPeerLeft = useCallback((connectionId: string, userId?: number) => webrtc.removePeer(connectionId, userId), [webrtc]);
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
      if (sameUserId(user?.id, userId)) webrtc.setPublishPermission(hasAudio, hasVideo);
      webrtc.setPeerMediaByUserId(userId, hasAudio, hasVideo);
    },
    [user?.id, webrtc]
  );

  const hub = useClassroomHub({
    sessionId,
    enabled: true,
    onSignal: (msg) => void webrtc.handleSignal(msg),
    onPeerJoined,
    onPeerLeft,
    onRoomState,
    onMediaPermissionChanged,
    onKicked: () => {
      leaving.current = true;
      webrtc.stopAll();
      leaveClassroomAfterKick();
    },
    onJoinDenied: () => {
      leaving.current = true;
      webrtc.stopAll();
      router.replace(isGuest ? "/" : "/dashboard");
    },
  });
  const tools = useClassroomTools({ sessionId, connection: hub.hubConnection, invoke: hub.invoke, roomState: hub.roomState });
  const remoteStreams = useMemo(() => webrtc.remotes.flatMap((r) => (r.stream ? [r.stream] : [])), [webrtc.remotes]);
  const recorder = useClassRecorder({ sessionId, localStream: webrtc.localStream, remoteStreams });
  const recorderRef = useRef(recorder);
  recorderRef.current = recorder;

  const rs = hub.roomState;
  const admitted = Boolean(rs && !rs.awaitingAdmission);
  const canModerate = isClassroomModerator({ role, userId: user?.id, roomState: rs });
  const canPublishAudio = studentCanPublish(canModerate, rs?.selfHasAudio);
  const canPublishVideo = studentCanPublish(canModerate, rs?.selfHasVideo);
  const avRequested = Boolean(rs?.selfRequestedAudio || rs?.selfRequestedVideo);
  const needsAv = !canModerate && admitted && !(canPublishAudio && canPublishVideo);
  const selfUserId = rs?.selfUserId || (user?.id != null ? Number(user.id) : 0);
  const teacherUserId = rs?.teacherUserId || lobby?.teacherUserId || 0;
  const myName = user?.fullName || "شما";

  const act = useCallback(
    (p: Promise<unknown>, ok?: string) => {
      void p.then(() => ok && toast(ok)).catch((e) => toast(hubError(e), true));
    },
    [toast]
  );

  useEffect(() => {
    webrtc.setPublishPermission(canPublishAudio, canPublishVideo);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [canPublishAudio, canPublishVideo]);

  // Adopt the pre-join tracks before peers/offers arrive so the first answer already has sendrecv m-lines.
  useEffect(() => {
    if (!ready.mediaStream) return;
    void webrtc.startLocalMedia(ready.mediaStream).then(() => {
      // Apply the pre-join choices before any peer connects, so no audio or video leaks out first.
      if (ready.startMuted) webrtc.setMicEnabled(false);
      if (ready.startCamOff) webrtc.setCamEnabled(false);
    });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const firstMediaRun = useRef(true);
  useEffect(() => {
    if (hub.status !== "connected" || rs?.awaitingAdmission) return;
    let cancelled = false;
    void (async () => {
      const stream = await webrtc.startLocalMedia(ready.mediaStream);
      if (cancelled || !stream) return;
      webrtc.setPublishPermission(canPublishAudio, canPublishVideo);
      if (firstMediaRun.current) {
        // Students may use their mic and camera from the start (until the teacher turns them off),
        // so the pre-join choices apply to anyone allowed to publish.
        if (canPublishAudio) webrtc.setMicEnabled(!ready.startMuted);
        if (canPublishVideo) webrtc.setCamEnabled(!ready.startCamOff);
      } else if (canModerate) {
        webrtc.setMicEnabled(webrtcRef.current.micOn);
        webrtc.setCamEnabled(webrtcRef.current.camOn);
      }
      firstMediaRun.current = false;
    })();
    return () => {
      cancelled = true;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [hub.status, rs?.awaitingAdmission, canModerate, canPublishAudio, canPublishVideo]);

  useEffect(() => {
    void unlockClassroomAudio(webrtc.audioOutputMode);
    function onGesture() {
      void unlockClassroomAudio(webrtc.audioOutputMode);
      if (hub.classroomMediaPlayback?.action === "play") {
        document.querySelectorAll<HTMLMediaElement>('[data-classroom-media="true"]').forEach((m) => void m.play().catch(() => undefined));
      }
    }
    document.addEventListener("pointerdown", onGesture);
    document.addEventListener("keydown", onGesture);
    return () => {
      document.removeEventListener("pointerdown", onGesture);
      document.removeEventListener("keydown", onGesture);
    };
  }, [hub.classroomMediaPlayback?.action, webrtc.audioOutputMode]);

  useEffect(() => {
    sendSignalRef.current = async (target, payload) => {
      await hub.sendSignal(target, payload);
    };
  }, [hub.sendSignal]);

  useEffect(() => {
    if (rs?.selfConnectionId) setSelfConnectionId(rs.selfConnectionId);
  }, [rs?.selfConnectionId]);

  useEffect(() => () => webrtcRef.current.stopAll(), []);

  // Link quality: report to the server (session-quality page) and show it in the top bar.
  const [net, setNet] = useState<NetQuality>(null);
  useEffect(() => {
    if (hub.status !== "connected" || rs?.awaitingAdmission) return;
    const timer = window.setInterval(() => {
      void (async () => {
        const samples = await webrtc.collectQualitySamples();
        let loss = 0;
        let rtt = 0;
        for (const s of samples) {
          loss = Math.max(loss, s.packetLossPercent);
          rtt = Math.max(rtt, s.rttMs ?? 0);
          void hub.reportSessionQuality(s.peerConnectionId, s.peerUserId, s.packetLossPercent, s.packetsLost, s.packetsReceived, s.rttMs);
        }
        setNet(samples.length === 0 ? null : loss < 2 && rtt < 250 ? "good" : loss < 8 && rtt < 500 ? "fair" : "poor");
      })();
    }, 5000);
    return () => window.clearInterval(timer);
  }, [hub.status, rs?.awaitingAdmission, hub.reportSessionQuality, webrtc.collectQualitySamples]);

  /* ── Leave / end ──────────────────────────────────────────────────── */
  const leaving = useRef(false);
  const leave = useCallback(
    async (endForAll = false) => {
      if (leaving.current) return;
      leaving.current = true;
      // Send the last recorded seconds before the room (and the page) goes away.
      if (recorderRef.current.phase === "recording") await recorderRef.current.stop();
      if (endForAll) await run(`LiveSessions/${sessionId}/close`, "POST", {}, "کلاس برای همه پایان یافت");
      await hub.leaveRoom();
      webrtcRef.current.stopAll();
      if (isGuest) {
        // The guest account was only for this visit; the courses page is where a guest can sign up for a term.
        await fetch("/auth/logout", { method: "POST", credentials: "include" }).catch(() => undefined);
        dispatch(clearSession());
        router.replace("/courses");
        return;
      }
      // Replace, not push: the Back guard's extra entry must not stay in the history.
      router.replace(canModerate ? "/dashboard" : `/classroom/${sessionId}/summary`);
    },
    [canModerate, dispatch, hub, isGuest, router, run, sessionId]
  );
  useEffect(() => {
    if (tools.sessionEnded && !canModerate) void leave();
  }, [tools.sessionEnded, canModerate, leave]);

  /* ── Class files ──────────────────────────────────────────────────── */
  const { data: filesRaw, refetch: refetchFiles } = useApi<unknown>(admitted ? `LiveSessions/${sessionId}/files` : null, { id: `files-${sessionId}` });
  const sessionFiles = useMemo(() => toSessionFiles(filesRaw), [filesRaw]);
  // Someone uploaded or the teacher removed a file: everyone's list follows.
  useEffect(() => {
    const conn = hub.hubConnection;
    if (!conn) return;
    const onChanged = () => void refetchFiles();
    conn.on("ClassFilesChanged", onChanged);
    // A file's copy for every device is ready: "preparing" goes away and "play for everyone" unlocks.
    conn.on("LibraryPlaybackReady", onChanged);
    return () => {
      conn.off("ClassFilesChanged", onChanged);
      conn.off("LibraryPlaybackReady", onChanged);
    };
  }, [hub.hubConnection, refetchFiles]);
  // Upload in progress (name, bytes) and the last failure; both stay in the panel until replaced.
  const [uploadState, setUploadState] = useState<{ name: string; sent: number; total: number } | null>(null);
  const [uploadError, setUploadError] = useState<string | null>(null);
  const abortUpload = useRef<(() => void) | null>(null);
  async function upload(file: File) {
    setUploadError(null);
    if (file.size > MAX_SESSION_FILE_BYTES) {
      setUploadError(`«${file.name}» بیشتر از ${fa(100)} مگابایت است؛ فایل کوچک‌تری بفرستید.`);
      return;
    }
    setUploadState({ name: file.name, sent: 0, total: file.size });
    const form = new FormData();
    form.append("title", file.name.replace(/\.[^.]+$/, ""));
    form.append("file", file);
    const handle = uploadWithProgress(`LiveSessions/${sessionId}/files`, form, (sent, total) => setUploadState({ name: file.name, sent, total }));
    abortUpload.current = handle.abort;
    const r = await handle.done;
    abortUpload.current = null;
    setUploadState(null);
    if (r.ok) {
      toast(`«${file.name}» برای کلاس فرستاده شد`);
      void refetchFiles();
    } else if (!r.aborted) setUploadError(`«${file.name}»: ${r.error}`);
  }
  // A file this person plays only for themselves (Files panel).
  const [personalFile, setPersonalFile] = useState<SessionFile | null>(null);
  const [fileToDelete, setFileToDelete] = useState<SessionFile | null>(null);
  async function deleteFile(item: SessionFile) {
    const r = await run(`LiveSessions/${sessionId}/files/${item.id}`, "DELETE", undefined, "فایل از کلاس حذف شد");
    if (r.ok) {
      if (personalFile?.id === item.id) setPersonalFile(null);
      void refetchFiles();
    }
  }
  // Everyone's file list drops a removed file, so a personal player for it closes too.
  const personalGone = personalFile != null && filesRaw != null && !sessionFiles.some((f) => f.id === personalFile.id);
  // The list's copy carries the latest playback status, so the player reloads once the playable copy is ready.
  const personalShown = personalGone ? null : personalFile && (sessionFiles.find((f) => f.id === personalFile.id) ?? personalFile);

  /* ── Roster → tiles ───────────────────────────────────────────────── */
  const peersByUser = useMemo(() => new Map((rs?.peers ?? []).map((p) => [p.userId, p] as const)), [rs?.peers]);
  const displayRemotes = useMemo(() => patchRemotesFromRoster(webrtc.remotes, rs?.peers ?? []), [rs?.peers, webrtc.remotes]);
  const permission = useMemo(() => {
    const audio: Record<number, boolean> = {};
    const video: Record<number, boolean> = {};
    const requested: Record<number, boolean> = {};
    for (const p of rs?.peers ?? []) {
      audio[p.userId] = p.hasAudio === true;
      video[p.userId] = p.hasVideo === true;
      if (p.requestedAudio || p.requestedVideo) requested[p.userId] = true;
    }
    for (const [id, req] of Object.entries(hub.avRequestByUserId ?? {})) if (req.audio || req.video) requested[Number(id)] = true;
    return { audio, video, requested };
  }, [rs?.peers, hub.avRequestByUserId]);

  const handUp = Boolean(rs?.selfHandRaised || hub.handRaisedByUserId[selfUserId]);
  const localTile: TileModel = {
    key: "local",
    connectionId: rs?.selfConnectionId,
    userId: selfUserId,
    name: myName,
    stream: webrtc.localStream ?? undefined,
    isLocal: true,
    isTeacher: canModerate,
    micOff: !(webrtc.micOn && canPublishAudio),
    hasAudio: canPublishAudio,
    hasVideo: canPublishVideo,
    handRaised: handUp,
  };
  const remoteTiles: TileModel[] = displayRemotes.map((r) => {
    const peer = peersByUser.get(r.userId);
    const isTeacher = r.userId === teacherUserId;
    return {
      key: r.connectionId,
      connectionId: r.connectionId,
      userId: r.userId,
      name: r.userName || peer?.fullName || "—",
      stream: r.stream,
      isLocal: false,
      isTeacher,
      micOff: !r.audioEnabled,
      hasAudio: isTeacher || Boolean(permission.audio[r.userId]),
      hasVideo: isTeacher || Boolean(permission.video[r.userId]),
      linkState: r.linkState,
      observeVideo: r.observeVideo,
      handRaised: Boolean(hub.handRaisedByUserId[r.userId] || peer?.handRaised),
      requestedAv: Boolean(permission.requested[r.userId]),
    };
  });
  const teacherTile = remoteTiles.find((t) => t.isTeacher);
  const tiles: TileModel[] = canModerate ? [localTile, ...remoteTiles] : [...(teacherTile ? [teacherTile] : []), localTile, ...remoteTiles.filter((t) => !t.isTeacher)];
  const nameOf = useMemo(() => Object.fromEntries(tiles.map((t) => [t.userId, t.name])) as Record<number, string>, [tiles.map((t) => `${t.userId}:${t.name}`).join("|")]); // eslint-disable-line react-hooks/exhaustive-deps

  /* ── Speaking + talk-time ─────────────────────────────────────────── */
  const sourceSig = tiles.map((t) => `${t.key}:${t.stream?.id ?? ""}`).join("|");
  const sources = useMemo(() => tiles.map((t) => ({ key: t.key, stream: t.stream })), [sourceSig]); // eslint-disable-line react-hooks/exhaustive-deps
  const { speaking } = useSpeaking(sources, {
    selfKey: "local",
    selfMicOn: webrtc.micOn && canPublishAudio,
    onSelfTalk: (s) => void tools.reportTalkTime(s).catch(() => undefined),
  });
  const [lastSpeaker, setLastSpeaker] = useState<number | null>(null);
  useEffect(() => {
    const t = remoteTiles.find((x) => speaking[x.key]);
    if (t) setLastSpeaker(t.userId);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [speaking]);
  const talkTotal = Object.values(tools.talkSeconds).reduce((a, b) => a + b, 0);
  const talkPct: Record<number, number> = {};
  const lowTalk: Record<number, boolean> = {};
  for (const [id, s] of Object.entries(tools.talkSeconds)) talkPct[Number(id)] = talkTotal ? Math.round((s / talkTotal) * 100) : 0;
  for (const t of remoteTiles) if (!t.isTeacher) lowTalk[t.userId] = talkTotal > 120 && (talkPct[t.userId] ?? 0) < 5;

  /* ── Breakouts ────────────────────────────────────────────────────── */
  const breakout = tools.breakout?.active ? tools.breakout : null;
  const groupOf = useGroupsOf(breakout);
  const myGroup = breakout ? rs?.selfBreakoutGroup ?? groupOf[selfUserId] ?? null : null;
  // Audio isolation is local: each browser only plays the people it should hear.
  const mutedUserIds = new Set<number>();
  if (breakout) {
    for (const t of remoteTiles) {
      if (canModerate) {
        if (breakout.teacherFocusGroup != null && groupOf[t.userId] !== breakout.teacherFocusGroup) mutedUserIds.add(t.userId);
      } else if (t.isTeacher) {
        // The teacher is heard in the group they joined, or by every group while talking to all.
        if (!breakout.teacherBroadcast && (breakout.teacherFocusGroup == null || breakout.teacherFocusGroup !== myGroup)) mutedUserIds.add(t.userId);
      } else if (groupOf[t.userId] !== myGroup) mutedUserIds.add(t.userId);
    }
  }

  /* ── UI state ─────────────────────────────────────────────────────── */
  const [panel, setPanel] = useState<PanelKind | null>(null);
  useEffect(() => {
    if (window.matchMedia("(min-width: 1200px)").matches) setPanel("chat");
  }, []);
  const [view, setView] = useState<"stage" | "board">("stage");
  const [layout, setLayout] = useState<StageLayout>("grid");
  const [selectedUserId, setSelectedUserId] = useState<number | null>(null);
  const [reactOpen, setReactOpen] = useState(false);
  const [moreOpen, setMoreOpen] = useState(false);
  const [ccOn, setCcOn] = useState(false);
  const [modal, setModal] = useState<ModalKind>(null);
  const [pinKind, setPinKind] = useState<PinKind>("word");
  const [pinBusy, setPinBusy] = useState(false);
  const [openLesson, setOpenLesson] = useState<SessionGrammar | null>(null);
  const [agendaSaving, setAgendaSaving] = useState(false);
  const [hiddenSharedId, setHiddenSharedId] = useState<string | null>(null);
  const [dismissed, setDismissed] = useState<Set<string>>(new Set());
  const reactRef = useRef<HTMLSpanElement>(null);
  const moreRef = useRef<HTMLSpanElement>(null);

  useEffect(() => {
    if (!reactOpen && !moreOpen) return;
    function onDown(e: MouseEvent) {
      const t = e.target as Node;
      if (reactOpen && reactRef.current && !reactRef.current.contains(t)) setReactOpen(false);
      if (moreOpen && !isPhone && moreRef.current && !moreRef.current.contains(t)) setMoreOpen(false);
    }
    function onKey(e: KeyboardEvent) {
      if (e.key === "Escape") {
        setReactOpen(false);
        setMoreOpen(false);
      }
    }
    document.addEventListener("mousedown", onDown);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("mousedown", onDown);
      document.removeEventListener("keydown", onKey);
    };
  }, [reactOpen, moreOpen, isPhone]);

  /* ── Phone / browser Back: ask before leaving the class ───────────── */
  const [confirmLeave, setConfirmLeave] = useState(false);
  const backRef = useRef({ canModerate, overlay: false });
  backRef.current = { canModerate, overlay: Boolean(modal || moreOpen || reactOpen || openLesson || confirmLeave || (isPhone && panel)) };
  const guardPushed = useRef(false);
  useEffect(() => {
    if (!admitted || guardPushed.current) return;
    guardPushed.current = true;
    // A same-URL entry on top: Back lands on it (no navigation) and we ask instead of leaving.
    window.history.pushState({ classroomGuard: true }, "", window.location.href);
  }, [admitted]);
  useEffect(() => {
    function onPop() {
      if (leaving.current || !guardPushed.current) return;
      window.history.pushState({ classroomGuard: true }, "", window.location.href);
      // Back first closes whatever is open on top (sheet, menu, dialog), like on other phone apps.
      if (backRef.current.overlay) {
        setModal(null);
        setMoreOpen(false);
        setReactOpen(false);
        setOpenLesson(null);
        setConfirmLeave(false);
        if (window.matchMedia("(max-width: 639px)").matches) setPanel(null);
        return;
      }
      if (backRef.current.canModerate) setModal("leave");
      else setConfirmLeave(true);
    }
    function onBeforeUnload(e: BeforeUnloadEvent) {
      if (leaving.current || !guardPushed.current) return;
      e.preventDefault();
      e.returnValue = "";
    }
    window.addEventListener("popstate", onPop);
    window.addEventListener("beforeunload", onBeforeUnload);
    return () => {
      window.removeEventListener("popstate", onPop);
      window.removeEventListener("beforeunload", onBeforeUnload);
    };
  }, []);

  // New synced media takes the stage; on a phone the side sheet would hide it, so it closes.
  useEffect(() => {
    if (!hub.classroomMediaItem && !hub.sharedLibraryItem) return;
    setView("stage");
    if (isPhone) setPanel(null);
    if (hub.classroomMediaItem) setPersonalFile(null);
  }, [hub.classroomMediaItem?.id, hub.sharedLibraryItem?.id]); // eslint-disable-line react-hooks/exhaustive-deps

  // Unread chat (history loaded on join does not count).
  const msgCount = hub.messages.length;
  const msgCountRef = useRef(msgCount);
  msgCountRef.current = msgCount;
  const [chatSeen, setChatSeen] = useState<number | null>(null);
  useEffect(() => {
    if (!admitted || chatSeen !== null) return;
    const t = window.setTimeout(() => setChatSeen(msgCountRef.current), 1500);
    return () => window.clearTimeout(t);
  }, [admitted, chatSeen]);
  useEffect(() => {
    if (panel === "chat") setChatSeen(msgCount);
  }, [panel, msgCount]);
  const unreadChat = panel === "chat" || chatSeen === null ? 0 : Math.max(0, msgCount - chatSeen);

  // Google Meet–style popup for a new message from someone else while the chat is closed (not for history).
  const [chatPop, setChatPop] = useState<{ id: number; name: string; body: string } | null>(null);
  const lastMsgIdRef = useRef(0);
  useEffect(() => {
    const latest = hub.messages.reduce((m, x) => Math.max(m, x.id), 0);
    const prev = lastMsgIdRef.current;
    lastMsgIdRef.current = Math.max(prev, latest);
    if (chatSeen === null || panel === "chat") return;
    const fresh = hub.messages.filter((m) => m.id > prev && !m.isHidden && !sameUserId(m.userId, selfUserId));
    const m = fresh[fresh.length - 1];
    if (m) setChatPop({ id: m.id, name: m.userName || nameOf[m.userId] || "کاربر", body: m.body });
  }, [hub.messages]); // eslint-disable-line react-hooks/exhaustive-deps
  useEffect(() => {
    if (panel === "chat") setChatPop(null);
  }, [panel]);
  useEffect(() => {
    if (!chatPop) return;
    const t = window.setTimeout(() => setChatPop(null), 6000);
    return () => window.clearTimeout(t);
  }, [chatPop]);

  // Board activity while someone else draws.
  const opsCount = hub.whiteboardOps.length;
  const [opsSeen, setOpsSeen] = useState(0);
  useEffect(() => {
    if (view === "board") setOpsSeen(opsCount);
  }, [view, opsCount]);
  const boardBadge = view !== "board" && opsCount > opsSeen ? "•" : undefined;

  // Live captions: the teacher's speech is recognised in the browser and sent to everyone.
  const captions = useCaptionBroadcast(canModerate && ccOn && admitted, (text, isFinal) => void tools.sendCaption(text, isFinal).catch(() => undefined));

  // Screen share ended from the browser's own "Stop sharing" button.
  const wasSharing = useRef(false);
  useEffect(() => {
    if (wasSharing.current && !webrtc.screenSharing && tools.screenShareUserId === selfUserId) act(tools.setScreenShare(false));
    wasSharing.current = webrtc.screenSharing;
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [webrtc.screenSharing]);

  /* ── Actions ──────────────────────────────────────────────────────── */
  async function toggleMic() {
    if (!canPublishAudio) return;
    const stream = webrtc.localStream ?? (await webrtc.startLocalMedia());
    if (!stream?.getAudioTracks().length) return;
    webrtc.setMicEnabled(!webrtc.micOn);
  }
  async function toggleCam() {
    if (!canPublishVideo) return;
    const stream = webrtc.localStream ?? (await webrtc.startLocalMedia());
    if (!stream?.getVideoTracks().length) return;
    webrtc.setCamEnabled(!webrtc.camOn);
  }
  function cycleOutput() {
    const i = OUTPUT_MODES.indexOf(webrtc.audioOutputMode);
    const next = OUTPUT_MODES[(i + 1) % OUTPUT_MODES.length];
    webrtc.setSpeakerMode(next);
    toast(`خروجی صدا: ${OUTPUT_FA[next]}`);
  }
  const requestAv = () => act(hub.requestMedia(true, true), "درخواست برای استاد فرستاده شد");
  const togglePeerAudio = (userId: number) => act(hub.setMediaPermission(userId, !permission.audio[userId], Boolean(permission.video[userId])));
  const togglePeerVideo = (userId: number) => act(hub.setMediaPermission(userId, Boolean(permission.audio[userId]), !permission.video[userId]));
  function kickPeer(userId: number, connectionId?: string) {
    if (!window.confirm("این نفر از کلاس اخراج شود؟ تا باز کردن قفل ورود نمی‌تواند برگردد.")) return;
    webrtc.removePeer(connectionId ?? "", userId);
    act(hub.kick(userId));
  }
  const spotlight = (userId: number) => act(tools.setSpotlight(tools.spotlightUserId === userId ? null : userId));
  function invite(userId: number) {
    act(hub.setMediaPermission(userId, true, Boolean(permission.video[userId])));
    act(tools.setSpotlight(userId));
    if (hub.handRaisedByUserId[userId]) act(hub.acknowledgeHand(userId));
  }
  async function saveWord(id: number) {
    const r = await run(`LiveSessions/${sessionId}/vocabulary/save?vocabularyItemId=${id}`, "POST", {}, "در واژه‌های من ذخیره شد");
    if (r.ok) tools.markWordSaved([id]);
  }
  async function saveAllWords() {
    const r = await run(`LiveSessions/${sessionId}/vocabulary/save`, "POST", {}, "همهٔ واژه‌ها در واژه‌های من ذخیره شد");
    if (r.ok) tools.markWordSaved(tools.words.map((w) => w.id));
  }
  async function saveGrammar(id: number) {
    const r = await run(`LiveSessions/${sessionId}/grammar/save?grammarItemId=${id}`, "POST", {}, "در گرامر من ذخیره شد");
    if (r.ok) tools.markGrammarSaved([id]);
  }
  async function saveAllGrammar() {
    const r = await run(`LiveSessions/${sessionId}/grammar/save`, "POST", {}, "همهٔ درس‌ها در گرامر من ذخیره شد");
    if (r.ok) tools.markGrammarSaved(tools.grammar.map((g) => g.id));
  }

  /* ── Pin dialog: saved words and grammar first, new ones only when missing ── */
  const openPin = (kind: PinKind) => {
    setPinKind(kind);
    setModal("pin");
  };
  async function pinWith(p: () => Promise<unknown>, ok: string) {
    setPinBusy(true);
    try {
      await p();
      toast(ok);
      setModal(null);
    } catch (e) {
      toast(hubError(e), true);
    } finally {
      setPinBusy(false);
    }
  }
  const pinSavedWord = (w: VocabularyWord) => void pinWith(() => tools.pinBankWord(w.id), `«${w.word}» برای همه سنجاق شد`);
  const pinSavedLesson = (l: GrammarListItem) => void pinWith(() => tools.pinGrammar(l.id), `«${l.title}» برای همه سنجاق شد`);
  async function pinNewWord(f: NewWord) {
    const typed = { languageId: f.languageId, word: f.word.trim(), ipa: f.ipa.trim(), partOfSpeech: f.partOfSpeech.trim(), meaning: f.meaning.trim(), example: f.example.trim() };
    if (!f.saveToBank) return pinWith(() => tools.pinWord(typed), "واژه برای همه سنجاق شد");
    setPinBusy(true);
    const r = await run<{ id: number }>(
      "Vocabulary",
      "POST",
      { languageId: typed.languageId, word: typed.word, meaning: typed.meaning, ipa: typed.ipa || null, partOfSpeech: typed.partOfSpeech || null, example: typed.example || null },
      undefined,
      { silent: true }
    );
    setPinBusy(false);
    if (r.ok && r.data?.id) return pinWith(() => tools.pinBankWord(r.data!.id), "واژه در فهرست ذخیره و برای همه سنجاق شد");
    // Already in the list (added meanwhile): pin it as typed; other errors keep the dialog open.
    if (r.status === 409) return pinWith(() => tools.pinWord(typed), "این واژه از قبل در فهرست بود؛ همان‌طور که نوشتید سنجاق شد");
    toast(r.error ?? "ذخیرهٔ واژه ممکن نشد.", true);
  }
  async function pinNewLesson(g: NewGrammar) {
    setPinBusy(true);
    const base = lessonSlug(g.title);
    const suffix = Date.now().toString(36);
    const body = (slug: string) => ({
      title: g.title.trim(),
      slug,
      summary: g.summary.trim(),
      level: g.level,
      languageId: g.languageId,
      contentHtml: null,
      contentMd: g.contentMd.trim() || null,
      pdfPath: null,
      isPublished: false,
    });
    // A clean slug first; if it is taken, the same with a short suffix.
    let r = await run<{ id: number }>("Grammar", "POST", body(base || `grammar-${suffix}`), undefined, { silent: Boolean(base) });
    if (!r.ok && base) r = await run<{ id: number }>("Grammar", "POST", body(`${base}-${suffix}`));
    setPinBusy(false);
    if (r.ok && r.data?.id) await pinWith(() => tools.pinGrammar(r.data!.id), "درس به‌صورت پیش‌نویس ذخیره و برای همه سنجاق شد");
  }
  async function saveAgenda(topic: string, steps: Array<{ title: string; minutes: number }>) {
    setAgendaSaving(true);
    const r = await run<SessionAgenda>(`LiveSessions/${sessionId}/agenda`, "PUT", { topic, steps }, "برنامهٔ جلسه ذخیره شد");
    setAgendaSaving(false);
    if (r.ok) {
      if (r.data) tools.setAgendaLocal(r.data);
      setModal(null);
    }
  }
  async function toggleScreen() {
    if (webrtc.screenSharing) {
      await webrtc.stopScreenShare();
      act(tools.setScreenShare(false));
      return;
    }
    if (await webrtc.startScreenShare()) act(tools.setScreenShare(true));
  }
  const recStatus = rs?.recordingStatus ?? "None";
  // Room-wide: everyone sees that the class is being recorded.
  const recording = recStatus === "Pending";
  const selfRecording = recorder.phase === "recording" || recorder.phase === "stopping";
  // Recordings__Mode=off on the server: the button stays visible but disabled, with the reason.
  const recordingOff = (rs?.recordingMode ?? "off") === "off";
  function toggleRecording() {
    if (recordingOff && !selfRecording) {
      toast(RECORDING_OFF_NOTE, true);
      return;
    }
    if (recorder.phase === "recording") {
      void recorder.stop().then((saved) => saved && toast("ضبط ذخیره شد؛ در «ضبط کلاس‌ها» در پنل در دسترس است."));
      return;
    }
    if (recorder.phase !== "idle") return;
    if (!classRecordingSupported()) {
      toast("ضبط کلاس فقط در Chrome یا Edge روی کامپیوتر ممکن است.", true);
      return;
    }
    // Straight from the click: the browser asks which tab to record ("this tab" is offered first).
    void recorder.start().then((ok) => ok && toast("ضبط شروع شد؛ صفحهٔ کلاس با صدای همه ضبط می‌شود."));
  }
  /**
   * Audio/video the server could not convert would fail on some students' phones: it is not put in front of
   * the class at all, and only the teacher hears why. Files still being converted are fine (students see
   * "being prepared" until the copy is ready, then it plays from where the class is).
   */
  function playsEverywhere(item: { mediaType?: string; playbackStatus?: string }) {
    if ((item.mediaType === "audio" || item.mediaType === "video") && item.playbackStatus === "Failed") {
      toast("این فایل برای پخش روی همهٔ دستگاه‌ها آماده نشد و ممکن است روی گوشی بعضی زبان‌آموزان پخش نشود؛ آن را با فرمت MP4 یا MP3 دوباره بارگذاری کنید.", true);
      return false;
    }
    return true;
  }
  function toggleCaptions() {
    if (!ccOn && canModerate && !captionsSupported()) {
      toast("مرورگر شما زیرنویس زنده را پشتیبانی نمی‌کند (Chrome یا Edge را امتحان کنید).", true);
      return;
    }
    if (!ccOn && canModerate) toast("زیرنویس روشن شد؛ صحبت شما به متن انگلیسی برای کلاس نمایش داده می‌شود.");
    setCcOn((v) => !v);
  }
  async function voiceAll(on: boolean) {
    try {
      await tools.setTeacherBreakoutBroadcast(on);
      // Talking to everyone needs the mic: turn it on if it was muted.
      if (on && !webrtc.micOn) await toggleMic();
      toast(on ? "همهٔ گروه‌ها صدای شما را می‌شنوند" : "صحبت با همهٔ گروه‌ها تمام شد");
    } catch (e) {
      toast(hubError(e), true);
    }
  }
  function endBreakout() {
    if (window.confirm("گروه‌ها تمام شوند و همه به کلاس اصلی برگردند؟")) act(tools.endBreakout());
  }
  const togglePanel = (k: PanelKind) => setPanel((p) => (p === k ? null : k));

  /* ── Derived labels ───────────────────────────────────────────────── */
  const participantCount = rs?.participantCount ?? displayRemotes.length + 1;
  const maxParticipants = rs?.maxParticipants ?? 10;
  const roomFull = isRoomFull(participantCount, maxParticipants);
  const occupancy = formatRoomOccupancyFa(participantCount, maxParticipants);
  const waiting = rs?.waitingParticipants ?? [];
  const pendingAv = Object.values(hub.avRequestByUserId ?? {}).filter((r) => (r.audio || r.video) && r.userId > 0 && !sameUserId(r.userId, selfUserId));
  const peopleBadge = canModerate ? waiting.length + pendingAv.length + remoteTiles.filter((t) => t.handRaised).length : 0;
  const title = lobby ? `${lobby.classTitle}${lobby.level ? ` · ${lobby.level}` : ""}` : "کلاس زنده";
  const sub = lobby
    ? [lobby.courseName, lobby.sequenceNo ? (lobby.totalSessions ? `جلسهٔ ${fa(lobby.sequenceNo)} از ${fa(lobby.totalSessions)}` : `جلسهٔ ${fa(lobby.sequenceNo)}`) : null].filter(Boolean).join(" · ")
    : rs?.roomCode
      ? `کد ${rs.roomCode}`
      : "";
  const agenda = tools.agenda ?? lobby?.agenda ?? null;
  const connText =
    hub.status === "connected"
      ? webrtc.hasIceFailure
        ? "متصل · اتصال ضعیف"
        : net === "good"
          ? "متصل · اتصال عالی"
          : net === "fair"
            ? "متصل · اتصال متوسط"
            : net === "poor"
              ? "متصل · اتصال ضعیف"
              : "متصل"
      : hub.status === "connecting"
        ? "در حال اتصال…"
        : hub.status === "reconnecting"
          ? "اتصال دوباره…"
          : hub.status === "error"
            ? "خطا در اتصال"
            : "قطع";
  const connTone = hub.status === "error" || hub.status === "disconnected" ? "bad" : hub.status !== "connected" || webrtc.hasIceFailure || net === "poor" ? "warn" : "";

  if (rs?.awaitingAdmission) {
    return <WaitingRoom title={title} sub={sub} name={myName} micReady={Boolean(ready.mediaStream)} onRecheck={onRecheck} onLeave={() => void leave()} />;
  }

  /* ── Notices on top of the stage ──────────────────────────────────── */
  const notices: Array<{ id: string; tone: "bad" | "warn" | "info"; text: string; action?: ReactNode }> = [];
  const reconnectBtn = (
    <button type="button" className="lnk xs" onClick={hub.reconnect}>
      اتصال دوباره
    </button>
  );
  if (hub.errorMessage) notices.push({ id: "hub", tone: "bad", text: hub.errorMessage, action: reconnectBtn });
  else if (hub.status === "disconnected")
    notices.push({ id: "hub", tone: "bad", text: "اتصال به کلاس قطع شد؛ خودکار دوباره وصل می‌شویم.", action: reconnectBtn });
  if (webrtc.mediaError)
    notices.push({
      id: "media",
      tone: "bad",
      text: webrtc.mediaError,
      action:
        canPublishAudio || canPublishVideo ? (
          <button type="button" className="lnk xs" onClick={() => void webrtc.startLocalMedia()}>
            تلاش دوباره
          </button>
        ) : null,
    });
  if (webrtc.hasIceFailure) notices.push({ id: "ice", tone: "bad", text: "اتصال صدا و تصویر با یک یا چند نفر قطع ماند. اینترنت یا VPN را بررسی کنید." });
  else if (webrtc.isRecoveringAv) notices.push({ id: "recover", tone: "warn", text: "قطع کوتاه شبکه — در حال بازیابی صدا و تصویر…" });
  if (webrtc.usingSimulatedMedia) notices.push({ id: "sim", tone: "warn", text: "بدون دستگاه واقعی وارد شده‌اید؛ دیگران تصویر آزمایشی شما را می‌بینند." });
  if (recorder.error) notices.push({ id: `rec-${recorder.error}`, tone: "warn", text: recorder.error });
  else if (recStatus === "Failed" && canModerate) notices.push({ id: "recfail", tone: "warn", text: "ضبط قبلی ناموفق بود؛ چیزی ذخیره نشد." });
  if (roomFull && canModerate) notices.push({ id: "full", tone: "warn", text: `ظرفیت اتاق تکمیل است (${occupancy}). نفر جدید نمی‌تواند وارد شود.` });
  if (needsAv && !breakout)
    notices.push({
      id: avRequested ? "av-wait" : "av-ask",
      tone: "info",
      text: avRequested
        ? "درخواست صدا و تصویر فرستاده شد — منتظر تأیید استاد بمانید."
        : `استاد ${!canPublishAudio && !canPublishVideo ? "میکروفون و دوربین" : !canPublishAudio ? "میکروفون" : "دوربین"} شما را بسته است؛ برای روشن کردن دوباره از استاد اجازه بگیرید.`,
      action: avRequested ? null : (
        <button type="button" className="lnk xs" onClick={requestAv}>
          درخواست اجازه
        </button>
      ),
    });
  if (webrtc.speakerHint) notices.push({ id: "spk", tone: "info", text: webrtc.speakerHint });
  if (captions.error) notices.push({ id: "cc", tone: "warn", text: captions.error });
  const visibleNotices = notices.filter((n) => !dismissed.has(n.id));

  /* ── Stage ────────────────────────────────────────────────────────── */
  const localSharing = webrtc.screenSharing && Boolean(webrtc.screenStream);
  const sharer = !localSharing && tools.screenShareUserId ? remoteTiles.find((t) => t.userId === tools.screenShareUserId) : null;
  const screenTile: TileModel | null = localSharing
    ? { ...localTile, key: "screen-local", stream: webrtc.screenStream ?? undefined, screen: true }
    : sharer
      ? { ...sharer, key: `screen-${sharer.key}`, screen: true }
      : null;

  let focus: ReactNode = null;
  if (view === "board") {
    focus = (
      <Board
        canEdit={admitted}
        canClear={canModerate}
        remoteOps={hub.whiteboardOps}
        onBroadcast={(payload) => void hub.broadcastWhiteboard(payload)}
        onClear={() => void hub.clearWhiteboard()}
        toolbarEnd={
          <button type="button" className="btn sec sm" onClick={() => setView("stage")}>
            <Icon name="x" size="s" />
            بستن وایت‌برد
          </button>
        }
      />
    );
  } else if (hub.classroomMediaItem) {
    focus = (
      <SyncedMedia
        item={hub.classroomMediaItem}
        canControl={canModerate}
        synchronized
        playback={hub.classroomMediaPlayback}
        audioSinkId={webrtc.audioSinkId}
        audioOutputMode={webrtc.audioOutputMode}
        onPlaybackChange={(a, pos) => void hub.setClassroomMediaPlaybackState(a, pos)}
        onClose={canModerate ? () => void hub.stopClassroomMedia() : undefined}
        serverStream={webrtc.serverMediaStream ?? null}
        closeLabel="توقف برای همه"
      />
    );
  } else if (hub.sharedLibraryItem && hiddenSharedId !== hub.sharedLibraryItem.id) {
    const item = hub.sharedLibraryItem;
    focus = (
      <SyncedMedia
        item={item}
        canControl={canModerate}
        synchronized={false}
        playback={hub.libraryPlayback}
        audioSinkId={webrtc.audioSinkId}
        audioOutputMode={webrtc.audioOutputMode}
        onPlaybackChange={(a, pos) => void hub.setLibraryPlaybackState(a, pos)}
        onClose={canModerate ? () => void hub.clearSharedLibrary() : () => setHiddenSharedId(item.id)}
        closeLabel={canModerate ? "پایان نمایش" : "بستن"}
      />
    );
  }

  const tileProps = {
    speaking,
    talkPct,
    lowTalk,
    canModerate,
    selectedUserId,
    mutedUserIds,
    audioSinkId: webrtc.audioSinkId,
    audioOutputMode: webrtc.audioOutputMode,
    onSelect: (id: number) => setSelectedUserId((c) => (c === id ? null : id)),
    onToggleAudio: togglePeerAudio,
    onToggleVideo: togglePeerVideo,
    onKick: kickPeer,
    onAckHand: (id: number) => act(hub.acknowledgeHand(id)),
    onSpotlight: canModerate ? spotlight : undefined,
  };

  let stage: ReactNode;
  if (breakout && canModerate) {
    const focusGroup = breakout.teacherFocusGroup ?? null;
    stage = (
      <div className="flex flex-col gap-2" style={{ flex: 1, minHeight: 0 }}>
        <BreakoutTeacherBar
          breakout={breakout}
          onExtend={() => act(tools.extendBreakout(2), "۲ دقیقه اضافه شد")}
          onBroadcast={(t) => act(tools.broadcastToBreakouts(t), "پیام برای همهٔ گروه‌ها رفت")}
          onVoiceAll={(on) => void voiceAll(on)}
          onEnd={endBreakout}
        />
        {breakout.teacherBroadcast ? (
          <div className="flex items-center gap-2 flex-wrap" role="status" style={{ background: "var(--hand)", color: "#2A1E00", borderRadius: 12, padding: "8px 14px" }}>
            <Icon name="megaphone" size="s" />
            <b>همهٔ گروه‌ها صدای شما را می‌شنوند</b>
            <span className="sm">گروه‌ها همچنان فقط صدای خودشان را دارند؛ شما صدای همه را می‌شنوید.</span>
            <button type="button" className="btn sm sec ms-auto" onClick={() => void voiceAll(false)}>
              پایان صحبت با همه
            </button>
          </div>
        ) : null}
        {focusGroup != null ? (
          <div className="flex items-center gap-2 flex-wrap" style={{ background: "var(--teal-l)", color: "#05211D", borderRadius: 12, padding: "8px 14px" }}>
            <b>شما در گروه {fa(focusGroup)} هستید</b>
            <span className="sm">فقط صدای این گروه را می‌شنوید و فقط آن‌ها صدای شما را می‌شنوند.</span>
            <button type="button" className="btn sm sec ms-auto" onClick={() => act(tools.setTeacherBreakoutFocus(null))}>
              بازگشت به همهٔ گروه‌ها
            </button>
          </div>
        ) : null}
        <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3" style={{ flex: 1, minHeight: 0, overflow: "auto", gap: 12, alignContent: "start" }}>
          {breakout.groups.map((g) => {
            const help = breakout.helpGroups.includes(g.group);
            const focused = focusGroup === g.group;
            const members = remoteTiles.filter((t) => g.userIds.includes(t.userId));
            const talking = members.find((t) => speaking[t.key]);
            return (
              <div key={g.group} className="flex flex-col gap-2" style={{ background: "var(--tile)", borderRadius: 16, padding: 12, border: `2px solid ${help ? "var(--hand)" : focused ? "var(--teal-l)" : "transparent"}` }}>
                <div className="flex items-center gap-3 justify-between">
                  <b>گروه {fa(g.group)}</b>
                  {help ? (
                    <span className="pill" style={{ background: "var(--hand)", color: "#2A1E00" }}>
                      <Icon name="hand" size="s" />
                      کمک می‌خواهند
                    </span>
                  ) : talking ? (
                    <span className="xs flex items-center gap-1" style={{ color: "var(--smuted)" }}>
                      <Icon name="vol" size="s" />
                      {talking.name.split(" ")[0]} در حال صحبت
                    </span>
                  ) : (
                    <span className="xs" style={{ color: "var(--smuted)" }}>{fa(g.userIds.length)} نفر</span>
                  )}
                </div>
                <div style={{ display: "grid", gridTemplateColumns: `repeat(${members.length > 2 ? 3 : 2},minmax(0,1fr))`, gap: 6 }}>
                  {members.map((t) => (
                    <Tile key={t.key} p={t} small speaking={speaking[t.key]} audioMuted={mutedUserIds.has(t.userId)} audioSinkId={webrtc.audioSinkId} audioOutputMode={webrtc.audioOutputMode} style={{ aspectRatio: "1" }} />
                  ))}
                  {members.length === 0 ? <span className="xs" style={{ color: "var(--smuted)" }}>هنوز کسی از این گروه وصل نیست.</span> : null}
                </div>
                <button
                  type="button"
                  className="btn sm onnavy block"
                  onClick={() => {
                    act(tools.setTeacherBreakoutFocus(focused ? null : g.group));
                    if (help && !focused) act(tools.clearBreakoutHelp(g.group));
                  }}
                >
                  <Icon name="door" size="s" />
                  {focused ? "خروج از گروه" : "ورود به گروه"}
                </button>
              </div>
            );
          })}
        </div>
        <div className="d-only" style={{ maxWidth: 520 }}>
          <BreakoutTask breakout={breakout} />
        </div>
      </div>
    );
  } else if (breakout) {
    const teacherWithUs = breakout.teacherBroadcast || (breakout.teacherFocusGroup != null && breakout.teacherFocusGroup === myGroup);
    const groupTiles = [
      ...(teacherTile && teacherWithUs ? [teacherTile] : []),
      localTile,
      ...remoteTiles.filter((t) => !t.isTeacher && myGroup != null && groupOf[t.userId] === myGroup),
    ];
    const mates = groupTiles.filter((t) => !t.isLocal && !t.isTeacher).map((t) => t.name);
    stage = (
      <div className="flex flex-col gap-2" style={{ flex: 1, minHeight: 0, overflow: "auto" }}>
        <BreakoutStudentBanner breakout={breakout} group={myGroup} mates={mates} teacherName={teacherTile?.name ?? lobby?.teacherName ?? "استاد"} onCallTeacher={() => act(tools.callTeacher())} />
        <div className="gal" style={{ ["--gc" as string]: groupTiles.length <= 1 ? 1 : 2, minHeight: isPhone ? 320 : 0 }}>
          {groupTiles.map((t) => (
            <Tile key={t.key} p={t} speaking={speaking[t.key]} audioMuted={mutedUserIds.has(t.userId)} audioSinkId={webrtc.audioSinkId} audioOutputMode={webrtc.audioOutputMode} />
          ))}
        </div>
      </div>
    );
  } else {
    stage = (
      <Stage
        {...tileProps}
        tiles={tiles}
        layout={tools.spotlightUserId ? "speaker" : layout}
        isPhone={isPhone}
        focus={focus}
        focusUserId={selectedUserId ?? tools.spotlightUserId ?? lastSpeaker}
        screenTile={screenTile}
      />
    );
  }

  /* ── Side panel ───────────────────────────────────────────────────── */
  const people: PersonRow[] = tiles.map((t) => ({
    userId: t.userId,
    connectionId: t.connectionId,
    name: t.name,
    isTeacher: t.isTeacher,
    isSelf: t.isLocal,
    handRaised: Boolean(t.handRaised),
    hasAudio: t.hasAudio,
    hasVideo: t.hasVideo,
    micOn: !t.micOff,
    requested: Boolean(t.requestedAv),
    group: breakout ? groupOf[t.userId] ?? null : null,
  }));
  const panelBody =
    panel === "chat" ? (
      <ChatTab
        messages={hub.messages}
        words={tools.words}
        grammar={tools.grammar}
        reactions={tools.reactions}
        teacherUserId={teacherUserId}
        selfUserId={selfUserId}
        canModerate={canModerate}
        disabled={hub.status !== "connected" || !admitted}
        onSend={hub.sendChat}
        onHide={(id) => void hub.hideChatMessage(id)}
        onDelete={(id) => void hub.deleteChatMessage(id)}
        onSaveWord={(id) => void saveWord(id)}
        onSaveGrammar={(id) => void saveGrammar(id)}
        onOpenGrammar={setOpenLesson}
        onPin={() => openPin(pinKind)}
      />
    ) : panel === "people" ? (
      <PeopleTab
        people={people}
        canModerate={canModerate}
        roomState={rs}
        talkSeconds={tools.talkSeconds}
        waiting={waiting}
        avRequests={pendingAv}
        onMuteAll={() => act(hub.muteAll(), "میکروفون همه بسته شد")}
        onLock={(locked) => act(locked ? hub.setLockJoin(true) : hub.unlockJoin())}
        onWaitingRoom={(on) => act(hub.setWaitingRoom(on))}
        onAdmit={(id) => act(hub.admitWaiting(id))}
        onDeny={(id) => act(hub.denyWaiting(id))}
        onAdmitAll={() => waiting.forEach((w) => act(hub.admitWaiting(w.userId)))}
        onAckHand={(id) => act(hub.acknowledgeHand(id))}
        onToggleAudio={togglePeerAudio}
        onToggleVideo={togglePeerVideo}
        onGrant={(id, ok) => act(hub.setMediaPermission(id, ok, ok))}
        onKick={kickPeer}
        onInvite={invite}
        onSpotlight={spotlight}
        onRequestAv={requestAv}
        avRequested={avRequested}
        needsAv={needsAv}
      />
    ) : panel === "words" ? (
      <WordsTab words={tools.words} canModerate={canModerate} onSave={(id) => void saveWord(id)} onSaveAll={() => void saveAllWords()} onUnpin={(id) => act(tools.unpinWord(id))} onAdd={() => openPin("word")} />
    ) : panel === "grammar" ? (
      <GrammarTab
        items={tools.grammar}
        canModerate={canModerate}
        onOpen={setOpenLesson}
        onSave={(id) => void saveGrammar(id)}
        onSaveAll={() => void saveAllGrammar()}
        onUnpin={(id) => act(tools.unpinGrammar(id))}
        onAdd={() => openPin("grammar")}
      />
    ) : panel === "files" ? (
      <FilesTab
        items={sessionFiles}
        canModerate={canModerate}
        activeId={hub.classroomMediaItem?.id ?? hub.sharedLibraryItem?.id ?? null}
        activeSynced={Boolean(hub.classroomMediaItem)}
        personal={
          personalShown ? (
            <PersonalPlayer
              key={personalShown.id}
              item={personalShown}
              audioSinkId={webrtc.audioSinkId}
              muted={webrtc.audioOutputMode === "muted"}
              onClose={() => setPersonalFile(null)}
            />
          ) : null
        }
        onPlayForAll={(item) => {
          if (!playsEverywhere(item)) return;
          setPersonalFile(null);
          act(hub.startClassroomMedia(item));
        }}
        onGiveToAll={(item) => playsEverywhere(item) && act(hub.shareLibrary(item))}
        onPlayForMe={(item) => setPersonalFile(item)}
        onStop={() => act(hub.classroomMediaItem ? hub.stopClassroomMedia() : hub.clearSharedLibrary())}
        onDelete={(item) => {
          setFileToDelete(item);
          setModal("deleteFile");
        }}
        onUpload={(f) => void upload(f)}
        upload={uploadState ? { name: uploadState.name, percent: uploadState.total ? (uploadState.sent / uploadState.total) * 100 : 0 } : null}
        uploadError={uploadError}
        onCancelUpload={() => abortUpload.current?.()}
        onDismissError={() => setUploadError(null)}
      />
    ) : null;
  const sidePanel = panel ? (
    <SidePanel kind={panel} onKind={setPanel} onClose={() => setPanel(null)} counts={{ chat: unreadChat || undefined, people: participantCount, words: tools.words.length || undefined, grammar: tools.grammar.length || undefined }}>
      {panelBody}
    </SidePanel>
  ) : null;

  /* ── More menu ────────────────────────────────────────────────────── */
  /** `off`: shown greyed out with `note` as its tooltip; a tap still runs onClick, which explains why. */
  type MoreItem = { icon: IconName; text: string; onClick: () => void; active?: boolean; danger?: boolean; off?: boolean; note?: string };
  const more: MoreItem[] = [];
  if (isPhone) {
    more.push({ icon: "users", text: "افراد", onClick: () => setPanel("people"), active: panel === "people" });
    more.push({ icon: "words", text: "واژه‌ها", onClick: () => setPanel("words"), active: panel === "words" });
    more.push({ icon: "note", text: "گرامر", onClick: () => setPanel("grammar"), active: panel === "grammar" });
    more.push({ icon: "board", text: view === "board" ? "بستن وایت‌برد" : "وایت‌برد", onClick: () => setView((v) => (v === "board" ? "stage" : "board")), active: view === "board" });
    more.push({ icon: "cc", text: ccOn ? "زیرنویس روشن" : "زیرنویس", onClick: toggleCaptions, active: ccOn });
    more.push({ icon: OUTPUT_ICON[webrtc.audioOutputMode], text: "خروجی صدا", onClick: cycleOutput });
  }
  more.push({ icon: "folder", text: "فایل‌ها", onClick: () => setPanel("files"), active: panel === "files" });
  if (!isPhone && !breakout) more.push({ icon: layout === "grid" ? "spk" : "grid", text: layout === "grid" ? "نمای سخنران" : "نمای گالری", onClick: () => setLayout((l) => (l === "grid" ? "speaker" : "grid")) });
  if (canModerate) {
    more.push({ icon: "list", text: "برنامهٔ جلسه", onClick: () => setModal("agenda") });
    more.push({ icon: "poll", text: tools.poll?.open ? "نظرسنجی در جریان است" : "نظرسنجی سریع", onClick: () => setModal("poll"), active: Boolean(tools.poll?.open) });
    more.push({ icon: "timer", text: tools.timer ? "توقف زمان‌سنج" : "زمان‌سنج", onClick: () => (tools.timer ? act(tools.stopTimer()) : setModal("timer")), active: Boolean(tools.timer) });
    more.push({ icon: "bookmark", text: "سنجاق واژه یا گرامر", onClick: () => openPin(pinKind) });
    if (!isPhone) more.push({ icon: "share", text: webrtc.screenSharing ? "توقف اشتراک صفحه" : "اشتراک صفحه", onClick: () => void toggleScreen(), active: webrtc.screenSharing });
    if (tools.spotlightUserId) more.push({ icon: "spotlight", text: "لغو نمایش برای همه", onClick: () => act(tools.setSpotlight(null)), active: true });
    more.push({
      icon: "rec",
      text: recorder.phase === "stopping" ? "در حال ذخیرهٔ ضبط…" : selfRecording ? "توقف ضبط" : "ضبط جلسه",
      onClick: toggleRecording,
      active: selfRecording,
      off: recordingOff && !selfRecording,
      note: recordingOff && !selfRecording ? RECORDING_OFF_NOTE : undefined,
    });
    more.push({ icon: "micOff", text: "بی‌صدا کردن همه", onClick: () => act(hub.muteAll(), "میکروفون همه بسته شد") });
    more.push({ icon: "door", text: rs?.waitingRoomEnabled ? "اتاق انتظار روشن" : "اتاق انتظار", onClick: () => act(hub.setWaitingRoom(!rs?.waitingRoomEnabled)), active: Boolean(rs?.waitingRoomEnabled) });
    more.push({ icon: rs?.lockJoin ? "lock" : "unlock", text: rs?.lockJoin ? "ورود قفل است" : "قفل ورود", onClick: () => act(rs?.lockJoin ? hub.unlockJoin() : hub.setLockJoin(true)), active: Boolean(rs?.lockJoin) });
    more.push({ icon: "link", text: "لینک عمومی کلاس", onClick: () => setModal("link") });
  }
  const runMore = (fn: () => void) => () => {
    setMoreOpen(false);
    fn();
  };

  /* ── Control bar pieces ───────────────────────────────────────────── */
  const micBtn = canPublishAudio ? (
    <CB icon={webrtc.micOn ? "mic" : "micOff"} label={webrtc.micOn ? "قطع میکروفون" : "وصل میکروفون"} text={webrtc.micOn ? "میکروفون" : "میکروفون بسته"} tone={webrtc.micOn ? undefined : "off"} pressed={!webrtc.micOn} onClick={() => void toggleMic()} />
  ) : (
    <CB icon="micOff" label={avRequested ? "منتظر تأیید استاد" : "استاد میکروفون شما را بسته است؛ درخواست اجازه"} text={avRequested ? "در انتظار" : "اجازهٔ صحبت"} tone="off" disabled={avRequested || !admitted} onClick={requestAv} />
  );
  const camBtn = canPublishVideo ? (
    <CB icon={webrtc.camOn ? "video" : "videoOff"} label={webrtc.camOn ? "قطع دوربین" : "وصل دوربین"} text="دوربین" tone={webrtc.camOn ? undefined : "off"} pressed={!webrtc.camOn} onClick={() => void toggleCam()} />
  ) : (
    <CB icon="videoOff" label={avRequested ? "منتظر تأیید استاد" : "استاد دوربین شما را بسته است؛ درخواست اجازه"} text="دوربین" tone="off" disabled={avRequested || !admitted} onClick={requestAv} />
  );
  const outputBtn = <CB icon={OUTPUT_ICON[webrtc.audioOutputMode]} label={`خروجی صدا: ${OUTPUT_FA[webrtc.audioOutputMode]}. برای تغییر بزنید`} text="بلندگو" tone={webrtc.audioOutputMode === "muted" ? "off" : undefined} onClick={cycleOutput} />;
  const handBtn = <CB icon="hand" label={handUp ? "پایین آوردن دست" : "بالا بردن دست"} text="دست" tone={handUp ? "hand" : undefined} pressed={handUp} disabled={!admitted} onClick={() => act(handUp ? hub.lowerHand() : hub.raiseHand())} />;
  const groupsBtn = canModerate ? (
    <CB icon="split" label={breakout ? "پایان گروه‌های کوچک" : "گروه‌های کوچک"} text="گروه‌ها" tone={breakout ? "act" : undefined} pressed={Boolean(breakout)} onClick={() => (breakout ? endBreakout() : setModal("breakout"))} />
  ) : null;
  const chatBtn = <CB icon="chat" label="گفتگو" text="گفتگو" tone={panel === "chat" ? "act" : undefined} pressed={panel === "chat"} badge={unreadChat ? fa(unreadChat) : undefined} onClick={() => togglePanel("chat")} />;
  const reactBtn = (
    <span ref={reactRef} style={{ position: "relative" }}>
      <CB icon="smile" label="واکنش" text="واکنش" tone={reactOpen ? "act" : undefined} pressed={reactOpen} disabled={!admitted} onClick={() => setReactOpen((o) => !o)} />
      {reactOpen ? (
        <div className="pop" role="menu" aria-label="واکنش‌ها">
          {REACTIONS.map((k) => (
            <button key={k} type="button" role="menuitem" onClick={() => { setReactOpen(false); act(tools.sendReaction(k)); }}>
              <Icon name={REACTION_FA[k][1]} size="s" />
              {REACTION_FA[k][0]}
            </button>
          ))}
        </div>
      ) : null}
    </span>
  );
  const moreBtn = (
    <span ref={moreRef} style={{ position: "relative" }}>
      <CB icon="more" label={moreOpen ? "بستن منو" : "ابزارهای بیشتر"} text="بیشتر" tone={moreOpen ? "act" : undefined} pressed={moreOpen} onClick={() => setMoreOpen((o) => !o)} />
      {moreOpen && !isPhone ? (
        <div className="pop" role="menu" aria-label="ابزارهای بیشتر" style={{ flexDirection: "column", alignItems: "stretch", maxHeight: "60dvh", overflow: "auto", minWidth: 220 }}>
          {more.map((m) => (
            <button
              key={m.text}
              type="button"
              role="menuitem"
              aria-disabled={m.off || undefined}
              title={m.note}
              onClick={runMore(m.onClick)}
              style={m.active ? { background: "var(--teal-1)", color: "var(--teal-7)" } : m.off ? { opacity: 0.5 } : undefined}
            >
              <Icon name={m.icon} size="s" />
              {m.text}
            </button>
          ))}
        </div>
      ) : null}
    </span>
  );
  const leaveBtn = isPhone ? (
    <button type="button" className="cb" aria-label="ترک کلاس" onClick={() => (canModerate ? setModal("leave") : void leave())}>
      <span className="k" style={{ background: "var(--live)", color: "#fff" }}>
        <Icon name="phone" />
      </span>
      <span className="lb">خروج</span>
    </button>
  ) : (
    <button type="button" className="leave" aria-label="ترک کلاس" onClick={() => (canModerate ? setModal("leave") : void leave())}>
      <Icon name="phone" />
      <span className="dt-only">ترک کلاس</span>
    </button>
  );

  return (
    <div className="room">
      <header className="rtop">
        <div className="rtitle">
          <b>{title}</b>
          {sub ? <span>{sub}</span> : null}
        </div>
        {lobby?.startedAt ? <Elapsed since={lobby.startedAt} /> : null}
        {!isPhone ? <AgendaBar agenda={agenda} canControl={canModerate} onStep={(i) => act(tools.setAgendaStep(i))} onEdit={() => setModal("agenda")} /> : null}
        <span className="ms-auto" />
        {selfRecording && recorder.startedAt ? (
          <button type="button" className={cx("rchip bad", isPhone && "solo")} onClick={toggleRecording} title="توقف ضبط" aria-label="در حال ضبط؛ برای توقف بزنید">
            <Icon name="rec" />
            {/* Phone top bar has no room for a second clock next to the class timer. */}
            {!isPhone ? <RecClock since={recorder.startedAt} /> : null}
            {recorder.phase === "stopping" ? <span className="dt-only">ذخیره…</span> : null}
          </button>
        ) : recording ? (
          <span className={cx("rchip bad", isPhone && "solo")} title="این کلاس ضبط می‌شود">
            <Icon name="rec" />
            <span className="dt-only">در حال ضبط</span>
          </span>
        ) : null}
        {!isPhone || hub.status !== "connected" ? (
          <span className={cx("rchip", connTone)} role="status">
            <Icon name="signal" />
            {connText}
          </span>
        ) : null}
        {canModerate && waiting.length ? (
          <button type="button" className="rchip warn" onClick={() => setPanel("people")}>
            <Icon name="door" />
            {fa(waiting.length)} در انتظار
          </button>
        ) : null}
        {!isPhone ? (
          <span className={cx("rchip", roomFull && "warn")} title={roomFull ? "ظرفیت اتاق تکمیل است" : `ظرفیت اتاق: حداکثر ${fa(maxParticipants)} نفر`}>
            <Icon name="users" />
            <span className="tabular-nums">{occupancy}</span>
          </span>
        ) : (
          <button type="button" className="cb" aria-label={`خروجی صدا: ${OUTPUT_FA[webrtc.audioOutputMode]}`} onClick={cycleOutput}>
            <span className="k" style={{ width: 40, height: 40 }}>
              <Icon name={OUTPUT_ICON[webrtc.audioOutputMode]} size="s" />
            </span>
          </button>
        )}
      </header>

      <div className="rmain">
        <div className="stage">
          {stage}
          {tools.timer ? <TimerChip timer={tools.timer} canControl={canModerate} onStop={() => act(tools.stopTimer())} /> : null}
          {visibleNotices.length ? (
            <div style={{ position: "absolute", top: tools.timer ? 56 : 8, insetInline: 8, zIndex: 7, display: "flex", flexDirection: "column", alignItems: "center", gap: 6, pointerEvents: "none" }}>
              {visibleNotices.map((n) => (
                <div key={n.id} className={cx("rchip", n.tone === "bad" && "bad", n.tone === "warn" && "warn")} role={n.tone === "bad" ? "alert" : "status"} style={{ pointerEvents: "auto", height: "auto", minHeight: 34, whiteSpace: "normal", padding: "6px 10px 6px 12px", maxWidth: "min(640px,100%)", background: n.tone === "info" ? "rgba(5,12,20,.82)" : undefined }}>
                  <Icon name={n.tone === "info" ? "info" : "alert"} />
                  <span className="sm" style={{ fontWeight: 600 }}>{n.text}</span>
                  {n.action}
                  <button type="button" aria-label="بستن پیام" onClick={() => setDismissed((d) => new Set(d).add(n.id))} style={{ display: "grid", placeItems: "center", opacity: 0.8 }}>
                    <Icon name="x" size="s" />
                  </button>
                </div>
              ))}
            </div>
          ) : null}
          {canModerate && pendingAv.length && panel !== "people" ? (
            <div className="card s flex flex-col gap-2" data-testid="av-request-float" style={{ position: "absolute", top: 8, insetInlineEnd: 8, zIndex: 8, width: "min(340px,calc(100% - 16px))", color: "var(--text)" }}>
              <b className="sm">درخواست صدا و تصویر ({fa(pendingAv.length)})</b>
              {pendingAv.slice(0, 3).map((req) => (
                <div key={req.userId} className="flex items-center gap-2">
                  <span className="sm min-w-0 flex-1" style={{ minWidth: 0, overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" }}>
                    {req.fullName || nameOf[req.userId] || `کاربر ${fa(req.userId)}`}
                  </span>
                  <button type="button" className="btn pri xs" onClick={() => act(hub.setMediaPermission(req.userId, true, true))}>
                    اجازه صدا و تصویر
                  </button>
                  <button type="button" className="btn ghost xs" onClick={() => act(hub.setMediaPermission(req.userId, false, false))}>
                    رد
                  </button>
                </div>
              ))}
            </div>
          ) : null}
          {chatPop && panel !== "chat" ? (
            <div key={chatPop.id} className="chatpop" role="status" aria-live="polite" style={{ ["--av" as string]: avatarColor(chatPop.name) }}>
              <button type="button" onClick={() => setPanel("chat")} aria-label={`پیام ${chatPop.name}؛ باز کردن گفتگو`} style={{ display: "flex", gap: 10, alignItems: "flex-start", flex: 1, minWidth: 0, textAlign: "start", color: "inherit" }}>
                <span className="cav" aria-hidden="true">{(chatPop.name || "?").trim()[0]}</span>
                <span className="cb2">
                  <b>{chatPop.name}</b>
                  <span>{chatPop.body}</span>
                </span>
              </button>
              <button type="button" className="cx" aria-label="بستن" onClick={() => setChatPop(null)}>
                <Icon name="x" size="s" />
              </button>
            </div>
          ) : null}
          {ccOn ? <CaptionBar caption={tools.caption} /> : null}
          <ReactionsFeed reactions={tools.reactions} />
          {tools.poll ? (
            <PollCard poll={tools.poll} isTeacher={canModerate} people={nameOf} onVote={(i) => act(tools.votePoll(i))} onEnd={(reveal) => act(tools.endPoll(reveal))} onClear={() => act(tools.clearPoll())} />
          ) : null}
        </div>
        {!isPhone && sidePanel ? <aside className="rpanel">{sidePanel}</aside> : null}
      </div>

      <footer className="rbar">
        <div className="rtitle d-only" style={{ minWidth: 150 }}>
          <b className="tabular-nums">
            <WallClock />
          </b>
          <span>{rs?.roomCode ? `کد کلاس ${rs.roomCode}` : lobby?.teacherName ?? ""}</span>
        </div>
        <div className="mid">
          {micBtn}
          {camBtn}
          {!isPhone ? outputBtn : null}
          {!canModerate ? handBtn : isPhone ? groupsBtn : null}
          {!isPhone ? reactBtn : null}
          {!isPhone ? <CB icon="cc" label={ccOn ? "خاموش کردن زیرنویس" : "روشن کردن زیرنویس"} text="زیرنویس" tone={ccOn ? "act" : undefined} pressed={ccOn} onClick={toggleCaptions} /> : null}
          {!isPhone ? <CB icon="board" label={view === "board" ? "بستن وایت‌برد" : "وایت‌برد"} text="وایت‌برد" tone={view === "board" ? "act" : undefined} pressed={view === "board"} badge={boardBadge} onClick={() => setView((v) => (v === "board" ? "stage" : "board"))} /> : null}
          {!isPhone ? groupsBtn : null}
          {isPhone ? chatBtn : null}
          {moreBtn}
          {leaveBtn}
        </div>
        {!isPhone ? (
          <div className="flex items-center gap-1">
            <CB icon="users" label="افراد" text="افراد" tone={panel === "people" ? "act" : undefined} pressed={panel === "people"} badge={peopleBadge ? fa(peopleBadge) : undefined} onClick={() => togglePanel("people")} />
            {chatBtn}
            <CB icon="words" label="واژه‌ها" text="واژه‌ها" tone={panel === "words" ? "act" : undefined} pressed={panel === "words"} badge={tools.autoSavedWordIds.size && panel !== "words" ? fa(tools.words.length) : undefined} onClick={() => togglePanel("words")} />
            <CB icon="note" label="گرامر" text="گرامر" tone={panel === "grammar" ? "act" : undefined} pressed={panel === "grammar"} badge={tools.autoSavedGrammarIds.size && panel !== "grammar" ? fa(tools.grammar.length) : undefined} onClick={() => togglePanel("grammar")} />
          </div>
        ) : null}
      </footer>

      {/* Phone: panels and "More" as bottom sheets */}
      <Sheet open={isPhone && Boolean(sidePanel)} onClose={() => setPanel(null)} label="پنل کلاس" style={{ padding: 0, display: "flex", flexDirection: "column", height: "78%" }}>
        <div style={{ paddingTop: 10 }} />
        <div className="rpanel" style={{ display: "flex", position: "static", boxShadow: "none", width: "100%", maxWidth: "none", flex: 1, borderRadius: 0, minHeight: 0 }}>
          {sidePanel}
        </div>
      </Sheet>
      <Sheet open={isPhone && moreOpen} onClose={() => setMoreOpen(false)} label="ابزارهای بیشتر">
        <div className="grid grid-cols-3 gap-2 sm:grid-cols-2 desktop:grid-cols-3">
          {more.map((m) => (
            <button key={m.text} type="button" className="flex flex-col gap-1" aria-disabled={m.off || undefined} title={m.note} onClick={runMore(m.onClick)} style={{ alignItems: "center", padding: "14px 6px", borderRadius: 14, background: m.active ? "var(--teal-1)" : "var(--paper)", color: m.active ? "var(--teal-7)" : undefined, opacity: m.off ? 0.5 : undefined, fontSize: 12.5, fontWeight: 600, textAlign: "center" }}>
              <Icon name={m.icon} />
              {m.text}
            </button>
          ))}
        </div>
        {admitted ? (
          <div className="flex flex-col gap-2" style={{ marginTop: 14 }}>
            <span className="xs mut">واکنش سریع</span>
            <div className="flex items-center flex-wrap gap-1">
              {REACTIONS.map((k) => (
                <button key={k} type="button" className="btn sec sm" onClick={runMore(() => act(tools.sendReaction(k)))}>
                  <Icon name={REACTION_FA[k][1]} size="s" />
                  {REACTION_FA[k][0]}
                </button>
              ))}
            </div>
          </div>
        ) : null}
      </Sheet>

      {/* Teacher tools */}
      <AgendaEditor open={modal === "agenda"} agenda={agenda} onClose={() => setModal(null)} onSave={(topic, steps) => void saveAgenda(topic, steps)} saving={agendaSaving} />
      <PollCreator open={modal === "poll"} onClose={() => setModal(null)} onStart={(q, options, anonymous) => { setModal(null); act(tools.startPoll(q, options, anonymous)); }} />
      <TimerPicker open={modal === "timer"} onClose={() => setModal(null)} onStart={(seconds, label) => { setModal(null); act(tools.startTimer(seconds, label)); }} />
      {canModerate ? <PublicLinkModal open={modal === "link"} sessionId={sessionId} onClose={() => setModal(null)} /> : null}
      {canModerate && modal === "pin" ? (
        <PinModal
          kind={pinKind}
          onKind={setPinKind}
          onClose={() => setModal(null)}
          pinnedWords={tools.words}
          pinnedLessonIds={tools.grammar.map((g) => g.grammarLessonId)}
          classLevel={lobby?.level}
          busy={pinBusy}
          onPinWord={pinSavedWord}
          onNewWord={(f) => void pinNewWord(f)}
          onPinGrammar={pinSavedLesson}
          onNewGrammar={(g) => void pinNewLesson(g)}
        />
      ) : null}
      <GrammarLessonModal g={openLesson} onClose={() => setOpenLesson(null)} />
      <BreakoutSetup
        open={modal === "breakout"}
        studentCount={remoteTiles.filter((t) => !t.isTeacher).length}
        words={tools.words.map((w) => w.word)}
        onClose={() => setModal(null)}
        onStart={(groups, minutes, task, words) => {
          setModal(null);
          act(tools.startBreakoutGroups(groups, minutes, task.trim() || null, words));
        }}
      />
      <Modal
        open={modal === "deleteFile" && fileToDelete != null}
        onClose={() => setModal(null)}
        title="حذف فایل از کلاس"
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setModal(null)}>
              انصراف
            </button>
            <button
              type="button"
              className="btn bad"
              onClick={() => {
                setModal(null);
                if (fileToDelete) void deleteFile(fileToDelete);
              }}
            >
              حذف
            </button>
          </>
        }
      >
        <p className="sm">
          «<span className={/[A-Za-z]/.test(fileToDelete?.title ?? "") ? "lat" : undefined}>{fileToDelete?.title}</span>» از فایل‌های کلاس حذف می‌شود و اگر در حال پخش یا نمایش باشد، برای همه متوقف می‌شود.
        </p>
      </Modal>
      <Modal
        open={modal === "leave"}
        onClose={() => setModal(null)}
        title="ترک کلاس"
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setModal(null)}>
              انصراف
            </button>
            <button type="button" className="btn sec" onClick={() => void leave(false)}>
              فقط خودم خارج شوم
            </button>
            <button type="button" className="btn bad" onClick={() => void leave(true)}>
              پایان کلاس برای همه
            </button>
          </>
        }
      >
        <p className="sm">با «پایان کلاس برای همه» جلسه بسته می‌شود و زبان‌آموزان به صفحهٔ خلاصهٔ جلسه می‌روند. اگر فقط خودتان خارج شوید، کلاس باز می‌ماند و می‌توانید برگردید.</p>
      </Modal>
      <Modal
        open={confirmLeave}
        onClose={() => setConfirmLeave(false)}
        title="از کلاس خارج می‌شوید؟"
        footer={
          <>
            <button type="button" className="btn pri" onClick={() => setConfirmLeave(false)} autoFocus>
              ماندن در کلاس
            </button>
            <button
              type="button"
              className="btn bad"
              onClick={() => {
                setConfirmLeave(false);
                void leave();
              }}
            >
              خروج از کلاس
            </button>
          </>
        }
      >
        <p className="sm">کلاس هنوز در جریان است. اگر خارج شوید، صدا و تصویر شما قطع می‌شود؛ بعداً می‌توانید دوباره وارد شوید.</p>
      </Modal>
    </div>
  );
}
