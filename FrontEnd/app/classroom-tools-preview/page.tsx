import { headers } from "next/headers";
import { notFound } from "next/navigation";

import ClassroomToolsPreview from "./ClassroomToolsPreview";

export default async function ClassroomToolsPreviewPage() {
  const host = (await headers()).get("host") ?? "";
  const local =
    host.includes("localhost") ||
    host.startsWith("127.0.0.1") ||
    host.startsWith("0.0.0.0");
  if (!local) notFound();
  return <ClassroomToolsPreview />;
}
