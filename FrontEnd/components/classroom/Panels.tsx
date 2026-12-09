"use client";

import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";

import { Av, Bar, Icon, Lvl, Pill, Tabs, cx } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import type { ChatMessageDto, RoomState, WaitingParticipant } from "@hooks/useClassroomHub";
import type { Reaction } from "@hooks/useClassroomTools";
import { fa, pct, timeFa } from "@lib/fa";
import type { MediaAvRequest } from "@lib/classroomMediaPermission";
import ContentLanguageSelect, { useContentLanguages } from "@components/ui/ContentLanguageSelect";
import { ENGLISH_LANGUAGE_ID } from "@lib/contentLanguages";
import { renderLesson } from "@lib/grammarMd";
import { isPreparingPlayback, libraryDownloadUrl, mapLibraryItem, type LibraryItem } from "@models/index";
import type { SessionGrammar, SessionVocabulary } from "@models/redesign";

export type PanelKind = "chat" | "people" | "words" | "grammar" | "files";

export const REACTION_FA: Record<string, [string, Parameters<typeof Icon>[0]["name"]]> = {
  got: ["فهمیدم", "check"],
  repeat: ["دوباره بگو", "repeat"],
  slower: ["آهسته‌تر", "slow"],
  question: ["سؤال دارم", "quiz"],
  bravo: ["آفرین", "clap"],
};

// On phones the default voice follows the system language (often Persian), and
// `lang` alone doesn't switch it, so an English voice is picked explicitly.
// Voices load asynchronously on mobile, hence the early load + voiceschanged.
let enVoice: SpeechSynthesisVoice | null = null;
// Kept referenced: mobile Safari can drop an utterance that gets garbage-collected mid-speech.
let current: SpeechSynthesisUtterance | null = null;

function pickEnglishVoice() {
  const voices = window.speechSynthesis.getVoices();
  const norm = (v: SpeechSynthesisVoice) => v.lang.replace("_", "-").toLowerCase();
  const en = voices.filter((v) => norm(v).startsWith("en"));
  enVoice =
    en.find((v) => norm(v) === "en-us" && v.localService) ??
    en.find((v) => norm(v) === "en-us") ??
    en.find((v) => norm(v) === "en-gb") ??
    en[0] ??
    null;
}

if (typeof window !== "undefined" && "speechSynthesis" in window) {
  pickEnglishVoice();
  window.speechSynthesis.addEventListener?.("voiceschanged", pickEnglishVoice);
}

export function speak(text: string) {
  try {
    const synth = window.speechSynthesis;
    if (!enVoice) pickEnglishVoice();
    const u = new SpeechSynthesisUtterance(text);
    if (enVoice) u.voice = enVoice;
    u.lang = enVoice?.lang.replace("_", "-") ?? "en-US";
    u.rate = 0.9;
    u.onend = u.onerror = () => {
      if (current === u) current = null;
    };
    // cancel() right before speak() silently drops the new utterance on Android Chrome.
    if (synth.speaking || synth.pending) synth.cancel();
    synth.resume();
    current = u;
    synth.speak(u);
  } catch {
    /* not supported */
  }
}

const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

export function WordCard({
  w,
  onSave,
  onUnpin,
  compact,
}: {
  w: SessionVocabulary;
  onSave?: () => void;
  onUnpin?: () => void;
  compact?: boolean;
}) {
  return (
    <div className="wordc">
      {compact ? (
        <div className="flex items-center gap-3 justify-between">
          <span className="xs tl m6 flex items-center gap-1">
            <Icon name="bookmark" size="s" />
            واژهٔ سنجاق‌شده
          </span>
          <span className="xs faint">{timeFa(w.createdAt)}</span>
        </div>
      ) : null}
      <div className="flex items-center gap-3 justify-between">
        <span className="w">{w.word}</span>
        <span className="flex items-center gap-1">
          <button type="button" className="btn ghost xs ic" aria-label={`تلفظ ${w.word}`} onClick={() => speak(w.word)}>
            <Icon name="vol" size="s" />
          </button>
          {onUnpin ? (
            <button type="button" className="btn ghost xs ic" aria-label="برداشتن سنجاق" onClick={onUnpin}>
              <Icon name="x" size="s" />
            </button>
          ) : null}
        </span>
      </div>
      {w.ipa || w.partOfSpeech ? (
        <span className="ipa">
          {[w.ipa, w.partOfSpeech].filter(Boolean).join(" · ")}
        </span>
      ) : null}
      {w.meaning ? <span className="sm">{w.meaning}</span> : null}
      {w.example ? <span className="ex">{w.example}</span> : null}
      {onSave ? (
        <button type="button" className={cx("btn sm", w.savedByMe ? "soft" : "sec")} onClick={onSave} disabled={w.savedByMe}>
          <Icon name={w.savedByMe ? "check" : "plus"} size="s" />
          {w.savedByMe ? "در واژه‌های من ذخیره شد" : "ذخیره در واژه‌های من"}
        </button>
      ) : null}
    </div>
  );
}

