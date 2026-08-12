"use client";

import type { LibraryItem } from "@models/index";

export default function MediaPlayer({ item }: { item: LibraryItem | null }) {
  if (!item) {
    return (
      <div className="flex h-48 items-center justify-center rounded-xl border border-dashed border-white/15 text-sm text-slate-400">
        رسانه‌ای انتخاب نشده
      </div>
    );
  }

  if (item.mediaType === "pdf") {
    return (
      <iframe
        title={item.title}
        src={item.fileUrl}
        className="h-[420px] w-full rounded-xl border border-white/10 bg-white"
      />
    );
  }

  if (item.mediaType === "audio") {
    return (
      <div className="rounded-xl border border-white/10 bg-[#0f1b28] p-4">
        <p className="mb-3 text-sm text-white">{item.title}</p>
        <audio controls className="w-full" src={item.fileUrl} />
      </div>
    );
  }

  if (item.mediaType === "video") {
    return (
      <video
        controls
        className="w-full rounded-xl border border-white/10 bg-black"
        src={item.fileUrl}
      />
    );
  }

  return (
    <a
      href={item.fileUrl}
      target="_blank"
      rel="noreferrer"
      className="text-sm text-teal-300 underline"
    >
      دانلود {item.title}
    </a>
  );
}
