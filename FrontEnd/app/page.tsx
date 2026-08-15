"use client";

import Link from "next/link";

import Button from "@components/atoms/Button";
import PublicLayout from "@components/templates/PublicLayout";
import { siteName } from "@lib/api";
import { useI18n } from "@lib/i18n/useI18n";

export default function HomePage() {
  const { t } = useI18n();

  const cards = [
    { title: t("home.liveTitle"), body: t("home.liveBody") },
    { title: t("home.grammarTitle"), body: t("home.grammarBody") },
    { title: t("home.libraryTitle"), body: t("home.libraryBody") },
  ];

  return (
    <PublicLayout>
      <section className="relative overflow-hidden">
        <div
          className="absolute inset-0 -z-10 bg-[linear-gradient(120deg,#0f2c4c_0%,#0f766e_55%,#134e4a_100%)]"
          aria-hidden
        />
        <div className="absolute inset-0 -z-10 opacity-30 [background-image:radial-gradient(circle_at_20%_20%,white_0.8px,transparent_1px)] [background-size:18px_18px]" />
        <div className="mx-auto flex min-h-[78vh] max-w-6xl flex-col justify-center gap-6 px-4 py-16 text-white">
          <p className="font-[family-name:var(--font-display)] text-4xl font-bold tracking-tight md:text-6xl">
            {siteName}
          </p>
          <h1 className="max-w-2xl text-xl font-medium text-teal-50 md:text-2xl">
            {t("home.headline")}
          </h1>
          <p className="max-w-xl text-sm text-teal-100/90 md:text-base">
            {t("home.sub")}
          </p>
          <div className="flex flex-wrap gap-3">
            <Link href="/login">
              <Button size="lg" className="bg-white text-[var(--color-navy)] hover:bg-teal-50">
                {t("home.ctaLogin")}
              </Button>
            </Link>
            <Link href="/schedule">
              <Button size="lg" variant="outline" className="border-white/40 text-white hover:bg-white/10">
                {t("home.ctaSchedule")}
              </Button>
            </Link>
            <Link href="/verify">
              <Button size="lg" variant="outline" className="border-white/40 text-white hover:bg-white/10">
                {t("home.ctaVerify")}
              </Button>
            </Link>
          </div>
        </div>
      </section>

      <section className="mx-auto grid max-w-6xl gap-6 px-4 py-14 md:grid-cols-3">
        {cards.map((card) => (
          <article key={card.title} className="rounded-2xl border border-[var(--color-border)] bg-white/80 p-5">
            <h2 className="mb-2 font-[family-name:var(--font-display)] text-lg font-semibold text-[var(--color-navy)]">
              {card.title}
            </h2>
            <p className="text-sm text-[var(--color-ink-muted)]">{card.body}</p>
          </article>
        ))}
      </section>
    </PublicLayout>
  );
}
