import type { Metadata } from "next";

import { getI18n } from "@lib/i18n/server";

import SummaryClient from "./SummaryClient";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return {
    title: t("roomPage.summaryTitle"),
    robots: { index: false, follow: false },
  };
}

export default async function SessionSummaryPage({ params }: { params: Promise<{ sessionId: string }> }) {
  const { sessionId } = await params;
  return <SummaryClient sessionId={sessionId} />;
}
