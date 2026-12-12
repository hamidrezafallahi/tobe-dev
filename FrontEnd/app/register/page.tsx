import type { Metadata } from "next";
import { getI18n } from "@lib/i18n/server";
import RegisterForm from "@components/site/RegisterForm";
import Link from "next/link";
import { publicRegistrationEnabled } from "@lib/server/publicRegistration";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return { title: t("registration.title"), robots: { index: false, follow: true } };
}

export default async function RegisterPage() {
  if (await publicRegistrationEnabled()) return <RegisterForm />;
  const { t } = await getI18n();
  return <main className="card flex flex-col gap-4" style={{ maxWidth: 480, margin: "32px auto", padding: 24 }}>
    <h1 className="h1">{t("registration.title")}</h1>
    <p>{t("registration.closed")}</p>
    <Link className="btn pri" href="/placement-request">{t("login.placement")}</Link>
    <Link className="lnk" href="/login">{t("registration.signIn")}</Link>
  </main>;
}