export function GrammarCard({
  g,
  onOpen,
  onSave,
  onUnpin,
  compact,
}: {
  g: SessionGrammar;
  onOpen: () => void;
  onSave?: () => void;
  onUnpin?: () => void;
  compact?: boolean;
}) {
  return (
    <div className="wordc">
      {compact ? (
        <div className="flex items-center gap-3 justify-between">
          <span className="xs tl m6 flex items-center gap-1">
            <Icon name="note" size="s" />
            گرامر سنجاق‌شده
          </span>
          <span className="xs faint">{timeFa(g.createdAt)}</span>
        </div>
      ) : null}
      <div className="flex items-center justify-between gap-2">
        <span className="flex items-center gap-1" style={{ minWidth: 0 }}>
          <Lvl level={g.level} />
          <b className={cx("sm", isLatin(g.title) && "lat ltr")} style={{ textAlign: "start" }}>
            {g.title}
          </b>
        </span>
        {onUnpin ? (
          <button type="button" className="btn ghost xs ic" aria-label="برداشتن سنجاق" onClick={onUnpin}>
            <Icon name="x" size="s" />
          </button>
        ) : null}
      </div>
      {g.summary ? <span className="sm">{g.summary}</span> : null}
      <div className="flex items-center flex-wrap gap-1">
        <button type="button" className="btn sec sm" onClick={onOpen}>
          <Icon name="book" size="s" />
          خواندن درس
        </button>
        {onSave ? (
          <button type="button" className={cx("btn sm", g.savedByMe ? "soft" : "sec")} onClick={onSave} disabled={g.savedByMe}>
            <Icon name={g.savedByMe ? "check" : "plus"} size="s" />
            {g.savedByMe ? "در گرامر من ذخیره شد" : "ذخیره در گرامر من"}
          </button>
        ) : null}
      </div>
    </div>
  );
}

/** The text of a pinned lesson, readable by everyone in class (drafts too, since they have no public page yet). */
export function GrammarLessonModal({ g, onClose }: { g: SessionGrammar | null; onClose: () => void }) {
  const html = useMemo(() => (g?.contentMd ? renderLesson(g.contentMd).html : ""), [g]);
  return (
    <Modal
      open={g !== null}
      onClose={onClose}
      title={g ? <span className={cx(isLatin(g.title) && "lat ltr")}>{g.title}</span> : ""}
      footer={
        <>
          {g?.isPublished ? (
            <a className="btn sec min-w-0 flex-1" href={`/grammar/${g.slug}`} target="_blank" rel="noopener noreferrer">
              <Icon name="ext" size="s" />
              صفحهٔ کامل درس
            </a>
          ) : null}
          <button type="button" className="btn pri min-w-0 flex-1" onClick={onClose}>
            بستن
          </button>
        </>
      }
    >
      {g ? (
        <>
          <span className="flex items-center gap-1">
            <Lvl level={g.level} />
            {g.isPublished ? null : <Pill>پیش‌نویس استاد</Pill>}
          </span>
          {g.summary ? <p className="sm">{g.summary}</p> : null}
          {html ? <div className="well prose" style={{ maxWidth: "none" }} dangerouslySetInnerHTML={{ __html: html }} /> : null}
        </>
      ) : null}
    </Modal>
  );
}

