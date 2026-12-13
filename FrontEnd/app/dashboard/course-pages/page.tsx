"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, LoadingCards, Lvl, PageHead, Pill, SearchBox } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import type { CoursePublicProfileAdmin } from "@models/index";
import { useAppSelector } from "@store/index";

/** Historical public profiles remain readable until reviewed migration and route retirement. */
export default function CoursePagesDashboardPage() {
  const { t } = useI18n();
  const staff = hasStaffAccess(useAppSelector(s => s.auth.role));
  const profiles = useApi<CoursePublicProfileAdmin[]>(staff ? "PublicCourses/admin" : null, { id: "course-pages-admin" });
  const [query, setQuery] = useState("");
  const [selectedId, setSelectedId] = useState<number | null>(null);
  useEffect(() => {
    const raw = new URLSearchParams(window.location.search).get("course");
    if (raw && /^[1-9]\d*$/.test(raw) && Number(raw) <= 2147483647) setSelectedId(Number(raw));
  }, []);
  const rows = profiles.data ?? [];
  const selected = rows.find(c => c.courseId === selectedId);
  const filtered = rows.filter(c => [c.courseName, c.programName, c.levelCode].join(" ").toLowerCase().includes(query.trim().toLowerCase()));
  function select(id: number) {
    setSelectedId(id);
    const url = new URL(window.location.href);
    url.searchParams.set("course", String(id));
    window.history.replaceState(window.history.state, "", url.toString());
  }
  return <DashShell title={t("programPublic.legacy")}>
    <PageHead title={t("programPublic.legacy")} sub={t("programs.legacyNote")} actions={
      <Link className="btn pri" href="/dashboard/program-pages">{t("programPublic.admin")}</Link>
    } />
    {!staff ? <Empty icon="lock" title={t("broadcast.staffOnlyT")} text={t("broadcast.staffOnlyS")} /> :
      profiles.isLoading ? <LoadingCards n={3} /> :
      profiles.error ? <ErrorNote text={profiles.error} onRetry={() => void profiles.refetch()} /> :
      <div className="grid gap-4 desktop:grid-cols-2 items-start">
        <section className="card flex flex-col gap-3">
          <SearchBox value={query} onChange={setQuery} placeholder={t("programs.colCourse")} />
          {filtered.length === 0 ? <Empty icon="book" title={t("programs.noCourses")} /> : filtered.map(c =>
            <button type="button" key={c.courseId} className={selectedId === c.courseId ? "card s ring-1 ring-current text-start" : "card s text-start"}
              onClick={() => select(c.courseId)}>
              <div className="flex items-center flex-wrap gap-2"><Lvl level={c.levelCode} />
                <b>{c.courseName}</b><span className="xs mut">{c.programName}</span>
                <Pill tone={c.isPublished ? "ok" : "out"}>{t(c.isPublished ? "cpages.published" : c.hasProfile ? "cpages.draft" : "cpages.noIntro")}</Pill>
              </div>
            </button>)}
        </section>
        {selected ? <section className="card flex flex-col gap-4">
          <h2 className="h3">{selected.courseName}</h2>
          <div className="flex flex-wrap gap-2"><Lvl level={selected.levelCode} /><span>{selected.programName}</span>
            <Pill tone={selected.courseIsActive ? "ok" : "out"}>{selected.courseIsActive ? t("programs.active") : t("programs.inactive")}</Pill>
          </div>
          {([
            ["cpages.language", selected.language], ["cpages.summary", selected.shortDescription],
            ["cpages.about", selected.description], ["cpages.highlights", selected.highlights],
            ["cpages.audience", selected.audience], ["cpages.image", selected.imageUrl],
            ["cpages.order", String(selected.sortOrder)]
          ] as const).map(([label, value]) => <div key={label} className="well">
            <b className="sm">{t(label)}</b><p className="sm whitespace-pre-wrap break-words">{value || "—"}</p>
          </div>)}
          <div className="well"><b className="sm">{t("cpages.modes")}</b><p>{selected.teachingModes?.join(" · ") || "—"}</p></div>
          {selected.isPublished && selected.courseIsActive ? <Link className="btn sec" href={`/courses/${selected.courseId}`} target="_blank" rel="noopener noreferrer">{t("cpages.viewOnSite")}</Link> : null}
        </section> : <Empty icon="book" title={t("cpages.pickT")} text={t("programs.legacyNote")} />}
      </div>}
  </DashShell>;
}
