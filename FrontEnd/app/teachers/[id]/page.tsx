import { publicMetadata } from "@lib/seo";
import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd, MODE_KEY, ReviewCard } from "@components/site/blocks";
import { classModeKeys } from "@components/site/levels";
import ReviewForm from "@components/site/ReviewForm";
import { Bar, Crumbs, Icon, Lvl, Ph, Pill, Stars } from "@components/ui/kit";
import { siteBaseUrl, siteName } from "@lib/api";
import { getI18n } from "@lib/i18n/server";
import { serverGetRecord } from "@lib/serverApi";
import type { PublicTeacherDetailFull } from "@models/redesign";

export const revalidate = 300;

const LEVELS = ["Pre-A1", "A1", "A2", "B1", "B2", "C1", "C2"];

async function load(id: string) {
  if (!/^\d+$/.test(id)) return null;
  return serverGetRecord<PublicTeacherDetailFull>(`Teachers/${id}`, 0);
}

export async function generateMetadata({ params }: { params: Promise<{ id: string }> }): Promise<Metadata> {
  const { id } = await params;
  const tp = await load(id);
  const { t } = await getI18n();
  if (!tp) return { title: t("teacherPage.notFound") };
  const description = tp.headline || `پروفایل ${tp.fullName}، استاد زبان در ${siteName}.`;
  return publicMetadata(`/teachers/${tp.id}`, {
    title: tp.fullName,
    description,
    alternates: { canonical: `/teachers/${tp.id}` },
    openGraph: { title: tp.fullName, description, images: tp.photoUrl ? [tp.photoUrl] : undefined, type: "profile" },
  });
}

function isEmbeddable(url: string) {
  return /youtube\.com|youtu\.be|aparat\.com/i.test(url);
}

function embedUrl(url: string) {
  const yt = /(?:youtu\.be\/|v=)([\w-]{6,})/.exec(url);
  if (yt) return `https://www.youtube-nocookie.com/embed/${yt[1]}`;
  const ap = /aparat\.com\/v\/([\w]+)/.exec(url);
  if (ap) return `https://www.aparat.com/video/video/embed/videohash/${ap[1]}/vt/frame`;
  return url;
}

