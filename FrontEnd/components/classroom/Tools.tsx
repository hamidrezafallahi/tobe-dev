"use client";

import { useEffect, useMemo, useState, type FormEvent } from "react";

import { REACTION_FA } from "@components/classroom/Panels";
import { Av, Field, Icon, Pill, Seg, cx } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import type { Breakout, Caption, ClassTimer, Poll, Reaction } from "@hooks/useClassroomTools";
import { clockFa, fa, pct } from "@lib/fa";
import type { SessionAgenda } from "@models/redesign";

/** Seconds left until an ISO time, ticking every second. */
export function useCountdown(endsAt?: string | null) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    if (!endsAt) return;
    const t = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(t);
  }, [endsAt]);
  return endsAt ? Math.max(0, Math.round((new Date(endsAt).getTime() - now) / 1000)) : 0;
}

export function ReactionsFeed({ reactions }: { reactions: Reaction[] }) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const t = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(t);
  }, []);
  const recent = reactions.filter((r) => now - r.at < 6000).slice(-4);
  if (!recent.length) return null;
  return (
    <div className="reacts" aria-live="polite">
      {recent.map((r) => (
        <span key={r.id} className="rx">
          <Icon name={REACTION_FA[r.kind]?.[1] ?? "smile"} size="s" />
          {r.fullName.split(" ")[0]}: {REACTION_FA[r.kind]?.[0] ?? r.kind}
        </span>
      ))}
    </div>
  );
}

export function TimerChip({ timer, canControl, onStop }: { timer: ClassTimer; canControl: boolean; onStop: () => void }) {
  const left = useCountdown(timer.endsAtUtc);
  return (
    <div className={cx("ttimer", left <= 10 && "low")} role="timer" aria-live={left <= 10 ? "assertive" : "off"}>
      <Icon name="timer" size="s" />
      {timer.label ? <span className="xs" style={{ opacity: 0.85 }}>{timer.label}</span> : null}
      <span className="num">{left > 0 ? clockFa(left) : "تمام شد"}</span>
      {canControl ? (
        <button type="button" onClick={onStop} aria-label="توقف زمان‌سنج" style={{ display: "grid", placeItems: "center" }}>
          <Icon name="x" size="s" />
        </button>
      ) : null}
    </div>
  );
}

export function CaptionBar({ caption }: { caption: Caption | null }) {
  if (!caption) return null;
  return (
    <div className="caps" aria-live="polite">
      <span className="xs" style={{ opacity: 0.7 }}>
        {caption.fullName}:
      </span>{" "}
      <span className="ltr">{caption.text}</span>
    </div>
  );
}

