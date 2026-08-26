import Badge from "@components/atoms/Badge";
import Button from "@components/atoms/Button";
import type { LibraryItem } from "@models/index";

const typeLabel: Record<LibraryItem["mediaType"], string> = {
  pdf: "PDF",
  audio: "صوت",
  video: "ویدیو",
  other: "فایل",
};

export default function LibraryCard({
  item,
  onOpen,
  onShare,
  onClassShare,
}: {
  item: LibraryItem;
  onOpen?: () => void;
  onShare?: () => void;
  onClassShare?: () => void;
}) {
  return (
    <article className="flex min-w-0 h-full flex-col gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4">
      <div className="flex min-w-0 items-start justify-between gap-2">
        <h3 className="min-w-0 break-words font-medium text-[var(--color-ink)]">{item.title}</h3>
        <Badge tone="teal">{typeLabel[item.mediaType]}</Badge>
      </div>
      {item.description ? (
        <p className="line-clamp-2 text-sm text-[var(--color-ink-muted)]">
          {item.description}
        </p>
      ) : null}
      <div className="mt-auto flex flex-wrap gap-2">
        {onOpen ? (
          <Button size="sm" className="min-w-0 flex-1" onClick={onOpen}>
            باز کردن
          </Button>
        ) : null}
        {onShare ? (
          <Button size="sm" className="min-w-0 flex-1" variant="outline" onClick={onShare}>
            اشتراک در کلاس
          </Button>
        ) : null}
        {onClassShare ? (
          <Button size="sm" className="min-w-0 flex-1" variant="outline" onClick={onClassShare}>
            پخش برای کلاس
          </Button>
        ) : null}
      </div>
    </article>
  );
}