export default async function TeacherDetailPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  const tp = await load(id);
  if (!tp) notFound();
  const { t, num, pct, fmtSlots } = await getI18n();

  const breakdown = tp.ratingBreakdown ?? [0, 0, 0, 0, 0];
  const total = breakdown.reduce((a, b) => a + b, 0);
  const open = tp.openClasses ?? [];
  const yearsLine = tp.yearsOfExperience ? t("teacherPage.years", { count: tp.yearsOfExperience }) : null;

  return (
    <PublicShell active="teachers">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@type": "Person",
          name: tp.fullName,
          jobTitle: "استاد زبان",
          description: tp.headline ?? undefined,
          image: tp.photoUrl ?? undefined,
          url: `${siteBaseUrl}/teachers/${tp.id}`,
          worksFor: { "@type": "EducationalOrganization", name: siteName, url: siteBaseUrl },
          knowsLanguage: tp.languages.map((l) => l.language),
        }}
      />
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("teachersPage.crumb"), "/teachers"], [tp.fullName]]} />
          <div className="flex flex-col gap-6 sm:flex-row sm:flex-wrap sm:items-center">
            <Ph icon="user" src={tp.photoUrl} alt={tp.fullName} style={{ width: 112, height: 112, borderRadius: "50%", flex: "none" }} />
            <div className="flex flex-col gap-2 min-w-0 flex-1">
              <h1 className="h1">{tp.fullName}</h1>
              <p className="lead" style={{ fontSize: 16 }}>
                {[tp.headline, yearsLine].filter(Boolean).join(" · ")}
              </p>
              <div className="flex items-center flex-wrap gap-2">
                {tp.rating.count > 0 ? (
                  <>
                    <Stars value={tp.rating.average} />
                    <b className="tabular-nums">{num(tp.rating.average)}</b>
                    <span className="sm mut">{t("teacherPage.fromReviews", { count: tp.rating.count })}</span>
                    <span className="w-px self-stretch bg-(--line) dt-only" />
                  </>
                ) : null}
                {tp.teachingModes.map((m) => (
                  <Pill key={m} tone="navy">
                    {MODE_KEY[m] ? t(MODE_KEY[m]) : m}
                  </Pill>
                ))}
              </div>
            </div>
            <div className="flex items-center flex-wrap gap-2 m-col">
              {open.length > 0 ? (
                <a className="btn pri" href="#open-classes">
                  {t("teacherPage.openClasses")}
                </a>
              ) : null}
              <Link className="btn sec" href={`/placement-request?mode=Private&teacher=${encodeURIComponent(tp.fullName)}`}>
                {t("teacherPage.privateRequest")}
              </Link>
            </div>
          </div>
        </div>
      </section>

      <section className="py-8 sm:py-12">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] sm:grid-cols-[minmax(0,1fr)_var(--aside-t,300px)]" style={{ ["--aside" as string]: "360px", ["--aside-t" as string]: "300px" }}>
          <div className="flex flex-col gap-10">
            {tp.introVideoUrl ? (
              <div className="flex flex-col gap-2">
                {isEmbeddable(tp.introVideoUrl) ? (
                  <iframe
                    src={embedUrl(tp.introVideoUrl)}
                    title={t("teacherPage.introVideo", { name: tp.fullName })}
                    style={{ width: "100%", aspectRatio: "16/9", border: 0, borderRadius: 18, background: "var(--stage)" }}
                    loading="lazy"
                    allow="encrypted-media; picture-in-picture"
                    allowFullScreen
                  />
                ) : (
                  <video src={tp.introVideoUrl} controls preload="metadata" style={{ width: "100%", aspectRatio: "16/9", borderRadius: 18, background: "var(--stage)" }} />
                )}
              </div>
            ) : null}

            {tp.bio ? (
              <div className="flex flex-col gap-4">
                <h2 className="h2">{t("teacherPage.about")}</h2>
                <div className="prose">
                  {tp.bio.split(/\n{2,}/).map((p, i) => (
                    <p key={i}>{p}</p>
                  ))}
                </div>
              </div>
            ) : null}

            {tp.teachingStyle ? (
              <div className="flex flex-col gap-4">
                <h2 className="h2">{t("teacherPage.style")}</h2>
                <div className="prose">
                  {tp.teachingStyle.split(/\n{2,}/).map((p, i) => (
                    <p key={i}>{p}</p>
                  ))}
                </div>
              </div>
            ) : null}

            {tp.languages.length > 0 ? (
              <div className="flex flex-col gap-4">
                <h2 className="h2">{t("teacherPage.languages")}</h2>
                <div className="tbl-w">
                  <table className="tbl" style={{ minWidth: 520 }}>
                    <thead>
                      <tr>
                        <th scope="col">{t("teacherPage.language")}</th>
                        {LEVELS.map((l) => (
                          <th key={l} scope="col" className="ltr" style={{ textAlign: "center" }}>
                            {l}
                          </th>
                        ))}
                      </tr>
                    </thead>
                    <tbody>
                      {tp.languages.map((lang) => (
                        <tr key={lang.language}>
                          <td>
                            <b>{lang.language}</b>
                          </td>
                          {LEVELS.map((l) => {
                            const has = lang.levels.some((x) => x.replace("+", "") === l);
                            return (
                              <td key={l} style={{ textAlign: "center" }}>
                                {has ? (
                                  <span className="tl" aria-label={t("teacherPage.yes")}>
                                    <Icon name="check" size="s" />
                                  </span>
                                ) : (
                                  <span className="faint" aria-label={t("teacherPage.no")}>
                                    —
                                  </span>
                                )}
                              </td>
                            );
                          })}
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>
            ) : null}

            <div className="flex flex-col gap-4" id="reviews">
              <h2 className="h2">{t("teacherPage.reviews")}</h2>
              {tp.rating.count > 0 ? (
                <div className="card flex items-center gap-10 flex-wrap">
                  <div className="flex flex-col gap-1" style={{ alignItems: "center" }}>
                    <span className="h-xl tabular-nums" style={{ fontSize: 48 }}>
                      {num(tp.rating.average)}
                    </span>
                    <Stars value={tp.rating.average} />
                    <span className="xs mut">{t("teacherPage.reviewCount", { count: tp.rating.count })}</span>
                  </div>
                  <div className="flex flex-col gap-2 min-w-0 flex-1" style={{ minWidth: 220 }}>
                    {[5, 4, 3, 2, 1].map((s) => {
                      const v = total ? (breakdown[s - 1] / total) * 100 : 0;
                      return (
                        <div key={s} className="flex items-center gap-2 xs">
                          <span className="tabular-nums" style={{ width: 12 }}>
                            {num(s)}
                          </span>
                          <Icon name="star" size="s" className="fill" style={{ color: "#E2A429" }} />
                          <div className="min-w-0 flex-1">
                            <Bar value={v} />
                          </div>
                          <span className="tabular-nums mut" style={{ width: 34 }}>
                            {pct(v)}
                          </span>
                        </div>
                      );
                    })}
                  </div>
                </div>
              ) : (
                <p className="sm mut">{t("teacherPage.noReviews")}</p>
              )}
              {tp.reviews.length > 0 ? (
                <div className="grid grid-cols-1 gap-3 sm:gap-5 desktop:grid-cols-2">
                  {tp.reviews.slice(0, 8).map((r) => (
                    <ReviewCard key={r.id} r={r} />
                  ))}
                </div>
              ) : null}
              <ReviewForm teacherProfileId={tp.id} />
            </div>
          </div>

          <aside data-sticky-aside className="flex flex-col gap-4 sm:sticky sm:top-24" id="open-classes">
            <div className="card flex flex-col gap-4">
              <b className="h3">{t("teacherPage.open")}</b>
              {open.length === 0 ? (
                <p className="sm mut">{t("teacherPage.noOpen")}</p>
              ) : (
                open.map((k) => (
                  <Link
                    key={k.id}
                    className="flex items-start gap-4"
                    href={k.courseId ? `/courses/${k.courseId}` : "/schedule"}
                    style={{ padding: 12, borderRadius: 12, background: "var(--paper)" }}
                  >
                    <Lvl level={k.level} />
                    <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 2 }}>
                      <b className="sm">{k.courseName ?? k.title}</b>
                      <span className="xs mut tabular-nums">{[k.slots?.length ? fmtSlots(k.slots) : k.termName, ...classModeKeys(k).map((m) => t(m))].join(" · ")}</span>
                    </span>
                    <Pill tone={k.seatsLeft < 3 ? "warn" : "teal"}>{k.seatsLeft > 0 ? t("teacherPage.seats", { count: k.seatsLeft }) : t("teacherPage.full")}</Pill>
                  </Link>
                ))
              )}
              <Link className="btn sec block" href="/schedule">
                {t("teacherPage.fullSchedule")}
              </Link>
            </div>
            <div className="card flex flex-col gap-2">
              <b className="h4">{t("teacherPage.info")}</b>
              <dl className="kv">
                <dt>{t("teacherPage.language")}</dt>
                <dd>{tp.languages.map((l) => l.language).join(t("fmt.listSep")) || "—"}</dd>
                {tp.yearsOfExperience ? (
                  <>
                    <dt>{t("teacherPage.experience")}</dt>
                    <dd>{t("teacherPage.yearsShort", { count: tp.yearsOfExperience })}</dd>
                  </>
                ) : null}
                <dt>{t("teacherPage.privateClass")}</dt>
                <dd>{tp.teachingModes.includes("Private") ? t("teacherPage.has") : t("teacherPage.hasNot")}</dd>
                {tp.courses.length > 0 ? (
                  <>
                    <dt>{t("teacherPage.courses")}</dt>
                    <dd>{num(tp.courses.length)}</dd>
                  </>
                ) : null}
              </dl>
            </div>
          </aside>
        </div>
      </section>
    </PublicShell>
  );
}
