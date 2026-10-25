"use client";

import { useParams } from "next/navigation";

import DashShell from "@components/shell/DashShell";
import ThemeStudio from "@components/settings/ThemeStudio";
import { Empty, ErrorNote, LoadingCards } from "@components/ui/kit";
import { toPalette } from "@lib/theme";
import { useApi } from "@lib/useApi";
import { hasDirectorAccess } from "@lib/utils";
import type { ThemeSetting } from "@models/siteContent";
import { useAppSelector } from "@store/index";

/** Edit one theme in the studio. */
export default function EditThemePage() {
  const params = useParams<{ id: string }>();
  const id = /^\d+$/.test(params.id ?? "") ? Number(params.id) : null;
  const role = useAppSelector((s) => s.auth.role);
  const director = hasDirectorAccess(role);
  const theme = useApi<ThemeSetting>(director && id ? `ThemeSettings/${id}` : null, { id: `theme-${id}` });

  return (
    <DashShell title="ویرایش تم" back="/dashboard/theme-settings">
      {!director ? (
        <Empty icon="lock" title="این بخش برای مدیر است" text="تغییر رنگ‌های سایت فقط برای مدیر مؤسسه فعال است." />
      ) : !id ? (
        <Empty icon="palette" title="تم پیدا نشد" />
      ) : theme.isLoading ? (
        <LoadingCards n={2} h={260} />
      ) : theme.error || !theme.data ? (
        <ErrorNote text="دریافت تم ممکن نشد." onRetry={() => void theme.refetch()} />
      ) : (
        <ThemeStudio key={theme.data.id} id={theme.data.id} isActive={theme.data.isActive} initialName={theme.data.name} initialPalette={toPalette(theme.data)} />
      )}
    </DashShell>
  );
}
