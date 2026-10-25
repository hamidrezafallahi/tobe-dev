"use client";

import Link from "next/link";
import { useEffect, useMemo, useRef, useState } from "react";

import DashShell from "@components/shell/DashShell";
import ColorField from "@components/settings/ColorField";
import { AnnouncementView, resolveAnnouncementHref } from "@components/site/AnnouncementStrip";
import { Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, Switch, type Tone } from "@components/ui/kit";
import { Drawer, Modal } from "@components/ui/overlay";
import { dayDateFa, fa, timeFa } from "@lib/fa";
import { refreshSite } from "@lib/refreshSite";
import { SITE_TAGS } from "@lib/siteTags";
import { contrastRatio, HEX } from "@lib/theme";
import { useNow } from "@lib/useNow";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import type { AnnouncementBar, PagedList } from "@models/siteContent";
import { useAppSelector } from "@store/index";

type Draft = {
  id: number | null;
  messageFa: string;
  messageEn: string;
  linkUrl: string;
  backgroundColor: string;
  textColor: string;
  heightPx: number;
  startsAt: string;
  endsAt: string;
  displayOrder: string;
  isActive: boolean;
  imageUrl: string;
  file: File | null;
  removeImage: boolean;
};

const MESSAGE_MAX = 300;
const IMAGE_MAX = 2 * 1024 * 1024;
const IMAGE_TYPES = ["image/jpeg", "image/png", "image/webp", "image/gif"];

