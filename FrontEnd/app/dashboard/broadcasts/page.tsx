"use client";

import { useState, type FormEvent } from "react";

import ResponsiveList from "@components/ui/ResponsiveList";
import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import type { BroadcastAudience, NotificationBroadcastItem } from "@models/index";
import { useAppSelector } from "@store/index";

const AUDIENCES: BroadcastAudience[] = ["AllStudents", "AllTeachers", "AllStaff", "Class", "Course", "Program", "AllUsers"];
const TITLE_MAX = 120;
const BODY_MAX = 500;

type Option = { id: number; label: string };

/** Director and staff: a notification to everyone, to one role, or to the students of one class, course or program. */
export default function BroadcastsPage() {
  const { t, num, ago } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);

  const [audience, setAudience] = useState<BroadcastAudience>("AllStudents");
  const [targetId, setTargetId] = useState("");
  // Null until edited, so the default follows the interface language.
  const [title, setTitle] = useState<string | null>(null);
  const [body, setBody] = useState("");
  const [confirming, setConfirming] = useState(false);
  const { run, busy } = useAction();

  const history = useApi<NotificationBroadcastItem[]>(staff ? "NotificationBroadcasts" : null, { id: "broadcasts" });
  const classes = useApi<Array<{ id: number; title: string; termName?: string | null }>>(staff && audience === "Class" ? "Classes" : null, { id: "classes-all" });
  const courses = useApi<Array<{ id: number; name: string; programName: string }>>(staff && audience === "Course" ? "Courses" : null, { id: "courses" });
  const programs = useApi<Array<{ id: number; name: string }>>(staff && audience === "Program" ? "Programs" : null, { id: "programs" });

  const needsTarget = audience === "Class" || audience === "Course" || audience === "Program";
  const options: Option[] =
    audience === "Class"
      ? (classes.data ?? []).map((c) => ({ id: c.id, label: [c.title, c.termName].filter(Boolean).join(" · ") }))
      : audience === "Course"
        ? (courses.data ?? []).map((c) => ({ id: c.id, label: `${c.name} · ${c.programName}` }))
        : audience === "Program"
          ? (programs.data ?? []).map((p) => ({ id: p.id, label: p.name }))
          : [];

  const audienceReady = staff && (!needsTarget || Boolean(targetId));
  const count = useApi<{ recipientCount: number }>(
    audienceReady ? `NotificationBroadcasts/audience-count?audience=${audience}${needsTarget ? `&targetId=${targetId}` : ""}` : null
  );
  const recipients = count.data?.recipientCount;
  const finalTitle = (title ?? t("broadcast.defaultTitle")).trim();
  const canSend = audienceReady && Boolean(body.trim()) && Boolean(recipients);

  function pickAudience(next: BroadcastAudience) {
    setAudience(next);
    setTargetId("");
  }

  function askToSend(e: FormEvent) {
    e.preventDefault();
    if (!canSend) return;
    void count.refetch();
    setConfirming(true);
  }

  async function send() {
    const r = await run(
      "NotificationBroadcasts",
      "POST",
      { audience, targetId: needsTarget ? Number(targetId) : null, title: finalTitle, body: body.trim() },
      t("broadcast.sent")
    );
    setConfirming(false);
    if (!r.ok) return;
    setBody("");
    setTitle(null);
    void history.refetch();
  }

  return (
    <DashShell title={t("broadcast.title")}>
      <PageHead title={t("broadcast.title")} sub={t("broadcast.sub")} />
      {!staff ? (
        <Empty icon="lock" title={t("broadcast.staffOnlyT")} text={t("broadcast.staffOnlyS")} />
      ) : (
        <div className="grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "420px" }}>
          <form className="card flex flex-col gap-4" onSubmit={askToSend}>
            <Field label={t("broadcast.audience")}>
              <select className="inp" value={audience} onChange={(e) => pickAudience(e.target.value as BroadcastAudience)}>
                {AUDIENCES.map((a) => (
                  <option key={a} value={a}>
                    {t(`broadcast.aud.${a}`)}
                  </option>
                ))}
              </select>
            </Field>
            {needsTarget ? (
              <Field label={t(`broadcast.target.${audience}`)}>
                <select className="inp" value={targetId} onChange={(e) => setTargetId(e.target.value)} required>
                  <option value="">{t("broadcast.pick")}</option>
                  {options.map((o) => (
                    <option key={o.id} value={o.id}>
                      {o.label}
                    </option>
                  ))}
                </select>
              </Field>
            ) : null}
            <Field label={t("broadcast.titleLabel")}>
              <input className="inp" value={title ?? t("broadcast.defaultTitle")} maxLength={TITLE_MAX} onChange={(e) => setTitle(e.target.value)} />
            </Field>
            <Field label={t("broadcast.text")} hint={t("broadcast.textCount", { count: body.length, max: BODY_MAX })}>
              <textarea className="inp" rows={5} value={body} maxLength={BODY_MAX} placeholder={t("broadcast.textPlaceholder")} onChange={(e) => setBody(e.target.value)} required />
            </Field>
            {audienceReady && recipients != null ? (
              <div className={recipients ? "note navy" : "note bad"} role="status">
                <Icon name={recipients ? "users" : "alert"} />
                <span className="sm">{recipients ? t("broadcast.willReach", { count: recipients }) : t("broadcast.noRecipients")}</span>
              </div>
            ) : null}
            <div>
              <button type="submit" className="btn pri" disabled={busy || !canSend}>
                <Icon name="megaphone" size="s" />
                {t("broadcast.send")}
              </button>
            </div>
          </form>

          <section className="card flex flex-col gap-4">
            <b className="h3">{t("broadcast.history")}</b>
            {history.isLoading ? (
              <LoadingCards n={2} />
            ) : history.error ? (
              <ErrorNote text={history.error} onRetry={() => void history.refetch()} />
            ) : (history.data ?? []).length === 0 ? (
              <Empty icon="megaphone" title={t("broadcast.emptyT")} text={t("broadcast.emptyS")} />
            ) : (
              <ResponsiveList>{(history.data ?? []).map((b) => (
                <div key={b.id} className="flex flex-col gap-1" style={{ padding: 12, borderRadius: 12, background: "var(--paper)" }}>
                  <div className="flex items-center justify-between flex-wrap gap-2">
                    <b className="sm">{b.title}</b>
                    <Pill tone="out">{b.targetName ?? t(`broadcast.aud.${b.audience}`)}</Pill>
                  </div>
                  <span className="sm" style={{ whiteSpace: "pre-line", overflowWrap: "anywhere" }}>
                    {b.body}
                  </span>
                  <span className="xs mut">
                    {b.authorName} · {ago(b.publishedAt)} · {t("broadcast.reached", { count: num(b.recipientCount) })}
                  </span>
                </div>
              ))}</ResponsiveList>
            )}
          </section>
        </div>
      )}

      <Modal
        open={confirming}
        onClose={() => setConfirming(false)}
        title={t("broadcast.confirmT")}
        footer={
          <>
            <button type="button" className="btn sec min-w-0 flex-1" onClick={() => setConfirming(false)}>
              {t("common.cancel")}
            </button>
            <button type="button" className="btn pri min-w-0 flex-1" disabled={busy || !recipients} onClick={() => void send()}>
              {t("broadcast.send")}
            </button>
          </>
        }
      >
        <p className="sm">{t("broadcast.confirmS", { title: finalTitle, count: recipients ?? 0 })}</p>
      </Modal>
    </DashShell>
  );
}
