import type { Metadata } from "next";

import CoursesClient from "./CoursesClient";

export const metadata: Metadata = {
  title: "دوره‌های آموزشی",
  description: "معرفی دوره‌های آموزش زبان مؤسسه با سطح، مدت، شهریه و نحوه برگزاری.",
};

export default function CoursesPage() {
  return <CoursesClient />;
}
