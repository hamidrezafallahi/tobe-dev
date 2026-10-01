"use client";

import Link from "next/link";
import { FormEvent, useState } from "react";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import PublicLayout from "@components/templates/PublicLayout";
import { useI18n } from "@lib/i18n/useI18n";
import { apiErrorOf, normalizeIranMobile, teachingModeKey } from "@lib/publicSite";
import { CEFR_LEVELS, TEACHING_MODES, type TeachingMode } from "@models/index";
import { useCUDDataMutation } from "@services/apiService";

const LANGUAGE_SUGGESTIONS = ["انگلیسی", "آلمانی", "فرانسوی", "ترکی استانبولی", "اسپانیایی", "ایتالیایی", "عربی", "چینی"];

const emptyForm = {
  firstName: "",
  lastName: "",
  phone: "",
  email: "",
  age: "",
  language: "",
  currentLevel: "",
  preferredMode: "Any" as TeachingMode | "Any",
  preferredTime: "",
  notes: "",
};

type FormState = typeof emptyForm;
type FieldErrors = Partial<Record<keyof FormState, string>>;

export default function PlacementRequestClient() {
  const { t } = useI18n();
  const [form, setForm] = useState<FormState>(emptyForm);
  const [errors, setErrors] = useState<FieldErrors>({});
  const [serverError, setServerError] = useState("");
  const [done, setDone] = useState(false);
  const [cud, { isLoading }] = useCUDDataMutation();

  function set<K extends keyof FormState>(key: K, value: FormState[K]) {
    setForm((f) => ({ ...f, [key]: value }));
    setErrors((e) => ({ ...e, [key]: undefined }));
  }

  function validate(): { ok: boolean; phone: string | null; age: number } {
    const next: FieldErrors = {};
    if (!form.firstName.trim()) next.firstName = t("site.required");
    if (!form.lastName.trim()) next.lastName = t("site.required");
    if (!form.language.trim()) next.language = t("site.required");
    const phone = normalizeIranMobile(form.phone);
    if (!form.phone.trim()) next.phone = t("site.required");
    else if (!phone) next.phone = t("site.invalidPhone");
    const age = Number(
      Array.from(form.age.trim())
        .map((ch) => {
          const c = ch.charCodeAt(0);
          return c >= 0x06f0 && c <= 0x06f9 ? String(c - 0x06f0) : ch;
        })
        .join("")
    );
    if (!form.age.trim()) next.age = t("site.required");
    else if (!Number.isInteger(age) || age < 4 || age > 100) next.age = t("site.invalidAge");
    setErrors(next);
    return { ok: Object.keys(next).length === 0, phone, age };
  }

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setServerError("");
    const { ok, phone, age } = validate();
    if (!ok) return;

    const result = await cud({
      url: "PlacementRequests",
      method: "POST",
      body: {
        firstName: form.firstName.trim(),
        lastName: form.lastName.trim(),
        phone,
        email: form.email.trim() || null,
        age,
        language: form.language.trim(),
        currentLevel: form.currentLevel || null,
        preferredMode: form.preferredMode,
        preferredTime: form.preferredTime.trim() || null,
        notes: form.notes.trim() || null,
      },
      id: "placement-request",
    });
    const error = apiErrorOf(result);
    if (!error) {
      setDone(true);
      setForm(emptyForm);
      return;
    }
    setServerError(
      error.status === 429 ? t("site.tooMany") : error.message || t("site.submitError")
    );
  }

  return (
    <PublicLayout>
      <div className="mx-auto max-w-3xl px-4 py-10">
        <header className="mb-6">
          <h1 className="mb-2 font-[family-name:var(--font-display)] text-3xl font-bold text-[var(--color-navy)]">
            {t("site.placementTitle")}
          </h1>
          <p className="text-sm text-[var(--color-ink-muted)]">{t("site.placementSub")}</p>
        </header>

        {done ? (
          <div
            role="status"
            className="flex flex-col items-start gap-4 rounded-2xl border border-[var(--color-teal)] bg-white p-6"
          >
            <p className="text-base font-medium text-[var(--color-teal-dark)]">{t("site.placementSuccess")}</p>
            <div className="flex flex-wrap gap-2">
              <Button variant="outline" onClick={() => setDone(false)}>
                {t("site.placementAgain")}
              </Button>
              <Link
                href="/courses"
                className="inline-flex items-center rounded-lg px-4 py-2 text-sm font-medium text-[var(--color-teal-dark)] hover:bg-black/5"
              >
                {t("site.coursesTitle")}
              </Link>
            </div>
          </div>
        ) : (
          <form
            onSubmit={onSubmit}
            noValidate
            className="flex flex-col gap-5 rounded-2xl border border-[var(--color-border)] bg-white p-5 sm:p-6"
          >
            <div className="grid gap-4 sm:grid-cols-2">
              <Input
                name="firstName"
                label={t("site.firstName")}
                value={form.firstName}
                onChange={(e) => set("firstName", e.target.value)}
                error={errors.firstName}
                autoComplete="given-name"
                maxLength={80}
                required
              />
              <Input
                name="lastName"
                label={t("site.lastName")}
                value={form.lastName}
                onChange={(e) => set("lastName", e.target.value)}
                error={errors.lastName}
                autoComplete="family-name"
                maxLength={80}
                required
              />
              <Input
                name="phone"
                label={t("site.phone")}
                placeholder={t("site.phoneHint")}
                value={form.phone}
                onChange={(e) => set("phone", e.target.value)}
                error={errors.phone}
                inputMode="tel"
                autoComplete="tel"
                dir="ltr"
                maxLength={20}
                required
              />
              <Input
                name="age"
                label={t("site.age")}
                value={form.age}
                onChange={(e) => set("age", e.target.value)}
                error={errors.age}
                inputMode="numeric"
                dir="ltr"
                maxLength={3}
                required
              />
              <div className="flex flex-col gap-1.5">
                <Input
                  name="language"
                  label={t("site.targetLanguage")}
                  value={form.language}
                  onChange={(e) => set("language", e.target.value)}
                  error={errors.language}
                  list="placement-languages"
                  maxLength={60}
                  required
                />
                <datalist id="placement-languages">
                  {LANGUAGE_SUGGESTIONS.map((l) => (
                    <option key={l} value={l} />
                  ))}
                </datalist>
              </div>
              <label className="flex flex-col gap-1.5 text-sm">
                <span className="font-medium text-[var(--color-ink)]">{t("site.currentLevel")}</span>
                <select
                  name="currentLevel"
                  value={form.currentLevel}
                  onChange={(e) => set("currentLevel", e.target.value)}
                  className="w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2 text-[var(--color-ink)]"
                >
                  <option value="">{t("site.levelUnknown")}</option>
                  {CEFR_LEVELS.map((level) => (
                    <option key={level} value={level}>
                      {level}
                    </option>
                  ))}
                </select>
              </label>
              <Input
                name="email"
                type="email"
                label={t("site.email")}
                value={form.email}
                onChange={(e) => set("email", e.target.value)}
                autoComplete="email"
                dir="ltr"
                maxLength={200}
              />
              <Input
                name="preferredTime"
                label={t("site.preferredTime")}
                placeholder={t("site.preferredTimePlaceholder")}
                value={form.preferredTime}
                onChange={(e) => set("preferredTime", e.target.value)}
                maxLength={120}
              />
            </div>

            <fieldset className="flex flex-col gap-2 text-sm">
              <legend className="mb-1 font-medium text-[var(--color-ink)]">{t("site.preferredMode")}</legend>
              <div className="flex flex-wrap gap-2">
                {(["Any", ...TEACHING_MODES] as const).map((mode) => (
                  <label
                    key={mode}
                    className={`cursor-pointer rounded-lg border px-3 py-2 transition focus-within:ring-2 focus-within:ring-[var(--color-teal)]/30 ${
                      form.preferredMode === mode
                        ? "border-[var(--color-teal)] bg-[var(--color-teal-soft)] text-[var(--color-teal-dark)]"
                        : "border-[var(--color-border)] hover:bg-black/5"
                    }`}
                  >
                    <input
                      type="radio"
                      name="preferredMode"
                      value={mode}
                      checked={form.preferredMode === mode}
                      onChange={() => set("preferredMode", mode)}
                      className="sr-only"
                    />
                    {t(teachingModeKey(mode))}
                  </label>
                ))}
              </div>
            </fieldset>

            <label className="flex flex-col gap-1.5 text-sm">
              <span className="font-medium text-[var(--color-ink)]">{t("site.notes")}</span>
              <textarea
                name="notes"
                value={form.notes}
                onChange={(e) => set("notes", e.target.value)}
                rows={3}
                maxLength={1000}
                className="w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2 text-[var(--color-ink)] outline-none transition focus:border-[var(--color-teal)] focus:ring-2 focus:ring-[var(--color-teal)]/20"
              />
            </label>

            {serverError ? (
              <p role="alert" className="text-sm text-[var(--color-danger)]">
                {serverError}
              </p>
            ) : null}

            <div>
              <Button type="submit" size="lg" disabled={isLoading}>
                {isLoading ? t("site.submitting") : t("site.submitPlacement")}
              </Button>
            </div>
          </form>
        )}
      </div>
    </PublicLayout>
  );
}
