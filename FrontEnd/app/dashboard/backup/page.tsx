"use client";

import { useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Bar, Empty, ErrorNote, Field, Icon, Kpi, LoadingCards, PageHead, Pill, Switch, type Tone } from "@components/ui/kit";
import { Modal, useToast } from "@components/ui/overlay";
import { browserApiBaseUrl } from "@lib/api";
import { downloadApiFile } from "@lib/download";
import { codeText, errorText, failureOf } from "@lib/errors";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useNow } from "@lib/useNow";
import { useAction, useApi } from "@lib/useApi";
import { hasDirectorAccess } from "@lib/utils";
import type { BackupFile, BackupKind, BackupList, BackupSettings, RestoreResult } from "@models/siteContent";
import { useAppSelector } from "@store/index";

const KIND: Record<BackupKind, [MessageKey, Tone]> = {
  full: ["backup.kind.full", "teal"],
  auto: ["backup.kind.auto", "ok"],
  "pre-restore": ["backup.kind.preRestore", "warn"],
  database: ["backup.kind.database", "out"],
};
const REMIND_AFTER_DAYS = 7;
const CONFIRM_WORD = "RESTORE";
/** Iran has used UTC+03:30 all year since 2022. */
const TEHRAN_OFFSET_MIN = 210;

/** "HH:MM" in Tehran for a UTC hour (Latin digits; show it through digits()). */
function tehranTime(hourUtc: number) {
  const m = (hourUtc * 60 + TEHRAN_OFFSET_MIN) % 1440;
  const p = (n: number) => String(n).padStart(2, "0");
  return `${p(Math.floor(m / 60))}:${p(m % 60)}`;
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
  const { t, num, digits, pct, ago, fmtDayDate, fmtTime, fileSize, locale } = useI18n();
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
    if (r.ok) toast(kind === "full" ? t("backup.fullCreated") : t("backup.dbCreated"));
    // No answer, or a proxy that gave up waiting: the backup may still finish, so the list is the place to look.
    else if (r.failure?.kind !== "server" || r.status === 502 || r.status === 504)
      toast(t("backup.slow"), true);
    else toast(r.error || t("backup.failed"), true);
    void list.refetch();
  }

  async function download(file: BackupFile) {
    setBusyFile(file.fileName);
    const failure = await downloadApiFile(`Backup/${encodeURIComponent(file.fileName)}/download`, file.fileName);
    setBusyFile(null);
    toast(failure ? errorText(failure, locale) : t("backup.downloadStarted"), Boolean(failure));
    if (!failure) void settings.refetch();
  }

  async function remove() {
    if (!toDelete) return;
    setBusyFile(toDelete.fileName);
    const r = await run(`Backup/${encodeURIComponent(toDelete.fileName)}`, "DELETE", undefined, t("backup.deleted"));
    setBusyFile(null);
    if (r.ok) setToDelete(null);
    void list.refetch();
  }

  async function saveSettings() {
    if (!form) return;
    setSavingSettings(true);
    const r = await run<BackupSettings>("Backup/settings", "PUT", { autoEnabled: form.autoEnabled, hourUtc: form.hourUtc, keepCount: form.keepCount }, t("backup.settingsSaved"));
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
      if (res.status === 401 || res.status === 403) toast(t("backup.restoreAuth"), true);
      else if (res.status === 413) toast(t("backup.restoreTooBig"), true);
      else if (!json?.isSuccess) toast(errorText(failureOf(res.status, json), locale), true);
      else {
        toast(t("backup.restored", { file: json.data?.safetyBackupFileName ?? "" }));
        setRestoreFile(null);
        setConfirm("");
      }
    } catch {
      toast(t("backup.restoreNetwork"), true);
    } finally {
      setStage("idle");
      void list.refetch();
      void settings.refetch();
    }
  }

  return (
    <DashShell title={t("backup.title")}>
      <PageHead
        title={t("backup.title")}
        sub={t("backup.sub")}
        actions={
          allowed ? (
            <>
              <button type="button" className="btn sec" disabled={creating !== null || restoring} onClick={() => void create("db")}>
                <Icon name="db" size="s" />
                {creating === "db" ? t("backup.building") : t("backup.dbOnly")}
              </button>
              <button type="button" className="btn pri" disabled={creating !== null || restoring} onClick={() => void create("full")}>
                <Icon name="download" size="s" />
                {creating === "full" ? t("backup.buildingFull") : t("backup.full")}
              </button>
            </>
          ) : null
        }
      />
      {!allowed ? (
        <Empty icon="lock" title={t("backup.directorOnlyT")} text={t("backup.directorOnlyS")} />
      ) : list.isLoading ? (
        <LoadingCards n={3} />
      ) : list.error ? (
        <ErrorNote text={list.error} onRetry={() => void list.refetch()} />
      ) : (
        <>
          {remind ? (
            <div className="note warn" role="alert">
              <Icon name="alert" />
              <span className="sm">
                {daysSinceDownload === null
                  ? t("backup.neverDownloaded")
                  : t("backup.lastDownloadDays", { count: daysSinceDownload })}{" "}
                {t("backup.remind")}
              </span>
            </div>
          ) : null}
          {lastError ? (
            <div className="note bad" role="alert">
              <Icon name="alert" />
              <span className="sm">
                {t("backup.autoFailed", { ago: ago(lastError.lastAutoErrorUtc) })} {codeText(lastError.lastAutoErrorCode, "errors.client.backupFailed", locale)}
              </span>
            </div>
          ) : null}

          <div className="grid grid-cols-2 gap-3 sm:gap-5 desktop:grid-cols-4">
            <Kpi label={t("backup.count")} value={num(list.data?.totalCount ?? 0)} delta={t("backup.onServer")} icon="db" />
            <Kpi
              label={t("backup.lastAuto")}
              value={settings.data?.lastAutoBackupUtc ? ago(settings.data.lastAutoBackupUtc) : "—"}
              delta={settings.data?.autoEnabled ? t("backup.dailyAt", { time: digits(tehranTime(settings.data.hourUtc)) }) : t("backup.autoOff")}
              icon="clock"
              tone={settings.data?.autoEnabled ? "ok" : ""}
            />
            <Kpi label={t("backup.lastDownload")} value={lastDownload ? ago(lastDownload) : t("backup.notYet")} delta={t("backup.keepOutside")} icon="download" tone={remind ? "warn" : ""} />
            <Kpi label={t("backup.size")} value={fileSize(list.data?.totalBytes) || num(0)} delta={settings.data ? t("backup.keepLast", { count: settings.data.keepCount }) : undefined} icon="layers" tone="navy" />
          </div>

          <section className="flex flex-col gap-2">
            <div className="flex items-center gap-3 justify-between">
              <h2 className="h2">{t("backup.files")}</h2>
              <button type="button" className="btn ghost sm" disabled={list.isFetching} onClick={() => void list.refetch()}>
                <Icon name="rotate" size="s" />
                {t("backup.reload")}
              </button>
            </div>
            <DataTable<BackupFile>
              rows={items}
              rowKey={(b) => b.fileName}
              empty={
                <div className="card">
                  <Empty icon="db" title={t("backup.emptyT")} text={t("backup.emptyS")} />
                </div>
              }
              columns={[
                {
                  header: t("backup.colFile"),
                  cell: (b) => (
                    <span className="font-(family-name:--fm) xs ltr" style={{ textAlign: "start", overflowWrap: "anywhere" }}>
                      {b.fileName}
                    </span>
                  ),
                },
                { header: t("backup.colKind"), cell: (b) => <Pill tone={KIND[b.kind]?.[1] ?? ""}>{KIND[b.kind] ? t(KIND[b.kind][0]) : b.kind}</Pill> },
                { header: t("backup.colCreated"), cell: (b) => <span className="sm">{`${fmtDayDate(b.createdAtUtc)} · ${fmtTime(b.createdAtUtc)}`}</span> },
                { header: t("backup.colSize"), end: true, cell: (b) => <span className="tabular-nums sm">{fileSize(b.sizeBytes)}</span> },
                {
                  header: "",
                  end: true,
                  cell: (b) => (
                    <span className="flex items-center gap-1" style={{ justifyContent: "flex-end" }}>
                      <button type="button" className="btn sec xs" disabled={busyFile === b.fileName || restoring} onClick={() => void download(b)}>
                        <Icon name="download" size="s" />
                        {t("backup.download")}
                      </button>
                      <button type="button" className="btn ghost xs ic" aria-label={t("backup.deleteFile", { name: b.fileName })} style={{ color: "var(--bad)" }} disabled={busyFile === b.fileName || restoring} onClick={() => setToDelete(b)}>
                        <Icon name="trash" size="s" />
                      </button>
                    </span>
                  ),
                },
              ]}
            />
          </section>

          <div className="grid grid-cols-1 gap-3 sm:gap-5 desktop:grid-cols-2" style={{ alignItems: "start" }}>
            <section className="card flex flex-col gap-4">
              <div className="flex items-start justify-between gap-4">
                <div className="flex flex-col gap-3" style={{ gap: 0 }}>
                  <b className="h3">{t("backup.autoH")}</b>
                  <span className="xs mut">{t("backup.autoS")}</span>
                </div>
                {s ? <Switch on={s.autoEnabled} onChange={(v) => setForm({ ...s, autoEnabled: v })} label={t("backup.autoSwitch")} /> : null}
              </div>
              {s ? (
                <>
                  <div className="fgrid">
                    <Field label={t("backup.hour")} hint={t("backup.hourUtc", { hour: s.hourUtc })}>
                      <select className="inp" value={s.hourUtc} onChange={(e) => setForm({ ...s, hourUtc: Number(e.target.value) })}>
                        {Array.from({ length: 24 }, (_, h) => (
                          <option key={h} value={h}>
                            {digits(tehranTime(h))}
                          </option>
                        ))}
                      </select>
                    </Field>
                    <Field label={t("backup.keep")} hint={t("backup.keepHint")}>
                      <input className="inp ltr" type="number" min={1} max={60} value={s.keepCount} onChange={(e) => setForm({ ...s, keepCount: Math.min(60, Math.max(1, Number(e.target.value) || 1)) })} />
                    </Field>
                  </div>
                  <dl className="kv">
                    <dt>{t("backup.lastRun")}</dt>
                    <dd>{s.lastAutoBackupUtc ? `${fmtDayDate(s.lastAutoBackupUtc)} · ${fmtTime(s.lastAutoBackupUtc)}` : t("backup.notDone")}</dd>
                    <dt>{t("backup.lastFullDownload")}</dt>
                    <dd>{s.lastDownloadedUtc ? `${fmtDayDate(s.lastDownloadedUtc)} · ${fmtTime(s.lastDownloadedUtc)}` : t("backup.notDone")}</dd>
                  </dl>
                  <button type="button" className="btn pri" style={{ alignSelf: "flex-start" }} disabled={!settingsDirty || savingSettings} onClick={() => void saveSettings()}>
                    {savingSettings ? t("common.saving") : t("backup.saveSettings")}
                  </button>
                </>
              ) : settings.error ? (
                <ErrorNote text={settings.error} onRetry={() => void settings.refetch()} />
              ) : (
                <LoadingCards n={1} h={120} />
              )}
            </section>

            <section className="card flex flex-col gap-4" style={{ borderColor: "#F1C4C0" }}>
              <div className="flex flex-col gap-3" style={{ gap: 0 }}>
                <b className="h3">{t("backup.restoreH")}</b>
                <span className="xs mut">{t("backup.restoreS")}</span>
              </div>
              <div className="note bad">
                <Icon name="alert" />
                <span className="sm">{t("backup.restoreWarn")}</span>
              </div>
              <label className="drop" style={{ cursor: restoring ? "default" : "pointer" }}>
                <Icon name="upload" size="l" />
                {restoreFile ? (
                  <>
                    <b className="sm ltr" style={{ overflowWrap: "anywhere" }}>
                      {restoreFile.name}
                    </b>
                    <span className="xs mut">{t("backup.changeFile", { size: fileSize(restoreFile.size) })}</span>
                  </>
                ) : (
                  <>
                    <b className="sm">{t("backup.pickFile")}</b>
                    <span className="xs mut">{t("backup.onlyFull")}</span>
                  </>
                )}
                <input type="file" accept=".zip,application/zip" className="sr-only" disabled={restoring} onChange={(e) => setRestoreFile(e.target.files?.[0] ?? null)} />
              </label>
              <Field label={t("backup.typeConfirm", { word: CONFIRM_WORD })}>
                <input className="inp ltr" autoComplete="off" value={confirm} disabled={restoring} placeholder={CONFIRM_WORD} onChange={(e) => setConfirm(e.target.value)} />
              </Field>
              {stage === "uploading" ? (
                <div className="flex flex-col gap-1">
                  <Bar value={percent} tone="bad" />
                  <span className="xs mut">{t("backup.uploading", { percent: pct(percent) })}</span>
                </div>
              ) : stage === "processing" ? (
                <span className="sm mut flex items-center gap-2">
                  <Icon name="clock" size="s" />
                  {t("backup.processing")}
                </span>
              ) : null}
              <button type="button" className="btn bad" style={{ alignSelf: "flex-start" }} disabled={!canRestore} onClick={() => void restore()}>
                <Icon name="rotate" size="s" />
                {t("backup.restore")}
              </button>
            </section>
          </div>
        </>
      )}

      <Modal
        open={toDelete !== null}
        onClose={() => setToDelete(null)}
        title={t("backup.deleteTitle")}
        footer={
          <>
            <button type="button" className="btn sec min-w-0 flex-1" onClick={() => setToDelete(null)}>
              {t("common.cancel")}
            </button>
            <button type="button" className="btn bad min-w-0 flex-1" disabled={busyFile !== null} onClick={() => void remove()}>
              {t("common.delete")}
            </button>
          </>
        }
      >
        <p className="sm">
          {t("backup.deleteText", { name: toDelete?.fileName ?? "" })}
        </p>
      </Modal>
    </DashShell>
  );
}