export function PollCard({
  poll,
  isTeacher,
  people,
  onVote,
  onEnd,
  onClear,
}: {
  poll: Poll;
  isTeacher: boolean;
  people: Record<number, string>;
  onVote: (i: number) => void;
  onEnd: (reveal: boolean) => void;
  onClear: () => void;
}) {
  const [collapsed, setCollapsed] = useState(false);
  const total = poll.totalVotes;
  const showCounts = Boolean(poll.counts);
  return (
    <section className="pollcard" aria-label="نظرسنجی کلاس">
      <div className="row between">
        <span className="xs tl m6 row gap-xs">
          <Icon name="poll" size="s" />
          {poll.open ? "نظرسنجی سریع" : poll.revealed ? "نتیجهٔ نظرسنجی" : "نظرسنجی بسته شد"}
        </span>
        <span className="row gap-xs">
          <span className="xs mut">{fa(total)} رأی</span>
          <button type="button" className="btn ghost xs ic" onClick={() => setCollapsed((c) => !c)} aria-label={collapsed ? "باز کردن" : "جمع کردن"}>
            <Icon name={collapsed ? "chevU" : "chevD"} size="s" />
          </button>
        </span>
      </div>
      {collapsed ? null : (
        <>
          <b className={cx("sm", /[A-Za-z]/.test(poll.question) && !/[؀-ۿ]/.test(poll.question) && "lat ltr")} style={{ textAlign: "start" }}>
            {poll.question}
          </b>
          <div className="col gap-xs" role={isTeacher ? undefined : "radiogroup"}>
            {poll.options.map((o, i) => {
              const c = poll.counts?.[i] ?? 0;
              const v = total ? Math.round((c / total) * 100) : 0;
              const voters = poll.voterIds?.[i]?.map((id) => people[id]?.split(" ")[0]).filter(Boolean);
              return (
                <button
                  key={i}
                  type="button"
                  role={isTeacher ? undefined : "radio"}
                  aria-checked={isTeacher ? undefined : poll.myVote === i}
                  className={cx("pollopt", poll.myVote === i && "on")}
                  disabled={isTeacher || !poll.open}
                  onClick={() => onVote(i)}
                >
                  {showCounts ? <span className="fillbar" style={{ ["--v" as string]: `${v}%` }} /> : null}
                  <span className="grow" style={{ minWidth: 0 }}>
                    <span className={cx("sm m6", /[A-Za-z]/.test(o) && !/[؀-ۿ]/.test(o) && "lat")}>{o}</span>
                    {voters?.length ? <span className="xs mut" style={{ display: "block" }}>{voters.join("، ")}</span> : null}
                  </span>
                  {showCounts ? <span className="xs num m6">{pct(v)}</span> : poll.myVote === i ? <Icon name="check" size="s" /> : null}
                </button>
              );
            })}
          </div>
          {isTeacher ? (
            <div className="row gap-s wrap-r">
              {poll.open ? (
                <>
                  <button type="button" className="btn pri sm grow" onClick={() => onEnd(true)}>
                    پایان و نمایش نتیجه
                  </button>
                  <button type="button" className="btn sec sm" onClick={() => onEnd(false)}>
                    فقط پایان
                  </button>
                </>
              ) : (
                <>
                  {!poll.revealed ? (
                    <button type="button" className="btn sec sm grow" onClick={() => onEnd(true)}>
                      نمایش نتیجه به کلاس
                    </button>
                  ) : null}
                  <button type="button" className="btn ghost sm" onClick={onClear}>
                    بستن
                  </button>
                </>
              )}
            </div>
          ) : !poll.open && !poll.revealed ? (
            <p className="xs mut">رأی‌گیری بسته شد؛ استاد نتیجه را اعلام می‌کند.</p>
          ) : null}
        </>
      )}
    </section>
  );
}

/* ─── Teacher dialogs ──────────────────────────────────────────────── */

