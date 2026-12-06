"use client";

import Link from "next/link";
import { useCallback, useEffect, useRef, useState } from "react";

import { AgendaEditor } from "@components/classroom/Tools";
import { Avs, Field, Icon, Logo, Lvl, Pill, avatarColor, cx } from "@components/ui/kit";
import { unlockClassroomAudio } from "@lib/classroomAudio";
import { sameUserId } from "@lib/classroomMediaPermission";
import { fetchMediaProvider, type MediaProvider } from "@lib/media/classroomMedia";
import { fa, leftFa, timeRangeFa } from "@lib/fa";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import type { SessionAgenda, SessionLobby } from "@models/redesign";
import { useAppSelector } from "@store/index";

export type PreJoinReady = {
  iceServers: RTCIceServer[];
  mediaStream: MediaStream | null;
  startMuted: boolean;
  startCamOff: boolean;
  /** Media transport chosen by the backend (Media__Provider); fixed for this visit to the room. */
  mediaProvider: MediaProvider;
};

type IceServerConfig = { urls: string | string[]; username?: string; credential?: string };
type NetState = "checking" | "direct" | "relay" | "limited" | "offline";

function mapIce(raw?: IceServerConfig[]): RTCIceServer[] {
  if (!raw?.length) return [{ urls: "stun:stun.l.google.com:19302" }, { urls: "stun:stun1.l.google.com:19302" }];
  return raw.map((s) => ({ urls: s.urls, username: s.username || undefined, credential: s.credential || undefined }));
}

async function loadIce(): Promise<{ servers: RTCIceServer[]; ok: boolean }> {
  try {
    const res = await fetch("/auth/bff/LiveSessions/ice-servers", { credentials: "include" });
    if (res.ok) {
      const json = (await res.json()) as { data?: { iceServers?: IceServerConfig[] } };
      return { servers: mapIce(json.data?.iceServers), ok: true };
    }
  } catch {
    /* fall back to STUN */
  }
  return { servers: mapIce(), ok: false };
}

/** Gathers ICE candidates for a few seconds to tell whether a direct or relayed path exists. */
async function probeNetwork(servers: RTCIceServer[]): Promise<NetState> {
  if (typeof RTCPeerConnection === "undefined") return "limited";
  const pc = new RTCPeerConnection({ iceServers: servers });
  let srflx = false;
  let relay = false;
  let host = false;
  pc.onicecandidate = (e) => {
    const c = e.candidate?.candidate ?? "";
    if (c.includes(" srflx ")) srflx = true;
    if (c.includes(" relay ")) relay = true;
    if (c.includes(" host ")) host = true;
  };
  try {
    pc.createDataChannel("probe");
    await pc.setLocalDescription(await pc.createOffer());
    await new Promise((r) => window.setTimeout(r, 2500));
  } catch {
    /* ignore */
  } finally {
    pc.close();
  }
  if (srflx) return "direct";
  if (relay) return "relay";
  return host ? "limited" : "offline";
}

function errorText(err: unknown): string {
  const name = err && typeof err === "object" && "name" in err ? String((err as { name: string }).name) : "";
  if (name === "NotAllowedError" || name === "PermissionDeniedError")
    return "اجازهٔ دوربین یا میکروفون داده نشد. روی قفل کنار نشانی مرورگر بزنید، اجازه دهید و دوباره تلاش کنید.";
  if (name === "NotFoundError" || name === "DevicesNotFoundError" || name === "NotReadableError")
    return "دوربین یا میکروفون پیدا نشد یا برنامهٔ دیگری از آن استفاده می‌کند. می‌توانید بدون دستگاه وارد شوید.";
  return "بررسی دستگاه انجام نشد. اجازهٔ مرورگر و اتصال سخت‌افزار را بررسی کنید.";
}

