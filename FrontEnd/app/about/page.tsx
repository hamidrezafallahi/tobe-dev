import type { Metadata } from "next";

import AboutClient from "./AboutClient";

export const metadata: Metadata = {
  title: "درباره ما",
  description: "آشنایی با مؤسسه آموزش زبان، مأموریت، ویژگی‌ها و نظر زبان‌آموزان.",
};

export default function AboutPage() {
  return <AboutClient />;
}
