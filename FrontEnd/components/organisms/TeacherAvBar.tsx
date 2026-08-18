export type AvRow = {
  userId: number;
  name: string;
  isSelf: boolean;
  hasAudio: boolean;
  hasVideo: boolean;
  requested: boolean;
};

export default function TeacherAvBar({
  focused,
  roster,
  onGrant,
}: {
  focused: AvRow | null;
  roster: AvRow[];
  onGrant: (userId: number, audio: boolean, video: boolean) => void;
}) {
  return (
    <section
      data-testid="teacher-av-bar"
      className="rounded-2xl border border-teal-400/50 bg-teal-950 p-3 shadow-lg"
    >
      {focused ? (
        <div className="mb-3">
          <p className="text-sm font-medium text-teal-100">
            دسترسی {focused.name}
          </p>
          <p className="mt-1 text-xs text-slate-400">
            {focused.requested
              ? "این دانشجو درخواست صدا/تصویر داده است."
              : `صدا: ${focused.hasAudio ? "فعال" : "قطع"} · تصویر: ${focused.hasVideo ? "فعال" : "قطع"}`}
          </p>
          <div className="mt-2 flex flex-wrap gap-2">
            {focused.requested ? (
              <button
                type="button"
                className="min-h-11 rounded-lg bg-sky-600 px-3 py-2 text-xs font-medium text-white"
                onClick={() => onGrant(focused.userId, true, true)}
              >
                تأیید درخواست
              </button>
            ) : null}
            <button
              type="button"
              className={`min-h-11 rounded-lg px-3 py-2 text-xs font-medium ${
                focused.hasAudio
                  ? "bg-emerald-600 text-white"
                  : "bg-white/10 text-slate-200"
              }`}
              onClick={() =>
                onGrant(focused.userId, !focused.hasAudio, focused.hasVideo)
              }
            >
              {focused.hasAudio ? "قطع صدا" : "اجازه صدا"}
            </button>
            <button
              type="button"
              className={`min-h-11 rounded-lg px-3 py-2 text-xs font-medium ${
                focused.hasVideo
                  ? "bg-emerald-600 text-white"
                  : "bg-white/10 text-slate-200"
              }`}
              onClick={() =>
                onGrant(focused.userId, focused.hasAudio, !focused.hasVideo)
              }
            >
              {focused.hasVideo ? "قطع تصویر" : "اجازه تصویر"}
            </button>
          </div>
        </div>
      ) : (
        <p className="text-sm text-slate-200">
          روی کارت یک دانشجو بزنید تا تصویرش بزرگ شود و همین‌جا دسترسی صدا و
          تصویر همان نفر را بدهید.
        </p>
      )}
      {roster.length > 0 ? (
        <ul className="space-y-2">
          {roster.map((row) => (
            <li
              key={row.userId}
              className={`flex flex-col gap-2 rounded-xl p-3 sm:flex-row sm:items-center sm:justify-between ${
                focused?.userId === row.userId ? "bg-teal-500/15" : "bg-black/25"
              }`}
            >
              <p className="truncate text-sm font-medium text-white">
                {row.name}
                {row.requested ? " · درخواست" : ""}
              </p>
              <div className="flex flex-wrap gap-2">
                <button
                  type="button"
                  className={`min-h-11 flex-1 rounded-lg px-3 py-2 text-xs font-medium sm:flex-none ${
                    row.hasAudio
                      ? "bg-emerald-600 text-white"
                      : "bg-white/10 text-slate-200"
                  }`}
                  onClick={() => onGrant(row.userId, !row.hasAudio, row.hasVideo)}
                >
                  {row.hasAudio ? "قطع صدا" : "اجازه صدا"}
                </button>
                <button
                  type="button"
                  className={`min-h-11 flex-1 rounded-lg px-3 py-2 text-xs font-medium sm:flex-none ${
                    row.hasVideo
                      ? "bg-emerald-600 text-white"
                      : "bg-white/10 text-slate-200"
                  }`}
                  onClick={() =>
                    onGrant(row.userId, row.hasAudio, !row.hasVideo)
                  }
                >
                  {row.hasVideo ? "قطع تصویر" : "اجازه تصویر"}
                </button>
              </div>
            </li>
          ))}
        </ul>
      ) : (
        <p className="mt-2 text-xs text-slate-400">
          هنوز دانشجویی وارد کلاس نشده است.
        </p>
      )}
    </section>
  );
}