/* ─── Chat ─────────────────────────────────────────────────────────── */
export function ChatTab({
  messages,
  words,
  grammar,
  reactions,
  teacherUserId,
  selfUserId,
  canModerate,
  disabled,
  onSend,
  onHide,
  onDelete,
  onSaveWord,
  onSaveGrammar,
  onOpenGrammar,
  onPin,
}: {
  messages: ChatMessageDto[];
  words: SessionVocabulary[];
  grammar: SessionGrammar[];
  reactions: Reaction[];
  teacherUserId?: number;
  selfUserId?: number;
  canModerate: boolean;
  disabled: boolean;
  onSend: (text: string) => Promise<void> | void;
  onHide: (id: number) => void;
  onDelete: (id: number) => void;
  onSaveWord: (id: number) => void;
  onSaveGrammar: (id: number) => void;
  onOpenGrammar: (g: SessionGrammar) => void;
  /** Teacher: open the pin dialog (word or grammar). */
  onPin: () => void;
}) {
  const [text, setText] = useState("");
  const endRef = useRef<HTMLDivElement>(null);
  const items = useMemo(() => {
    const list: Array<
      { at: string; kind: "msg"; m: ChatMessageDto } | { at: string; kind: "word"; w: SessionVocabulary } | { at: string; kind: "grammar"; g: SessionGrammar }
    > = [
      ...messages.map((m) => ({ at: m.sentAt, kind: "msg" as const, m })),
      ...words.map((w) => ({ at: w.createdAt, kind: "word" as const, w })),
      ...grammar.map((g) => ({ at: g.createdAt, kind: "grammar" as const, g })),
    ];
    return list.sort((a, b) => a.at.localeCompare(b.at));
  }, [messages, words, grammar]);
  const recent = reactions.filter((r) => Date.now() - r.at < 60_000);
  const counts = Object.entries(
    recent.reduce<Record<string, Set<number>>>((acc, r) => {
      (acc[r.kind] ??= new Set()).add(r.userId);
      return acc;
    }, {})
  );

  useEffect(() => {
    endRef.current?.scrollIntoView({ block: "end" });
  }, [items.length]);

  async function submit(e: FormEvent) {
    e.preventDefault();
    const t = text.trim();
    if (!t) return;
    setText("");
    await onSend(t);
  }

  return (
    <>
      <div className="rp-b" aria-live="polite">
        {items.length === 0 ? <p className="xs faint" style={{ textAlign: "center" }}>هنوز پیامی نیست. اولین سؤال را بپرسید.</p> : null}
        {items.map((it) =>
          it.kind === "word" ? (
            <WordCard key={`w-${it.w.id}`} w={it.w} compact onSave={canModerate ? undefined : () => onSaveWord(it.w.id)} />
          ) : it.kind === "grammar" ? (
            <GrammarCard key={`g-${it.g.id}`} g={it.g} compact onOpen={() => onOpenGrammar(it.g)} onSave={canModerate ? undefined : () => onSaveGrammar(it.g.id)} />
          ) : (
            <div key={`m-${it.m.id}`} className={cx("msg", it.m.userId === teacherUserId && "t", it.m.isHidden && "hidden")}>
              <Av name={it.m.userName} size="s" />
              <div className="mb min-w-0 flex-1">
                <div className="mn">
                  {it.m.userName}
                  {it.m.userId === teacherUserId ? <Pill tone="teal">استاد</Pill> : null}
                  <time>{timeFa(it.m.sentAt)}</time>
                  {canModerate && !it.m.isHidden && it.m.userId !== selfUserId ? (
                    <span className="flex items-center gap-1 ms-auto">
                      <button type="button" className="btn ghost xs ic" aria-label="پنهان کردن پیام" onClick={() => onHide(it.m.id)}>
                        <Icon name="eyeOff" size="s" />
                      </button>
                      <button type="button" className="btn ghost xs ic" aria-label="حذف پیام" onClick={() => onDelete(it.m.id)}>
                        <Icon name="trash" size="s" />
                      </button>
                    </span>
                  ) : null}
                </div>
                <div className={cx(it.m.userId === teacherUserId && "mtext", isLatin(it.m.body) && "lat ltr")}>{it.m.isHidden ? "این پیام توسط استاد پنهان شد." : it.m.body}</div>
              </div>
            </div>
          )
        )}
        {counts.length ? (
          <div className="flex items-center flex-wrap gap-2 xs mut" style={{ justifyContent: "center" }}>
            {counts.map(([kind, users]) => (
              <Pill key={kind} tone="out" icon={REACTION_FA[kind]?.[1]}>
                {fa(users.size)} نفر: {REACTION_FA[kind]?.[0] ?? kind}
              </Pill>
            ))}
          </div>
        ) : null}
        <div ref={endRef} />
      </div>
      <form className="rp-f" onSubmit={submit}>
        <label className="min-w-0 flex-1">
          <span className="sr-only">پیام</span>
          <input className="inp" style={{ height: 42 }} placeholder="پیام به همه…" value={text} onChange={(e) => setText(e.target.value)} disabled={disabled} maxLength={2000} />
        </label>
        {canModerate ? (
          <button type="button" className="btn sec sm ic" aria-label="سنجاق واژه یا گرامر" title="سنجاق واژه یا گرامر" onClick={onPin}>
            <Icon name="bookmark" size="s" />
          </button>
        ) : null}
        <button type="submit" className="btn pri sm ic" aria-label="ارسال" disabled={disabled || !text.trim()}>
          <Icon name="send" size="s" className="flip" />
        </button>
      </form>
    </>
  );
}

/* ─── People ───────────────────────────────────────────────────────── */
export type PersonRow = {
  userId: number;
  connectionId?: string;
  name: string;
  isTeacher: boolean;
  isSelf: boolean;
  handRaised: boolean;
  hasAudio: boolean;
  hasVideo: boolean;
  micOn: boolean;
  requested: boolean;
  group?: number | null;
};

