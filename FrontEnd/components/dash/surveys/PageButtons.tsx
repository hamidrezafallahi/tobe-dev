"use client";

import { useI18n } from "@lib/i18n/useI18n";
import type { SurveyPage } from "@models/surveys";

export default function PageButtons({ data, onPage }: { data: SurveyPage<unknown>; onPage: (page: number) => void }) {
  const { t } = useI18n();
  const pages = Math.ceil(data.totalCount / data.pageSize);
  if (pages <= 1) return null;
  return (
    <nav className="flex flex-wrap items-center gap-3" aria-label={t("surveys.page", { page: data.pageNumber, pages })}>
      <button type="button" className="btn sec sm" disabled={data.pageNumber === 1} onClick={() => onPage(data.pageNumber - 1)}>{t("surveys.previous")}</button>
      <span className="text-sm text-(--muted)">{t("surveys.page", { page: data.pageNumber, pages })}</span>
      <button type="button" className="btn sec sm" disabled={data.pageNumber === pages} onClick={() => onPage(data.pageNumber + 1)}>{t("surveys.next")}</button>
    </nav>
  );
}
