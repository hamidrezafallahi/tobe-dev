import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd, MODE_FA, ReviewCard } from "@components/site/blocks";
import ReviewForm from "@components/site/ReviewForm";
import { Bar, Crumbs, Icon, Lvl, Ph, Pill, Stars } from "@components/ui/kit";
import { siteBaseUrl, siteName } from "@lib/api";
import { fa, pct, slotsFa } from "@lib/fa";
import { serverGet } from "@lib/serverApi";
import type { PublicTeacherDetailFull } from "@models/redesign";

export const revalidate = 300;

const LEVELS = ["Pre-A1", "A1", "A2", "B1", "B2", "C1", "C2"];

async function load(id: string) {
  if (!/^\d+$/.test(id)) return null;
  return serverGet<PublicTeacherDetailFull>(`Teachers/${id}`);
}

export async function generateMetadata({ params }: { params: Promise<{ id: string }> }): Promise<Metadata> {
  const { id } = await params;
  const t = await load(id);
  if (!t) return { title: "استاد پیدا نشد" };
  const description = t.headline || `پروفایل ${t.fullName}، استاد زبان در ${siteName}.`;
  return {
    title: t.fullName,
    description,
    alternates: { canonical: `/teachers/${t.id}` },
    openGraph: { title: t.fullName, description, images: t.photoUrl ? [t.photoUrl] : undefined, type: "profile" },
  };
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
  const t = await load(id);
  if (!t) notFound();

  const breakdown = t.ratingBreakdown ?? [0, 0, 0, 0, 0];
  const total = breakdown.reduce((a, b) => a + b, 0);
  const open = t.openClasses ?? [];
  const yearsLine = t.yearsOfExperience ? `${fa(t.yearsOfExperience)} سال سابقهٔ تدریس` : null;

  return (
    <PublicShell active="teachers">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@type": "Person",
          name: t.fullName,
          jobTitle: "استاد زبان",
          description: t.headline ?? undefined,
          image: t.photoUrl ?? undefined,
          url: `${siteBaseUrl}/teachers/${t.id}`,
          worksFor: { "@type": "EducationalOrganization", name: siteName, url: siteBaseUrl },
          knowsLanguage: t.languages.map((l) => l.language),
        }}
      />
      <section className="phead">
        <div className="wrap col gap-l">
          <Crumbs items={[["خانه", "/"], ["اساتید", "/teachers"], [t.fullName]]} />
          <div className="row gap-l wrap-r">
            <Ph icon="user" src={t.photoUrl} alt={t.fullName} style={{ width: 112, height: 112, borderRadius: "50%", flex: "none" }} />
            <div className="col gap-s grow">
              <h1 className="h1">{t.fullName}</h1>
              <p className="lead" style={{ fontSize: 16 }}>
                {[t.headline, yearsLine].filter(Boolean).join(" · ")}
              </p>
              <div className="row wrap-r gap-s">
                {t.rating.count > 0 ? (
                  <>
                    <Stars value={t.rating.average} />
                    <b className="num">{fa(t.rating.average)}</b>
                    <span className="sm mut">از {fa(t.rating.count)} نظر</span>
                    <span className="vline dt-only" />
                  </>
                ) : null}
                {t.teachingModes.map((m) => (
                  <Pill key={m} tone="navy">
                    {MODE_FA[m] ?? m}
                  </Pill>
                ))}
              </div>
            </div>
            <div className="row wrap-r gap-s m-col">
              {open.length > 0 ? (
                <a className="btn pri" href="#open-classes">
                  کلاس‌های باز این استاد
                </a>
              ) : null}
              <Link className="btn sec" href={`/placement-request?mode=Private&teacher=${encodeURIComponent(t.fullName)}`}>
                درخواست کلاس خصوصی
              </Link>
            </div>
          </div>
        </div>
      </section>

      <section className="sect s">
        <div className="wrap split" style={{ ["--aside" as string]: "360px", ["--aside-t" as string]: "300px" }}>
          <div className="col gap-xl">
            {t.introVideoUrl ? (
              <div className="col gap-s">
                {isEmbeddable(t.introVideoUrl) ? (
                  <iframe
                    src={embedUrl(t.introVideoUrl)}
                    title={`ویدیوی معرفی ${t.fullName}`}
                    style={{ width: "100%", aspectRatio: "16/9", border: 0, borderRadius: 18, background: "var(--stage)" }}
                    loading="lazy"
                    allow="encrypted-media; picture-in-picture"
                    allowFullScreen
                  />
                ) : (
                  <video src={t.introVideoUrl} controls preload="metadata" style={{ width: "100%", aspectRatio: "16/9", borderRadius: 18, background: "var(--stage)" }} />
                )}
              </div>
            ) : null}

            {t.bio ? (
              <div className="col gap-m">
                <h2 className="h2">دربارهٔ استاد</h2>
                <div className="prose">
                  {t.bio.split(/\n{2,}/).map((p, i) => (
                    <p key={i}>{p}</p>
                  ))}
                </div>
              </div>
            ) : null}

            {t.teachingStyle ? (
              <div className="col gap-m">
                <h2 className="h2">روش تدریس</h2>
                <div className="prose">
                  {t.teachingStyle.split(/\n{2,}/).map((p, i) => (
                    <p key={i}>{p}</p>
                  ))}
                </div>
              </div>
            ) : null}

            {t.languages.length > 0 ? (
              <div className="col gap-m">
                <h2 className="h2">زبان‌ها و سطح‌ها</h2>
                <div className="tbl-w">
                  <table className="tbl" style={{ minWidth: 520 }}>
                    <thead>
                      <tr>
                        <th scope="col">زبان</th>
                        {LEVELS.map((l) => (
                          <th key={l} scope="col" className="ltr" style={{ textAlign: "center" }}>
                            {l}
                          </th>
                        ))}
                      </tr>
                    </thead>
                    <tbody>
                      {t.languages.map((lang) => (
                        <tr key={lang.language}>
                          <td>
                            <b>{lang.language}</b>
                          </td>
                          {LEVELS.map((l) => {
                            const has = lang.levels.some((x) => x.replace("+", "") === l);
                            return (
                              <td key={l} style={{ textAlign: "center" }}>
                                {has ? (
                                  <span className="tl" aria-label="بله">
                                    <Icon name="check" size="s" />
                                  </span>
                                ) : (
                                  <span className="faint" aria-label="خیر">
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

            <div className="col gap-m" id="reviews">
              <h2 className="h2">نظرات زبان‌آموزان</h2>
              {t.rating.count > 0 ? (
                <div className="card row gap-xl wrap-r">
                  <div className="col gap-xs" style={{ alignItems: "center" }}>
                    <span className="h-xl num" style={{ fontSize: 48 }}>
                      {fa(t.rating.average)}
                    </span>
                    <Stars value={t.rating.average} />
                    <span className="xs mut">{fa(t.rating.count)} نظر</span>
                  </div>
                  <div className="col gap-s grow" style={{ minWidth: 220 }}>
                    {[5, 4, 3, 2, 1].map((s) => {
                      const v = total ? (breakdown[s - 1] / total) * 100 : 0;
                      return (
                        <div key={s} className="row gap-s xs">
                          <span className="num" style={{ width: 12 }}>
                            {fa(s)}
                          </span>
                          <Icon name="star" size="s" className="fill" style={{ color: "#E2A429" }} />
                          <div className="grow">
                            <Bar value={v} />
                          </div>
                          <span className="num mut" style={{ width: 34 }}>
                            {pct(v)}
                          </span>
                        </div>
                      );
                    })}
                  </div>
                </div>
              ) : (
                <p className="sm mut">هنوز نظری برای این استاد منتشر نشده است.</p>
              )}
              {t.reviews.length > 0 ? (
                <div className="g" style={{ ["--c" as string]: 2, ["--ct" as string]: 1, ["--cm" as string]: 1 }}>
                  {t.reviews.slice(0, 8).map((r) => (
                    <ReviewCard key={r.id} r={r} />
                  ))}
                </div>
              ) : null}
              <ReviewForm teacherProfileId={t.id} />
            </div>
          </div>

          <aside className="col gap-m sticky" id="open-classes">
            <div className="card col gap-m">
              <b className="h3">کلاس‌های باز</b>
              {open.length === 0 ? (
                <p className="sm mut">این ترم کلاس بازی ندارد.</p>
              ) : (
                open.map((k) => (
                  <Link
                    key={k.id}
                    className="row top gap-m"
                    href={k.courseId ? `/courses/${k.courseId}` : "/schedule"}
                    style={{ padding: 12, borderRadius: 12, background: "var(--paper)" }}
                  >
                    <Lvl level={k.level} />
                    <span className="col grow" style={{ gap: 2 }}>
                      <b className="sm">{k.courseName ?? k.title}</b>
                      <span className="xs mut num">{k.slots?.length ? slotsFa(k.slots) : k.termName}</span>
                    </span>
                    <Pill tone={k.seatsLeft < 3 ? "warn" : "teal"}>{k.seatsLeft > 0 ? `${fa(k.seatsLeft)} جا` : "تکمیل"}</Pill>
                  </Link>
                ))
              )}
              <Link className="btn sec block" href="/schedule">
                برنامهٔ کامل
              </Link>
            </div>
            <div className="card col gap-s">
              <b className="h4">اطلاعات</b>
              <dl className="kv">
                <dt>زبان</dt>
                <dd>{t.languages.map((l) => l.language).join("، ") || "—"}</dd>
                {t.yearsOfExperience ? (
                  <>
                    <dt>سابقه</dt>
                    <dd>{fa(t.yearsOfExperience)} سال</dd>
                  </>
                ) : null}
                <dt>کلاس خصوصی</dt>
                <dd>{t.teachingModes.includes("Private") ? "دارد" : "ندارد"}</dd>
                {t.courses.length > 0 ? (
                  <>
                    <dt>دوره‌ها</dt>
                    <dd>{fa(t.courses.length)}</dd>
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
