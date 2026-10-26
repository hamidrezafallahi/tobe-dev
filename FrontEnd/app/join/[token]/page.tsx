import type { Metadata } from "next";

import JoinClient from "./JoinClient";

export const metadata: Metadata = {
  title: "ورود به کلاس زنده",
  robots: { index: false, follow: false },
};

export default async function JoinPage({ params }: { params: Promise<{ token: string }> }) {
  const token = String((await params).token ?? "").trim();
  return <JoinClient token={token} />;
}
