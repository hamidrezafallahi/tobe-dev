"use client";

import { ListNavigation } from "@components/ui/ResponsiveList";
import Link from "next/link";
import { useEffect, useRef, useState } from "react";

import DashShell from "@components/shell/DashShell";
import ColorField from "@components/settings/ColorField";
import { AnnouncementView, resolveAnnouncementHref } from "@components/site/AnnouncementStrip";
import { Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, Switch, type Tone } from "@components/ui/kit";
import { Drawer, Modal } from "@components/ui/overlay";
import { DateTimeField } from "@components/ui/DateTime";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { refreshSite } from "@lib/refreshSite";
import { SITE_TAGS } from "@lib/siteTags";
import { contrastRatio, HEX } from "@lib/theme";
import { useNow } from "@lib/useNow";
import { usePagedApi } from "@lib/usePagedApi";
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

type L = ReturnType<typeof useI18n>;
const whenFa = (L: L, iso: string) => `${L.fmtDayDate(iso)} · ${L.fmtTime(iso)}`;

function statusOf(b: AnnouncementBar, currentId: number | null, now: number): [MessageKey, Tone, boolean] {
  if (!b.isActive) return ["abar.status.hidden", "", false];
  if (b.startsAt && new Date(b.startsAt).getTime() > now) return ["abar.status.scheduled", "navy", false];
  if (b.endsAt && new Date(b.endsAt).getTime() < now) return ["abar.status.ended", "out", false];
  if (b.id === currentId) return ["abar.status.live", "ok", true];
  return ["abar.status.behind", "warn", false];
}