export function AgendaEditor({
  open,
  agenda,
  onClose,
  onSave,
  saving,
}: {
  open: boolean;
  agenda: SessionAgenda | null;
  onClose: () => void;
  onSave: (topic: string, steps: Array<{ title: string; minutes: number }>) => void;
  saving: boolean;
}) {
  const [topic, setTopic] = useState("");
  const [steps, setSteps] = useState<Array<{ title: string; minutes: number }>>([]);
  useEffect(() => {
    if (!open) return;
    setTopic(agenda?.topic ?? "");
    setSteps(agenda?.steps.map((s) => ({ title: s.title, minutes: s.minutes })) ?? []);
  }, [open, agenda]);
  const total = steps.reduce((a, s) => a + (Number(s.minutes) || 0), 0);
  return (
    <Modal
      open={open}
      onClose={onClose}
      title="برنامهٔ جلسه"
      footer={
        <>
          <button type="button" className="btn sec grow" onClick={onClose}>
            انصراف
          </button>
          <button type="button" className="btn pri grow" disabled={saving || steps.some((s) => !s.title.trim())} onClick={() => onSave(topic.trim(), steps)}>
            ذخیره
          </button>
        </>
      }
    >
      <Field label="موضوع امروز" optional>
        <input className="inp" value={topic} onChange={(e) => setTopic(e.target.value)} placeholder="مثلاً At the airport" maxLength={200} />
      </Field>
      <div className="col gap-s">
        <div className="row between">
          <span className="lbl">مراحل</span>
          <span className="xs mut">مجموع {fa(total)} دقیقه</span>
        </div>
        {steps.map((s, i) => (
          <div key={i} className="row gap-s">
            <b className="lat faint" style={{ width: 18 }}>
              {i + 1}
            </b>
            <input className="inp grow" value={s.title} onChange={(e) => setSteps(steps.map((x, k) => (k === i ? { ...x, title: e.target.value } : x)))} aria-label={`عنوان مرحلهٔ ${fa(i + 1)}`} maxLength={120} />
            <input className="inp num" style={{ width: 80 }} inputMode="numeric" value={s.minutes} onChange={(e) => setSteps(steps.map((x, k) => (k === i ? { ...x, minutes: Math.max(1, Math.min(240, Number(e.target.value.replace(/\D/g, "")) || 0)) } : x)))} aria-label="دقیقه" />
            <button type="button" className="btn ghost sm ic" onClick={() => setSteps(steps.filter((_, k) => k !== i))} aria-label="حذف مرحله">
              <Icon name="x" size="s" />
            </button>
          </div>
        ))}
        {steps.length < 12 ? (
          <button type="button" className="btn ghost sm" style={{ alignSelf: "flex-start" }} onClick={() => setSteps([...steps, { title: "", minutes: 10 }])}>
            <Icon name="plus" size="s" />
            مرحلهٔ تازه
          </button>
        ) : null}
      </div>
    </Modal>
  );
}

export function BreakoutSetup({
  open,
  studentCount,
  words,
  onClose,
  onStart,
}: {
  open: boolean;
  studentCount: number;
  words: string[];
  onClose: () => void;
  onStart: (groups: number, minutes: number, task: string, words: string[]) => void;
}) {
  const maxGroups = Math.max(2, Math.min(5, Math.floor(studentCount / 2) || 2));
  const [groups, setGroups] = useState(2);
  const [minutes, setMinutes] = useState("6");
  const [task, setTask] = useState("");
  const [picked, setPicked] = useState<string[]>([]);
  useEffect(() => {
    if (open) setPicked(words.slice(-4));
  }, [open, words]);
  return (
    <Modal
      open={open}
      onClose={onClose}
      title="گروه‌های کوچک"
      footer={
        <>
          <button type="button" className="btn sec grow" onClick={onClose}>
            انصراف
          </button>
          <button type="button" className="btn pri grow" disabled={studentCount < 2} onClick={() => onStart(groups, Number(minutes) || 0, task.trim(), picked)}>
            شروع گروه‌ها
          </button>
        </>
      }
    >
      {studentCount < 2 ? <div className="note warn"><Icon name="info" /><span className="sm">برای گروه‌بندی حداقل دو زبان‌آموز لازم است.</span></div> : null}
      <div className="col gap-s">
        <span className="lbl">تعداد گروه</span>
        <Seg
          items={Array.from({ length: maxGroups - 1 }, (_, i) => ({ value: String(i + 2), label: `${fa(i + 2)} گروه` }))}
          value={String(groups)}
          onChange={(v) => setGroups(Number(v))}
          label="تعداد گروه"
        />
        <span className="xs mut">حدود {fa(Math.ceil(studentCount / groups))} نفر در هر گروه</span>
      </div>
      <div className="col gap-s">
        <span className="lbl">زمان</span>
        <Seg items={["3", "5", "6", "8", "10", "0"].map((m) => ({ value: m, label: m === "0" ? "بدون زمان" : `${fa(m)} دقیقه` }))} value={minutes} onChange={setMinutes} label="زمان" />
      </div>
      <Field label="برگهٔ تمرین" optional hint="همه همین متن را در گروه خود می‌بینند.">
        <textarea className="inp ltr lat" rows={3} value={task} onChange={(e) => setTask(e.target.value)} placeholder="Plan a 3-day trip together. Agree on one itinerary." maxLength={600} />
      </Field>
      {words.length ? (
        <div className="col gap-s">
          <span className="lbl">واژه‌های هدف</span>
          <div className="chips">
            {words.map((w) => (
              <button key={w} type="button" className={cx("chip lat", picked.includes(w) && "on")} aria-pressed={picked.includes(w)} onClick={() => setPicked(picked.includes(w) ? picked.filter((x) => x !== w) : [...picked, w])}>
                {w}
              </button>
            ))}
          </div>
        </div>
      ) : null}
    </Modal>
  );
}

