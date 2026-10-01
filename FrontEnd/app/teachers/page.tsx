import type { Metadata } from "next";

import TeachersClient from "./TeachersClient";

export const metadata: Metadata = {
  title: "اساتید",
  description: "معرفی اساتید مؤسسه، زبان‌ها و سطح‌هایی که تدریس می‌کنند و نحوه تدریس آن‌ها.",
};

export default function TeachersPage() {
  return <TeachersClient />;
}
