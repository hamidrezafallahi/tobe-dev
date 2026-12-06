"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import Link from "next/link";
import { useMemo, useState } from "react";

import { CourseCard, MODE_KEY } from "@components/site/blocks";
import { Chips, Empty, Icon, SearchBox, Switch, cx } from "@components/ui/kit";
import { Sheet } from "@components/ui/overlay";
import { useI18n } from "@lib/i18n/useI18n";
import type { PublicCourseCard } from "@models/index";

type Band = "all" | "Pre" | "A" | "B" | "C";
type Sort = "newest" | "suggested" | "fee" | "level" | "open";

function bandOf(level: string): Band {
  if (/^Pre/i.test(level)) return "Pre";
  return (level[0] as Band) ?? "all";
}

const LEVEL_ORDER = ["Pre-A1", "A1", "A1+", "A2", "A2+", "B1", "B1+", "B2", "B2+", "C1", "C2"];

export default function CoursesClient({
  courses,
  initialLevel,
  initialLanguage,
}: {
  courses: Array<PublicCourseCard & { teacherNames?: string[] | null }>;
  initialLevel: string | null;
  initialLanguage: string | null;
}) {
  const { t } = useI18n();
  const languages = useMemo(() => [...new Set(courses.map((c) => c.language).filter(Boolean))], [courses]);
  const [lang, setLang] = useState<string>(initialLanguage && languages.includes(initialLanguage) ? initialLanguage : "all");
  const [band, setBand] = useState<Band>(initialLevel ? bandOf(initialLevel) : "all");
  const [mode, setMode] = useState<string>("all");
  const [openOnly, setOpenOnly] = useState(false);
  const [q, setQ] = useState("");
  const [sort, setSort] = useState<Sort>("newest");
  const [sheet, setSheet] = useState(false);

  const modes = useMemo(() => [...new Set(courses.flatMap((c) => c.teachingModes))], [courses]);

  const list = useMemo(() => {
    const term = q.trim().toLowerCase();
    const filtered = courses.filter(
      (c) =>
        (lang === "all" || c.language === lang) &&
        (band === "all" || bandOf(c.levelCode) === band) &&
        (mode === "all" || c.teachingModes.includes(mode as never)) &&
        (!openOnly || c.openClassCount > 0) &&
        (!term || `${c.name} ${c.programName} ${c.levelCode} ${c.shortDescription ?? ""}`.toLowerCase().includes(term))
    );
    const sorted = [...filtered];
    if (sort === "suggested") sorted.sort((a, b) => (a.sortOrder ?? 0) - (b.sortOrder ?? 0) || LEVEL_ORDER.indexOf(a.levelCode) - LEVEL_ORDER.indexOf(b.levelCode) || a.name.localeCompare(b.name));
    if (sort === "fee") sorted.sort((a, b) => (a.feeAmount ?? Infinity) - (b.feeAmount ?? Infinity));
    if (sort === "level") sorted.sort((a, b) => LEVEL_ORDER.indexOf(a.levelCode) - LEVEL_ORDER.indexOf(b.levelCode));
    if (sort === "open") sorted.sort((a, b) => b.openClassCount - a.openClassCount);
    return sorted;
  }, [courses, lang, band, mode, openOnly, q, sort]);

  const activeFilters = [lang !== "all", band !== "all", mode !== "all", openOnly].filter(Boolean).length;

  const filters = (
    <div className="flex flex-col gap-6">
      {languages.length > 1 ? (
        <div className="flex flex-col gap-2">
          <b className="sm">{t("coursesPage.language")}</b>
          <Chips
            items={[{ value: "all", label: t("coursesPage.all"), count: courses.length }, ...languages.map((l) => ({ value: l, label: l, count: courses.filter((c) => c.language === l).length }))]}
            value={lang}
            onChange={setLang}
          />
        </div>
      ) : null}
      <div className="flex flex-col gap-2">
        <b className="sm">{t("coursesPage.level")}</b>
        <Chips<Band>
          items={[
            { value: "all", label: t("coursesPage.all") },
            { value: "Pre", label: "Pre-A1" },
            { value: "A", label: "A1–A2" },
            { value: "B", label: "B1–B2" },
            { value: "C", label: "C1–C2" },
          ]}
          value={band}
          onChange={setBand}
        />
      </div>
      {modes.length > 0 ? (
        <div className="flex flex-col gap-2">
          <b className="sm">{t("coursesPage.mode")}</b>
          <Chips items={[{ value: "all", label: t("coursesPage.all") }, ...modes.map((m) => ({ value: m, label: MODE_KEY[m] ? t(MODE_KEY[m]) : m }))]} value={mode} onChange={setMode} />
        </div>
      ) : null}
      <label className="flex items-center gap-3 justify-between sm m6" style={{ cursor: "pointer" }}>
        {t("coursesPage.openOnly")}
        <Switch on={openOnly} onChange={setOpenOnly} label={t("coursesPage.openOnly")} />
      </label>
    </div>
  );

  const cards = list.map((c) => <CourseCard key={c.id} c={c} />);
  cards.splice(
    Math.min(3, cards.length),
    0,
    <div key="placement" className="card navy flex flex-col gap-4" style={{ justifyContent: "center" }}>
      <span className="ico" style={{ background: "rgba(255,255,255,.08)", color: "var(--teal-l)" }}>
        <Icon name="target" />
      </span>
      <h3 className="h2">{t("coursesPage.notSureH")}</h3>
      <p className="sm">{t("coursesPage.notSureS")}</p>
      <Link className="btn pri" href="/placement-request">
        {t("coursesPage.placement")}
      </Link>
    </div>
  );

  return (
    <section className="py-8 sm:py-12">
      <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[var(--aside,360px)_minmax(0,1fr)] sm:grid-cols-[var(--aside-t,300px)_minmax(0,1fr)]" style={{ ["--aside" as string]: "268px" }}>
        <aside data-sticky-aside className="card flex flex-col gap-6 d-only sm:sticky sm:top-24">
          <b className="h3">{t("coursesPage.filters")}</b>
          {filters}
        </aside>
        <div className="flex flex-col gap-6">
          <div className="t-only flex flex-col gap-2">
            <Chips<Band>
              scroll
              items={[
                { value: "all", label: t("coursesPage.allLevels") },
                { value: "A", label: "A1–A2" },
                { value: "B", label: "B1–B2" },
                { value: "C", label: "C1–C2" },
                { value: "Pre", label: t("coursesPage.kidsPre") },
              ]}
              value={band}
              onChange={setBand}
            />
            {languages.length > 1 ? (
              <Chips scroll items={[{ value: "all", label: t("coursesPage.allLanguages") }, ...languages.map((l) => ({ value: l, label: l }))]} value={lang} onChange={setLang} />
            ) : null}
          </div>
          <div className="flex items-center justify-between gap-2 flex-wrap">
            <span className="sm mut">{t("coursesPage.count", { count: list.length })}</span>
            <span className="flex items-center gap-2 min-w-0 flex-1" style={{ justifyContent: "flex-end", minWidth: 0 }}>
              <SearchBox value={q} onChange={setQ} placeholder={t("coursesPage.searchPlaceholder")} className="dt-only" />
              <button type="button" className="btn sec sm m-only" onClick={() => setSheet(true)}>
                <Icon name="filter" size="s" />
                {activeFilters ? t("coursesPage.filtersCount", { count: activeFilters }) : t("coursesPage.filters")}
              </button>
              <label className="inpw">
                <span className="sr-only">{t("coursesPage.sort")}</span>
                <select className="inp" style={{ height: 36, fontSize: 13.5, width: "auto" }} value={sort} onChange={(e) => setSort(e.target.value as Sort)}>
                  <option value="newest">{t("coursesPage.sortNewest")}</option>
                  <option value="suggested">{t("coursesPage.sortSuggested")}</option>
                  <option value="open">{t("coursesPage.sortOpen")}</option>
                  <option value="fee">{t("coursesPage.sortFee")}</option>
                  <option value="level">{t("coursesPage.sortLevel")}</option>
                </select>
              </label>
            </span>
          </div>
          {list.length === 0 ? (
            <Empty icon="book" title={t("coursesPage.emptyT")} text={t("coursesPage.emptyS")} />
          ) : (
            <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3">
              <ResponsiveList resetKey={JSON.stringify([q, lang, band, mode, openOnly, sort])}>{cards}</ResponsiveList>
            </div>
          )}
        </div>
      </div>
      <Sheet open={sheet} onClose={() => setSheet(false)} label={t("coursesPage.filters")}>
        <div className="flex items-center gap-3 justify-between" style={{ marginBottom: 14 }}>
          <b className="h3">{t("coursesPage.filters")}</b>
          <button
            type="button"
            className={cx("btn ghost sm")}
            onClick={() => {
              setLang("all");
              setBand("all");
              setMode("all");
              setOpenOnly(false);
            }}
          >
            {t("coursesPage.clear")}
          </button>
        </div>
        <SearchBox value={q} onChange={setQ} placeholder={t("coursesPage.searchShort")} />
        <div style={{ height: 14 }} />
        {filters}
        <button type="button" className="btn pri lg block" style={{ marginTop: 20 }} onClick={() => setSheet(false)}>
          {t("coursesPage.show", { count: list.length })}
        </button>
      </Sheet>
    </section>
  );
}
