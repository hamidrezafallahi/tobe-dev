import type { Metadata } from "next";

import TeacherDetailClient from "./TeacherDetailClient";

export const metadata: Metadata = {
  title: "معرفی استاد",
};

export default async function TeacherDetailPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = await params;
  return <TeacherDetailClient id={id} />;
}
