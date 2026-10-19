"use client";

import { useEffect, useMemo, useRef, useState } from "react";

import { Icon, Pill, Seg, cx } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { fa, fullDateFa, leftFa, sizeFa, timeFa } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import {
  assignmentSubmissionFields,
  isDraftStatus,
  submissionStatusLabel,
  submissionTypeLabel,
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
      setError("حجم فایل بیش از ۱۰ مگابایت است.");
      setFile(null);
      return;
    }
    setError("");
    setFile(f);
  }

  async function send(submit: boolean) {
    if (!target) return;
    if (submit && lateClosed) {
      setError("مهلت گذشته و تحویل با تأخیر برای این تکلیف مجاز نیست.");
      return;
    }
    const form = new FormData();
    if (fields.includes("text")) form.append("bodyText", bodyText);
    if (fields.includes("link")) form.append("linkUrl", linkUrl);
    if (fields.includes("file") && file) form.append("file", file);
    const r = await run(submit ? `Assignments/${target.id}/submission/submit` : `Assignments/${target.id}/submission`, submit ? "POST" : "PUT", form, submit ? "تکلیف ارسال شد. استاد پس از تصحیح نمره می‌دهد." : "پیش‌نویس ذخیره شد");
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
      label="تحویل تکلیف"
      sub={target ? `${target.classTitle ? `${target.classTitle} · ` : ""}نمرهٔ کل ${fa(target.maxScore)}` : undefined}
      title={<span className={cx(target && isLatin(target.title) && "lat ltr")} style={{ display: "block", textAlign: "start" }}>{target?.title}</span>}
      footer={
        target && !locked ? (
          <>
            <button type="button" className="btn sec grow" disabled={busy} onClick={() => void send(false)}>
              ذخیرهٔ پیش‌نویس
            </button>
            <button type="button" className="btn pri grow" disabled={busy || lateClosed} onClick={() => void send(true)}>
              ارسال تکلیف
            </button>
          </>
        ) : undefined
      }
    >
      {target ? (
        <>
          <div className="row wrap-r gap-s">
            <Pill tone={due < Date.now() ? "bad" : soon ? "warn" : "teal"}>
              مهلت: {fullDateFa(target.dueAtUtc)} {timeFa(target.dueAtUtc)}
              {due > Date.now() ? ` · ${leftFa(target.dueAtUtc)}` : ""}
            </Pill>
            {target.allowLate ? <Pill tone="out">تحویل با تأخیر مجاز است</Pill> : null}
            <Pill tone="out">نوع تحویل: {submissionTypeLabel(target.submissionType)}</Pill>
          </div>
          {instructions ? (
            <div className="well col gap-xs">
              <b className="sm">دستور کار</b>
              <p className={cx("sm", isLatin(instructions) && "lat ltr")} style={{ whiteSpace: "pre-wrap", textAlign: "start" }}>
                {instructions}
              </p>
            </div>
          ) : null}

          {isLoading ? (
            <p className="sm mut">در حال بارگذاری…</p>
          ) : locked && sub ? (
            <div className="col gap-m">
              <div className="row gap-s wrap-r">
                <Pill tone={graded ? "ok" : "navy"}>{graded ? `نمره: ${fa(sub.score ?? 0)} از ${fa(target.maxScore)}` : submissionStatusLabel(sub.status)}</Pill>
                {sub.isLate ? <Pill tone="warn">با تأخیر</Pill> : null}
                {sub.submittedAt ? <span className="xs mut">ارسال: {fullDateFa(sub.submittedAt)}</span> : null}
              </div>
              {sub.rubricContent != null || sub.rubricOrganization != null || sub.rubricLanguage != null ? (
                <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 3, ["--cm" as string]: 3, gap: 8 }}>
                  {(
                    [
                      ["محتوا", sub.rubricContent],
                      ["ساختار", sub.rubricOrganization],
                      ["زبان", sub.rubricLanguage],
                    ] as Array<[string, number | null | undefined]>
                  ).map(([t, v]) => (
                    <div key={t} className="well col" style={{ gap: 0, alignItems: "center" }}>
                      <span className="xs mut">{t}</span>
                      <b className="num">{v == null ? "—" : fa(v)}</b>
                    </div>
                  ))}
                </div>
              ) : null}
              {sub.feedback ? (
                <div className="note navy col" style={{ alignItems: "stretch" }}>
                  <b className="sm">بازخورد {sub.gradedByName ?? "استاد"}</b>
                  <span className="sm" style={{ whiteSpace: "pre-wrap" }}>
                    {sub.feedback}
                  </span>
                </div>
              ) : !graded ? (
                <p className="sm mut">تکلیف شما رسیده است؛ پس از تصحیح، نمره و بازخورد اینجا نمایش داده می‌شود.</p>
              ) : null}
              <div className="col gap-s">
                <b className="sm">تحویل شما</b>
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
                    {sub.originalFileName || "دانلود فایل"}
                  </a>
                ) : null}
              </div>
            </div>
          ) : (
            <div className="col gap-m">
              {sub ? <span className="xs mut">وضعیت: {submissionStatusLabel(sub.status)} · می‌توانید ادامه دهید و ارسال کنید.</span> : null}
              {fields.length > 1 ? (
                <Seg<Mode>
                  items={fields.map((f) => ({ value: f, label: f === "text" ? "نوشتن متن" : f === "file" ? "آپلود فایل" : "لینک" }))}
                  value={mode}
                  onChange={setMode}
                  label="نوع تحویل"
                  stretch
                />
              ) : null}
              {mode === "text" ? (
                <label className="fld">
                  <span className="row between">
                    <span className="lbl">متن شما</span>
                    <span className="xs mut num">{fa(words)} کلمه</span>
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
                  <b>{file ? file.name : "فایل را اینجا رها کنید یا انتخاب کنید"}</b>
                  <span className="xs mut">{file ? sizeFa(file.size) : "PDF، Word، متن، تصویر، صوت (mp3, m4a, wav) · حداکثر ۱۰ مگابایت"}</span>
                  {sub?.originalFileName && !file ? <span className="xs">فایل فعلی: {sub.originalFileName}</span> : null}
                  <input ref={inputRef} type="file" hidden accept={SUBMISSION_FILE_ACCEPT} onChange={(e) => { pick(e.target.files?.[0] ?? null); e.target.value = ""; }} />
                  <button type="button" className="btn sec sm" onClick={() => inputRef.current?.click()}>
                    انتخاب فایل
                  </button>
                </div>
              ) : (
                <label className="fld">
                  <span className="lbl">لینک</span>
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
                  <span className="sm">مهلت گذشته است و تحویل با تأخیر برای این تکلیف مجاز نیست. پیش‌نویس را می‌توانید ذخیره کنید.</span>
                </div>
              ) : (
                <p className="xs mut">بعد از ارسال، تا قبل از تصحیح استاد امکان ویرایش نیست؛ اگر استاد برگرداند، دوباره می‌توانید بفرستید.</p>
              )}
            </div>
          )}
        </>
      ) : null}
    </Drawer>
  );
}
