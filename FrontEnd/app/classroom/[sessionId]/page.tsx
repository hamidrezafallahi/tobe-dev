import type { Metadata } from "next";
import Link from "next/link";

import ClassroomRoom from "@components/classroom/ClassroomRoom";
import { Icon } from "@components/ui/kit";
import { getI18n } from "@lib/i18n/server";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return {
    title: t("roomPage.title"),
    robots: { index: false, follow: false },
  };
}

export default async function ClassroomPage({ params }: { params: Promise<{ sessionId: string }> }) {
  const sessionId = String((await params).sessionId ?? "").trim();

  if (!/^\d+$/.test(sessionId)) {
    const { t } = await getI18n();
    return (
      <main className="room" style={{ display: "grid", placeItems: "center", padding: 20, gridTemplateRows: "1fr" }}>
        <div className="card flex flex-col gap-4" style={{ maxWidth: 440, width: "100%", alignItems: "center", textAlign: "center", color: "var(--text)" }}>
          <span className="ico l warn" style={{ width: 56, height: 56, borderRadius: "50%" }}>
            <Icon name="alert" size="l" />
          </span>
          <h1 className="h2">{t("roomPage.badId")}</h1>
          <p className="sm mut">
            {t("roomPage.badIdHint", { example: "/classroom/1" })}
          </p>
          <Link className="btn pri block" href="/dashboard">
            {t("roomPage.backDashboard")}
          </Link>
        </div>
      </main>
    );
  }

  return <ClassroomRoom sessionId={sessionId} />;
}
