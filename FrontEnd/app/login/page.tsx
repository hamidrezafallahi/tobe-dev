import type { Metadata } from "next";
import { Suspense } from "react";

import LoginForm from "@components/site/LoginForm";

export const metadata: Metadata = {
  title: "ورود به سامانه",
  description: "ورود زبان‌آموزان، اساتید و کارکنان به پنل آموزشگاه.",
  robots: { index: false, follow: true },
};

export default function LoginPage() {
  return (
    <Suspense fallback={<div className="login" />}>
      <LoginForm />
    </Suspense>
  );
}
