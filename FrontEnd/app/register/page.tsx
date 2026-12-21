import type { Metadata } from "next";
import { getI18n } from "@lib/i18n/server";
import RegisterForm from "@components/site/RegisterForm";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return { title: t("registration.title"), robots: { index: false, follow: true } };
}

export default async function RegisterPage({ searchParams }: { searchParams: Promise<{ next?: string }> }) {
  const { next } = await searchParams;
  return <RegisterForm placementAfterRegistration={next === "/dashboard/placement"} />;
}
