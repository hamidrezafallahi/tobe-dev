import type { Metadata } from "next";
import { Suspense } from "react";

import PublicShell from "@components/shell/PublicShell";
import { Icon } from "@components/ui/kit";

import VerifyClient from "./VerifyClient";

export const metadata: Metadata = {
  title: "استعلام اصالت گواهی",
  description: "کد سریال گواهی پایان دوره یا حضور را وارد کنید تا اعتبار آن را بدون نیاز به ورود بررسی کنید.",
  alternates: { canonical: "/verify" },
};

export default function VerifyPage() {
  return (
    <PublicShell active="verify">
      <section className="sect">
        <div className="wrap" style={{ maxWidth: 720 }}>
          <div className="col gap-l">
            <div className="col gap-s" style={{ alignItems: "center", textAlign: "center" }}>
              <span className="ico l">
                <Icon name="shield" size="l" />
              </span>
              <h1 className="h1">استعلام اصالت گواهی</h1>
              <p className="lead" style={{ textAlign: "center" }}>
                کد سریال روی گواهی را وارد کنید. نیازی به ورود نیست.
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
