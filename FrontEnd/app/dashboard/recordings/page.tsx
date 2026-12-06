"use client";

import { ListNavigation } from "@components/ui/ResponsiveList";
import { useState, type SyntheticEvent } from "react";

import DashShell from "@components/shell/DashShell";
import { Chips, Empty, ErrorNote, Icon, LoadingCards, PageHead, Pill, type Tone } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import { browserApiBaseUrl } from "@lib/api";
import { clockFa, fa, fullDateFa, sizeFa, timeFa } from "@lib/fa";
import { usePagedApi } from "@lib/usePagedApi";
import type { PagedList } from "@models/siteContent";
import { useAction } from "@lib/useApi";

/** SessionRecordingListItemDto */
type Recording = {
  id: number;
  sessionId: number;
  classId: number;
  classTitle: string;
  classLevel: string;
  teacherName: string;
  sessionStartedAt: string;
  startedAt: string;
  endedAt: string | null;
  status: "Pending" | "Available" | "Failed";
  mimeType: string;
  sizeBytes: number;
  durationSeconds: number;
  failureReason: string | null;
};

type RecordingPage = PagedList<Recording> & { classes: { id: number; title: string; count: number }[] };

const fileUrl = (id: number, download = false) => `${browserApiBaseUrl}/Recordings/${id}/file${download ? "?download=true" : ""}`;

function statusOf(r: Recording): [string, Tone] {
  if (r.status === "Pending") return ["در حال ضبط", "live"];
  if (r.status === "Failed") return ["ناموفق", "bad"];
  return r.failureReason ? ["ذخیره تا لحظهٔ قطع", "warn"] : ["کامل", "ok"];
}

/**
 * Browser recordings (WebM) carry no total length, so players show no seek bar until the end is read.
 * Asking for a far position makes the browser find the real length; then playback returns to the start.
 */
function fixUnknownDuration(e: SyntheticEvent<HTMLVideoElement>) {
  const v = e.currentTarget;
  if (Number.isFinite(v.duration)) return;
  const back = () => {
    v.removeEventListener("timeupdate", back);
    v.currentTime = 0;
  };
  v.addEventListener("timeupdate", back);
  v.currentTime = 1e101;
}

