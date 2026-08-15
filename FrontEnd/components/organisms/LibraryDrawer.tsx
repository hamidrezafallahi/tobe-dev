"use client";

import { useState } from "react";

import LibraryCard from "@components/molecules/LibraryCard";
import MediaPlayer from "@components/organisms/MediaPlayer";
import type { LibraryItem } from "@models/index";

export default function LibraryDrawer({
  items,
  onShare,
  open,
  onClose,
  canShare = false,
}: {
  items: LibraryItem[];
  onShare: (item: LibraryItem) => void;
  open: boolean;
  onClose: () => void;
  canShare?: boolean;
}) {
  const [active, setActive] = useState<LibraryItem | null>(null);

  if (!open) return null;

  return (
    <aside className="fixed inset-y-0 left-0 z-50 flex w-full max-w-md flex-col border-r border-white/10 bg-[#0b1520] shadow-2xl">
      <div className="flex items-center justify-between border-b border-white/10 px-4 py-3">
        <h2 className="font-medium text-white">کتابخانه کلاس</h2>
        <button
          type="button"
          onClick={onClose}
          className="text-sm text-slate-300 hover:text-white"
        >
          بستن
        </button>
      </div>
      <div className="space-y-3 overflow-y-auto p-3">
        <MediaPlayer item={active} />
        {!canShare ? (
          <p className="text-xs text-slate-400">
            فقط معلم می‌تواند رسانه را برای همه اشتراک بگذارد.
          </p>
        ) : null}
        <div className="grid gap-3">
          {items.map((item) => (
            <LibraryCard
              key={item.id}
              item={item}
              onOpen={() => setActive(item)}
              onShare={canShare ? () => onShare(item) : undefined}
            />
          ))}
        </div>
      </div>
    </aside>
  );
}
