import Badge from "@components/atoms/Badge";
import { formatDateFa } from "@lib/utils";
import type { ScheduleItem } from "@models/index";

export default function ScheduleRow({ item }: { item: ScheduleItem }) {
  return (
    <div className="grid gap-2 border-b border-[var(--color-border)] py-4 last:border-b-0 md:grid-cols-[1.4fr_1fr_1fr_auto] md:items-center">
      <div>
        <p className="font-medium text-[var(--color-ink)]">{item.classTitle}</p>
        <p className="text-sm text-[var(--color-ink-muted)]">
          مدرس: {item.teacherName}
        </p>
      </div>
      <p className="text-sm text-[var(--color-ink-muted)]">
        {formatDateFa(item.startAt)}
      </p>
      <p className="text-sm text-[var(--color-ink-muted)]">
        تا {formatDateFa(item.endAt)}
      </p>
      {item.room ? <Badge tone="muted">{item.room}</Badge> : <span />}
    </div>
  );
}