export function PeopleTab({
  people,
  canModerate,
  roomState,
  talkSeconds,
  waiting,
  avRequests,
  onMuteAll,
  onLock,
  onWaitingRoom,
  onAdmit,
  onDeny,
  onAdmitAll,
  onAckHand,
  onToggleAudio,
  onToggleVideo,
  onGrant,
  onKick,
  onInvite,
  onSpotlight,
  onRequestAv,
  avRequested,
  needsAv,
}: {
  people: PersonRow[];
  canModerate: boolean;
  roomState: RoomState | null;
  talkSeconds: Record<number, number>;
  waiting: WaitingParticipant[];
  avRequests: MediaAvRequest[];
  onMuteAll: () => void;
  onLock: (locked: boolean) => void;
  onWaitingRoom: (on: boolean) => void;
  onAdmit: (userId: number) => void;
  onDeny: (userId: number) => void;
  onAdmitAll: () => void;
  onAckHand: (userId: number) => void;
  onToggleAudio: (userId: number) => void;
  onToggleVideo: (userId: number) => void;
  onGrant: (userId: number, ok: boolean) => void;
  onKick: (userId: number, connectionId?: string) => void;
  onInvite: (userId: number) => void;
  onSpotlight: (userId: number) => void;
  onRequestAv: () => void;
  avRequested: boolean;
  needsAv: boolean;
}) {
  const [menuFor, setMenuFor] = useState<number | null>(null);
  const students = people.filter((p) => !p.isTeacher);
  const total = Object.entries(talkSeconds).reduce((a, [, v]) => a + v, 0);
  const teacher = people.find((p) => p.isTeacher);
  const teacherShare = teacher && total ? Math.round(((talkSeconds[teacher.userId] ?? 0) / total) * 100) : 0;
  const sorted = [...students].sort((a, b) => (talkSeconds[b.userId] ?? 0) - (talkSeconds[a.userId] ?? 0));
  const share = (id: number) => (total ? Math.round(((talkSeconds[id] ?? 0) / total) * 100) : 0);
  const low = sorted.filter((p) => total > 120 && share(p.userId) < 5);
  const ordered = [...people].sort((a, b) => Number(b.isTeacher) - Number(a.isTeacher) || Number(b.handRaised) - Number(a.handRaised) || a.name.localeCompare(b.name));

  return (
    <>
      <div className="rp-b">
        {canModerate ? (
          <>
            <div className="flex items-center gap-2 flex-wrap">
              <button type="button" className="btn sec sm" onClick={onMuteAll}>
                <Icon name="micOff" size="s" />
                بی‌صدا کردن همه
              </button>
              <button type="button" className="btn sec sm" onClick={() => onLock(!roomState?.lockJoin)} aria-pressed={Boolean(roomState?.lockJoin)}>
                <Icon name={roomState?.lockJoin ? "lock" : "unlock"} size="s" />
                {roomState?.lockJoin ? "ورود قفل است" : "قفل ورود"}
              </button>
              <button type="button" className="btn sec sm" onClick={() => onWaitingRoom(!roomState?.waitingRoomEnabled)} aria-pressed={Boolean(roomState?.waitingRoomEnabled)}>
                <Icon name="door" size="s" />
                {roomState?.waitingRoomEnabled ? "اتاق انتظار روشن" : "اتاق انتظار"}
              </button>
            </div>

            {waiting.length > 0 ? (
              <div className="card s flex flex-col gap-2" style={{ background: "var(--warn-1)", borderColor: "transparent" }}>
                <div className="flex items-center gap-3 justify-between">
                  <b className="sm" style={{ color: "var(--warn)" }}>
                    اتاق انتظار ({fa(waiting.length)})
                  </b>
                  <button type="button" className="lnk xs" onClick={onAdmitAll}>
                    پذیرش همه
                  </button>
                </div>
                {waiting.map((w) => (
                  <div key={`${w.userId}-${w.connectionId}`} className="flex items-center gap-2">
                    <Av name={w.fullName} size="s" />
                    <span className="sm m6 min-w-0 flex-1">{w.fullName}</span>
                    <button type="button" className="btn pri xs" onClick={() => onAdmit(w.userId)}>
                      پذیرش
                    </button>
                    <button type="button" className="btn ghost xs" onClick={() => onDeny(w.userId)}>
                      رد
                    </button>
                  </div>
                ))}
              </div>
            ) : null}

            {avRequests.length > 0 ? (
              <div className="card s flex flex-col gap-2" style={{ background: "var(--teal-0)", borderColor: "transparent" }} data-testid="av-request-banner">
                <b className="sm tl">درخواست صدا و تصویر ({fa(avRequests.length)})</b>
                {avRequests.map((r) => {
                  const name = r.fullName || people.find((p) => p.userId === r.userId)?.name || `کاربر ${r.userId}`;
                  return (
                    <div key={r.userId} className="flex items-center gap-2">
                      <Av name={name} size="s" />
                      <span className="sm m6 min-w-0 flex-1">{name}</span>
                      <button type="button" className="btn pri xs" onClick={() => onGrant(r.userId, true)}>
                        اجازه صدا و تصویر
                      </button>
                      <button type="button" className="btn ghost xs" onClick={() => onGrant(r.userId, false)}>
                        رد
                      </button>
                    </div>
                  );
                })}
              </div>
            ) : null}

            {students.length > 0 ? (
              <div className="flex flex-col gap-2">
                <div className="flex items-center gap-3 justify-between">
                  <b className="sm">سهم صحبت در این جلسه</b>
                  <span className="xs faint">استاد {pct(teacherShare)}</span>
                </div>
                {total === 0 ? <p className="xs mut">هنوز کسی صحبت نکرده است؛ سهم هر نفر از صدای میکروفونش اندازه‌گیری می‌شود.</p> : null}
                {sorted.map((p) => {
                  const s = share(p.userId);
                  const isLow = low.some((l) => l.userId === p.userId);
                  return (
                    <div key={p.userId} className="flex items-center gap-2 xs">
                      <span style={{ width: 84, whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }} className="m6">
                        {p.name.split(" ")[0]}
                      </span>
                      <div className="min-w-0 flex-1">
                        <Bar value={s * 3} tone={isLow ? "warn" : ""} />
                      </div>
                      <span className="tabular-nums mut" style={{ width: 30 }}>
                        {pct(s)}
                      </span>
                      {isLow ? (
                        <button type="button" className="btn soft xs" onClick={() => onInvite(p.userId)} title="اجازهٔ میکروفون و نمایش برای همه">
                          دعوت
                        </button>
                      ) : (
                        <span style={{ width: 46 }} />
                      )}
                    </div>
                  );
                })}
                {low.length ? (
                  <p className="xs mut flex items-center gap-1">
                    <Icon name="info" size="s" />
                    {low.map((l) => l.name.split(" ")[0]).join(" و ")} کمتر از ۵٪ صحبت کرده‌اند.
                  </p>
                ) : null}
              </div>
            ) : null}
            <div className="m-0 h-px border-0 bg-(--line-2)" />
          </>
        ) : null}

        <b className="sm">در کلاس ({fa(people.length)})</b>
        {ordered.map((p) => (
          <div key={p.userId}>
            <div className="person">
              <Av name={p.name} size="s" />
              <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0, minWidth: 0 }}>
                <span className="pn">
                  {p.name}
                  {p.isSelf ? " (شما)" : ""}
                </span>
                <span className="xs mut">
                  {p.isTeacher ? "استاد" : p.handRaised ? "دستش بالاست" : p.requested ? "اجازهٔ صدا می‌خواهد" : !p.micOn ? "میکروفون بسته" : "در حال گوش دادن"}
                  {p.group ? ` · گروه ${fa(p.group)}` : ""}
                </span>
              </span>
              {p.handRaised && canModerate ? (
                <button type="button" className="btn soft xs ic" aria-label={`تأیید دست ${p.name}`} title="تأیید دست" onClick={() => onAckHand(p.userId)}>
                  <Icon name="hand" size="s" />
                </button>
              ) : null}
              {canModerate && !p.isTeacher ? (
                <span className="pa">
                  <button type="button" className={p.hasAudio ? "" : "off"} onClick={() => onToggleAudio(p.userId)} aria-label={p.hasAudio ? "قطع صدای این نفر" : "اجازه صدا"}>
                    <Icon name={p.hasAudio ? "mic" : "micOff"} />
                  </button>
                  <button type="button" className={p.hasVideo ? "" : "off"} onClick={() => onToggleVideo(p.userId)} aria-label={p.hasVideo ? "قطع تصویر این نفر" : "اجازه تصویر"}>
                    <Icon name={p.hasVideo ? "video" : "videoOff"} />
                  </button>
                  <button
                    type="button"
                    className={menuFor === p.userId ? "on" : undefined}
                    aria-label={`گزینه‌های بیشتر برای ${p.name}`}
                    onClick={() => setMenuFor(menuFor === p.userId ? null : p.userId)}
                    aria-expanded={menuFor === p.userId}
                    aria-controls={`pmenu-${p.userId}`}
                  >
                    <Icon name="moreV" />
                  </button>
                </span>
              ) : (
                <span className="pa" style={{ color: "var(--faint)" }}>
                  <Icon name={p.micOn ? "mic" : "micOff"} size="s" />
                </span>
              )}
            </div>
            {/* Opens under the row (not a floating popover) so it is never clipped by the panel or the phone sheet. */}
            {canModerate && !p.isTeacher && menuFor === p.userId ? (
              <div className="pmenu" id={`pmenu-${p.userId}`} role="menu">
                <button type="button" role="menuitem" className="btn sec sm" onClick={() => { setMenuFor(null); onSpotlight(p.userId); }}>
                  <Icon name="spotlight" size="s" />
                  نمایش برای همه
                </button>
                <button type="button" role="menuitem" className="btn bad-o sm" onClick={() => { setMenuFor(null); onKick(p.userId, p.connectionId); }}>
                  <Icon name="door" size="s" />
                  اخراج از کلاس
                </button>
              </div>
            ) : null}
          </div>
        ))}
      </div>
      {!canModerate && needsAv ? (
        <div className="rp-f">
          <button type="button" className="btn sec block" onClick={onRequestAv} disabled={avRequested}>
            <Icon name="mic" size="s" />
            {avRequested ? "منتظر تأیید استاد…" : "درخواست اجازهٔ میکروفون و دوربین"}
          </button>
        </div>
      ) : null}
    </>
  );
}

