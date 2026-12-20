import { publicMetadata } from "@lib/seo";
import type { Metadata } from "next";
import Link from "next/link";

import PublicShell from "@components/shell/PublicShell";
import { contactDetails } from "@components/site/contact";
import { JsonLd, ReviewCard } from "@components/site/blocks";
import ReviewForm from "@components/site/ReviewForm";
import { Crumbs, Icon, Ph, Stars } from "@components/ui/kit";
import { siteBaseUrl, siteName } from "@lib/api";
import type { MessageKey } from "@lib/i18n/messages";
import { getI18n } from "@lib/i18n/server";
import { serverGet } from "@lib/serverApi";
import type { InstituteReviews } from "@models/index";

export const revalidate = 600;

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return publicMetadata("/about", {
    title: t("aboutPage.title"),
    description: "آشنایی با مؤسسه، مأموریت و شیوهٔ کلاس‌های آنلاین زندهٔ زبان در گروه‌های کوچک.",
    alternates: { canonical: "/about" },
  });
}

const WHY: Array<[Parameters<typeof Icon>[0]["name"], MessageKey, MessageKey]> = [
  ["users", "aboutPage.why.smallT", "aboutPage.why.smallS"],
  ["target", "aboutPage.why.placementT", "aboutPage.why.placementS"],
  ["video", "aboutPage.why.liveT", "aboutPage.why.liveS"],
  ["shield", "aboutPage.why.certT", "aboutPage.why.certS"],
];

const RHYTHM: Array<[MessageKey, number, MessageKey]> = [
  ["aboutPage.rhythm.warmT", 10, "aboutPage.rhythm.warmS"],
  ["aboutPage.rhythm.inputT", 20, "aboutPage.rhythm.inputS"],
  ["aboutPage.rhythm.practiceT", 25, "aboutPage.rhythm.practiceS"],
  ["aboutPage.rhythm.groupsT", 20, "aboutPage.rhythm.groupsS"],
  ["aboutPage.rhythm.wrapT", 15, "aboutPage.rhythm.wrapS"],
];

export default async function AboutPage() {
  const reviews = await serverGet<InstituteReviews>("Reviews/institute?take=6");
  const { t, num } = await getI18n();
  const contact = contactDetails(t);

  return (
    <PublicShell active="about">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@type": "AboutPage",
          url: `${siteBaseUrl}/about`,
          about: { "@type": "EducationalOrganization", name: siteName, url: siteBaseUrl },
        }}
      />
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-2">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("aboutPage.title")]]} />
          <h1 className="h1">{t("aboutPage.title")}</h1>
          <p className="lead">{t("aboutPage.lead")}</p>
        </div>
      </section>

      <section className="py-8 sm:py-12">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "520px" }}>
          <div className="flex flex-col gap-4">
            <span className="eyebrow">{t("aboutPage.missionEyebrow")}</span>
            <h2 className="h1">{t("aboutPage.missionH")}</h2>
            <div className="prose">
              <p>{t("aboutPage.missionP1")}</p>
              <p>{t("aboutPage.missionP2")}</p>
            </div>
          </div>
          <Ph label={t("aboutPage.teamPhoto")} style={{ aspectRatio: "4/3", borderRadius: 22 }} />
        </div>
      </section>

      <section className="py-8 sm:py-12" style={{ background: "var(--card)", borderBlock: "1px solid var(--line)" }}>
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6">
          <h2 className="h1">{t("aboutPage.whyH")}</h2>
          <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-4">
            {WHY.map(([icon, title, sub]) => (
              <div key={title} className="card flex flex-col gap-2">
                <span className="ico">
                  <Icon name={icon} />
                </span>
                <b className="h3">{t(title)}</b>
                <span className="sm mut">{t(sub)}</span>
              </div>
            ))}
          </div>
        </div>
      </section>

      <section className="py-8 sm:py-12">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6">
          <h2 className="h1">{t("aboutPage.sessionH")}</h2>
          <ol className="grid grid-cols-1 gap-3 sm:grid-cols-3 desktop:grid-cols-5">
            {RHYTHM.map(([title, minutes, sub], i) => (
              <li key={title} className="card s flex flex-col gap-1">
                <span className="lat" style={{ fontSize: 26, fontWeight: 600, color: "var(--teal-7)" }}>
                  {num(i + 1)}
                </span>
                <b>{t(title)}</b>
                <span className="xs tl m6">{t("aboutPage.minutes", { count: minutes })}</span>
                <span className="sm mut">{t(sub)}</span>
              </li>
            ))}
          </ol>
        </div>
      </section>

      <section className="py-8 sm:py-12" id="reviews" style={{ background: "var(--card)", borderBlock: "1px solid var(--line)" }}>
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6">
          <div className="flex items-center justify-between flex-wrap gap-4">
            <h2 className="h1">{t("aboutPage.reviewsH")}</h2>
            {reviews && reviews.rating.count > 0 ? (
              <div className="flex items-center gap-2">
                <Stars value={reviews.rating.average} />
                <b className="tabular-nums">{num(reviews.rating.average)}</b>
                <span className="sm mut">({num(reviews.rating.count)})</span>
              </div>
            ) : null}
          </div>
          {reviews && reviews.reviews.length > 0 ? (
            <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3">
              {reviews.reviews.map((r) => (
                <ReviewCard key={r.id} r={r} />
              ))}
            </div>
          ) : (
            <p className="sm mut">{t("aboutPage.noReviews")}</p>
          )}
          <div style={{ maxWidth: 640 }}>
            <ReviewForm />
          </div>
        </div>
      </section>

      <section className="py-8 sm:py-12">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "480px" }}>
          <div className="flex flex-col gap-4">
            <h2 className="h1">{t("aboutPage.contactH")}</h2>
            <div className="flex flex-col gap-4">
              {(
                [
                  ["pin", t("contactRows.address"), contact.address],
                  ["phone", t("contactRows.phone"), contact.phone],
                  ["mail", t("contactRows.email"), contact.email],
                ] as const
              ).map(([icon, label, v]) => (
                <div key={label} className="flex items-center gap-4">
                  <span className="ico">
                    <Icon name={icon} />
                  </span>
                  <div className="flex flex-col gap-3" style={{ gap: 0 }}>
                    <span className="xs mut">{label}</span>
                    <b className={icon === "pin" ? undefined : "ltr"} style={{ textAlign: "start" }}>
                      {v}
                    </b>
                  </div>
                </div>
              ))}
            </div>
            <div className="flex items-center flex-wrap gap-2">
              <Link className="btn pri" href="/placement-request">
                {t("aboutPage.placement")}
              </Link>
              <Link className="btn sec" href="/contact">
                <Icon name="mail" size="s" />
                {t("aboutPage.sendMessage")}
              </Link>
              <Link className="btn sec" href="/verify">
                {t("aboutPage.verify")}
              </Link>
            </div>
          </div>
          <Ph label={t("aboutPage.map")} icon="pin" style={{ aspectRatio: "4/3", borderRadius: 22 }} />
        </div>
      </section>
    </PublicShell>
  );
}
