"use client";

import { useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Bar, Empty, ErrorNote, Field, Icon, Kpi, LoadingCards, PageHead, Pill, Switch, type Tone } from "@components/ui/kit";
import { Modal, useToast } from "@components/ui/overlay";
import { browserApiBaseUrl } from "@lib/api";
import { downloadApiFile } from "@lib/download";
import { agoFa, dayDateFa, fa, faT, sizeFa, timeFa } from "@lib/fa";
import { useNow } from "@lib/useNow";
import { useAction, useApi } from "@lib/useApi";
import { hasDirectorAccess } from "@lib/utils";
import type { BackupFile, BackupKind, BackupList, BackupSettings, RestoreResult } from "@models/siteContent";
import { useAppSelector } from "@store/index";

const KIND: Record<BackupKind, [string, Tone]> = {
  full: ["کامل", "teal"],
  auto: ["خودکار", "ok"],
  "pre-restore": ["پیش از بازیابی", "warn"],
  database: ["فقط دیتابیس", "out"],
};
const REMIND_AFTER_DAYS = 7;
const CONFIRM_WORD = "RESTORE";
/** Iran has used UTC+03:30 all year since 2022. */
const TEHRAN_OFFSET_MIN = 210;

function tehranTime(hourUtc: number) {
  const m = (hourUtc * 60 + TEHRAN_OFFSET_MIN) % 1440;
  const p = (n: number) => String(n).padStart(2, "0");
  return faT(`${p(Math.floor(m / 60))}:${p(m % 60)}`);
}

/** Upload with progress (fetch cannot report upload progress). */
function uploadRestore(file: File, onProgress: (percent: number) => void, onSent: () => void) {
  return new Promise<{ status: number; body: string }>((resolve, reject) => {
    const form = new FormData();
    form.append("file", file);
    form.append("confirm", CONFIRM_WORD);
    const xhr = new XMLHttpRequest();
    xhr.open("POST", `${browserApiBaseUrl}/Backup/restore`);
    xhr.withCredentials = true;
    xhr.upload.onprogress = (e) => {
      if (e.lengthComputable) onProgress(Math.round((e.loaded / e.total) * 100));
    };
    xhr.upload.onload = onSent;
    xhr.onerror = () => reject(new Error("network"));
    xhr.onload = () => resolve({ status: xhr.status, body: xhr.responseText });
    xhr.send(form);
  });
}