/* ─── Words ────────────────────────────────────────────────────────── */
export function WordsTab({
  words,
  canModerate,
  onSave,
  onSaveAll,
  onUnpin,
  onAdd,
}: {
  words: SessionVocabulary[];
  canModerate: boolean;
  onSave: (id: number) => void;
  onSaveAll: () => void;
  onUnpin: (id: number) => void;
  onAdd: () => void;
}) {
  const [languageId, setLanguageId] = useState(0);
  const languages = useContentLanguages().data;
  const shown = words.filter((w) => !languageId || (w.languageId ?? ENGLISH_LANGUAGE_ID) === languageId);
  const unsaved = words.filter((w) => !w.savedByMe).length;
  return (
    <>
      <div className="rp-b">
        <p className="xs mut">واژه‌هایی که استاد در این جلسه سنجاق کرده؛ برای زبان‌آموزان حاضر خودکار در «واژه‌های من» ذخیره می‌شوند.</p>
        <ContentLanguageSelect value={languageId} onChange={setLanguageId} languages={languages} allowAll />
        {shown.length === 0 ? <p className="sm mut">واژه‌ای پیدا نشد.</p> : null}
        {shown.map((w) => (
          <WordCard key={w.id} w={w} onSave={canModerate ? undefined : () => onSave(w.id)} onUnpin={canModerate ? () => onUnpin(w.id) : undefined} />
        ))}
      </div>
      <div className="rp-f">
        <span className="xs mut min-w-0 flex-1">{fa(words.length)} واژه · مرور در پنل بعد از کلاس</span>
        {canModerate ? (
          <button type="button" className="btn pri sm" onClick={onAdd}>
            <Icon name="bookmark" size="s" />
            سنجاق واژه
          </button>
        ) : unsaved > 0 ? (
          <button type="button" className="btn soft sm" onClick={onSaveAll}>
            ذخیرهٔ همه
          </button>
        ) : null}
      </div>
    </>
  );
}