/** Class recordings: what the teacher's browser recorded (the class as the teacher saw it, with everyone's sound). */
export default function RecordingsPage() {
  const { run, busy } = useAction();
  const [classId, setClassId] = useState("all");
  const [playing, setPlaying] = useState<Recording | null>(null);
  const [removing, setRemoving] = useState<Recording | null>(null);

  const list = usePagedApi<Recording, RecordingPage>(classId === "all" ? "Recordings" : `Recordings?classId=${classId}`, {
    id: "recordings", fresh: true, keyOf: row => row.id,
  });
  const { rows, pending: isLoading, error, refetch } = list;
  const classes = (list.data ?? list.lastData)?.classes ?? [];

  async function remove() {
    if (!removing) return;
    const r = await run(`Recordings/${removing.id}`, "DELETE", undefined, "ضبط حذف شد");
    setRemoving(null);
    if (r.ok) list.refresh();
  }

  return (
    <DashShell title="ضبط کلاس‌ها">
      <PageHead
        title="ضبط کلاس‌ها"
        sub="استاد از منوی «بیشتر» در کلاس، «ضبط جلسه» را می‌زند؛ صفحهٔ کلاس همان‌طور که استاد می‌بیند با صدای همه ضبط و حین کلاس روی سرور ذخیره می‌شود."
        actions={
          <button type="button" className="btn sec" onClick={() => void refetch()}>
            <Icon name="rotate" size="s" />
            به‌روزرسانی
          </button>
        }
      />
      {classes.length > 1 ? (
        <Chips
          label="کلاس"
          scroll
          value={classId}
          onChange={setClassId}
          items={[{ value: "all", label: "همه", count: classes.reduce((total, c) => total + c.count, 0) }, ...classes.map((c) => ({ value: String(c.id), label: c.title, count: c.count }))]}
        />
      ) : null}
      {error ? (
        <ErrorNote text={error} onRetry={() => void refetch()} />
      ) : isLoading ? (
        <LoadingCards n={3} h={110} />
      ) : rows.length === 0 ? (
        <Empty icon="rec" title="هنوز ضبطی نیست" text="ضبط از داخل کلاس و در Chrome یا Edge روی کامپیوتر شروع می‌شود." />
      ) : (
        <div className="grid grid-cols-1 gap-[14px] sm:grid-cols-2">
          {rows.map((r) => {
            const [label, tone] = statusOf(r);
            const ready = r.status !== "Pending" && r.sizeBytes > 0;
            return (
              <article key={r.id} className="card flex flex-col gap-2">
                <div className="flex items-center justify-between gap-2" style={{ alignItems: "flex-start" }}>
                  <div className="flex flex-col gap-1" style={{ minWidth: 0 }}>
                    <b className="min-w-0 wrap-anywhere">
                      {r.classTitle}
                      {r.classLevel ? ` · ${r.classLevel}` : ""}
                    </b>
                    <span className="xs mut">
                      {fullDateFa(r.startedAt)} · ساعت {timeFa(r.startedAt)} · {r.teacherName}
                    </span>
                  </div>
                  <Pill tone={tone}>{label}</Pill>
                </div>
                <div className="flex items-center gap-4 flex-wrap sm">
                  <span className="flex items-center gap-1">
                    <Icon name="clock" size="s" />
                    <span className="tabular-nums">{clockFa(r.durationSeconds)}</span>
                  </span>
                  <span className="flex items-center gap-1">
                    <Icon name="db" size="s" />
                    <span className="tabular-nums">{sizeFa(r.sizeBytes)}</span>
                  </span>
                  <span className="xs mut">جلسهٔ {fa(r.sessionId)}</span>
                </div>
                {r.failureReason && r.status === "Available" ? (
                  <span className="xs mut">ضبط پیش از توقف عادی قطع شد؛ هر آنچه تا آن لحظه رسیده بود ذخیره شده است.</span>
                ) : null}
                <div className="flex items-center gap-2 flex-wrap" style={{ marginTop: "auto" }}>
                  <button type="button" className="btn pri sm" disabled={!ready} onClick={() => setPlaying(r)}>
                    <Icon name="play" size="s" />
                    پخش
                  </button>
                  {ready ? (
                    <a className="btn sec sm" href={fileUrl(r.id, true)} download>
                      <Icon name="download" size="s" />
                      دانلود
                    </a>
                  ) : null}
                  <button type="button" className="btn ghost sm ms-auto" style={{ color: "var(--bad)" }} disabled={r.status === "Pending"} onClick={() => setRemoving(r)}>
                    <Icon name="trash" size="s" />
                    حذف
                  </button>
                </div>
              </article>
            );
          })}
          <div className="list-navigation"><ListNavigation page={list.page} pages={list.pages} onPage={list.goTo} busy={list.isFetching} /></div>
        </div>
      )}

      <Modal open={playing != null} onClose={() => setPlaying(null)} title={playing ? `${playing.classTitle} · ${fullDateFa(playing.startedAt)}` : ""}>
        {playing ? (
          <video
            key={playing.id}
            src={fileUrl(playing.id)}
            controls
            autoPlay
            playsInline
            preload="metadata"
            onLoadedMetadata={fixUnknownDuration}
            style={{ width: "100%", maxHeight: "70dvh", borderRadius: 12, background: "#000" }}
          />
        ) : null}
      </Modal>
      <Modal
        open={removing != null}
        onClose={() => setRemoving(null)}
        title="حذف ضبط"
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setRemoving(null)}>
              انصراف
            </button>
            <button type="button" className="btn bad" disabled={busy} onClick={() => void remove()}>
              حذف برای همیشه
            </button>
          </>
        }
      >
        <p className="sm">ضبط «{removing?.classTitle}» در {fullDateFa(removing?.startedAt)} حذف می‌شود و برنمی‌گردد.</p>
      </Modal>
    </DashShell>
  );
}
