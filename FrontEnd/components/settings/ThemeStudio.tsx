"use client";

import { useRouter } from "next/navigation";
import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";

import ColorField from "@components/settings/ColorField";
import ThemePreview from "@components/settings/ThemePreview";
import { Chips, Field, PageHead, Pill, Seg, cx } from "@components/ui/kit";
import { fa } from "@lib/fa";
import { refreshSite, reloadWithTheme } from "@lib/refreshSite";
import { SITE_TAGS } from "@lib/siteTags";
import { COLOR_GROUPS, COLOR_LABELS, CONTRAST_CHECKS, contrastRatio, PRESETS, samePalette } from "@lib/theme";
import { useAction } from "@lib/useApi";
import type { ThemeColorKey, ThemePalette } from "@models/siteContent";

const BASE = "/dashboard/theme-settings";
const NAME_MAX = 100;

/**
 * Theme editor: colours grouped as brand / page & text / status, a live miniature of the site (desktop or
 * mobile width) that outlines where the pointed colour is used, and WCAG checks of the pairs the site renders.
 */
export default function ThemeStudio({
  id,
  isActive = false,
  initialName,
  initialPalette,
}: {
  /** Present when editing an existing theme. */
  id?: number;
  isActive?: boolean;
  initialName: string;
  initialPalette: ThemePalette;
}) {
  const router = useRouter();
  const { run, busy } = useAction();
  const [name, setName] = useState(initialName);
  const [palette, setPalette] = useState<ThemePalette>(initialPalette);
  const [focus, setFocus] = useState<ThemeColorKey | null>(null);
  const [device, setDevice] = useState<"desktop" | "mobile">("desktop");
  const [tab, setTab] = useState<"colors" | "preview">("colors");
  const [nameError, setNameError] = useState(false);
  const formRef = useRef<HTMLFormElement>(null);
  const leaving = useRef(false);

  const dirty = name !== initialName || !samePalette(palette, initialPalette);
  const preset = PRESETS.find((p) => samePalette(p.palette, palette))?.id ?? "";
  const checks = useMemo(
    () =>
      CONTRAST_CHECKS.map((c) => {
        const fg = c.fg(palette);
        const bg = palette[c.bg];
        const ratio = contrastRatio(fg, bg);
        return { ...c, fgHex: fg, bgHex: bg, ratio, ok: ratio >= c.min };
      }),
    [palette]
  );
  const passed = checks.filter((c) => c.ok).length;

  // Unsaved colours are easy to lose with a stray click on the sidebar.
  useEffect(() => {
    if (!dirty) return;
    const warn = (e: BeforeUnloadEvent) => {
      if (!leaving.current) e.preventDefault();
    };
    window.addEventListener("beforeunload", warn);
    return () => window.removeEventListener("beforeunload", warn);
  }, [dirty]);

  // Ctrl/⌘ + S saves.
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "s") {
        e.preventDefault();
        formRef.current?.requestSubmit();
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  function reset() {
    setName(initialName);
    setPalette(initialPalette);
    setNameError(false);
  }

  async function save(e: FormEvent) {
    e.preventDefault();
    if (busy) return;
    if (!name.trim()) {
      setNameError(true);
      setTab("colors");
      return;
    }
    const body = { ...(id ? { id } : {}), name: name.trim(), ...palette };
    const r = await run("ThemeSettings", id ? "PUT" : "POST", body, id ? (isActive ? "تم ذخیره شد و روی سایت اعمال می‌شود" : "تم ذخیره شد") : "تم تازه ساخته شد؛ برای استفاده آن را فعال کنید");
    if (!r.ok) return;
    leaving.current = true;
    if (isActive) {
      await refreshSite(SITE_TAGS.theme);
      reloadWithTheme(BASE);
      return;
    }
    router.push(BASE);
  }

  const colorsPane = (
    <div className={cx("col gap-l", tab !== "colors" && "d-only")}>
      <div className="card col gap-m">
        <Field label="نام تم" error={nameError ? "نام تم را بنویسید." : null} hint="فقط برای شناسایی در پنل؛ به بازدیدکننده نشان داده نمی‌شود.">
          <input
            className={cx("inp", nameError && "err")}
            value={name}
            maxLength={NAME_MAX}
            placeholder="مثلاً پاییز گرم"
            onChange={(e) => {
              setName(e.target.value);
              if (e.target.value.trim()) setNameError(false);
            }}
          />
        </Field>
        <div className="col gap-s">
          <span className="lbl">نقطهٔ شروع</span>
          <Chips<string>
            items={PRESETS.map((p) => ({
              value: p.id,
              label: (
                <span className="row" style={{ gap: 6 }}>
                  <span className="row" style={{ gap: 2 }} aria-hidden="true">
                    {(["primaryColor", "surfaceColor", "secondaryColor"] as const).map((k) => (
                      <span key={k} className="swatch" style={{ width: 12, height: 12, background: p.palette[k], boxShadow: "0 0 0 1px rgba(11,35,64,.2) inset" }} />
                    ))}
                  </span>
                  {p.label}
                </span>
              ),
            }))}
            value={preset}
            onChange={(v) => {
              const p = PRESETS.find((x) => x.id === v);
              if (p) setPalette({ ...p.palette });
            }}
            label="پالت‌های پیشنهادی"
          />
          <span className="hint">همهٔ رنگ‌ها با پالت انتخابی جایگزین می‌شوند؛ با «بازنشانی» به مقدارهای ذخیره‌شده برمی‌گردید.</span>
        </div>
      </div>

      {COLOR_GROUPS.map((g) => (
        <section key={g.id} className="card col gap-s">
          <div className="col" style={{ gap: 0 }}>
            <b className="h3">
              <span className="lat faint" style={{ fontWeight: 500 }}>
                {g.index}
              </span>{" "}
              {g.title}
            </b>
            <span className="xs mut">{g.hint}</span>
          </div>
          <div>
            {g.keys.map((k) => (
              <div key={k} className="crow" onMouseEnter={() => setFocus(k)} onMouseLeave={() => setFocus(null)} onFocus={() => setFocus(k)} onBlur={() => setFocus(null)}>
                <div className="col grow" style={{ gap: 0, minWidth: 0 }}>
                  <b className="sm">
                    {COLOR_LABELS[k].label}
                    {palette[k] !== initialPalette[k] ? (
                      <span className="xs mut" style={{ fontWeight: 500 }}>
                        {" "}
                        · تغییر کرده
                      </span>
                    ) : null}
                  </b>
                  <span className="xs mut">{COLOR_LABELS[k].help}</span>
                </div>
                <ColorField label={COLOR_LABELS[k].label} value={palette[k]} original={initialPalette[k]} onChange={(v) => setPalette((p) => ({ ...p, [k]: v }))} />
              </div>
            ))}
          </div>
        </section>
      ))}

      <section className="card col gap-s">
        <div className="row between wrap-r gap-s">
          <div className="col" style={{ gap: 0 }}>
            <b className="h3">
              <span className="lat faint" style={{ fontWeight: 500 }}>
                ۴
              </span>{" "}
              خوانایی
            </b>
            <span className="xs mut">کنتراست جفت‌رنگ‌هایی که در سایت کنار هم می‌آیند (WCAG AA).</span>
          </div>
          <Pill tone={passed === checks.length ? "ok" : "warn"}>
            {fa(passed)} از {fa(checks.length)} قبول
          </Pill>
        </div>
        <div>
          {checks.map((c) => (
            <div key={c.id} className="crow" onMouseEnter={() => setFocus(c.bg)} onMouseLeave={() => setFocus(null)}>
              <span
                aria-hidden="true"
                style={{ width: 36, height: 36, borderRadius: 9, display: "grid", placeItems: "center", background: c.bgHex, color: c.fgHex, fontWeight: 800, boxShadow: "0 0 0 1px rgba(11,35,64,.1) inset", flex: "none" }}
              >
                آب
              </span>
              <span className="sm grow">{c.label}</span>
              <span className="xs mut num" style={{ whiteSpace: "nowrap" }}>
                {fa(Math.round(c.ratio * 10) / 10)} به ۱ (حداقل {fa(c.min)})
              </span>
              <Pill tone={c.ok ? "ok" : "bad"}>{c.ok ? "قبول" : "ضعیف"}</Pill>
            </div>
          ))}
        </div>
      </section>
    </div>
  );

  const previewPane = (
    <div className={cx("col gap-s sticky", tab !== "preview" && "d-only")}>
      <div className="row between">
        <span className="sm mut">پیش‌نمایش زنده</span>
        <Seg<"desktop" | "mobile">
          items={[
            { value: "desktop", label: "دسکتاپ" },
            { value: "mobile", label: "موبایل" },
          ]}
          value={device}
          onChange={setDevice}
          label="اندازهٔ پیش‌نمایش"
        />
      </div>
      <div className="card" style={{ padding: 0, overflow: "hidden" }}>
        <div className="devbar">
          <span>tobe.ir</span>
          <span>{device === "desktop" ? "1440" : "390"}</span>
        </div>
        <div style={{ padding: 14, background: "var(--paper)" }}>
          <ThemePreview palette={palette} mobile={device === "mobile"} focus={focus} />
        </div>
      </div>
      <p className="xs mut">نشانگر را روی یک رنگ نگه دارید تا جاهایی که به کار رفته در پیش‌نمایش مشخص شود.</p>
    </div>
  );

  return (
    <form ref={formRef} onSubmit={(e) => void save(e)} noValidate className="col" style={{ gap: 24 }}>
      <PageHead
        title={id && initialName ? initialName : "تم تازه"}
        sub="رنگ‌ها را تغییر دهید؛ پیش‌نمایش هم‌زمان به‌روز می‌شود."
        crumbs={[["تم سایت", BASE], [id ? "ویرایش تم" : "تم تازه"]]}
        actions={
          <>
            {isActive ? (
              <Pill tone="ok" dot>
                روی سایت
              </Pill>
            ) : null}
            <button type="button" className="btn sec" onClick={() => router.push(BASE)}>
              بازگشت
            </button>
          </>
        }
      />
      <div className="tm-only">
        <Seg<"colors" | "preview">
          items={[
            { value: "colors", label: "رنگ‌ها" },
            { value: "preview", label: "پیش‌نمایش" },
          ]}
          value={tab}
          onChange={setTab}
          label="رنگ‌ها یا پیش‌نمایش"
          stretch
        />
      </div>
      <div className="studio">
        {previewPane}
        {colorsPane}
      </div>
      <div className="savebar">
        <span className="row gap-s sm mut grow">
          <span style={{ width: 8, height: 8, borderRadius: "50%", background: dirty ? "var(--warn)" : "var(--line)" }} aria-hidden="true" />
          {dirty ? "تغییرات ذخیره نشده‌اند" : "تغییری ایجاد نشده"}
        </span>
        <button type="button" className="btn sec" onClick={reset} disabled={!dirty || busy}>
          بازنشانی
        </button>
        <button type="submit" className="btn pri" disabled={busy} title="ذخیره (Ctrl+S)">
          {busy ? "در حال ذخیره…" : "ذخیره"}
        </button>
      </div>
    </form>
  );
}
