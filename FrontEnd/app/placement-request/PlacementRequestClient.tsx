"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useEffect, useMemo, useState } from "react";

import { CANDO, MODE_KEY } from "@components/site/blocks";
import { Chips, Field, Icon, Steps, cx } from "@components/ui/kit";
import { errorText, failureFromRtk } from "@lib/errors";
import { toLatinDigits } from "@lib/fa";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { publicContactPhoneForApi } from "@lib/fa";
import type { PlacementClass } from "@lib/programPublic";
import { useCUDDataMutation } from "@services/apiService";

/* Values sent to the API stay Persian (reception reads them); only their labels follow the UI language. */
const FALLBACK_LANGUAGES: Array<[value: string, label: MessageKey]> = [
  ["انگلیسی", "placementForm.lang.english"],
  ["آلمانی", "placementForm.lang.german"],
  ["فرانسوی", "placementForm.lang.french"],
  ["ترکی استانبولی", "placementForm.lang.turkish"],
];
const TIMES: Array<[value: string, label: MessageKey]> = [
  ["صبح", "placementForm.time.morning"],
  ["ظهر", "placementForm.time.noon"],
  ["عصر", "placementForm.time.afternoon"],
  ["شب", "placementForm.time.night"],
];
const MODES: Array<[string, MessageKey, MessageKey | null]> = [
  ["Group", "placementForm.mode.groupT", "placementForm.mode.groupS"],
  ["InPerson", "placementForm.mode.inPersonT", "placementForm.mode.inPersonS"],
  ["SemiPrivate", "placementForm.mode.semiT", "placementForm.mode.semiS"],
  ["Private", "placementForm.mode.privateT", "placementForm.mode.privateS"],
  ["Any", "placementForm.mode.anyT", null],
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

export default function PlacementRequestClient({ languages, selection, invalidSelection }: { languages: Array<{ language: string; count: number }>; selection: PlacementClass | null; invalidSelection: boolean }) {
  const { t, digits } = useI18n();
  const sp = useSearchParams();
  const langOptions = useMemo<Array<{ language: string; count: number; label?: MessageKey }>>(
    () => (languages.length ? languages : FALLBACK_LANGUAGES.map(([language, label]) => ({ language, count: 0, label }))),
    [languages]
  );
  const timeLabel = (v: string) => {
    const key = TIMES.find(([value]) => value === v)?.[1];
    return key ? t(key) : v;
  };
  const [step, setStep] = useState(1);
  const [done, setDone] = useState<null | { phone: string }>(null);
  const [errors, setErrors] = useState<Partial<Record<keyof Form, MessageKey>>>({});
  const [serverError, setServerError] = useState("");
  const [cud, { isLoading }] = useCUDDataMutation();
  const [f, setF] = useState<Form>({
    firstName: "",
    lastName: "",
    phone: "",
    age: "",
    email: "",
    language: selection?.language ?? langOptions[0]?.language ?? "انگلیسی",
    level: "?",
    mode: "Group",
    times: [],
    notes: "",
  });

  const classId = selection?.classId ?? null;

  useEffect(() => {
    const level = sp.get("level");
    const mode = sp.get("mode");
    const teacher = sp.get("teacher");
    setF((prev) => ({
      ...prev,
      level: !selection && level ? level.replace("+", "") : prev.level,
      mode: mode && MODES.some((m) => m[0] === mode) ? mode : prev.mode,
      notes: teacher ? t("placementForm.teacherNote", { teacher }) : prev.notes,
    }));
    // Runs when the query changes; t only changes with the language, which must not overwrite typed notes.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sp]);

  function set<K extends keyof Form>(k: K, v: Form[K]) {
    setF((p) => ({ ...p, [k]: v }));
    setErrors((e) => ({ ...e, [k]: undefined }));
  }

  function validateStep(s: number): boolean {
    const next: Partial<Record<keyof Form, MessageKey>> = {};
    if (s === 1) {
      if (!f.firstName.trim()) next.firstName = "placementForm.errFirst";
      if (!f.lastName.trim()) next.lastName = "placementForm.errLast";
      if (!f.phone.trim()) next.phone = "placementForm.errPhoneRequired";
      else if (!publicContactPhoneForApi(f.phone)) next.phone = "placementForm.errPhone";
      const age = Number(toLatinDigits(f.age.trim()));
      if (!f.age.trim()) next.age = "placementForm.errAgeRequired";
      else if (!Number.isInteger(age) || age < 4 || age > 100) next.age = "placementForm.errAge";
      if (f.email.trim() && !/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(f.email.trim())) next.email = "placementForm.errEmail";
    }
    if (s === 2 && !f.language.trim()) next.language = "placementForm.errLanguage";
    setErrors(next);
    return Object.keys(next).length === 0;
  }

  async function submit() {
    setServerError("");
    if (invalidSelection || isLoading) return;
    if (!validateStep(1)) {
      setStep(1);
      return;
    }
    const phone = publicContactPhoneForApi(f.phone)!;
    const result = await cud({
      url: "PlacementRequests",
      method: "POST",
      body: {
        firstName: f.firstName.trim(),
        lastName: f.lastName.trim(),
        phone,
        email: f.email.trim() || null,
        age: Number(toLatinDigits(f.age.trim())),
        language: selection?.language ?? f.language,
        currentLevel: f.level === "?" ? null : f.level,
        preferredMode: f.mode,
        preferredTime: f.times.length ? f.times.join("، ") : null,
        notes: f.notes.trim() || null,
        requestedClassId: classId,
      },
      id: "placement-request",
    });
    const failure = failureFromRtk(result);
    if (!failure) {
      setDone({ phone });
      return;
    }
    setServerError(errorText(failure));
  }

  const err = (k: keyof Form) => (errors[k] ? t(errors[k]) : undefined);
  const langLabel = (v: string) => {
    const opt = langOptions.find((l) => l.language === v);
    return opt?.label ? t(opt.label) : v;
  };

  if (done) {
    return (
      <div className="card raise flex flex-col gap-6" style={{ alignItems: "center", textAlign: "center", paddingBlock: 36 }} role="status">
        <span className="ico l ok" style={{ width: 72, height: 72, borderRadius: "50%" }}>
          <Icon name="check" size="xl" />
        </span>
        <h2 className="h1">{t("placementForm.doneH")}</h2>
        <p className="lead" style={{ textAlign: "center" }}>
          {t("placementForm.doneText", { phone: digits(done.phone) })}
        </p>
        <div className="well flex flex-col gap-1" style={{ width: "100%", maxWidth: 420, textAlign: "start" }}>
          <dl className="kv">
            <dt>{t("placementForm.language")}</dt>
            <dd>{langLabel(f.language)}</dd>
            <dt>{t("placementForm.currentLevel")}</dt>
            <dd>{f.level === "?" ? t("placementForm.dontKnow") : f.level}</dd>
            <dt>{t("placementForm.classType")}</dt>
            <dd>
              {MODE_KEY[f.mode] ? t(MODE_KEY[f.mode]) : f.mode}
              {f.times.length ? ` · ${f.times.map(timeLabel).join(t("fmt.listSep"))}` : ""}
            </dd>
          </dl>
        </div>
        <div className="flex items-center flex-wrap gap-2" style={{ justifyContent: "center" }}>
          <Link className="btn pri" href="/programs">
            {t("placementForm.seeCourses")}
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
            {t("placementForm.another")}
          </button>
        </div>
      </div>
    );
  }

  return (
    <form
      className="card raise flex flex-col gap-6"
      noValidate
      onSubmit={(e) => {
        e.preventDefault();
        if (step < 3) {
          if (validateStep(step)) setStep(step + 1);
        } else void submit();
      }}
    >
      <Steps labels={[t("placementForm.stepInfo"), t("placementForm.stepLanguage"), t("placementForm.stepMode")]} current={step} />
      <div className="m-0 h-px border-0 bg-(--line-2)" />
      {invalidSelection ? <div className="note warn flex flex-col gap-2" role="alert"><span>{t("programPublic.selectionUnavailable")}</span><Link className="btn sec" href="/placement-request">{t("programPublic.generalRequest")}</Link><Link href="/programs" className="lnk">{t("programPublic.title")}</Link></div> : null}
      {selection ? <div className="well flex flex-col gap-2" data-testid="selected-placement-class"><b>{selection.title} · {selection.level}</b><span>{selection.programName ?? selection.language} · {selection.termName}</span><span className="sm mut">{t("programPublic.requestNote")}</span><Link className="lnk" href="/placement-request">{t("programPublic.generalRequest")}</Link></div> : null}

      {step === 1 ? (
        <div className="fgrid">
          <Field label={t("placementForm.firstName")} error={err("firstName")}>
            <input className={cx("inp", errors.firstName && "err")} value={f.firstName} onChange={(e) => set("firstName", e.target.value)} autoComplete="given-name" name="firstName" />
          </Field>
          <Field label={t("placementForm.lastName")} error={err("lastName")}>
            <input className={cx("inp", errors.lastName && "err")} value={f.lastName} onChange={(e) => set("lastName", e.target.value)} autoComplete="family-name" name="lastName" />
          </Field>
          <Field label={t("placementForm.mobile")} hint={t("placementForm.mobileHint")} error={err("phone")}>
            <input className={cx("inp ltr", errors.phone && "err")} type="tel" inputMode="tel" placeholder={t("placementForm.mobilePlaceholder")} value={f.phone} onChange={(e) => set("phone", e.target.value)} autoComplete="tel" name="phone" maxLength={128} />
          </Field>
          <Field label={t("placementForm.age")} error={err("age")}>
            <input className={cx("inp", errors.age && "err")} inputMode="numeric" placeholder={t("placementForm.agePlaceholder")} value={f.age} onChange={(e) => set("age", e.target.value)} name="age" />
          </Field>
          <div className="full">
            <Field label={t("placementForm.email")} optional error={err("email")}>
              <input className={cx("inp ltr", errors.email && "err")} type="email" placeholder="name@example.com" value={f.email} onChange={(e) => set("email", e.target.value)} autoComplete="email" name="email" />
            </Field>
          </div>
        </div>
      ) : null}

      {step === 2 ? (
        <div className="flex flex-col gap-6">
          <div className="flex flex-col gap-2">
            <span className="lbl">{t("placementForm.wantedLanguage")}</span>
            <div className="opts" role="radiogroup" aria-label={t("placementForm.wantedLanguage")}>
              {(selection ? [{language:selection.language,count:0,label:undefined}] : langOptions).map((l) => (
                <button key={l.language} type="button" role="radio" aria-checked={f.language === l.language} className={cx("opt-c", f.language === l.language && "on")} onClick={() => set("language", l.language)}>
                  <span className="rad" />
                  <span className="min-w-0 flex-1">{l.label ? t(l.label) : l.language}</span>
                  {l.count ? <span className="xs mut">{t("placementForm.courses", { count: l.count })}</span> : null}
                </button>
              ))}
            </div>
          </div>
          <div className="flex flex-col gap-2">
            <span className="lbl">
              {t("placementForm.currentLevel")} <span className="opt">{t("placementForm.optional")}</span>
            </span>
            <Chips
              items={[{ value: "?", label: t("placementForm.dontKnow") }, ...CANDO.map(([l]) => ({ value: l, label: l }))]}
              value={f.level}
              onChange={(v) => set("level", v)}
              label={t("placementForm.currentLevel")}
            />
            <p className="hint">{f.level === "?" ? t("placementForm.levelUnknownHint") : (() => {
              const can = CANDO.find(([l]) => l === f.level)?.[2];
              return can ? t(can) : "";
            })()}</p>
          </div>
        </div>
      ) : null}

      {step === 3 ? (
        <div className="flex flex-col gap-6">
          <div className="flex flex-col gap-2">
            <span className="lbl">{t("placementForm.wantedMode")}</span>
            <div className="opts" role="radiogroup" aria-label={t("placementForm.classType")}>
              {MODES.map(([k, title, sub]) => (
                <button key={k} type="button" role="radio" aria-checked={f.mode === k} className={cx("opt-c", f.mode === k && "on")} onClick={() => set("mode", k)}>
                  <span className="rad" />
                  <span className="min-w-0 flex-1">{t(title)}</span>
                  {sub ? <span className="xs mut">{t(sub)}</span> : null}
                </button>
              ))}
            </div>
          </div>
          <div className="flex flex-col gap-2">
            <span className="lbl">
              {t("placementForm.goodTime")} <span className="opt">{t("placementForm.optionalMulti")}</span>
            </span>
            <Chips
              items={TIMES.map(([v, l]) => ({ value: v, label: t(l) }))}
              value={f.times}
              onChange={(v) => set("times", f.times.includes(v) ? f.times.filter((x) => x !== v) : [...f.times, v])}
              label={t("placementForm.goodTime")}
            />
          </div>
          <Field label={t("placementForm.notes")} optional>
            <textarea className="inp" rows={3} placeholder={t("placementForm.notesPlaceholder")} value={f.notes} onChange={(e) => set("notes", e.target.value)} maxLength={1000} />
          </Field>
        </div>
      ) : null}

      {serverError ? (
        <div className="note bad" role="alert">
          <Icon name="alert" />
          <span className="sm">{serverError}</span>{selection?<Link className="lnk" href="/programs">{t("programPublic.title")}</Link>:null}
        </div>
      ) : null}

      <div className="flex items-center justify-between gap-2" style={{ marginTop: 8 }}>
        {step > 1 ? (
          <button type="button" className="btn sec" onClick={() => setStep(step - 1)}>
            <Icon name="arrowR" />
            {t("placementForm.prev")}
          </button>
        ) : (
          <span />
        )}
        <button type="submit" className="btn pri" disabled={isLoading || invalidSelection}>
          {step < 3 ? (
            <>
              {t("placementForm.next")}
              <Icon name="arrowL" />
            </>
          ) : isLoading ? (
            t("placementForm.submitting")
          ) : (
            t("placementForm.submit")
          )}
        </button>
      </div>
    </form>
  );
}