export default function PreJoin({ sessionId, onReady }: { sessionId: string; onReady: (r: PreJoinReady) => void }) {
  const { t } = useI18n();
  const { user, role } = useAppSelector((s) => s.auth);
  const { data: lobby, error: lobbyError, refetch: refetchLobby } = useApi<SessionLobby>(`LiveSessions/${sessionId}/lobby`, { id: `lobby-${sessionId}`, fresh: true });
  const isTeacher = role === "Teacher" || (lobby != null && sameUserId(user?.id, lobby.teacherUserId));
  // The teacher (or management) can plan the lesson before going in; the room shows the plan in its top bar.
  const canEditAgenda = isTeacher || role === "Director" || role === "Developer";
  const { run } = useAction();
  const [agendaOpen, setAgendaOpen] = useState(false);
  const [agendaSaving, setAgendaSaving] = useState(false);
  const [stream, setStream] = useState<MediaStream | null>(null);
  const [mic, setMic] = useState(true);
  const [cam, setCam] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [devices, setDevices] = useState<MediaDeviceInfo[]>([]);
  const [micId, setMicId] = useState("");
  const [camId, setCamId] = useState("");
  const [spkId, setSpkId] = useState("");
  const [level, setLevel] = useState(0);
  const [net, setNet] = useState<NetState>("checking");
  const [serverOk, setServerOk] = useState<boolean | null>(null);
  const [startMutedChoice, setStartMuted] = useState<boolean | null>(null);
  const [startCamOffChoice, setStartCamOff] = useState<boolean | null>(null);
  // Everyone enters with mic and camera off unless they untick it (so the ticks match what happens in the room).
  const startMuted = startMutedChoice ?? true;
  const startCamOff = startCamOffChoice ?? true;
  const [joining, setJoining] = useState(false);
  const iceRef = useRef<RTCIceServer[]>(mapIce());
  const videoRef = useRef<HTMLVideoElement>(null);
  const streamRef = useRef<MediaStream | null>(null);
  const handedOff = useRef(false);
  const providerRef = useRef<Promise<MediaProvider> | null>(null);

  const acquire = useCallback(async (mId?: string, cId?: string) => {
    setError(null);
    try {
      const s = await navigator.mediaDevices.getUserMedia({
        audio: mId ? { deviceId: { exact: mId }, echoCancellation: true, noiseSuppression: true, autoGainControl: true } : { echoCancellation: true, noiseSuppression: true, autoGainControl: true },
        video: cId ? { deviceId: { exact: cId }, width: { ideal: 1280 }, height: { ideal: 720 } } : { width: { ideal: 1280 }, height: { ideal: 720 }, facingMode: "user" },
      });
      streamRef.current?.getTracks().forEach((t) => t.stop());
      streamRef.current = s;
      setStream(s);
      const list = await navigator.mediaDevices.enumerateDevices();
      setDevices(list);
      setMicId(s.getAudioTracks()[0]?.getSettings().deviceId ?? "");
      setCamId(s.getVideoTracks()[0]?.getSettings().deviceId ?? "");
    } catch (err) {
      setError(errorText(err));
    }
  }, []);

  useEffect(() => {
    void acquire();
    providerRef.current ??= fetchMediaProvider();
    void (async () => {
      const { servers, ok } = await loadIce();
      iceRef.current = servers;
      setServerOk(ok);
      setNet(await probeNetwork(servers));
    })();
    return () => {
      if (!handedOff.current) streamRef.current?.getTracks().forEach((t) => t.stop());
    };
  }, [acquire]);

  useEffect(() => {
    const v = videoRef.current;
    if (v && stream) {
      v.srcObject = stream;
      void v.play().catch(() => undefined);
    }
  }, [stream]);

  useEffect(() => {
    stream?.getAudioTracks().forEach((t) => (t.enabled = mic));
  }, [mic, stream]);
  useEffect(() => {
    stream?.getVideoTracks().forEach((t) => (t.enabled = cam));
  }, [cam, stream]);

  // Live mic meter.
  useEffect(() => {
    const track = stream?.getAudioTracks()[0];
    if (!track || !mic) {
      setLevel(0);
      return;
    }
    const Ctor = window.AudioContext || (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
    if (!Ctor) return;
    const ctx = new Ctor();
    const src = ctx.createMediaStreamSource(new MediaStream([track]));
    const an = ctx.createAnalyser();
    an.fftSize = 512;
    src.connect(an);
    const data = new Uint8Array(an.fftSize);
    let raf = 0;
    const loop = () => {
      an.getByteTimeDomainData(data);
      let sum = 0;
      for (let i = 0; i < data.length; i++) {
        const v = (data[i] - 128) / 128;
        sum += v * v;
      }
      setLevel(Math.min(1, Math.sqrt(sum / data.length) * 6));
      raf = requestAnimationFrame(loop);
    };
    loop();
    return () => {
      cancelAnimationFrame(raf);
      src.disconnect();
      void ctx.close();
    };
  }, [stream, mic]);

  async function testSpeaker() {
    const Ctor = window.AudioContext || (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
    if (!Ctor) return;
    const ctx = new Ctor();
    const withSink = ctx as AudioContext & { setSinkId?: (id: string) => Promise<void> };
    if (spkId && withSink.setSinkId) await withSink.setSinkId(spkId).catch(() => undefined);
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    osc.frequency.value = 660;
    gain.gain.setValueAtTime(0.0001, ctx.currentTime);
    gain.gain.exponentialRampToValueAtTime(0.25, ctx.currentTime + 0.05);
    gain.gain.exponentialRampToValueAtTime(0.0001, ctx.currentTime + 0.9);
    osc.connect(gain).connect(ctx.destination);
    osc.start();
    osc.stop(ctx.currentTime + 1);
    window.setTimeout(() => void ctx.close(), 1200);
  }

  async function saveAgenda(topic: string, steps: Array<{ title: string; minutes: number }>) {
    setAgendaSaving(true);
    const r = await run<SessionAgenda>(`LiveSessions/${sessionId}/agenda`, "PUT", { topic, steps }, "برنامهٔ جلسه ذخیره شد");
    setAgendaSaving(false);
    if (r.ok) {
      setAgendaOpen(false);
      void refetchLobby();
    }
  }

  async function join(withDevices = true) {
    if (lobby?.midcourseSurveyRequired) return;
    setJoining(true);
    await unlockClassroomAudio("auto");
    if (role === "Student") {
      const current = await refetchLobby();
      const currentLobby = current.data?.data as SessionLobby | undefined;
      if (currentLobby?.midcourseSurveyRequired) {
        setJoining(false);
        return;
      }
    }
    // Everyone in a class must use the same transport, so wait for the backend's answer before entering.
    const mediaProvider = await (providerRef.current ??= fetchMediaProvider());
    handedOff.current = withDevices && Boolean(streamRef.current);
    if (!withDevices) streamRef.current?.getTracks().forEach((t) => t.stop());
    onReady({ iceServers: iceRef.current, mediaStream: withDevices ? streamRef.current : null, startMuted: startMuted || !mic, startCamOff: startCamOff || !cam, mediaProvider });
  }

  const name = user?.fullName || "شما";
  const mics = devices.filter((d) => d.kind === "audioinput");
  const cams = devices.filter((d) => d.kind === "videoinput");
  const spks = devices.filter((d) => d.kind === "audiooutput");
  const homework = lobby?.homeworkDue.find((h) => h.submissionStatus == null || h.submissionStatus === "Draft" || h.submissionStatus === 0);
  const closed = lobby?.status === "Closed";
  const netRow: [string, string, string] =
    net === "checking"
      ? ["", "در حال بررسی شبکه…", "چند ثانیه صبر کنید."]
      : net === "direct"
        ? ["ok", "شبکهٔ شما مناسب است", "اتصال مستقیم به هم‌کلاسی‌ها برقرار می‌شود."]
        : net === "relay"
          ? ["warn", "شبکهٔ شما محدود است", "از سرور میانی (TURN) وصل می‌شویم؛ کمی تأخیر ممکن است."]
          : net === "limited"
            ? ["warn", "شبکه محدود است", "اگر صدا وصل نشد، اینترنت دیگری (مثلاً اینترنت همراه) را امتحان کنید."]
            : ["bad", "اتصال اینترنت برقرار نیست", "اتصال را بررسی کنید."];

  const joinBtn = lobby?.midcourseSurveyRequired ? (
    <Link className="btn pri lg block" href={`/dashboard/classes/${lobby.classId}/survey?session=${sessionId}`}>
      {t("surveys.requiredToJoin")}
    </Link>
  ) : (
    <button type="button" className="btn pri lg block" onClick={() => void join(true)} disabled={joining || closed}>
      <Icon name="video" />
      <span className="sr-only">بررسی و </span>ورود به کلاس
    </button>
  );

  return (
    <div className="flex min-h-dvh flex-col bg-(--paper) [&>main]:flex-1">
      <header className="ptop">
        <div className="mx-auto flex h-(--ptop-h) w-full max-w-[1240px] items-center gap-3 px-4 sm:gap-4 sm:px-7 desktop:gap-7 desktop:px-10">
          <Logo />
          <span className="ms-auto" />
          <Link className="btn ghost sm" href={role === "Guest" ? "/" : "/dashboard"}>
            <Icon name="arrowR" size="s" />
            {role === "Guest" ? "بازگشت به سایت" : "بازگشت به داشبورد"}
          </Link>
        </div>
      </header>
      <main className="py-8 sm:py-12" id="main">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "420px" }}>
          <div className="flex flex-col gap-4">
            <div className="preview">
              <div className={cx("tile", stream && cam && "cam")} style={{ ["--av" as string]: avatarColor(name) }}>
                <video ref={videoRef} className="mirror" autoPlay playsInline muted style={{ opacity: stream && cam ? 1 : 0 }} />
                {!stream || !cam ? <span className="face">{name.trim()[0]}</span> : null}
                <span className="tag">{name} (شما)</span>
              </div>
              <div style={{ position: "absolute", top: 14, insetInlineStart: 14, zIndex: 3 }} className="rchip">
                {stream && mic ? (
                  <>
                    <span className="meter" aria-label="سطح صدای میکروفون">
                      {[0.15, 0.3, 0.5, 0.7, 0.9].map((th, i) => (
                        <i key={i} className={level > th ? "" : "o"} style={{ height: `${30 + i * 17}%` }} />
                      ))}
                    </span>
                    {level > 0.15 ? "صدای شما شنیده می‌شود" : "چیزی بگویید تا صدا را بسنجیم"}
                  </>
                ) : (
                  <>
                    <Icon name="micOff" size="s" />
                    میکروفون بسته است
                  </>
                )}
              </div>
              <div className="pv-bar">
                <button type="button" className={cx("cb", !mic && "off")} onClick={() => setMic((m) => !m)} aria-label={mic ? "بستن میکروفون" : "روشن کردن میکروفون"} aria-pressed={!mic} disabled={!stream}>
                  <span className="k">
                    <Icon name={mic ? "mic" : "micOff"} />
                  </span>
                </button>
                <button type="button" className={cx("cb", !cam && "off")} onClick={() => setCam((c) => !c)} aria-label={cam ? "بستن دوربین" : "روشن کردن دوربین"} aria-pressed={!cam} disabled={!stream}>
                  <span className="k">
                    <Icon name={cam ? "video" : "videoOff"} />
                  </span>
                </button>
              </div>
            </div>

            {error ? (
              <div className="note bad" role="alert">
                <Icon name="alert" />
                <div className="flex flex-col gap-2 min-w-0 flex-1">
                  <span className="sm">{error}</span>
                  <div className="flex items-center gap-2 flex-wrap">
                    <button type="button" className="btn sec sm" onClick={() => void acquire()}>
                      تلاش دوباره
                    </button>
                    <button type="button" className="btn ghost sm" onClick={() => void join(false)}>
                      ادامه بدون دستگاه واقعی
                    </button>
                  </div>
                </div>
              </div>
            ) : null}

            <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
              <Field label="میکروفون">
                <select className="inp" value={micId} onChange={(e) => { setMicId(e.target.value); void acquire(e.target.value, camId); }} disabled={!mics.length}>
                  {mics.length ? mics.map((d, i) => <option key={d.deviceId} value={d.deviceId}>{d.label || `میکروفون ${fa(i + 1)}`}</option>) : <option>—</option>}
                </select>
              </Field>
              <Field label="دوربین">
                <select className="inp" value={camId} onChange={(e) => { setCamId(e.target.value); void acquire(micId, e.target.value); }} disabled={!cams.length}>
                  {cams.length ? cams.map((d, i) => <option key={d.deviceId} value={d.deviceId}>{d.label || `دوربین ${fa(i + 1)}`}</option>) : <option>—</option>}
                </select>
              </Field>
              <label className="fld">
                <span className="lbl">بلندگو</span>
                <span className="flex items-center gap-2">
                  <select className="inp" value={spkId} onChange={(e) => setSpkId(e.target.value)} disabled={!spks.length}>
                    {spks.length ? spks.map((d, i) => <option key={d.deviceId} value={d.deviceId}>{d.label || `بلندگو ${fa(i + 1)}`}</option>) : <option value="">خروجی سیستم</option>}
                  </select>
                  <button type="button" className="btn sec ic" onClick={() => void testSpeaker()} aria-label="پخش صدای آزمایشی">
                    <Icon name="play" size="s" />
                  </button>
                </span>
              </label>
            </div>

            <div className="card s flex flex-col gap-2">
              {(
                [
                  [serverOk == null ? "" : serverOk ? "ok" : "warn", "اتصال به سرور کلاس", serverOk == null ? "در حال بررسی…" : serverOk ? "برقرار" : "پاسخ کند است؛ با تنظیمات پیش‌فرض ادامه می‌دهیم."],
                  [stream ? "ok" : error ? "bad" : "", "میکروفون و دوربین", stream ? "اجازه داده شد" : error ? "در دسترس نیست" : "در حال درخواست اجازه…"],
                  netRow,
                ] as Array<[string, string, string]>
              ).map(([tone, t, s]) => (
                <div key={t} className="flex items-center gap-4">
                  <span className={cx("ico sm", tone)}>
                    <Icon name={tone === "ok" ? "check" : tone === "bad" ? "alert" : tone === "" ? "clock" : "info"} size="s" />
                  </span>
                  <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0 }}>
                    <b className="sm">{t}</b>
                    <span className="xs mut">{s}</span>
                  </span>
                </div>
              ))}
            </div>
          </div>

          <aside className="flex flex-col gap-4">
            <div className="card flex flex-col gap-4">
              {lobbyError && !lobby ? (
                <div className="note warn">
                  <Icon name="info" />
                  <span className="sm">اطلاعات جلسه در دسترس نیست؛ می‌توانید وارد شوید.</span>
                </div>
              ) : null}
              <div className="flex items-center gap-2">
                <Lvl level={lobby?.level} large />
                <div className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0 }}>
                  <b className="h3">
                    {lobby?.courseName ?? lobby?.classTitle ?? "کلاس زنده"}
                    {lobby?.sequenceNo ? ` · جلسهٔ ${fa(lobby.sequenceNo)}` : ""}
                  </b>
                  <span className="sm mut">
                    {lobby?.occurrenceStartsAtUtc ? timeRangeFa(lobby.occurrenceStartsAtUtc, lobby.occurrenceEndsAtUtc) : ""}
                    {lobby?.teacherName ? ` · ${lobby.teacherName}` : ""}
                  </span>
                </div>
              </div>
              {lobby?.agenda.topic ? (
                <span className="sm">
                  موضوع امروز: <b className="lat">{lobby.agenda.topic}</b>
                </span>
              ) : null}
              {closed ? (
                <div className="note navy">
                  <Icon name="info" />
                  <div className="flex flex-col gap-1">
                    <span className="sm">این جلسه تمام شده است.</span>
                    <Link className="lnk sm" href={`/classroom/${sessionId}/summary`}>
                      خلاصهٔ جلسه
                    </Link>
                  </div>
                </div>
              ) : lobby ? (
                <div className="flex items-center gap-2 well">
                  {lobby.inside.length ? <Avs names={lobby.inside.map((p) => p.fullName)} /> : null}
                  <span className="sm min-w-0 flex-1">{lobby.inside.length ? <><b>{fa(lobby.inside.length)} نفر</b> داخل کلاس‌اند</> : "هنوز کسی وارد نشده است"}</span>
                  <Pill tone="live" dot>
                    زنده
                  </Pill>
                </div>
              ) : null}
              {lobby && canEditAgenda && !closed ? (
                <div className="flex items-center justify-between gap-2">
                  <b className="sm">برنامهٔ امروز</b>
                  <button type="button" className="btn sec xs" onClick={() => setAgendaOpen(true)}>
                    <Icon name={lobby.agenda.steps.length ? "edit" : "plus"} size="s" />
                    {lobby.agenda.steps.length ? "ویرایش برنامه" : "نوشتن برنامهٔ جلسه"}
                  </button>
                </div>
              ) : null}
              {lobby?.agenda.steps.length ? (
                <div className="flex flex-col gap-2">
                  {canEditAgenda && !closed ? null : <b className="sm">برنامهٔ امروز</b>}
                  {lobby.agenda.steps.map((s) => (
                    <div key={s.id} className="flex items-center gap-3 justify-between sm">
                      <span className="flex items-center gap-2">
                        <Icon name="clock" size="s" />
                        {s.title}
                      </span>
                      <span className="mut tabular-nums">{fa(s.minutes)} دقیقه</span>
                    </div>
                  ))}
                </div>
              ) : null}
              {homework ? (
                <Link className="note warn" href="/dashboard/homework">
                  <Icon name="inbox" />
                  <div className="flex flex-col gap-3" style={{ gap: 0 }}>
                    <b className="sm">تکلیف: {homework.title}</b>
                    <span className="xs">مهلت {leftFa(homework.dueAtUtc)} · هنوز تحویل نشده</span>
                  </div>
                </Link>
              ) : null}
              {lobby && lobby.wordsDue > 0 ? (
                <Link className="flex items-center gap-2 sm" href="/dashboard/words">
                  <Icon name="words" size="s" />
                  {fa(lobby.wordsDue)} واژه برای مرور امروز دارید
                </Link>
              ) : null}
              <label className="check sm">
                <input type="checkbox" checked={startMuted} onChange={(e) => setStartMuted(e.target.checked)} />
                با میکروفون خاموش وارد شو
              </label>
              <label className="check sm">
                <input type="checkbox" checked={startCamOff} onChange={(e) => setStartCamOff(e.target.checked)} />
                با دوربین خاموش وارد شو
              </label>
              <div className="dt-only">{joinBtn}</div>
            </div>
          </aside>
          {canEditAgenda ? (
            <AgendaEditor open={agendaOpen} agenda={lobby?.agenda ?? null} onClose={() => setAgendaOpen(false)} onSave={(topic, steps) => void saveAgenda(topic, steps)} saving={agendaSaving} />
          ) : null}
        </div>
      </main>
      <div data-mobile-cta className="m-only sticky bottom-0 z-30 flex items-center gap-3 border-t border-(--line) bg-(--card) px-4 pt-3 pb-[calc(12px+env(safe-area-inset-bottom))] shadow-[0_-6px_20px_rgba(11,35,64,.06)] print:hidden">{joinBtn}</div>
    </div>
  );
}