/* ─── Grammar ──────────────────────────────────────────────────────── */
export function GrammarTab({
  items,
  canModerate,
  onOpen,
  onSave,
  onSaveAll,
  onUnpin,
  onAdd,
}: {
  items: SessionGrammar[];
  canModerate: boolean;
  onOpen: (g: SessionGrammar) => void;
  onSave: (id: number) => void;
  onSaveAll: () => void;
  onUnpin: (id: number) => void;
  onAdd: () => void;
}) {
  const [languageId, setLanguageId] = useState(0);
  const languages = useContentLanguages().data;
  const shown = items.filter((g) => !languageId || (g.languageId ?? ENGLISH_LANGUAGE_ID) === languageId);
  const unsaved = items.filter((g) => !g.savedByMe).length;
  return (
    <>
      <div className="rp-b">
        <p className="xs mut">درس‌های گرامری که استاد در این جلسه سنجاق کرده؛ برای زبان‌آموزان حاضر خودکار در «گرامر من» ذخیره می‌شوند.</p>
        <ContentLanguageSelect value={languageId} onChange={setLanguageId} languages={languages} allowAll />
        {shown.length === 0 ? <p className="sm mut">درس گرامری پیدا نشد.</p> : null}
        {shown.map((g) => (
          <GrammarCard key={g.id} g={g} onOpen={() => onOpen(g)} onSave={canModerate ? undefined : () => onSave(g.id)} onUnpin={canModerate ? () => onUnpin(g.id) : undefined} />
        ))}
      </div>
      <div className="rp-f">
        <span className="xs mut min-w-0 flex-1">{fa(items.length)} درس · مرور در پنل بعد از کلاس</span>
        {canModerate ? (
          <button type="button" className="btn pri sm" onClick={onAdd}>
            <Icon name="bookmark" size="s" />
            سنجاق گرامر
          </button>
        ) : unsaved > 0 ? (
          <button type="button" className="btn soft sm" onClick={onSaveAll}>
            ذخیرهٔ همه
          </button>
        ) : null}
      </div>
    </>
  );
}