const QUICK_POLLS: Array<[string, string[]]> = [
  ["همه متوجه شدید؟", ["بله، کامل", "تقریباً", "نه، دوباره توضیح بدهید"]],
  ["درست یا نادرست؟", ["درست", "نادرست"]],
  ["آماده‌اید برای مرحلهٔ بعد؟", ["بله", "یک دقیقه وقت لازم دارم"]],
];

export function PollCreator({ open, onClose, onStart }: { open: boolean; onClose: () => void; onStart: (q: string, options: string[], anonymous: boolean) => void }) {
  const [q, setQ] = useState("");
  const [opts, setOpts] = useState<string[]>(["", ""]);
  const [anon, setAnon] = useState(false);
  useEffect(() => {
    if (open) {
      setQ("");
      setOpts(["", ""]);
    }
  }, [open]);
  const valid = q.trim() && opts.filter((o) => o.trim()).length >= 2;
  function submit(e: FormEvent) {
    e.preventDefault();
    if (valid) onStart(q.trim(), opts.map((o) => o.trim()).filter(Boolean), anon);
  }
  return (
    <Modal
      open={open}
      onClose={onClose}
      title="نظرسنجی سریع"
      footer={
        <>
          <button type="button" className="btn sec grow" onClick={onClose}>
            انصراف
          </button>
          <button type="submit" form="poll-form" className="btn pri grow" disabled={!valid}>
            شروع نظرسنجی
          </button>
        </>
      }
    >
      <div className="col gap-s">
        <span className="lbl">الگوهای آماده</span>
        <div className="chips">
          {QUICK_POLLS.map(([qq, oo]) => (
            <button key={qq} type="button" className="chip" onClick={() => { setQ(qq); setOpts(oo); }}>
              {qq}
            </button>
          ))}
        </div>
      </div>
      <form id="poll-form" className="col gap-m" onSubmit={submit}>
        <Field label="سؤال">
          <input className="inp" value={q} onChange={(e) => setQ(e.target.value)} maxLength={300} placeholder="مثلاً A layover is…" />
        </Field>
        <div className="col gap-s">
          <span className="lbl">گزینه‌ها</span>
          {opts.map((o, i) => (
            <div key={i} className="row gap-s">
              <input className="inp grow" value={o} onChange={(e) => setOpts(opts.map((x, k) => (k === i ? e.target.value : x)))} aria-label={`گزینهٔ ${fa(i + 1)}`} maxLength={80} />
              {opts.length > 2 ? (
                <button type="button" className="btn ghost sm ic" onClick={() => setOpts(opts.filter((_, k) => k !== i))} aria-label="حذف گزینه">
                  <Icon name="x" size="s" />
                </button>
              ) : null}
            </div>
          ))}
          {opts.length < 6 ? (
            <button type="button" className="btn ghost sm" style={{ alignSelf: "flex-start" }} onClick={() => setOpts([...opts, ""])}>
              <Icon name="plus" size="s" />
              گزینهٔ تازه
            </button>
          ) : null}
        </div>
        <label className="check">
          <input type="checkbox" checked={anon} onChange={(e) => setAnon(e.target.checked)} />
          رأی‌ها بی‌نام باشند (استاد هم نام‌ها را نمی‌بیند)
        </label>
      </form>
    </Modal>
  );
}

