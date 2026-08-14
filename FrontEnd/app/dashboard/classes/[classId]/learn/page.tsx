"use client";

import Link from "next/link";
import { useParams } from "next/navigation";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { ClassItem, ClassLearningPathModule } from "@models/index";
import { isModuleGrammar, isModuleLibrary, isModuleExternal } from "@models/index";
import { useGetData } from "@services/apiService";

function itemHref(item: ClassLearningPathModule["items"][number]) {
  if (isModuleGrammar(item.contentType) && item.slug) {
    return `/grammar/${item.slug}`;
  }
  if (isModuleExternal(item.contentType) && item.externalUrl) {
    return item.externalUrl;
  }
  if (isModuleLibrary(item.contentType) && item.filePath) {
    return item.filePath.startsWith("http") ? item.filePath : item.filePath;
  }
  return null;
}

function typeLabel(contentType: ClassLearningPathModule["items"][number]["contentType"]) {
  if (isModuleGrammar(contentType)) return "گرامر";
  if (isModuleExternal(contentType)) return "لینک خارجی";
  return "کتابخانه";
}

export default function ClassLearnPage() {
  const params = useParams();
  const classId = String(params.classId ?? "");

  const { data: classData } = useGetData<ClassItem>({
    url: `Classes/${classId}`,
    id: classId,
    skip: !classId,
  });
  const { data: pathData, isLoading, isError } = useGetData<ClassLearningPathModule[]>({
    url: `Modules/learning-path?classId=${encodeURIComponent(classId)}`,
    id: `learn-${classId}`,
    skip: !classId,
  });

  const cls = classData?.data;
  const modules = Array.isArray(pathData?.data) ? pathData.data : [];

  return (
    <DashboardLayout title="مسیر یادگیری">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <div>
          <p className="font-medium text-[var(--color-ink)]">
            {cls?.title ?? `کلاس #${classId}`}
          </p>
          <p className="text-sm text-[var(--color-ink-muted)]">
            محتوای منتشرشده به ترتیب ماژول
          </p>
        </div>
        <Link href="/dashboard">
          <Button size="sm" variant="outline">
            بازگشت به داشبورد
          </Button>
        </Link>
      </div>

      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : isError ? (
        <p className="text-sm text-[var(--color-danger)]">
          دریافت مسیر یادگیری ناموفق بود. ممکن است در این کلاس ثبت‌نام نکرده باشید.
        </p>
      ) : modules.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          هنوز محتوای منتشرشده‌ای برای این کلاس نیست.
        </p>
      ) : (
        <div className="space-y-4">
          {modules.map((mod) => (
            <section
              key={mod.id}
              className="rounded-xl border border-[var(--color-border)] bg-white p-4"
            >
              <h2 className="font-semibold text-[var(--color-ink)]">
                #{mod.sortOrder} · {mod.title}
              </h2>
              {mod.items.length === 0 ? (
                <p className="mt-2 text-sm text-[var(--color-ink-muted)]">
                  این ماژول هنوز آیتمی ندارد.
                </p>
              ) : (
                <ol className="mt-3 space-y-2">
                  {mod.items.map((item) => {
                    const href = itemHref(item);
                    const typeLabelText = typeLabel(item.contentType);
                    const openNewTab =
                      isModuleLibrary(item.contentType) || isModuleExternal(item.contentType);
                    return (
                      <li
                        key={item.id}
                        className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-[var(--color-border)] px-3 py-2"
                      >
                        <div>
                          <p className="text-sm font-medium">
                            {item.sortOrder}. {item.title}
                          </p>
                          <p className="text-xs text-[var(--color-ink-muted)]">
                            {typeLabelText}
                          </p>
                        </div>
                        {href ? (
                          <Link
                            href={href}
                            target={openNewTab ? "_blank" : undefined}
                            rel={openNewTab ? "noopener noreferrer" : undefined}
                          >
                            <Button size="sm" variant="outline">
                              مشاهده
                            </Button>
                          </Link>
                        ) : (
                          <Button size="sm" variant="outline" disabled>
                            بدون لینک
                          </Button>
                        )}
                      </li>
                    );
                  })}
                </ol>
              )}
            </section>
          ))}
        </div>
      )}
    </DashboardLayout>
  );
}