/** ISO → value for <input type="datetime-local"> in the viewer's time zone. */
function localInput(iso?: string | null) {
  if (!iso) return "";
  const d = new Date(iso);
  const p = (n: number) => String(n).padStart(2, "0");
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`;
}

const whenFa = (iso: string) => `${dayDateFa(iso)} · ${timeFa(iso)}`;

function statusOf(b: AnnouncementBar, currentId: number | null, now: number): [string, Tone, boolean] {
  if (!b.isActive) return ["پنهان", "", false];
  if (b.startsAt && new Date(b.startsAt).getTime() > now) return ["زمان‌بندی‌شده", "navy", false];
  if (b.endsAt && new Date(b.endsAt).getTime() < now) return ["پایان‌یافته", "out", false];
  if (b.id === currentId) return ["الان روی سایت", "ok", true];
  return ["معتبر؛ پشت نوار دیگر", "warn", false];
}

function scheduleText(b: AnnouncementBar) {
  if (!b.startsAt && !b.endsAt) return "بدون زمان‌بندی";
  if (b.startsAt && b.endsAt) return `${whenFa(b.startsAt)} تا ${whenFa(b.endsAt)}`;
  return b.startsAt ? `از ${whenFa(b.startsAt)} · بدون پایان` : `تا ${whenFa(b.endsAt!)}`;
}

const blank = (order: number): Draft => ({
  id: null,
  messageFa: "",
  messageEn: "",
  linkUrl: "",
  backgroundColor: "#0b2340",
  textColor: "#ffffff",
  heightPx: 40,
  startsAt: "",
  endsAt: "",
  displayOrder: String(order),
  isActive: true,
  imageUrl: "",
  file: null,
  removeImage: false,
});

function fromBar(b: AnnouncementBar): Draft {
  return {
    id: b.id,
    messageFa: b.messageFa,
    messageEn: b.messageEn,
    linkUrl: b.linkUrl,
    backgroundColor: b.backgroundColor,
    textColor: b.textColor,
    heightPx: b.heightPx,
    startsAt: localInput(b.startsAt),
    endsAt: localInput(b.endsAt),
    displayOrder: String(b.displayOrder),
    isActive: b.isActive,
    imageUrl: b.backgroundImageUrl,
    file: null,
    removeImage: false,
  };
}

function validate(d: Draft): string | null {
  if (!d.messageFa.trim()) return "متن فارسی نوار را بنویسید.";
  if (d.messageFa.length > MESSAGE_MAX || d.messageEn.length > MESSAGE_MAX) return `متن نوار حداکثر ${fa(MESSAGE_MAX)} نویسه است.`;
  if (d.linkUrl.trim() && !resolveAnnouncementHref(d.linkUrl)) return "لینک باید مسیری از سایت (مثل /placement-request) یا نشانی کامل http(s) باشد.";
  if (!HEX.test(d.backgroundColor) || !HEX.test(d.textColor)) return "رنگ‌ها باید کد شش‌رقمی مثل #0b2340 باشند.";
  if (d.startsAt && d.endsAt && new Date(d.endsAt) < new Date(d.startsAt)) return "پایان نمایش نمی‌تواند قبل از شروع آن باشد.";
  if (d.file && !IMAGE_TYPES.includes(d.file.type)) return "تصویر باید JPG، PNG، WebP یا GIF باشد.";
  if (d.file && d.file.size > IMAGE_MAX) return "حجم تصویر حداکثر ۲ مگابایت است.";
  return null;
}

/** One short message above every public page, for a set time. */
export default function AnnouncementBarsPage() {
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const list = useApi<PagedList<AnnouncementBar>>(staff ? "AnnouncementBars?pageSize=200" : null, { id: "announcement-bars" });
  const current = useApi<AnnouncementBar | null>(staff ? "AnnouncementBars/current" : null, { id: "announcement-current" });
  const { run, busy } = useAction();
  const [draft, setDraft] = useState<Draft | null>(null);
  const [toDelete, setToDelete] = useState<AnnouncementBar | null>(null);
  const now = useNow();
  const [filePreview, setFilePreview] = useState<string | null>(null);
  const previewRef = useRef<string | null>(null);
  useEffect(() => () => {
    if (previewRef.current) URL.revokeObjectURL(previewRef.current);
  }, []);

  const bars = useMemo(() => list.data?.records ?? [], [list.data]);
  const currentBar = current.data ?? null;

  /** Local preview of a picked image; the previous object URL is released. */
  function showPreview(file: File | null) {
    if (previewRef.current) URL.revokeObjectURL(previewRef.current);
    previewRef.current = file ? URL.createObjectURL(file) : null;
    setFilePreview(previewRef.current);
  }

  function openEditor(next: Draft | null) {
    showPreview(null);
    setDraft(next);
  }

  async function changed(ok: boolean) {
    if (!ok) return;
    await Promise.all([list.refetch(), current.refetch()]);
    void refreshSite(SITE_TAGS.announcement);
  }

  async function toggle(b: AnnouncementBar) {
    const r = await run("AnnouncementBars/active", "PUT", { id: b.id, isActive: !b.isActive }, b.isActive ? "نوار پنهان شد" : "نوار نمایش داده می‌شود");
    await changed(r.ok);
  }

  async function save() {
    if (!draft || validate(draft)) return;
    const fd = new FormData();
    if (draft.id) fd.append("id", String(draft.id));
    fd.append("messageFa", draft.messageFa.trim());
    fd.append("messageEn", draft.messageEn.trim());
    fd.append("linkUrl", draft.linkUrl.trim());
    fd.append("backgroundColor", draft.backgroundColor);
    fd.append("textColor", draft.textColor);
    fd.append("heightPx", String(draft.heightPx));
    if (draft.startsAt) fd.append("startsAt", new Date(draft.startsAt).toISOString());
    if (draft.endsAt) fd.append("endsAt", new Date(draft.endsAt).toISOString());
    fd.append("displayOrder", draft.displayOrder.trim() || "0");
    fd.append("isActive", String(draft.isActive));
    if (draft.file) fd.append("backgroundImage", draft.file);
    if (draft.removeImage) fd.append("removeBackgroundImage", "true");
    const r = await run("AnnouncementBars", draft.id ? "PUT" : "POST", fd, draft.id ? "نوار ذخیره شد" : "نوار تازه اضافه شد");
    if (r.ok) openEditor(null);
    await changed(r.ok);
  }

  async function remove() {
    if (!toDelete) return;
    const r = await run(`AnnouncementBars/${toDelete.id}`, "DELETE", undefined, "نوار حذف شد");
    if (r.ok) setToDelete(null);
    await changed(r.ok);
  }

  const error = draft ? validate(draft) : null;
  const ratio = draft && HEX.test(draft.backgroundColor) && HEX.test(draft.textColor) ? contrastRatio(draft.textColor, draft.backgroundColor) : 0;
  const nextOrder = bars.length ? Math.max(...bars.map((b) => b.displayOrder)) + 1 : 0;
  const previewImage = draft ? (draft.file ? filePreview : draft.removeImage ? "" : draft.imageUrl) : "";

  return (
    <DashShell title="نوار اعلان">
      <PageHead
        title="نوار اعلان سایت"
        sub="یک پیام کوتاه بالای همهٔ صفحه‌های سایت عمومی، برای زمانی که تعیین می‌کنید."
        actions={
          staff ? (
            <>
              <Link className="btn ghost" href="/" target="_blank">
                <Icon name="ext" size="s" />
                دیدن در سایت
              </Link>
              <button type="button" className="btn pri" onClick={() => openEditor(blank(nextOrder))}>
                <Icon name="plus" size="s" />
                نوار تازه
              </button>
            </>
          ) : null
        }
      />
      {!staff ? (
        <Empty icon="lock" title="این بخش برای پذیرش و مدیر است" text="این صفحه فقط برای مدیر و کارمندان مؤسسه است." />
      ) : list.isLoading ? (
        <LoadingCards n={3} />
      ) : list.error ? (
        <ErrorNote text="دریافت نوارها ممکن نشد." onRetry={() => void list.refetch()} />
      ) : (
        <>
          {currentBar ? (
            <div className="note ok">
              <Icon name="checkC" />
              <span className="sm">
                الان روی سایت: «{currentBar.messageFa}»{currentBar.endsAt ? ` · تا ${whenFa(currentBar.endsAt)}` : ""}. اگر چند نوار هم‌زمان معتبر باشند، نوار با ترتیب کوچک‌تر نمایش داده می‌شود.
              </span>
            </div>
          ) : (
            <div className="note navy">
              <Icon name="info" />
              <span className="sm">الان هیچ نواری روی سایت نیست. یک نوار را روشن کنید یا نوار تازه بسازید.</span>
            </div>
          )}
          {bars.length === 0 ? (
            <div className="card">
              <Empty icon="megaphone" title="هنوز نواری ندارید" text="با «نوار تازه» اولین اعلان را بسازید." />
            </div>
          ) : (
            <div className="col gap-m">
              {bars.map((b) => {
                const [label, tone, dot] = statusOf(b, currentBar?.id ?? null, now);
                return (
                  <div key={b.id} className="card col gap-m">
                    <div style={{ borderRadius: 12, overflow: "hidden", border: "1px solid var(--line)" }}>
                      <AnnouncementView bar={b} interactive={false} />
                    </div>
                    <div className="row wrap-r gap-s">
                      <Pill tone={tone} dot={dot}>
                        {label}
                      </Pill>
                      <span className="xs mut row gap-xs">
                        <Icon name="cal" size="s" />
                        {scheduleText(b)}
                      </span>
                      {b.linkUrl ? (
                        <span className="xs mut row gap-xs">
                          <Icon name="link" size="s" />
                          <span className="ltr">{b.linkUrl}</span>
                        </span>
                      ) : null}
                      <span className="xs mut">ترتیب {fa(b.displayOrder)}</span>
                      <span className="ms-auto row gap-s">
                        <span className="row gap-xs xs m6">
                          نمایش
                          <Switch on={b.isActive} onChange={() => void toggle(b)} label={`نمایش نوار «${b.messageFa}»`} disabled={busy} />
                        </span>
                        <button type="button" className="btn sec xs" onClick={() => openEditor(fromBar(b))}>
                          <Icon name="edit" size="s" />
                          ویرایش
                        </button>
                        <button type="button" className="btn ghost xs ic" aria-label={`حذف نوار «${b.messageFa}»`} style={{ color: "var(--bad)" }} onClick={() => setToDelete(b)}>
                          <Icon name="trash" size="s" />
                        </button>
                      </span>
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </>
      )}

      <Drawer
        open={draft !== null}
        onClose={() => openEditor(null)}
        title={draft?.id ? "ویرایش نوار" : "نوار تازه"}
        sub="نوار اعلان"
        footer={
          <>
            <button type="button" className="btn sec grow" onClick={() => openEditor(null)}>
              انصراف
            </button>
            <button type="button" className="btn pri grow" disabled={busy || Boolean(error)} onClick={() => void save()}>
              ذخیره
            </button>
          </>
        }
      >
        {draft ? (
          <>
            <div className="col gap-xs">
              <span className="lbl">پیش‌نمایش</span>
              <div style={{ borderRadius: 12, overflow: "hidden", border: "1px solid var(--line)" }}>
                <AnnouncementView
                  bar={{ ...draft, messageFa: draft.messageFa || "متن نوار اینجا دیده می‌شود", backgroundImageUrl: previewImage ?? "" }}
                  interactive={false}
                />
              </div>
            </div>
            <Field label="متن فارسی" hint={`${fa(draft.messageFa.length)} از ${fa(MESSAGE_MAX)} نویسه`}>
              <input className="inp" value={draft.messageFa} maxLength={MESSAGE_MAX} placeholder="مثلاً ثبت‌نام ترم زمستان آغاز شد" onChange={(e) => setDraft({ ...draft, messageFa: e.target.value })} />
            </Field>
            <Field label="متن انگلیسی" optional hint="برای نسخهٔ انگلیسی سایت؛ اگر خالی باشد متن فارسی نشان داده می‌شود.">
              <input className="inp ltr" value={draft.messageEn} maxLength={MESSAGE_MAX} placeholder="English message" onChange={(e) => setDraft({ ...draft, messageEn: e.target.value })} />
            </Field>
            <Field label="لینک" optional hint="کلیک روی نوار به این نشانی می‌رود؛ خالی یعنی بدون لینک.">
              <input className="inp ltr" value={draft.linkUrl} maxLength={500} placeholder="/placement-request یا https://…" onChange={(e) => setDraft({ ...draft, linkUrl: e.target.value })} />
            </Field>
            <div className="fgrid">
              <div className="fld">
                <span className="lbl">رنگ پس‌زمینه</span>
                <ColorField label="رنگ پس‌زمینه" value={draft.backgroundColor} onChange={(v) => setDraft({ ...draft, backgroundColor: v })} />
              </div>
              <div className="fld">
                <span className="lbl">رنگ متن</span>
                <ColorField label="رنگ متن" value={draft.textColor} onChange={(v) => setDraft({ ...draft, textColor: v })} />
              </div>
            </div>
            {ratio ? (
              <span className="xs row gap-xs" style={{ color: ratio >= 4.5 ? "var(--ok)" : "var(--warn)" }}>
                <Icon name={ratio >= 4.5 ? "checkC" : "alert"} size="s" />
                خوانایی متن روی پس‌زمینه: {fa(Math.round(ratio * 10) / 10)} به ۱ {ratio >= 4.5 ? "(قبول)" : "(کمتر از ۴٫۵؛ رنگ‌ها را پررنگ‌تر کنید)"}
              </span>
            ) : null}
            <div className="fld">
              <span className="row between">
                <span className="lbl">ارتفاع نوار</span>
                <b className="num sm">{fa(draft.heightPx)} پیکسل</b>
              </span>
              <input type="range" min={24} max={160} value={draft.heightPx} onChange={(e) => setDraft({ ...draft, heightPx: Number(e.target.value) })} aria-label="ارتفاع نوار" />
              <span className="hint">بین ۲۴ تا ۱۶۰ پیکسل؛ متن بلند در گوشی دو خط می‌شود.</span>
            </div>
            <div className="fld">
              <span className="lbl">
                تصویر پس‌زمینه <span className="opt">(اختیاری)</span>
              </span>
              {previewImage ? (
                <div className="row gap-m well">
                  {/* eslint-disable-next-line @next/next/no-img-element */}
                  <img src={previewImage} alt="" style={{ width: 96, height: 40, objectFit: "cover", borderRadius: 8, flex: "none" }} />
                  <span className="xs mut grow" style={{ overflowWrap: "anywhere" }}>
                    {draft.file ? `${draft.file.name} · ${fa(Math.round(draft.file.size / 1024))} کیلوبایت` : "تصویر فعلی"}
                  </span>
                  <button
                    type="button"
                    className="btn bad-o xs"
                    onClick={() => {
                      showPreview(null);
                      setDraft({ ...draft, file: null, removeImage: Boolean(draft.imageUrl) });
                    }}
                  >
                    حذف تصویر
                  </button>
                </div>
              ) : (
                <label className="drop" style={{ padding: 16, cursor: "pointer" }}>
                  <Icon name="upload" />
                  <span className="sm">تصویر افقی و کم‌حجم (JPG، PNG، WebP یا GIF، تا ۲ مگابایت)</span>
                  <span className="btn sec xs">انتخاب تصویر</span>
                  <input
                    type="file"
                    accept={IMAGE_TYPES.join(",")}
                    className="sr"
                    onChange={(e) => {
                      const file = e.target.files?.[0] ?? null;
                      showPreview(file);
                      setDraft({ ...draft, file, removeImage: false });
                      e.target.value = "";
                    }}
                  />
                </label>
              )}
            </div>
            <div className="fgrid">
              <Field label="شروع نمایش" optional hint={draft.startsAt ? whenFa(new Date(draft.startsAt).toISOString()) : "خالی = از همین حالا"}>
                <input className="inp ltr" type="datetime-local" value={draft.startsAt} onChange={(e) => setDraft({ ...draft, startsAt: e.target.value })} />
              </Field>
              <Field label="پایان نمایش" optional hint={draft.endsAt ? whenFa(new Date(draft.endsAt).toISOString()) : "خالی = بدون پایان"}>
                <input className="inp ltr" type="datetime-local" value={draft.endsAt} min={draft.startsAt || undefined} onChange={(e) => setDraft({ ...draft, endsAt: e.target.value })} />
              </Field>
              <Field label="ترتیب" hint="کوچک‌تر = اولویت بیشتر">
                <input className="inp ltr" inputMode="numeric" value={draft.displayOrder} onChange={(e) => setDraft({ ...draft, displayOrder: e.target.value.replace(/[^\d-]/g, "") })} />
              </Field>
              <div className="fld">
                <span className="lbl">نمایش</span>
                <span className="row gap-s" style={{ height: 46 }}>
                  <Switch on={draft.isActive} onChange={(v) => setDraft({ ...draft, isActive: v })} label="نمایش نوار" />
                  <span className="sm m6">{draft.isActive ? "روشن" : "خاموش"}</span>
                </span>
              </div>
            </div>
            {error && (draft.messageFa || draft.linkUrl || draft.file) ? (
              <div className="note bad" role="alert">
                <Icon name="alert" />
                <span className="sm">{error}</span>
              </div>
            ) : null}
          </>
        ) : null}
      </Drawer>

      <Modal
        open={toDelete !== null}
        onClose={() => setToDelete(null)}
        title="حذف نوار"
        footer={
          <>
            <button type="button" className="btn sec grow" onClick={() => setToDelete(null)}>
              انصراف
            </button>
            <button type="button" className="btn bad grow" disabled={busy} onClick={() => void remove()}>
              حذف
            </button>
          </>
        }
      >
        <p className="sm">«{toDelete?.messageFa}» حذف می‌شود و دیگر روی سایت نمایش داده نمی‌شود.</p>
      </Modal>
    </DashShell>
  );
}