export function TimerPicker({ open, onClose, onStart }: { open: boolean; onClose: () => void; onStart: (seconds: number, label: string) => void }) {
  const [label, setLabel] = useState("");
  return (
    <Modal open={open} onClose={onClose} title="زمان‌سنج کلاس">
      <Field label="برچسب" optional>
        <input className="inp" value={label} onChange={(e) => setLabel(e.target.value)} placeholder="مثلاً فکر کنید و بنویسید" maxLength={80} />
      </Field>
      <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 3, ["--cm" as string]: 3, gap: 8 }}>
        {[30, 60, 120, 180, 300, 600].map((s) => (
          <button key={s} type="button" className="btn sec" onClick={() => onStart(s, label.trim())}>
            {s < 60 ? `${fa(s)} ثانیه` : `${fa(s / 60)} دقیقه`}
          </button>
        ))}
      </div>
    </Modal>
  );
}

export function PinWordModal({ open, onClose, onPin }: { open: boolean; onClose: () => void; onPin: (w: { word: string; ipa: string; partOfSpeech: string; meaning: string; example: string }) => void }) {
  const [f, setF] = useState({ word: "", ipa: "", partOfSpeech: "", meaning: "", example: "" });
  useEffect(() => {
    if (open) setF({ word: "", ipa: "", partOfSpeech: "", meaning: "", example: "" });
  }, [open]);
  return (
    <Modal
      open={open}
      onClose={onClose}
      title="سنجاق واژه"
      footer={
        <>
          <button type="button" className="btn sec grow" onClick={onClose}>
            انصراف
          </button>
          <button type="button" className="btn pri grow" disabled={!f.word.trim()} onClick={() => onPin(f)}>
            سنجاق برای همه
          </button>
        </>
      }
    >
      <div className="fgrid">
        <Field label="واژه">
          <input className="inp ltr lat" value={f.word} onChange={(e) => setF({ ...f, word: e.target.value })} maxLength={80} autoFocus />
        </Field>
        <Field label="تلفظ (IPA)" optional>
          <input className="inp ltr lat" value={f.ipa} onChange={(e) => setF({ ...f, ipa: e.target.value })} placeholder="/aɪˈtɪn.ər.ər.i/" maxLength={80} />
        </Field>
        <Field label="نوع کلمه" optional>
          <input className="inp ltr" value={f.partOfSpeech} onChange={(e) => setF({ ...f, partOfSpeech: e.target.value })} placeholder="noun" maxLength={30} />
        </Field>
        <Field label="معنی" optional>
          <input className="inp" value={f.meaning} onChange={(e) => setF({ ...f, meaning: e.target.value })} maxLength={300} />
        </Field>
        <div className="full">
          <Field label="مثال" optional>
            <input className="inp ltr lat" value={f.example} onChange={(e) => setF({ ...f, example: e.target.value })} maxLength={300} />
          </Field>
        </div>
      </div>
    </Modal>
  );
}

/* ─── Breakouts ────────────────────────────────────────────────────── */

export function BreakoutTask({ breakout }: { breakout: Breakout }) {
  if (!breakout.task && breakout.words.length === 0) return null;
  return (
    <div className="card col gap-s" style={{ color: "var(--text)" }}>
      <span className="xs tl m6 row gap-xs">
        <Icon name="note" size="s" />
        تمرین گروهی
      </span>
      {breakout.task ? (
        <b className="lat ltr" style={{ fontSize: 17, textAlign: "left" }}>
          {breakout.task}
        </b>
      ) : null}
      {breakout.words.length ? (
        <div className="row wrap-r gap-xs">
          {breakout.words.map((w) => (
            <Pill key={w} tone="teal" className="lat ltr">
              {w}
            </Pill>
          ))}
        </div>
      ) : null}
      <span className="xs mut">بعد از پایان زمان، یک نفر از هر گروه نتیجه را برای کلاس تعریف می‌کند.</span>
    </div>
  );
}

