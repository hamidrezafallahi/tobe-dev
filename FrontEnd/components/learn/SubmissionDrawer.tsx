"use client";

import { useEffect, useMemo, useRef, useState } from "react";

import { Icon, Pill, Seg, cx } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import {
  assignmentSubmissionFields,
  isDraftStatus,
  submissionStatusKey,
  submissionTypeKey,
  type ClassAssignmentItem,
  type MyAssignmentSubmission,
  type SubmissionType,
} from "@models/index";

export const SUBMISSION_FILE_ACCEPT = ".pdf,.txt,.doc,.docx,.odt,.jpg,.jpeg,.png,.webp,.gif,.mp3,.m4a,.wav";
export const MAX_SUBMISSION_FILE_BYTES = 10 * 1024 * 1024;

export type SubmissionTarget = {
  id: number;
  classId: number;
  classTitle?: string | null;
  title: string;
  dueAtUtc: string;
  maxScore: number;
  allowLate: boolean;
  submissionType: SubmissionType;
  instructions?: string | null;
};

type Mode = "text" | "file" | "link";
const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

/** Student hand-in: text / file (≤10 MB) / link, saved as draft then submitted; shows grade and feedback after. */
export default function SubmissionDrawer({ target, onClose, onChanged }: { target: SubmissionTarget | null; onClose: () => void; onChanged?: () => void }) {
  const { t, num, fmtFullDate, fmtTime, timeLeft, fileSize } = useI18n();
  const open = target !== null;
  const { data: mine, refetch, isLoading } = useApi<MyAssignmentSubmission>(target ? `Assignments/${target.id}/submission` : null, { id: `submission-${target?.id}` });
  const { data: list } = useApi<ClassAssignmentItem[]>(target && target.instructions === undefined ? `Assignments?classId=${target.classId}` : null, { id: `assignments-${target?.classId}` });
  const { run, busy } = useAction();
  const [bodyText, setBodyText] = useState("");
  const [linkUrl, setLinkUrl] = useState("");
  const [file, setFile] = useState<File | null>(null);
  const [mode, setMode] = useState<Mode>("text");
  const [error, setError] = useState("");
  const [over, setOver] = useState(false);
  const inputRef = useRef<HTMLInputElement>(null);

  const sub = mine?.exists ? mine.submission ?? null : null;
  const locked = sub ? !isDraftStatus(sub.status) : false;
  const instructions = target?.instructions ?? list?.find((a) => a.id === target?.id)?.instructions ?? null;
  const fields = useMemo(() => {
    if (!target) return [] as Mode[];
    const f: Mode[] = [];
    if (assignmentSubmissionFields.wantsText(target.submissionType)) f.push("text");
    if (assignmentSubmissionFields.wantsFile(target.submissionType)) f.push("file");
    if (assignmentSubmissionFields.wantsLink(target.submissionType)) f.push("link");
    return f;
  }, [target]);
  const lateClosed = target ? !target.allowLate && new Date(target.dueAtUtc).getTime() < Date.now() : false;
  const words = bodyText.trim() ? bodyText.trim().split(/\s+/).length : 0;

  useEffect(() => {
    setBodyText(sub?.bodyText ?? "");
    setLinkUrl(sub?.linkUrl ?? "");
    setFile(null);
    setError("");
  }, [sub?.id, sub?.bodyText, sub?.linkUrl, target?.id]);
  useEffect(() => {
    if (fields.length && !fields.includes(mode)) setMode(fields[0]);
  }, [fields, mode]);

  function pick(f: File | null) {
    if (f && f.size > MAX_SUBMISSION_FILE_BYTES) {
      setError(t("submit.tooBig"));
      setFile(null);
      return;
    }
    setError("");
    setFile(f);
  }

  async function send(submit: boolean) {
    if (!target) return;
    if (submit && lateClosed) {
      setError(t("submit.lateClosed"));
      return;
    }
    const form = new FormData();
    if (fields.includes("text")) form.append("bodyText", bodyText);
    if (fields.includes("link")) form.append("linkUrl", linkUrl);
    if (fields.includes("file") && file) form.append("file", file);
    const r = await run(submit ? `Assignments/${target.id}/submission/submit` : `Assignments/${target.id}/submission`, submit ? "POST" : "PUT", form, submit ? t("submit.sent") : t("submit.draftSaved"));
    if (r.ok) {
      setFile(null);
      void refetch();
      onChanged?.();
      if (submit) onClose();
    }
  }

  const due = target ? new Date(target.dueAtUtc).getTime() : 0;
  const soon = due - Date.now() < 86_400_000;
  const graded = sub?.score != null;

  return (
    <Drawer
      open={open}
      onClose={onClose}
      label={t("submit.label")}
      sub={target ? `${target.classTitle ? `${target.classTitle} · ` : ""}${t("submit.maxScore", { max: target.maxScore })}` : undefined}
      title={<span className={cx(target && isLatin(target.title) && "lat ltr")} style={{ display: "block", textAlign: "start" }}>{target?.title}</span>}
      footer={
        target && !locked ? (
          <>
            <button type="button" className="btn sec min-w-0 flex-1" disabled={busy} onClick={() => void send(false)}>
              {t("submit.saveDraft")}
            </button>
            <button type="button" className="btn pri min-w-0 flex-1" disabled={busy || lateClosed} onClick={() => void send(true)}>
              {t("submit.send")}
            </button>
          </>
        ) : undefined
      }
    >
      {target ? (
        <>
          <div className="flex items-center flex-wrap gap-2">
            <Pill tone={due < Date.now() ? "bad" : soon ? "warn" : "teal"}>
              {t("submit.due", { date: fmtFullDate(target.dueAtUtc), time: fmtTime(target.dueAtUtc) })}
              {due > Date.now() ? ` · ${timeLeft(target.dueAtUtc)}` : ""}
            </Pill>
            {target.allowLate ? <Pill tone="out">{t("submit.lateOk")}</Pill> : null}
            <Pill tone="out">{t("submit.type", { type: t(submissionTypeKey(target.submissionType)) })}</Pill>
          </div>
          {instructions ? (
            <div className="well flex flex-col gap-1">
              <b className="sm">{t("submit.instructions")}</b>
              <p className={cx("sm", isLatin(instructions) && "lat ltr")} style={{ whiteSpace: "pre-wrap", textAlign: "start" }}>
                {instructions}
              </p>
            </div>
          ) : null}

          {isLoading ? (
            <p className="sm mut">{t("common.loading")}</p>
          ) : locked && sub ? (
            <div className="flex flex-col gap-4">
              <div className="flex items-center gap-2 flex-wrap">
                <Pill tone={graded ? "ok" : "navy"}>{graded ? t("hw.scoreOf", { score: sub.score ?? 0, max: target.maxScore }) : t(submissionStatusKey(sub.status))}</Pill>
                {sub.isLate ? <Pill tone="warn">{t("submit.late")}</Pill> : null}
                {sub.submittedAt ? <span className="xs mut">{t("submit.sentAt", { date: fmtFullDate(sub.submittedAt) })}</span> : null}
              </div>
              {sub.rubricContent != null || sub.rubricOrganization != null || sub.rubricLanguage != null ? (
                <div className="grid grid-cols-3 gap-2">
                  {(
                    [
                      [t("submit.content"), sub.rubricContent],
                      [t("submit.organization"), sub.rubricOrganization],
                      [t("submit.language"), sub.rubricLanguage],
                    ] as Array<[string, number | null | undefined]>
                  ).map(([label, v]) => (
                    <div key={label} className="well flex flex-col gap-3" style={{ gap: 0, alignItems: "center" }}>
                      <span className="xs mut">{label}</span>
                      <b className="tabular-nums">{v == null ? "—" : num(v)}</b>
                    </div>
                  ))}
                </div>
              ) : null}
              {sub.feedback ? (
                <div className="note navy flex flex-col gap-3" style={{ alignItems: "stretch" }}>
                  <b className="sm">{t("submit.feedbackOf", { name: sub.gradedByName ?? t("submit.teacher") })}</b>
                  <span className="sm" style={{ whiteSpace: "pre-wrap" }}>
                    {sub.feedback}
                  </span>
                </div>
              ) : !graded ? (
                <p className="sm mut">{t("submit.waiting")}</p>
              ) : null}
              <div className="flex flex-col gap-2">
                <b className="sm">{t("submit.yours")}</b>
                {sub.bodyText ? (
                  <div className="well sm lat ltr" style={{ whiteSpace: "pre-wrap", textAlign: "left" }}>
                    {sub.bodyText}
                  </div>
                ) : null}
                {sub.linkUrl ? (
                  <a className="lnk sm ltr" href={sub.linkUrl} target="_blank" rel="noopener noreferrer">
                    {sub.linkUrl}
                  </a>
                ) : null}
                {sub.filePath ? (
                  <a className="btn sec sm" href={sub.filePath} target="_blank" rel="noopener noreferrer" style={{ alignSelf: "flex-start" }}>
                    <Icon name="download" size="s" />
                    {sub.originalFileName || t("submit.downloadFile")}
                  </a>
                ) : null}
              </div>
            </div>
          ) : (
            <div className="flex flex-col gap-4">
              {sub ? <span className="xs mut">{t("submit.statusContinue", { status: t(submissionStatusKey(sub.status)) })}</span> : null}
              {fields.length > 1 ? (
                <Seg<Mode>
                  items={fields.map((f) => ({ value: f, label: f === "text" ? t("submit.writeText") : f === "file" ? t("submit.uploadFile") : t("submit.link") }))}
                  value={mode}
                  onChange={setMode}
                  label={t("hw.type")}
                  stretch
                />
              ) : null}
              {mode === "text" ? (
                <label className="fld">
                  <span className="flex items-center gap-3 justify-between">
                    <span className="lbl">{t("submit.yourText")}</span>
                    <span className="xs mut tabular-nums">{t("submit.words", { count: words })}</span>
                  </span>
                  <textarea className="inp ltr lat" rows={9} style={{ fontSize: 15 }} value={bodyText} onChange={(e) => setBodyText(e.target.value)} />
                </label>
              ) : mode === "file" ? (
                <div
                  className={cx("drop", over && "over")}
                  onDragOver={(e) => {
                    e.preventDefault();
                    setOver(true);
                  }}
                  onDragLeave={() => setOver(false)}
                  onDrop={(e) => {
                    e.preventDefault();
                    setOver(false);
                    pick(e.dataTransfer.files?.[0] ?? null);
                  }}
                >
                  <Icon name="upload" size="l" />
                  <b>{file ? file.name : t("submit.dropFile")}</b>
                  <span className="xs mut">{file ? fileSize(file.size) : t("submit.fileTypes")}</span>
                  {sub?.originalFileName && !file ? <span className="xs">{t("submit.currentFile", { name: sub.originalFileName })}</span> : null}
                  <input ref={inputRef} type="file" hidden accept={SUBMISSION_FILE_ACCEPT} onChange={(e) => { pick(e.target.files?.[0] ?? null); e.target.value = ""; }} />
                  <button type="button" className="btn sec sm" onClick={() => inputRef.current?.click()}>
                    {t("submit.pickFile")}
                  </button>
                </div>
              ) : (
                <label className="fld">
                  <span className="lbl">{t("submit.link")}</span>
                  <input className="inp ltr" type="url" placeholder="https://" value={linkUrl} onChange={(e) => setLinkUrl(e.target.value)} />
                </label>
              )}
              {error ? (
                <div className="note bad" role="alert">
                  <Icon name="alert" />
                  <span className="sm">{error}</span>
                </div>
              ) : null}
              {lateClosed ? (
                <div className="note warn">
                  <Icon name="clock" />
                  <span className="sm">{t("submit.lateNote")}</span>
                </div>
              ) : (
                <p className="xs mut">{t("submit.afterSend")}</p>
              )}
            </div>
          )}
        </>
      ) : null}
    </Drawer>
  );
}
