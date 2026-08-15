"use client";

import { useState } from "react";

import LibraryCard from "@components/molecules/LibraryCard";
import MediaPlayer from "@components/organisms/MediaPlayer";
import PublicLayout from "@components/templates/PublicLayout";
import { useI18n } from "@lib/i18n/useI18n";
import type { LibraryItem } from "@models/index";
import { useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

const fallback: LibraryItem[] = [
  {
    id: "1",
    title: "نمونه Listening",
    description: "تمرین شنیداری کوتاه",
    mediaType: "audio",
    fileUrl: "https://www.soundhelix.com/examples/mp3/SoundHelix-Song-1.mp3",
    requiresAuth: false,
  },
  {
    id: "2",
    title: "جزوه Reading",
    description: "PDF نمونه — ممکن است نیاز به ورود داشته باشد",
    mediaType: "pdf",
    fileUrl: "https://www.w3.org/WAI/ER/tests/xhtml/testfiles/resources/pdf/dummy.pdf",
    requiresAuth: true,
  },
];

export default function LibraryPage() {
  const { t } = useI18n();
  const isAuthenticated = useAppSelector((s) => s.auth.isAuthenticated);
  const { data, isError } = useGetData<LibraryItem[]>({ url: "Library" });
  const items =
    Array.isArray(data?.data) && data.data.length > 0 ? data.data : fallback;
  const [active, setActive] = useState<LibraryItem | null>(null);

  function openItem(item: LibraryItem) {
    if (item.requiresAuth && !isAuthenticated) {
      window.location.href = "/login";
      return;
    }
    setActive(item);
  }

  return (
    <PublicLayout>
      <div className="mx-auto max-w-6xl px-4 py-10">
        <h1 className="mb-2 font-[family-name:var(--font-display)] text-3xl font-bold text-[var(--color-navy)]">
          {t("public.libraryTitle")}
        </h1>
        <p className="mb-6 text-sm text-[var(--color-ink-muted)]">
          {t("public.librarySub")}
          {isError ? ` · ${t("public.grammarSample")}` : ""}
        </p>
        <div className="mb-6">
          <MediaPlayer item={active} />
        </div>
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {items.map((item) => (
            <LibraryCard
              key={item.id}
              item={item}
              onOpen={() => openItem(item)}
            />
          ))}
        </div>
      </div>
    </PublicLayout>
  );
}
