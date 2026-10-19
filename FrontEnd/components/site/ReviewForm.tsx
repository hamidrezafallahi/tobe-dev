"use client";

import Link from "next/link";
import { useEffect, useState } from "react";

import { Field, Icon, Pill } from "@components/ui/kit";
import { fa } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import type { ReviewEligibility } from "@models/index";
import { useAppSelector } from "@store/index";

const STATUS: Record<string, [string, "warn" | "ok" | "bad"]> = {
  Pending: ["در انتظار تأیید پذیرش", "warn"],
  Approved: ["منتشرشده", "ok"],
  Rejected: ["رد شد", "bad"],
};

/**
 * Review form for the teacher profile (teacherProfileId) or the institute (no id).
 * Explains who may post instead of failing silently.
 */
export default function ReviewForm({ teacherProfileId }: { teacherProfileId?: number }) {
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

  const who = teacherProfileId
    ? "فقط زبان‌آموزانی که با این استاد کلاس داشته‌اند می‌توانند نظر بدهند."
    : "زبان‌آموزان مؤسسه می‌توانند نظر بدهند.";

  if (!signedIn || role !== "Student") {
    return (
      <div className="note navy">
        <Icon name="info" />
        <div className="col gap-xs">
          <b>ثبت نظر</b>
          <span className="sm">{who} نظر بعد از تأیید پذیرش نمایش داده می‌شود.</span>
          {!signedIn ? (
            <Link className="lnk sm" href="/login">
              ورود برای ثبت نظر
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
        <div className="col gap-xs">
          <b>ثبت نظر</b>
          <span className="sm">{elig.reason || who}</span>
        </div>
      </div>
    );
  }

  const existing = elig?.existing;
  if (existing && !editing) {
    const [label, tone] = STATUS[existing.status] ?? [existing.status, "warn"];
    return (
      <div className="card s col gap-s">
        <div className="row between">
          <b className="sm">نظر شما</b>
          <Pill tone={tone}>{label}</Pill>
        </div>
        <p className="sm">«{existing.comment}»</p>
        {existing.moderationNote ? <p className="xs mut">یادداشت پذیرش: {existing.moderationNote}</p> : null}
        <button type="button" className="btn sec sm" style={{ alignSelf: "flex-start" }} onClick={() => setEditing(true)}>
          <Icon name="edit" size="s" />
          ویرایش (دوباره بررسی می‌شود)
        </button>
      </div>
    );
  }

  return (
    <form
      className="card s col gap-m"
      onSubmit={async (e) => {
        e.preventDefault();
        const r = await run("Reviews", "POST", { teacherProfileId: teacherProfileId ?? null, rating, comment }, "نظر شما ثبت شد و پس از تأیید نمایش داده می‌شود.");
        if (r.ok) {
          setEditing(false);
          void refetch();
        }
      }}
    >
      <b className="h4">نظر شما</b>
      <div className="row gap-xs" role="radiogroup" aria-label="امتیاز">
        {[1, 2, 3, 4, 5].map((i) => (
          <button
            key={i}
            type="button"
            role="radio"
            aria-checked={rating === i}
            aria-label={`${fa(i)} ستاره`}
            className="btn ghost ic"
            style={{ color: i <= rating ? "#E2A429" : "var(--line)" }}
            onClick={() => setRating(i)}
          >
            <Icon name="star" size="l" className="fill" />
          </button>
        ))}
      </div>
      <Field label="متن نظر" hint="نام شما به شکل «نام و حرف اول نام خانوادگی» نمایش داده می‌شود.">
        <textarea className="inp" rows={3} value={comment} onChange={(e) => setComment(e.target.value)} minLength={5} maxLength={1000} required />
      </Field>
      <div className="row gap-s">
        <button type="submit" className="btn pri" disabled={busy}>
          ارسال نظر
        </button>
        {editing ? (
          <button type="button" className="btn ghost" onClick={() => setEditing(false)}>
            انصراف
          </button>
        ) : null}
      </div>
    </form>
  );
}
