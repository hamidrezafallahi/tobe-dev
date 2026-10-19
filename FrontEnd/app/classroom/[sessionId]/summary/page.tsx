import type { Metadata } from "next";

import SummaryClient from "./SummaryClient";

export const metadata: Metadata = {
  title: "خلاصهٔ جلسه",
  robots: { index: false, follow: false },
};

export default async function SessionSummaryPage({ params }: { params: Promise<{ sessionId: string }> }) {
  const { sessionId } = await params;
  return <SummaryClient sessionId={sessionId} />;
}
