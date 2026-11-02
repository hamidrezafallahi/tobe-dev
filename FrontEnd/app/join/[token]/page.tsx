import type { Metadata } from "next";

import { getI18n } from "@lib/i18n/server";

import JoinClient from "./JoinClient";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return {
    title: t("joinPage.title"),
    robots: { index: false, follow: false },
  };
}

export default async function JoinPage({ params }: { params: Promise<{ token: string }> }) {
  const token = String((await params).token ?? "").trim();
  return <JoinClient token={token} />;
}