export function BreakoutTeacherBar({
  breakout,
  onExtend,
  onBroadcast,
  onEnd,
}: {
  breakout: Breakout;
  onExtend: () => void;
  onBroadcast: (text: string) => void;
  onEnd: () => void;
}) {
  const left = useCountdown(breakout.endsAtUtc);
  const [msg, setMsg] = useState("");
  return (
    <form
      className="row wrap-r gap-s"
      style={{ justifyContent: "space-between" }}
      onSubmit={(e) => {
        e.preventDefault();
        if (msg.trim()) {
          onBroadcast(msg.trim());
          setMsg("");
        }
      }}
    >
      {breakout.endsAtUtc ? (
        <span className="rchip">
          <Icon name="timer" />
          <b className="num">{clockFa(left)}</b> مانده
        </span>
      ) : (
        <span className="rchip">
          <Icon name="split" />
          {fa(breakout.groupCount)} گروه
        </span>
      )}
      <button type="button" className="btn sm onnavy" onClick={onExtend}>
        +۲ دقیقه
      </button>
      <label className="grow" style={{ minWidth: 200, maxWidth: 440 }}>
        <span className="sr">پیام به همه</span>
        <input className="inp" style={{ height: 38, background: "var(--tile)", borderColor: "var(--sline)", color: "var(--stext)" }} value={msg} onChange={(e) => setMsg(e.target.value)} placeholder="پیام به همهٔ گروه‌ها، مثلاً: یک دقیقه مانده" maxLength={300} />
      </label>
      <button type="button" className="btn sm bad" onClick={onEnd}>
        پایان گروه‌ها
      </button>
    </form>
  );
}

export function BreakoutStudentBanner({
  breakout,
  group,
  mates,
  teacherName,
  onCallTeacher,
}: {
  breakout: Breakout;
  group: number | null;
  mates: string[];
  teacherName: string;
  onCallTeacher: () => void;
}) {
  const left = useCountdown(breakout.endsAtUtc);
  const helping = group != null && breakout.helpGroups.includes(group);
  const teacherHere = group != null && breakout.teacherFocusGroup === group;
  const msg = breakout.lastMessage;
  return (
    <div className="col gap-s">
      <div className="row gap-s wrap-r" style={{ background: "var(--teal-l)", color: "#05211D", borderRadius: 12, padding: "10px 14px" }}>
        <b>شما در گروه {fa(group ?? 0)} هستید</b>
        {mates.length ? <span className="sm">با {mates.join(" و ")}</span> : null}
        {teacherHere ? <Pill tone="navy">استاد در گروه شماست</Pill> : null}
        {breakout.endsAtUtc ? (
          <span className="ms-auto row gap-xs m6">
            <Icon name="timer" size="s" />
            <span className="num">{clockFa(left)}</span>
          </span>
        ) : null}
      </div>
      <div className="row gap-s wrap-r">
        <div className="grow" style={{ minWidth: 260 }}>
          <BreakoutTask breakout={breakout} />
        </div>
        <div className="col gap-s" style={{ minWidth: 220 }}>
          {msg ? (
            <div className="card s row gap-s" style={{ color: "var(--text)" }}>
              <Av name={teacherName} size="s" />
              <span className="sm grow">
                <b>پیام استاد:</b> <span>{msg.text}</span>
              </span>
            </div>
          ) : null}
          <button type="button" className={cx("btn block", helping ? "sec" : "hand")} onClick={onCallTeacher} aria-pressed={helping}>
            <Icon name="hand" size="s" />
            {helping ? "استاد خبر شد · لغو" : "صدا زدن استاد"}
          </button>
        </div>
      </div>
    </div>
  );
}

export function useGroupsOf(breakout: Breakout | null) {
  return useMemo(() => {
    const map: Record<number, number> = {};
    for (const g of breakout?.groups ?? []) for (const id of g.userIds) map[id] = g.group;
    return map;
  }, [breakout]);
}