function scheduleText(L: L, b: AnnouncementBar) {
  if (!b.startsAt && !b.endsAt) return L.t("abar.noSchedule");
  if (b.startsAt && b.endsAt) return L.t("fmt.range", { from: whenFa(L, b.startsAt), to: whenFa(L, b.endsAt) });
  return b.startsAt ? L.t("abar.fromNoEnd", { from: whenFa(L, b.startsAt) }) : L.t("abar.until", { to: whenFa(L, b.endsAt!) });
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

/** First problem with the draft, as a dictionary key (abar.err.*). */
function validate(d: Draft): MessageKey | null {
  if (!d.messageFa.trim()) return "abar.err.fa";
  if (d.messageFa.length > MESSAGE_MAX || d.messageEn.length > MESSAGE_MAX) return "abar.err.length";
  if (d.linkUrl.trim() && !resolveAnnouncementHref(d.linkUrl)) return "abar.err.link";
  if (!HEX.test(d.backgroundColor) || !HEX.test(d.textColor)) return "abar.err.color";
  if (d.startsAt && d.endsAt && new Date(d.endsAt) < new Date(d.startsAt)) return "abar.err.dates";
  if (d.file && !IMAGE_TYPES.includes(d.file.type)) return "abar.err.imageType";
  if (d.file && d.file.size > IMAGE_MAX) return "abar.err.imageSize";
  return null;
}

/** One short message above every public page, for a set time. */
export default function AnnouncementBarsPage() {
  const L = useI18n();
  const { t, num, fileSize } = L;
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const list = usePagedApi<AnnouncementBar, PagedList<AnnouncementBar> & { nextDisplayOrder: number }>(staff ? "AnnouncementBars?pageSize=20" : null, { id: "announcement-bars", keyOf: row => row.id });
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

  const bars = list.rows;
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
    list.refresh();
    await current.refetch();
    void refreshSite(SITE_TAGS.announcement);
  }

  async function toggle(b: AnnouncementBar) {
    const r = await run("AnnouncementBars/active", "PUT", { id: b.id, isActive: !b.isActive }, b.isActive ? t("abar.hidden") : t("abar.shown"));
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
    const r = await run("AnnouncementBars", draft.id ? "PUT" : "POST", fd, draft.id ? t("abar.saved") : t("abar.added"));
    if (r.ok) openEditor(null);
    await changed(r.ok);
  }

  async function remove() {
    if (!toDelete) return;
    const r = await run(`AnnouncementBars/${toDelete.id}`, "DELETE", undefined, t("abar.deleted"));
    if (r.ok) setToDelete(null);
    await changed(r.ok);
  }

  const error = draft ? validate(draft) : null;
  const ratio = draft && HEX.test(draft.backgroundColor) && HEX.test(draft.textColor) ? contrastRatio(draft.textColor, draft.backgroundColor) : 0;
  const nextOrder = (list.data ?? list.lastData)?.nextDisplayOrder ?? 0;
  const previewImage = draft ? (draft.file ? filePreview : draft.removeImage ? "" : draft.imageUrl) : "";

  return (
    <DashShell title={t("abar.shellTitle")}>
      <PageHead
        title={t("abar.title")}
        sub={t("abar.sub")}
        actions={
          staff ? (
            <>
              <Link className="btn ghost" href="/" target="_blank">
                <Icon name="ext" size="s" />
                {t("abar.viewSite")}
              </Link>
              <button type="button" className="btn pri" onClick={() => openEditor(blank(nextOrder))}>
                <Icon name="plus" size="s" />
                {t("abar.new")}
              </button>
            </>
          ) : null
        }
      />
      {!staff ? (
        <Empty icon="lock" title={t("abar.staffOnlyT")} text={t("abar.staffOnlyS")} />
      ) : list.pending ? (
        <LoadingCards n={3} />
      ) : list.error ? (
        <ErrorNote text={list.error} onRetry={() => void list.refetch()} />
      ) : (
        <>
          {currentBar ? (
            <div className="note ok">
              <Icon name="checkC" />
              <span className="sm">
                {t("abar.liveNow", { message: currentBar.messageFa, until: currentBar.endsAt ? t("abar.liveUntil", { to: whenFa(L, currentBar.endsAt) }) : "" })}
              </span>
            </div>
          ) : (
            <div className="note navy">
              <Icon name="info" />
              <span className="sm">{t("abar.noneLive")}</span>
            </div>
          )}
          {bars.length === 0 ? (
            <div className="card">
              <Empty icon="megaphone" title={t("abar.emptyT")} text={t("abar.emptyS")} />
            </div>
          ) : (
            <div className="flex flex-col gap-4">
              {bars.map((b) => {
                const [label, tone, dot] = statusOf(b, currentBar?.id ?? null, now);
                return (
                  <div key={b.id} className="card flex flex-col gap-4">
                    <div style={{ borderRadius: 12, overflow: "hidden", border: "1px solid var(--line)" }}>
                      <AnnouncementView bar={b} interactive={false} />
                    </div>
                    <div className="flex items-center flex-wrap gap-2">
                      <Pill tone={tone} dot={dot}>
                        {t(label)}
                      </Pill>
                      <span className="xs mut flex items-center gap-1">
                        <Icon name="cal" size="s" />
                        {scheduleText(L, b)}
                      </span>
                      {b.linkUrl ? (
                        <span className="xs mut flex items-center gap-1">
                          <Icon name="link" size="s" />
                          <span className="ltr">{b.linkUrl}</span>
                        </span>
                      ) : null}
                      <span className="xs mut">{t("abar.order", { count: b.displayOrder })}</span>
                      <span className="ms-auto flex items-center gap-2">
                        <span className="flex items-center gap-1 xs m6">
                          {t("abar.show")}
                          <Switch on={b.isActive} onChange={() => void toggle(b)} label={t("abar.showBar", { message: b.messageFa })} disabled={busy} />
                        </span>
                        <button type="button" className="btn sec xs" onClick={() => openEditor(fromBar(b))}>
                          <Icon name="edit" size="s" />
                          {t("abar.edit")}
                        </button>
                        <button type="button" className="btn ghost xs ic" aria-label={t("abar.deleteBar", { message: b.messageFa })} style={{ color: "var(--bad)" }} onClick={() => setToDelete(b)}>
                          <Icon name="trash" size="s" />
                        </button>
                      </span>
                    </div>
                  </div>
                );
              })}
              <ListNavigation page={list.page} pages={list.pages} onPage={list.goTo} busy={list.isFetching} />
            </div>
          )}
        </>
      )}

      <Drawer
        open={draft !== null}
        onClose={() => openEditor(null)}
        title={draft?.id ? t("abar.editTitle") : t("abar.new")}
        sub={t("abar.shellTitle")}
        footer={
          <>
            <button type="button" className="btn sec min-w-0 flex-1" onClick={() => openEditor(null)}>
              {t("common.cancel")}
            </button>
            <button type="button" className="btn pri min-w-0 flex-1" disabled={busy || Boolean(error)} onClick={() => void save()}>
              {t("common.save")}
            </button>
          </>
        }
      >
        {draft ? (
          <>
            <div className="flex flex-col gap-1">
              <span className="lbl">{t("abar.preview")}</span>
              <div style={{ borderRadius: 12, overflow: "hidden", border: "1px solid var(--line)" }}>
                <AnnouncementView
                  bar={{ ...draft, messageFa: draft.messageFa || t("abar.previewText"), backgroundImageUrl: previewImage ?? "" }}
                  interactive={false}
                />
              </div>
            </div>
            <Field label={t("abar.textFa")} hint={t("abar.count", { count: draft.messageFa.length, max: MESSAGE_MAX })}>
              <input className="inp" value={draft.messageFa} maxLength={MESSAGE_MAX} placeholder={t("abar.faPlaceholder")} onChange={(e) => setDraft({ ...draft, messageFa: e.target.value })} />
            </Field>
            <Field label={t("abar.textEn")} optional hint={t("abar.enHint")}>
              <input className="inp ltr" value={draft.messageEn} maxLength={MESSAGE_MAX} placeholder="English message" onChange={(e) => setDraft({ ...draft, messageEn: e.target.value })} />
            </Field>
            <Field label={t("abar.link")} optional hint={t("abar.linkHint")}>
              <input className="inp ltr" value={draft.linkUrl} maxLength={500} placeholder={t("abar.linkPlaceholder")} onChange={(e) => setDraft({ ...draft, linkUrl: e.target.value })} />
            </Field>
            <div className="fgrid">
              <div className="fld">
                <span className="lbl">{t("abar.bg")}</span>
                <ColorField label={t("abar.bg")} value={draft.backgroundColor} onChange={(v) => setDraft({ ...draft, backgroundColor: v })} />
              </div>
              <div className="fld">
                <span className="lbl">{t("abar.fg")}</span>
                <ColorField label={t("abar.fg")} value={draft.textColor} onChange={(v) => setDraft({ ...draft, textColor: v })} />
              </div>
            </div>
            {ratio ? (
              <span className="xs flex items-center gap-1" style={{ color: ratio >= 4.5 ? "var(--ok)" : "var(--warn)" }}>
                <Icon name={ratio >= 4.5 ? "checkC" : "alert"} size="s" />
                {t("abar.contrast", { ratio: num(Math.round(ratio * 10) / 10), verdict: ratio >= 4.5 ? t("abar.pass") : t("abar.fail") })}
              </span>
            ) : null}
            <div className="fld">
              <span className="flex items-center gap-3 justify-between">
                <span className="lbl">{t("abar.height")}</span>
                <b className="tabular-nums sm">{t("abar.px", { count: draft.heightPx })}</b>
              </span>
              <input type="range" min={24} max={160} value={draft.heightPx} onChange={(e) => setDraft({ ...draft, heightPx: Number(e.target.value) })} aria-label={t("abar.height")} />
              <span className="hint">{t("abar.heightHint")}</span>
            </div>
            <div className="fld">
              <span className="lbl">
                {t("abar.bgImage")} <span className="opt">{t("abar.optional")}</span>
              </span>
              {previewImage ? (
                <div className="flex items-center gap-4 well">
                  {/* eslint-disable-next-line @next/next/no-img-element */}
                  <img src={previewImage} alt="" style={{ width: 96, height: 40, objectFit: "cover", borderRadius: 8, flex: "none" }} />
                  <span className="xs mut min-w-0 flex-1" style={{ overflowWrap: "anywhere" }}>
                    {draft.file ? t("abar.fileInfo", { name: draft.file.name, size: fileSize(draft.file.size) }) : t("abar.currentImage")}
                  </span>
                  <button
                    type="button"
                    className="btn bad-o xs"
                    onClick={() => {
                      showPreview(null);
                      setDraft({ ...draft, file: null, removeImage: Boolean(draft.imageUrl) });
                    }}
                  >
                    {t("abar.removeImage")}
                  </button>
                </div>
              ) : (
                <label className="drop" style={{ padding: 16, cursor: "pointer" }}>
                  <Icon name="upload" />
                  <span className="sm">{t("abar.imageHint")}</span>
                  <span className="btn sec xs">{t("abar.pickImage")}</span>
                  <input
                    type="file"
                    accept={IMAGE_TYPES.join(",")}
                    className="sr-only"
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
              <Field label={t("abar.start")} optional hint={draft.startsAt ? whenFa(L, new Date(draft.startsAt).toISOString()) : t("abar.startEmpty")}>
                <DateTimeField value={draft.startsAt} onChange={(v) => setDraft({ ...draft, startsAt: v })} />
              </Field>
              <Field label={t("abar.end")} optional hint={draft.endsAt ? whenFa(L, new Date(draft.endsAt).toISOString()) : t("abar.endEmpty")}>
                <DateTimeField value={draft.endsAt} onChange={(v) => setDraft({ ...draft, endsAt: v })} />
              </Field>
              <Field label={t("abar.orderLabel")} hint={t("abar.orderHint")}>
                <input className="inp ltr" inputMode="numeric" value={draft.displayOrder} onChange={(e) => setDraft({ ...draft, displayOrder: e.target.value.replace(/[^\d-]/g, "") })} />
              </Field>
              <div className="fld">
                <span className="lbl">{t("abar.show")}</span>
                <span className="flex items-center gap-2" style={{ height: 46 }}>
                  <Switch on={draft.isActive} onChange={(v) => setDraft({ ...draft, isActive: v })} label={t("abar.show")} />
                  <span className="sm m6">{draft.isActive ? t("abar.on") : t("abar.off")}</span>
                </span>
              </div>
            </div>
            {error && (draft.messageFa || draft.linkUrl || draft.file) ? (
              <div className="note bad" role="alert">
                <Icon name="alert" />
                <span className="sm">{t(error, { max: num(MESSAGE_MAX) })}</span>
              </div>
            ) : null}
          </>
        ) : null}
      </Drawer>

      <Modal
        open={toDelete !== null}
        onClose={() => setToDelete(null)}
        title={t("abar.deleteTitle")}
        footer={
          <>
            <button type="button" className="btn sec min-w-0 flex-1" onClick={() => setToDelete(null)}>
              {t("common.cancel")}
            </button>
            <button type="button" className="btn bad min-w-0 flex-1" disabled={busy} onClick={() => void remove()}>
              {t("common.delete")}
            </button>
          </>
        }
      >
        <p className="sm">{t("abar.deleteText", { message: toDelete?.messageFa ?? "" })}</p>
      </Modal>
    </DashShell>
  );
}
