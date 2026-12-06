import type { Metadata } from "next";
import { Suspense } from "react";

import PublicShell from "@components/shell/PublicShell";
import { Icon } from "@components/ui/kit";
import { getI18n } from "@lib/i18n/server";

import VerifyClient from "./VerifyClient";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return {
    title: t("verifyPage.title"),
    description: "کد سریال گواهی پایان دوره یا حضور را وارد کنید تا اعتبار آن را بدون نیاز به ورود بررسی کنید.",
    alternates: { canonical: "/verify" },
  };
}

export default async function VerifyPage() {
  const { t } = await getI18n();
  return (
    <PublicShell active="verify">
      <section className="py-11 sm:py-15 desktop:py-20">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10" style={{ maxWidth: 720 }}>
          <div className="flex flex-col gap-6">
            <div className="flex flex-col gap-2" style={{ alignItems: "center", textAlign: "center" }}>
              <span className="ico l">
                <Icon name="shield" size="l" />
              </span>
              <h1 className="h1">{t("verifyPage.title")}</h1>
              <p className="lead" style={{ textAlign: "center" }}>
                {t("verifyPage.lead")}
              </p>
            </div>
            <Suspense fallback={<div className="card raise" style={{ minHeight: 140 }} />}>
              <VerifyClient />
            </Suspense>
          </div>
        </div>
      </section>
    </PublicShell>
  );
}
