"use client";

import { use } from "react";

import ClassroomShell from "@components/organisms/ClassroomShell";

export default function ClassroomPage({
  params,
}: {
  params: Promise<{ sessionId: string }>;
}) {
  const { sessionId } = use(params);
  return <ClassroomShell sessionId={sessionId} />;
}
