"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useEffect, useMemo, useState } from "react";

import { CANDO, MODE_FA } from "@components/site/blocks";
import { Chips, Field, Icon, Steps, cx } from "@components/ui/kit";
import { fa, faT, toLatinDigits } from "@lib/fa";
import { apiErrorOf, normalizeIranMobile } from "@lib/publicSite";
import { useCUDDataMutation } from "@services/apiService";

const FALLBACK_LANGUAGES = ["انگلیسی", "آلمانی", "فرانسوی", "ترکی استانبولی"];
const TIMES: Array<[string, string]> = [
  ["صبح", "صبح"],
  ["ظهر", "ظهر"],
  ["عصر", "عصر"],
  ["شب", "شب"],
];
const MODES: Array<[string, string, string]> = [
  ["Group", "گروهی آنلاین", "تا ۱۰ نفر"],
  ["SemiPrivate", "نیمه‌خصوصی", "۲ تا ۴ نفر"],
  ["Private", "خصوصی", "یک‌به‌یک"],
  ["Any", "فرقی ندارد", ""],
];

type Form = {
  firstName: string;
  lastName: string;
  phone: string;
  age: string;
  email: string;
  language: string;
  level: string;
  mode: string;
  times: string[];
  notes: string;
};

export default function PlacementRequestClient({ languages }: { languages: Array<{ language: string; count: number }> }) {
  const sp = useSearchParams();
  const langOptions = useMemo(
    () => (languages.length ? languages : FALLBACK_LANGUAGES.map((l) => ({ language: l, count: 0 }))),
    [languages]
  );
  const [step, setStep] = useState(1);
  const [done, setDone] = useState<null | { phone: string }>(null);
  const [errors, setErrors] = useState<Partial<Record<keyof Form, string>>>({});
  const [serverError, setServerError] = useState("");
  const [cud, { isLoading }] = useCUDDataMutation();
  const [f, setF] = useState<Form>({
    firstName: "",
    lastName: "",
    phone: "",
    age: "",
    email: "",
    language: langOptions[0]?.language ?? "انگلیسی",
    level: "?",
    mode: "Group",
    times: [],
    notes: "",
  });

  const classId = Number(sp.get("classId")) || null;

  useEffect(() => {
    const level = sp.get("level");
    const mode = sp.get("mode");
    const teacher = sp.get("teacher");
    setF((prev) => ({
      ...prev,
      level: level ? level.replace("+", "") : prev.level,
      mode: mode && MODES.some((m) => m[0] === mode) ? mode : prev.mode,
      notes: teacher ? `درخواست کلاس با ${teacher}` : prev.notes,
    }));
  }, [sp]);

  function set<K extends keyof Form>(k: K, v: Form[K]) {
    setF((p) => ({ ...p, [k]: v }));
    setErrors((e) => ({ ...e, [k]: undefined }));
  }

  function validateStep(s: number): boolean {
    const next: Partial<Record<keyof Form, string>> = {};
    if (s === 1) {
      if (!f.firstName.trim()) next.firstName = "نام را بنویسید.";
      if (!f.lastName.trim()) next.lastName = "نام خانوادگی را بنویسید.";
      if (!f.phone.trim()) next.phone = "شماره موبایل لازم است.";
      else if (!normalizeIranMobile(f.phone)) next.phone = "شماره باید شبیه ۰۹۱۲۱۲۳۴۵۶۷ باشد.";
      const age = Number(toLatinDigits(f.age.trim()));
      if (!f.age.trim()) next.age = "سن را بنویسید.";
      else if (!Number.isInteger(age) || age < 4 || age > 100) next.age = "سن باید بین ۴ تا ۱۰۰ باشد.";
      if (f.email.trim() && !/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(f.email.trim())) next.email = "ایمیل درست نیست.";
    }
    if (s === 2 && !f.language.trim()) next.language = "زبان را انتخاب کنید.";
    setErrors(next);
    return Object.keys(next).length === 0;
  }

  async function submit() {
    setServerError("");
    if (!validateStep(1)) {
      setStep(1);
      return;
    }
    const phone = normalizeIranMobile(f.phone)!;
    const result = await cud({
      url: "PlacementRequests",
      method: "POST",
      body: {
        firstName: f.firstName.trim(),
        lastName: f.lastName.trim(),
        phone,
        email: f.email.trim() || null,
        age: Number(toLatinDigits(f.age.trim())),
        language: f.language,
        currentLevel: f.level === "?" ? null : f.level,
        preferredMode: f.mode,
        preferredTime: f.times.length ? f.times.join("، ") : null,
        notes: f.notes.trim() || null,
        requestedClassId: classId,
      },
      id: "placement-request",
    });
    const err = apiErrorOf(result);
    if (!err) {
      setDone({ phone });
      return;
    }
    setServerError(err.status === 429 ? "تعداد درخواست‌ها زیاد است؛ چند دقیقه بعد دوباره تلاش کنید." : err.message || "ثبت درخواست ممکن نشد. دوباره تلاش کنید.");
  }

  if (done) {
    return (
      <div className="card raise col gap-l" style={{ alignItems: "center", textAlign: "center", paddingBlock: 36 }} role="status">
        <span className="ico l ok" style={{ width: 72, height: 72, borderRadius: "50%" }}>
          <Icon name="check" size="xl" />
        </span>
        <h2 className="h1">درخواست شما ثبت شد</h2>
        <p className="lead" style={{ textAlign: "center" }}>
          همکاران ما تا پایان یک روز کاری با شمارهٔ <b className="num ltr">{faT(done.phone)}</b> تماس می‌گیرند تا زمان آزمون را هماهنگ کنند.
        </p>
        <div className="well col gap-xs" style={{ width: "100%", maxWidth: 420, textAlign: "start" }}>
          <dl className="kv">
            <dt>زبان</dt>
            <dd>{f.language}</dd>
            <dt>سطح فعلی</dt>
            <dd>{f.level === "?" ? "نمی‌دانم" : f.level}</dd>
            <dt>نوع کلاس</dt>
            <dd>
              {MODE_FA[f.mode] ?? f.mode}
              {f.times.length ? ` · ${f.times.join("، ")}` : ""}
            </dd>
          </dl>
        </div>
        <div className="row wrap-r gap-s" style={{ justifyContent: "center" }}>
          <Link className="btn pri" href="/courses">
            دیدن دوره‌ها
          </Link>
          <button
            type="button"
            className="btn sec"
            onClick={() => {
              setDone(null);
              setStep(1);
              setF((p) => ({ ...p, firstName: "", lastName: "", phone: "", age: "", email: "", notes: "" }));
            }}
          >
            ثبت درخواست دیگر
          </button>
        </div>
      </div>
    );
  }

  return (
    <form
      className="card raise col gap-l"
      noValidate
      onSubmit={(e) => {
        e.preventDefault();
        if (step < 3) {
          if (validateStep(step)) setStep(step + 1);
        } else void submit();
      }}
    >
      <Steps labels={["مشخصات", "زبان و سطح", "نوع کلاس"]} current={step} />
      <div className="hr" />
      {classId ? (
        <div className="note">
          <Icon name="info" />
          <span className="sm">این درخواست برای کلاسی است که در صفحهٔ دوره انتخاب کردید؛ پذیرش همان را بررسی می‌کند.</span>
        </div>
      ) : null}

      {step === 1 ? (
        <div className="fgrid">
          <Field label="نام" error={errors.firstName}>
            <input className={cx("inp", errors.firstName && "err")} value={f.firstName} onChange={(e) => set("firstName", e.target.value)} autoComplete="given-name" name="firstName" />
          </Field>
          <Field label="نام خانوادگی" error={errors.lastName}>
            <input className={cx("inp", errors.lastName && "err")} value={f.lastName} onChange={(e) => set("lastName", e.target.value)} autoComplete="family-name" name="lastName" />
          </Field>
          <Field label="شماره موبایل" hint="با همین شماره برای هماهنگی تماس می‌گیریم." error={errors.phone}>
            <input className={cx("inp ltr", errors.phone && "err")} type="tel" inputMode="tel" placeholder="۰۹۱۲۱۲۳۴۵۶۷" value={f.phone} onChange={(e) => set("phone", e.target.value)} autoComplete="tel" name="phone" />
          </Field>
          <Field label="سن" error={errors.age}>
            <input className={cx("inp", errors.age && "err")} inputMode="numeric" placeholder="مثلاً ۲۵" value={f.age} onChange={(e) => set("age", e.target.value)} name="age" />
          </Field>
          <div className="full">
            <Field label="ایمیل" optional error={errors.email}>
              <input className={cx("inp ltr", errors.email && "err")} type="email" placeholder="name@example.com" value={f.email} onChange={(e) => set("email", e.target.value)} autoComplete="email" name="email" />
            </Field>
          </div>
        </div>
      ) : null}

      {step === 2 ? (
        <div className="col gap-l">
          <div className="col gap-s">
            <span className="lbl">زبان مورد نظر</span>
            <div className="opts" role="radiogroup" aria-label="زبان مورد نظر">
              {langOptions.map((l) => (
                <button key={l.language} type="button" role="radio" aria-checked={f.language === l.language} className={cx("opt-c", f.language === l.language && "on")} onClick={() => set("language", l.language)}>
                  <span className="rad" />
                  <span className="grow">{l.language}</span>
                  {l.count ? <span className="xs mut">{fa(l.count)} دوره</span> : null}
                </button>
              ))}
            </div>
          </div>
          <div className="col gap-s">
            <span className="lbl">
              سطح فعلی <span className="opt">(اختیاری)</span>
            </span>
            <Chips
              items={[{ value: "?", label: "نمی‌دانم" }, ...CANDO.map(([l]) => ({ value: l, label: l }))]}
              value={f.level}
              onChange={(v) => set("level", v)}
              label="سطح فعلی"
            />
            <p className="hint">{f.level === "?" ? "اشکالی ندارد؛ آزمون تعیین سطح دقیقاً برای همین است." : CANDO.find(([l]) => l === f.level)?.[2] ?? ""}</p>
          </div>
        </div>
      ) : null}

      {step === 3 ? (
        <div className="col gap-l">
          <div className="col gap-s">
            <span className="lbl">نوع کلاس مورد نظر</span>
            <div className="opts" role="radiogroup" aria-label="نوع کلاس">
              {MODES.map(([k, t, x]) => (
                <button key={k} type="button" role="radio" aria-checked={f.mode === k} className={cx("opt-c", f.mode === k && "on")} onClick={() => set("mode", k)}>
                  <span className="rad" />
                  <span className="grow">{t}</span>
                  {x ? <span className="xs mut">{x}</span> : null}
                </button>
              ))}
            </div>
          </div>
          <div className="col gap-s">
            <span className="lbl">
              زمان مناسب <span className="opt">(اختیاری، چند انتخاب)</span>
            </span>
            <Chips
              items={TIMES.map(([v, l]) => ({ value: v, label: l }))}
              value={f.times}
              onChange={(v) => set("times", f.times.includes(v) ? f.times.filter((t) => t !== v) : [...f.times, v])}
              label="زمان مناسب"
            />
          </div>
          <Field label="توضیحات" optional>
            <textarea className="inp" rows={3} placeholder="مثلاً برای مهاجرت کاری به آیلتس نیاز دارم" value={f.notes} onChange={(e) => set("notes", e.target.value)} maxLength={1000} />
          </Field>
        </div>
      ) : null}

      {serverError ? (
        <div className="note bad" role="alert">
          <Icon name="alert" />
          <span className="sm">{serverError}</span>
        </div>
      ) : null}

      <div className="row between gap-s" style={{ marginTop: 8 }}>
        {step > 1 ? (
          <button type="button" className="btn sec" onClick={() => setStep(step - 1)}>
            <Icon name="arrowR" />
            قبلی
          </button>
        ) : (
          <span />
        )}
        <button type="submit" className="btn pri" disabled={isLoading}>
          {step < 3 ? (
            <>
              بعدی
              <Icon name="arrowL" />
            </>
          ) : isLoading ? (
            "در حال ثبت…"
          ) : (
            "ثبت درخواست"
          )}
        </button>
      </div>
    </form>
  );
}