/* ─── Files ────────────────────────────────────────────────────────── */
export type SessionFile = LibraryItem & { uploadedByName?: string };

/** Upload limit of the API (nginx and Kestrel both stop at 100 MB). */
export const MAX_SESSION_FILE_BYTES = 100 * 1024 * 1024;

export function toSessionFiles(raw: unknown): SessionFile[] {
  return Array.isArray(raw)
    ? raw.map((r) => {
        const row = r as Record<string, unknown>;
        const name = row.uploadedByName ?? row.UploadedByName;
        return { ...mapLibraryItem(row), uploadedByName: typeof name === "string" ? name : undefined };
      })
    : [];
}

const isPlayable = (item: LibraryItem) => item.mediaType === "audio" || item.mediaType === "video";

/**
 * Class files. Anyone uploads and plays a file for themselves; the teacher also plays it for everyone
 * (synced, teacher-controlled), hands it to everyone to play on their own, or removes it.
 */
export function FilesTab({
  items,
  canModerate,
  activeId,
  activeSynced,
  personal,
  onPlayForAll,
  onGiveToAll,
  onPlayForMe,
  onStop,
  onDelete,
  onUpload,
  upload,
  uploadError,
  onCancelUpload,
  onDismissError,
}: {
  items: SessionFile[];
  canModerate: boolean;
  /** File currently on everyone's stage. */
  activeId?: string | null;
  /** True when that file is the teacher-controlled synced playback. */
  activeSynced: boolean;
  /** Player for a file this person plays only for themselves. */
  personal?: React.ReactNode;
  onPlayForAll: (item: LibraryItem) => void;
  onGiveToAll: (item: LibraryItem) => void;
  onPlayForMe: (item: LibraryItem) => void;
  onStop: () => void;
  onDelete: (item: SessionFile) => void;
  onUpload: (file: File) => void;
  /** File being sent: progress of the bytes leaving this device (the server then saves it). */
  upload?: { name: string; percent: number } | null;
  uploadError?: string | null;
  onCancelUpload?: () => void;
  onDismissError?: () => void;
}) {
  const inputRef = useRef<HTMLInputElement>(null);
  const icon = (t: LibraryItem["mediaType"]) => (t === "audio" ? "audio" : t === "video" ? "play" : t === "pdf" ? "file" : "note");
  const kind = (t: LibraryItem["mediaType"]) => (t === "audio" ? "شنیداری" : t === "video" ? "ویدیو" : t === "pdf" ? "PDF" : "فایل");
  return (
    <>
      <div className="rp-b">
        {personal}
        {items.length === 0 ? <p className="sm mut">هنوز فایلی برای این کلاس نیست. هر کس می‌تواند فایل بفرستد.</p> : null}
        {items.map((item) => {
          const active = activeId === item.id;
          // Until the server has a copy that plays on every device, the teacher cannot put it on everyone's screen.
          const preparing = isPreparingPlayback(item);
          return (
            <div key={item.id} className="card s flex flex-col gap-2" style={active ? { borderColor: "var(--teal)" } : undefined}>
              <div className="flex items-center gap-4">
                <span className="ico">
                  <Icon name={icon(item.mediaType)} />
                </span>
                <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0, minWidth: 0 }}>
                  <b className={cx("sm", isLatin(item.title) && "lat ltr")} style={{ textAlign: "start", whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
                    {item.title}
                  </b>
                  <span className="xs mut">
                    {kind(item.mediaType)}
                    {item.uploadedByName ? ` · ${item.uploadedByName}` : ""}
                  </span>
                  {preparing ? (
                    <span className="xs flex items-center gap-1" role="status" style={{ color: "var(--warn)" }}>
                      <span className="lv" />
                      آماده‌سازی برای پخش روی همهٔ دستگاه‌ها…
                    </span>
                  ) : null}
                </span>
                {canModerate ? (
                  <button type="button" className="btn ghost xs ic" onClick={() => onDelete(item)} aria-label={`حذف ${item.title}`}>
                    <Icon name="trash" size="s" />
                  </button>
                ) : null}
              </div>
              {active ? (
                <div className="flex items-center gap-2">
                  <span className="xs min-w-0 flex-1" style={{ color: "var(--teal-7)" }}>
                    {activeSynced ? "برای همه پخش می‌شود" : isPlayable(item) ? "در اختیار همه است" : "برای همه نمایش داده می‌شود"}
                  </span>
                  {canModerate ? (
                    <button type="button" className="btn bad-o xs" onClick={onStop}>
                      {activeSynced ? "توقف برای همه" : "پایان"}
                    </button>
                  ) : null}
                </div>
              ) : (
                <div className="flex items-center flex-wrap gap-1">
                  {isPlayable(item) ? (
                    <>
                      <button type="button" className="btn sec xs" onClick={() => onPlayForMe(item)}>
                        <Icon name="headset" size="s" />
                        پخش برای خودم
                      </button>
                      {canModerate ? (
                        <>
                          <button type="button" className="btn pri xs" disabled={preparing} title={preparing ? "چند لحظه صبر کنید تا فایل برای همهٔ دستگاه‌ها آماده شود" : undefined} onClick={() => onPlayForAll(item)}>
                            <Icon name="play" size="s" />
                            پخش برای همه
                          </button>
                          <button type="button" className="btn soft xs" disabled={preparing} onClick={() => onGiveToAll(item)}>
                            <Icon name="users" size="s" />
                            در اختیار همه
                          </button>
                        </>
                      ) : null}
                    </>
                  ) : (
                    <>
                      <a className="btn sec xs" href={libraryDownloadUrl(item.id)} target="_blank" rel="noopener noreferrer">
                        <Icon name="ext" size="s" />
                        باز کردن
                      </a>
                      {canModerate ? (
                        <button type="button" className="btn pri xs" onClick={() => onGiveToAll(item)}>
                          <Icon name="monitor" size="s" />
                          نمایش برای همه
                        </button>
                      ) : null}
                    </>
                  )}
                </div>
              )}
            </div>
          );
        })}
      </div>
      <div className="rp-f flex flex-col gap-1" style={{ alignItems: "stretch" }}>
        <input
          ref={inputRef}
          type="file"
          hidden
          accept="audio/*,video/*,application/pdf,.pdf,.mp3,.m4a,.wav,.ogg,.opus,.aac,.flac,.wma,.mp4,.m4v,.webm,.mov,.mkv,.avi,.wmv,.3gp,.doc,.docx,.ppt,.pptx,.xls,.xlsx,.txt"
          onChange={(e) => {
            const f = e.target.files?.[0];
            if (f) onUpload(f);
            e.target.value = "";
          }}
        />
        {uploadError ? (
          <div className="note bad flex items-center gap-2" role="alert" style={{ alignItems: "flex-start" }}>
            <Icon name="alert" size="s" />
            <span className="xs min-w-0 flex-1">{uploadError}</span>
            {onDismissError ? (
              <button type="button" className="btn ghost xs ic" onClick={onDismissError} aria-label="بستن پیام">
                <Icon name="x" size="s" />
              </button>
            ) : null}
          </div>
        ) : null}
        {upload ? (
          <div className="flex flex-col gap-1" role="status" aria-live="polite">
            <div className="flex items-center gap-2">
              <span className={cx("xs min-w-0 flex-1", isLatin(upload.name) && "lat ltr")} style={{ textAlign: "start", whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
                {upload.name}
              </span>
              <b className="xs tabular-nums">{upload.percent >= 100 ? "ذخیره روی سرور…" : `${fa(Math.round(upload.percent))}٪`}</b>
            </div>
            <Bar value={upload.percent} small label={`بارگذاری ${fa(Math.round(upload.percent))} درصد`} />
            {onCancelUpload && upload.percent < 100 ? (
              <button type="button" className="btn ghost xs" onClick={onCancelUpload}>
                لغو ارسال
              </button>
            ) : null}
          </div>
        ) : (
          <button type="button" className="btn sec block" onClick={() => inputRef.current?.click()}>
            <Icon name="upload" size="s" />
            ارسال فایل برای کلاس
          </button>
        )}
        <span className="xs mut" style={{ textAlign: "center" }}>
          صوت، ویدیو، PDF یا سند · تا {fa(100)} مگابایت
        </span>
      </div>
    </>
  );
}

export function SidePanel({
  kind,
  onKind,
  onClose,
  counts,
  children,
}: {
  kind: PanelKind;
  onKind: (k: PanelKind) => void;
  onClose: () => void;
  counts: Partial<Record<PanelKind, number>>;
  children: React.ReactNode;
}) {
  return (
    <>
      <div className="rp-h">
        <div className="min-w-0 flex-1" style={{ minWidth: 0 }}>
          <Tabs<PanelKind>
            items={[
              { value: "chat", label: "گفتگو", count: counts.chat },
              { value: "people", label: "افراد", count: counts.people },
              { value: "words", label: "واژه‌ها", count: counts.words },
              { value: "grammar", label: "گرامر", count: counts.grammar },
              { value: "files", label: "فایل‌ها" },
            ]}
            value={kind}
            onChange={onKind}
            label="پنل کلاس"
          />
        </div>
        <button type="button" className="btn ghost sm ic" onClick={onClose} aria-label="بستن پنل">
          <Icon name="x" size="s" />
        </button>
      </div>
      {children}
    </>
  );
}

export function toLibraryItems(raw: unknown): LibraryItem[] {
  return Array.isArray(raw) ? raw.map((r) => mapLibraryItem(r as Record<string, unknown>)) : [];
}
