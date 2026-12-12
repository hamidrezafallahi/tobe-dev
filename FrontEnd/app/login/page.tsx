import type { Metadata } from "next";
import { Suspense } from "react";

import LoginForm from "@components/site/LoginForm";
import { publicRegistrationEnabled } from "@lib/server/publicRegistration";
import { getI18n } from "@lib/i18n/server";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return {
    title: t("loginPage.title"),
    description: "ورود زبان‌آموزان، اساتید و کارکنان به پنل آموزشگاه.",
    robots: { index: false, follow: true },
  };
}

export default async function LoginPage() {
  const registrationEnabled = await publicRegistrationEnabled();
  return (
    <Suspense fallback={<div className="login" />}>
      <LoginForm registrationEnabled={registrationEnabled} />
    </Suspense>
  );
}
