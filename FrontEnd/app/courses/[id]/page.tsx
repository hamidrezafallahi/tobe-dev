import type { Metadata } from "next";

import CourseDetailClient from "./CourseDetailClient";

export const metadata: Metadata = {
  title: "معرفی دوره",
};

export default async function CourseDetailPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = await params;
  return <CourseDetailClient id={id} />;
}