/** Backups of the database and uploaded files, the daily schedule, and restore (director and developer). */
export default function BackupPage() {
  const role = useAppSelector((s) => s.auth.role);
  const allowed = hasDirectorAccess(role);
  const toast = useToast();
  const list = useApi<BackupList>(allowed ? "Backup" : null, { id: "backups" });
  const settings = useApi<BackupSettings>(allowed ? "Backup/settings" : null, { id: "backup-settings" });
  const { run } = useAction();
  const [creating, setCreating] = useState<"full" | "db" | null>(null);
  const [form, setForm] = useState<BackupSettings | null>(null);
  const [savingSettings, setSavingSettings] = useState(false);
  const [busyFile, setBusyFile] = useState<string | null>(null);
  const [toDelete, setToDelete] = useState<BackupFile | null>(null);
  const [restoreFile, setRestoreFile] = useState<File | null>(null);
  const [confirm, setConfirm] = useState("");
  const [stage, setStage] = useState<"idle" | "uploading" | "processing">("idle");
  const [percent, setPercent] = useState(0);
  const now = useNow();

  const items = list.data?.items ?? [];
  const s = form ?? settings.data ?? null;
  const lastDownload = settings.data?.lastDownloadedUtc ?? null;
  const daysSinceDownload = lastDownload && now ? Math.floor((now - new Date(lastDownload).getTime()) / 86_400_000) : null;
  const remind = Boolean(settings.data) && (daysSinceDownload === null || daysSinceDownload >= REMIND_AFTER_DAYS);
  const lastError =
    settings.data?.lastAutoErrorUtc && (!settings.data.lastAutoBackupUtc || new Date(settings.data.lastAutoErrorUtc) > new Date(settings.data.lastAutoBackupUtc)) ? settings.data : null;
  const settingsDirty = Boolean(form && settings.data && (form.autoEnabled !== settings.data.autoEnabled || form.hourUtc !== settings.data.hourUtc || form.keepCount !== settings.data.keepCount));
  const restoring = stage !== "idle";
  const canRestore = Boolean(restoreFile) && confirm.trim() === CONFIRM_WORD && !restoring && creating === null;

  async function create(kind: "full" | "db") {
    setCreating(kind);
    const r = await run<BackupFile>(kind === "full" ? "Backup/full" : "Backup", "POST", {}, undefined, { silent: true });
    setCreating(null);
    if (r.ok) toast(kind === "full" ? "بک‌آپ کامل ساخته شد" : "بک‌آپ دیتابیس ساخته شد");
    else if (r.status === undefined || r.status >= 500)
      toast("ساخت بک‌آپ طول کشید یا پاسخ نیامد؛ چند دقیقه بعد فهرست را تازه کنید.", true);
    else toast(r.error || "ساخت بک‌آپ ممکن نشد.", true);
    void list.refetch();
  }

  async function download(file: BackupFile) {
    setBusyFile(file.fileName);
    const ok = await downloadApiFile(`Backup/${encodeURIComponent(file.fileName)}/download`, file.fileName);
    setBusyFile(null);
    toast(ok ? "دانلود آغاز شد" : "دانلود بک‌آپ ممکن نشد.", !ok);
    if (ok) void settings.refetch();
  }

  async function remove() {
    if (!toDelete) return;
    setBusyFile(toDelete.fileName);
    const r = await run(`Backup/${encodeURIComponent(toDelete.fileName)}`, "DELETE", undefined, "بک‌آپ حذف شد");
    setBusyFile(null);
    if (r.ok) setToDelete(null);
    void list.refetch();
  }

  async function saveSettings() {
    if (!form) return;
    setSavingSettings(true);
    const r = await run<BackupSettings>("Backup/settings", "PUT", { autoEnabled: form.autoEnabled, hourUtc: form.hourUtc, keepCount: form.keepCount }, "تنظیمات بک‌آپ خودکار ذخیره شد");
    setSavingSettings(false);
    if (r.ok) {
      setForm(null);
      void settings.refetch();
    }
  }

  async function restore() {
    if (!restoreFile || !canRestore) return;
    setStage("uploading");
    setPercent(0);
    try {
      // A cheap authenticated call first refreshes the session, so the large upload is not rejected with 401.
      await fetch(`${browserApiBaseUrl}/Backup/settings`, { credentials: "include" });
      const res = await uploadRestore(restoreFile, setPercent, () => setStage("processing"));
      let json: { isSuccess?: boolean; error?: string | null; data?: RestoreResult | null } | null = null;
      try {
        json = JSON.parse(res.body);
      } catch {
        json = null;
      }
      if (res.status === 401 || res.status === 403) toast("بازیابی فقط برای مدیر فعال است؛ دوباره وارد شوید.", true);
      else if (res.status === 413) toast("حجم فایل از سقف ارسال سرور بیشتر است.", true);
      else if (!json?.isSuccess) toast(json?.error || "بازیابی ناموفق بود.", true);
      else {
        toast(`بازیابی انجام شد. نسخهٔ ایمنی: ${json.data?.safetyBackupFileName ?? ""}`);
        setRestoreFile(null);
        setConfirm("");
      }
    } catch {
      toast("ارتباط با سرور قطع شد؛ چند دقیقه بعد فهرست بک‌آپ‌ها را بررسی کنید.", true);
    } finally {
      setStage("idle");
      void list.refetch();
      void settings.refetch();
    }
  }

  return (
    <DashShell title="بک‌آپ و بازیابی">
      <PageHead
        title="بک‌آپ و بازیابی"
        sub="بک‌آپ کامل (دیتابیس + فایل‌های آپلودشده)، بازیابی از فایل و بک‌آپ خودکار روزانه"
        actions={
          allowed ? (
            <>
              <button type="button" className="btn sec" disabled={creating !== null || restoring} onClick={() => void create("db")}>
                <Icon name="db" size="s" />
                {creating === "db" ? "در حال ساخت…" : "فقط دیتابیس"}
              </button>
              <button type="button" className="btn pri" disabled={creating !== null || restoring} onClick={() => void create("full")}>
                <Icon name="download" size="s" />
                {creating === "full" ? "در حال ساخت بک‌آپ کامل…" : "بک‌آپ کامل"}
              </button>
            </>
          ) : null
        }
      />
      {!allowed ? (
        <Empty icon="lock" title="این بخش برای مدیر است" text="بک‌آپ و بازیابی فقط برای مدیر مؤسسه و توسعه‌دهنده فعال است." />
      ) : list.isLoading ? (
        <LoadingCards n={3} />
      ) : list.error ? (
        <ErrorNote text="دریافت فهرست بک‌آپ‌ها ممکن نشد." onRetry={() => void list.refetch()} />
      ) : (
        <>
          {remind ? (
            <div className="note warn" role="alert">
              <Icon name="alert" />
              <span className="sm">
                {daysSinceDownload === null
                  ? "هنوز هیچ بک‌آپ کاملی را روی سیستم خودتان دانلود نکرده‌اید."
                  : `آخرین دانلود بک‌آپ کامل ${fa(daysSinceDownload)} روز پیش بوده است.`}{" "}
                بک‌آپ‌هایی که فقط روی همین سرور بمانند با خرابی سرور از بین می‌روند؛ یک نسخهٔ تازه را روی سیستم خودتان ذخیره کنید.
              </span>
            </div>
          ) : null}
          {lastError ? (
            <div className="note bad" role="alert">
              <Icon name="alert" />
              <span className="sm">
                آخرین بک‌آپ خودکار ({agoFa(lastError.lastAutoErrorUtc)}) ناموفق بود: <span className="ltr">{lastError.lastAutoError}</span>
              </span>
            </div>
          ) : null}

          <div className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 2, ["--cm" as string]: 2 }}>
            <Kpi label="تعداد بک‌آپ‌ها" value={fa(list.data?.totalCount ?? 0)} delta="روی همین سرور" icon="db" />
            <Kpi
              label="آخرین بک‌آپ خودکار"
              value={settings.data?.lastAutoBackupUtc ? agoFa(settings.data.lastAutoBackupUtc) : "—"}
              delta={settings.data?.autoEnabled ? `هر روز ساعت ${tehranTime(settings.data.hourUtc)}` : "بک‌آپ خودکار خاموش است"}
              icon="clock"
              tone={settings.data?.autoEnabled ? "ok" : ""}
            />
            <Kpi label="آخرین دانلود" value={lastDownload ? agoFa(lastDownload) : "هنوز نه"} delta="یک نسخه بیرون از سرور نگه دارید" icon="download" tone={remind ? "warn" : ""} />
            <Kpi label="حجم بک‌آپ‌ها" value={sizeFa(list.data?.totalBytes) || "۰"} delta={settings.data ? `خودکار: ${fa(settings.data.keepCount)} نسخهٔ آخر` : undefined} icon="layers" tone="navy" />
          </div>

          <section className="col gap-s">
            <div className="row between">
              <h2 className="h2">فایل‌های بک‌آپ</h2>
              <button type="button" className="btn ghost sm" disabled={list.isFetching} onClick={() => void list.refetch()}>
                <Icon name="rotate" size="s" />
                به‌روزرسانی
              </button>
            </div>
            <DataTable<BackupFile>
              rows={items}
              rowKey={(b) => b.fileName}
              empty={
                <div className="card">
                  <Empty icon="db" title="هنوز بک‌آپی وجود ندارد" text="با «بک‌آپ کامل» اولین نسخه را بسازید." />
                </div>
              }
              columns={[
                {
                  header: "فایل",
                  cell: (b) => (
                    <span className="mono xs ltr" style={{ textAlign: "right", overflowWrap: "anywhere" }}>
                      {b.fileName}
                    </span>
                  ),
                },
                { header: "نوع", cell: (b) => <Pill tone={KIND[b.kind]?.[1] ?? ""}>{KIND[b.kind]?.[0] ?? b.kind}</Pill> },
                { header: "زمان ایجاد", cell: (b) => <span className="sm">{`${dayDateFa(b.createdAtUtc)} · ${timeFa(b.createdAtUtc)}`}</span> },
                { header: "حجم", end: true, cell: (b) => <span className="num sm">{sizeFa(b.sizeBytes)}</span> },
                {
                  header: "",
                  end: true,
                  cell: (b) => (
                    <span className="row gap-xs" style={{ justifyContent: "flex-end" }}>
                      <button type="button" className="btn sec xs" disabled={busyFile === b.fileName || restoring} onClick={() => void download(b)}>
                        <Icon name="download" size="s" />
                        دانلود
                      </button>
                      <button type="button" className="btn ghost xs ic" aria-label={`حذف ${b.fileName}`} style={{ color: "var(--bad)" }} disabled={busyFile === b.fileName || restoring} onClick={() => setToDelete(b)}>
                        <Icon name="trash" size="s" />
                      </button>
                    </span>
                  ),
                },
              ]}
            />
          </section>

          <div className="g" style={{ ["--c" as string]: 2, ["--ct" as string]: 1, ["--cm" as string]: 1, alignItems: "start" }}>
            <section className="card col gap-m">
              <div className="row between top gap-m">
                <div className="col" style={{ gap: 0 }}>
                  <b className="h3">بک‌آپ خودکار روزانه</b>
                  <span className="xs mut">هر روز یک بک‌آپ کامل ساخته و نسخه‌های قدیمی‌تر حذف می‌شوند.</span>
                </div>
                {s ? <Switch on={s.autoEnabled} onChange={(v) => setForm({ ...s, autoEnabled: v })} label="بک‌آپ خودکار" /> : null}
              </div>
              {s ? (
                <>
                  <div className="fgrid">
                    <Field label="ساعت اجرا (به وقت تهران)" hint={`ساعت ${fa(s.hourUtc)}:۰۰ به وقت جهانی (UTC)`}>
                      <select className="inp" value={s.hourUtc} onChange={(e) => setForm({ ...s, hourUtc: Number(e.target.value) })}>
                        {Array.from({ length: 24 }, (_, h) => (
                          <option key={h} value={h}>
                            {tehranTime(h)}
                          </option>
                        ))}
                      </select>
                    </Field>
                    <Field label="تعداد نسخه‌های نگه‌داری‌شده" hint="بین ۱ تا ۶۰">
                      <input className="inp ltr" type="number" min={1} max={60} value={s.keepCount} onChange={(e) => setForm({ ...s, keepCount: Math.min(60, Math.max(1, Number(e.target.value) || 1)) })} />
                    </Field>
                  </div>
                  <dl className="kv">
                    <dt>آخرین اجرا</dt>
                    <dd>{s.lastAutoBackupUtc ? `${dayDateFa(s.lastAutoBackupUtc)} · ${timeFa(s.lastAutoBackupUtc)}` : "هنوز انجام نشده"}</dd>
                    <dt>آخرین دانلود بک‌آپ کامل</dt>
                    <dd>{s.lastDownloadedUtc ? `${dayDateFa(s.lastDownloadedUtc)} · ${timeFa(s.lastDownloadedUtc)}` : "هنوز انجام نشده"}</dd>
                  </dl>
                  <button type="button" className="btn pri" style={{ alignSelf: "flex-start" }} disabled={!settingsDirty || savingSettings} onClick={() => void saveSettings()}>
                    {savingSettings ? "در حال ذخیره…" : "ذخیرهٔ تنظیمات"}
                  </button>
                </>
              ) : settings.error ? (
                <ErrorNote text="دریافت تنظیمات ممکن نشد." onRetry={() => void settings.refetch()} />
              ) : (
                <LoadingCards n={1} h={120} />
              )}
            </section>

            <section className="card col gap-m" style={{ borderColor: "#F1C4C0" }}>
              <div className="col" style={{ gap: 0 }}>
                <b className="h3">بازیابی از فایل</b>
                <span className="xs mut">دیتابیس و فایل‌ها به وضعیت یک بک‌آپ کامل (zip) برمی‌گردند؛ برای انتقال به سرور تازه هم از همین بخش استفاده کنید.</span>
              </div>
              <div className="note bad">
                <Icon name="alert" />
                <span className="sm">همهٔ داده‌های فعلی با محتوای فایل جایگزین می‌شود. پیش از شروع، یک نسخهٔ ایمنی خودکار از وضعیت فعلی ساخته می‌شود. پس از بازیابی ممکن است لازم باشد دوباره وارد شوید.</span>
              </div>
              <label className="drop" style={{ cursor: restoring ? "default" : "pointer" }}>
                <Icon name="upload" size="l" />
                {restoreFile ? (
                  <>
                    <b className="sm ltr" style={{ overflowWrap: "anywhere" }}>
                      {restoreFile.name}
                    </b>
                    <span className="xs mut">{sizeFa(restoreFile.size)} · برای تغییر، فایل دیگری انتخاب کنید</span>
                  </>
                ) : (
                  <>
                    <b className="sm">فایل بک‌آپ کامل (.zip) را انتخاب کنید</b>
                    <span className="xs mut">فقط فایل‌های full_…zip که همین بخش ساخته است</span>
                  </>
                )}
                <input type="file" accept=".zip,application/zip" className="sr" disabled={restoring} onChange={(e) => setRestoreFile(e.target.files?.[0] ?? null)} />
              </label>
              <Field label={`برای تأیید، عبارت ${CONFIRM_WORD} را تایپ کنید`}>
                <input className="inp ltr" autoComplete="off" value={confirm} disabled={restoring} placeholder={CONFIRM_WORD} onChange={(e) => setConfirm(e.target.value)} />
              </Field>
              {stage === "uploading" ? (
                <div className="col gap-xs">
                  <Bar value={percent} tone="bad" />
                  <span className="xs mut">در حال ارسال فایل… {fa(percent)}٪ · صفحه را نبندید</span>
                </div>
              ) : stage === "processing" ? (
                <span className="sm mut row gap-s">
                  <Icon name="clock" size="s" />
                  در حال بازیابی؛ این کار ممکن است چند دقیقه طول بکشد. صفحه را نبندید.
                </span>
              ) : null}
              <button type="button" className="btn bad" style={{ alignSelf: "flex-start" }} disabled={!canRestore} onClick={() => void restore()}>
                <Icon name="rotate" size="s" />
                بازیابی
              </button>
            </section>
          </div>
        </>
      )}

      <Modal
        open={toDelete !== null}
        onClose={() => setToDelete(null)}
        title="حذف بک‌آپ"
        footer={
          <>
            <button type="button" className="btn sec grow" onClick={() => setToDelete(null)}>
              انصراف
            </button>
            <button type="button" className="btn bad grow" disabled={busyFile !== null} onClick={() => void remove()}>
              حذف
            </button>
          </>
        }
      >
        <p className="sm">
          فایل <b className="ltr">{toDelete?.fileName}</b> برای همیشه از سرور حذف می‌شود.
        </p>
      </Modal>
    </DashShell>
  );
}
