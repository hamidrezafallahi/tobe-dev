"use client";

import Link from "next/link";
import { useEffect, useState } from "react";

import { Field, Icon, Pill } from "@components/ui/kit";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import type { ReviewEligibility } from "@models/index";
import { useAppSelector } from "@store/index";

const STATUS: Record<string, [MessageKey, "warn" | "ok" | "bad"]> = {
  Pending: ["review.status.Pending", "warn"],
  Approved: ["review.status.Approved", "ok"],
  Rejected: ["review.status.Rejected", "bad"],
};

/**
 * Review form for the teacher profile (teacherProfileId) or the institute (no id).
 * Explains who may post instead of failing silently.
 */
export default function ReviewForm({ teacherProfileId }: { teacherProfileId?: number }) {
  const { t } = useI18n();
  const { isAuthenticated, role } = useAppSelector((s) => s.auth);
  const [mounted, setMounted] = useState(false);
  useEffect(() => setMounted(true), []);
  const signedIn = mounted && isAuthenticated;
  const url = signedIn ? (teacherProfileId ? `Reviews/eligibility?teacherProfileId=${teacherProfileId}` : "Reviews/eligibility") : null;
  const { data: elig, refetch } = useApi<ReviewEligibility>(url, { id: `elig-${teacherProfileId ?? "inst"}` });
  const { run, busy } = useAction();
  const [rating, setRating] = useState(5);
  const [comment, setComment] = useState("");
  const [editing, setEditing] = useState(false);

  useEffect(() => {
    if (elig?.existing) {
      setRating(elig.existing.rating);
      setComment(elig.existing.comment);
    }
  }, [elig?.existing]);

  const who = teacherProfileId ? t("review.whoTeacher") : t("review.whoInstitute");

  if (!signedIn || role !== "Student") {
    return (
      <div className="note navy">
        <Icon name="info" />
        <div className="flex flex-col gap-1">
          <b>{t("review.title")}</b>
          <span className="sm">{t("review.afterApproval", { who })}</span>
          {!signedIn ? (
            <Link className="lnk sm" href="/login">
              {t("review.loginToReview")}
            </Link>
          ) : null}
        </div>
      </div>
    );
  }

  if (elig && !elig.canReview) {
    return (
      <div className="note navy">
        <Icon name="info" />
        <div className="flex flex-col gap-1">
          <b>{t("review.title")}</b>
          <span className="sm">{elig.reason || who}</span>
        </div>
      </div>
    );
  }

  const existing = elig?.existing;
  if (existing && !editing) {
    const [label, tone] = STATUS[existing.status] ? [t(STATUS[existing.status][0]), STATUS[existing.status][1]] : [existing.status, "warn" as const];
    return (
      <div className="card s flex flex-col gap-2">
        <div className="flex items-center gap-3 justify-between">
          <b className="sm">{t("review.yours")}</b>
          <Pill tone={tone}>{label}</Pill>
        </div>
        <p className="sm">«{existing.comment}»</p>
        {existing.moderationNote ? <p className="xs mut">{t("review.moderationNote", { note: existing.moderationNote })}</p> : null}
        <button type="button" className="btn sec sm" style={{ alignSelf: "flex-start" }} onClick={() => setEditing(true)}>
          <Icon name="edit" size="s" />
          {t("review.editAgain")}
        </button>
      </div>
    );
  }

  return (
    <form
      className="card s flex flex-col gap-4"
      onSubmit={async (e) => {
        e.preventDefault();
        const r = await run("Reviews", "POST", { teacherProfileId: teacherProfileId ?? null, rating, comment }, t("review.sent"));
        if (r.ok) {
          setEditing(false);
          void refetch();
        }
      }}
    >
      <b className="h4">{t("review.yours")}</b>
      <div className="flex items-center gap-1" role="radiogroup" aria-label={t("review.rating")}>
        {[1, 2, 3, 4, 5].map((i) => (
          <button
            key={i}
            type="button"
            role="radio"
            aria-checked={rating === i}
            aria-label={t("review.stars", { count: i })}
            className="btn ghost ic"
            style={{ color: i <= rating ? "#E2A429" : "var(--line)" }}
            onClick={() => setRating(i)}
          >
            <Icon name="star" size="l" className="fill" />
          </button>
        ))}
      </div>
      <Field label={t("review.text")} hint={t("review.nameHint")}>
        <textarea className="inp" rows={3} value={comment} onChange={(e) => setComment(e.target.value)} minLength={5} maxLength={1000} required />
      </Field>
      <div className="flex items-center gap-2">
        <button type="submit" className="btn pri" disabled={busy}>
          {t("review.submit")}
        </button>
        {editing ? (
          <button type="button" className="btn ghost" onClick={() => setEditing(false)}>
            {t("common.cancel")}
          </button>
        ) : null}
      </div>
    </form>
  );
}
