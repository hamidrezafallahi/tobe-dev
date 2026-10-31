"use client";

import { useRef, useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Chips, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, SearchBox, Switch, cx, type IconName } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import { dayDateFa, fa, sizeFa } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { CEFR_LEVELS, libraryDownloadUrl } from "@models/index";
import { MEDIA_LABEL, mediaKind, type LibraryAdminItem } from "@models/redesign";
import { useAppSelector } from "@store/index";

type Kind = ReturnType<typeof mediaKind>;
type ClassLite = { id: number; title: string; level?: string };
const KIND_ICON: Record<Kind, IconName> = { pdf: "file", audio: "audio", video: "play", doc: "note", sheet: "note" };
const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

/** Upload class media; downloads are limited to members of linked classes unless the file is public. */
export default function LibraryAdminPage() {
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const { data, isLoading, error, refetch } = useApi<LibraryAdminItem[]>("Library/admin", { id: "library-admin" });
  const classes = useApi<ClassLite[]>(staff ? "Classes" : "Classes/mine", { id: staff ? "classes-all" : "mine" });
  const { run, busy } = useAction();
  const [q, setQ] = useState("");
  const [kind, setKind] = useState<"all" | Kind>("all");
  const [over, setOver] = useState(false);
  const [uploading, setUploading] = useState(0);
  const [linking, setLinking] = useState<{ item: LibraryAdminItem; classId: string } | null>(null);
  const [vis, setVis] = useState<{ item: LibraryAdminItem; isPublic: boolean; level: string } | null>(null);
  const inputRef = useRef<HTMLInputElement>(null);

  const items = data ?? [];
  const counts = items.reduce<Record<string, number>>((m, i) => {
    const k = mediaKind(i.mediaType);
    return { ...m, [k]: (m[k] ?? 0) + 1 };
  }, {});
  const rows = items.filter((i) => (kind === "all" || mediaKind(i.mediaType) === kind) && (!q.trim() || i.title.toLowerCase().includes(q.trim().toLowerCase())));

  async function upload(files: FileList | File[]) {
    const list = [...files];
    setUploading(list.length);
    for (const f of list) {
      const fd = new FormData();
      fd.append("title", f.name.replace(/\.[^.]+$/, ""));
      fd.append("description", "");
      fd.append("file", f);
      await run("Library/upload", "POST", fd, undefined);
      setUploading((n) => n - 1);
    }
    setUploading(0);
    void refetch();
  }
  async function link() {
    if (!linking?.classId) return;
    const r = await run(`Classes/${linking.classId}/materials`, "POST", { libraryItemId: linking.item.id }, "فایل به کلاس پیوند خورد");
    if (r.ok) {
      setLinking(null);
      void refetch();
    }
  }
  async function saveVisibility() {
    if (!vis) return;
    const r = await run(`Library/${vis.item.id}/visibility`, "PUT", { isPublic: vis.isPublic, level: vis.level || null }, "دسترسی به‌روز شد");
    if (r.ok) {
      setVis(null);
      void refetch();
    }
  }
  async function remove(i: LibraryAdminItem) {
    if (!window.confirm(`«${i.title}» حذف شود؟ پیوندهای کلاس و ماژول هم برداشته می‌شوند.`)) return;
    const r = await run(`Library/${i.id}`, "DELETE", undefined, "فایل حذف شد");
    if (r.ok) void refetch();
  }

  return (
    <DashShell title="کتابخانه">
      <PageHead title="کتابخانه" sub="فایل‌ها فقط برای اعضای کلاس‌های پیوندشده قابل دانلودند؛ فایل «عمومی» در کتابخانهٔ سایت هم دیده می‌شود." />
      <div
        className={cx("drop", over && "over")}
        onDragOver={(e) => {
          e.preventDefault();
          setOver(true);
        }}
        onDragLeave={() => setOver(false)}
        onDrop={(e) => {
          e.preventDefault();
          setOver(false);
          if (e.dataTransfer.files?.length) void upload(e.dataTransfer.files);
        }}
      >
        <Icon name="upload" size="l" />
        <b>{uploading ? `در حال بارگذاری ${fa(uploading)} فایل…` : "فایل‌ها را اینجا رها کنید"}</b>
        <span className="xs mut">PDF، صوت، ویدیو، سند و کاربرگ</span>
        <input ref={inputRef} type="file" multiple hidden accept=".pdf,.mp3,.m4a,.wav,.ogg,.mp4,.webm,.doc,.docx,.ppt,.pptx,.xls,.xlsx,audio/*,video/*,application/pdf" onChange={(e) => { if (e.target.files?.length) void upload(e.target.files); e.target.value = ""; }} />
        <button type="button" className="btn pri sm" disabled={uploading > 0} onClick={() => inputRef.current?.click()}>
          انتخاب فایل
        </button>
      </div>
      {isLoading ? (
        <LoadingCards n={2} />
      ) : error ? (
        <ErrorNote onRetry={() => void refetch()} />
      ) : (
        <>
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder="جستجوی فایل" className="search" />
            <Chips<"all" | Kind>
              items={[{ value: "all", label: "همه", count: items.length }, ...(Object.keys(MEDIA_LABEL) as Kind[]).filter((k) => counts[k]).map((k) => ({ value: k, label: MEDIA_LABEL[k], count: counts[k] }))]}
              value={kind}
              onChange={setKind}
              scroll
              label="نوع فایل"
            />
          </div>
          <DataTable
            rows={rows}
            rowKey={(i) => i.id}
            empty={<Empty icon="folder" title={items.length ? "فایلی با این فیلتر نیست" : "هنوز فایلی بارگذاری نشده است"} />}
            columns={[
              {
                header: "فایل",
                cell: (i) => {
                  const k = mediaKind(i.mediaType);
                  return (
                    <a className="row gap-s brk" href={libraryDownloadUrl(i.id)} target="_blank" rel="noopener noreferrer">
                      <span className={cx("ico", k !== "audio" && "navy")} style={{ width: 32, height: 32, borderRadius: 8 }}>
                        <Icon name={KIND_ICON[k]} size="s" />
                      </span>
                      <b className={cx("sm brk", isLatin(i.title) && "lat ltr")}>{i.title}</b>
                    </a>
                  );
                },
              },
              { header: "نوع", cell: (i) => MEDIA_LABEL[mediaKind(i.mediaType)] },
              { header: "حجم", cell: (i) => <span className="num">{i.sizeBytes ? sizeFa(i.sizeBytes) : "—"}</span> },
              {
                header: "کلاس‌ها",
                cell: (i) =>
                  i.classes.length ? (
                    <span className="row wrap-r gap-xs">
                      {i.classes.map((c) => (
                        <Pill key={c.classId} tone="navy">
                          {c.title}
                        </Pill>
                      ))}
                    </span>
                  ) : (
                    <span className="xs mut">بدون کلاس</span>
                  ),
              },
              {
                header: "دسترسی",
                cell: (i) =>
                  i.isPublic ? (
                    <Pill tone="teal" icon="globe">
                      عمومی{i.level ? ` · ${i.level}` : ""}
                    </Pill>
                  ) : (
                    <Pill tone="out" icon="lock">
                      فقط کلاس
                    </Pill>
                  ),
              },
              { header: "بارگذاری", hideOnCard: true, cell: (i) => <span className="xs mut">{i.uploadedByName} · {dayDateFa(i.createdAt)}</span> },
              {
                header: "",
                end: true,
                cell: (i) => (
                  <span className="row gap-xs" style={{ justifyContent: "flex-end" }}>
                    <button type="button" className="btn ghost xs" onClick={() => setLinking({ item: i, classId: "" })}>
                      <Icon name="link" size="s" />
                      پیوند
                    </button>
                    <button type="button" className="btn ghost xs" onClick={() => setVis({ item: i, isPublic: i.isPublic, level: i.level ?? "" })}>
                      <Icon name="globe" size="s" />
                      دسترسی
                    </button>
                    {staff ? (
                      <button type="button" className="btn ghost xs ic" aria-label={`حذف ${i.title}`} style={{ color: "var(--bad)" }} onClick={() => void remove(i)}>
                        <Icon name="trash" size="s" />
                      </button>
                    ) : null}
                  </span>
                ),
              },
            ]}
          />
        </>
      )}

      <Modal
        open={linking !== null}
        onClose={() => setLinking(null)}
        title="پیوند به کلاس"
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setLinking(null)}>
              انصراف
            </button>
            <button type="button" className="btn pri" disabled={busy || !linking?.classId} onClick={() => void link()}>
              پیوند
            </button>
          </>
        }
      >
        {linking ? (
          <div className="col gap-m">
            <p className="sm">
              <b className={cx(isLatin(linking.item.title) && "lat")}>{linking.item.title}</b> برای اعضای کلاس انتخابی قابل دانلود می‌شود و در «فایل‌ها»ی کلاس زنده دیده می‌شود.
            </p>
            <Field label="کلاس">
              <select className="inp" value={linking.classId} onChange={(e) => setLinking({ ...linking, classId: e.target.value })}>
                <option value="">انتخاب کلاس</option>
                {(classes.data ?? [])
                  .filter((c) => !linking.item.classes.some((x) => x.classId === c.id))
                  .map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.title}
                    </option>
                  ))}
              </select>
            </Field>
          </div>
        ) : null}
      </Modal>

      <Modal
        open={vis !== null}
        onClose={() => setVis(null)}
        title="دسترسی فایل"
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setVis(null)}>
              انصراف
            </button>
            <button type="button" className="btn pri" disabled={busy} onClick={() => void saveVisibility()}>
              ذخیره
            </button>
          </>
        }
      >
        {vis ? (
          <div className="col gap-m">
            <div className="row between sm m6">
              <span>نمایش در کتابخانهٔ عمومی سایت</span>
              <Switch on={vis.isPublic} onChange={(v) => setVis({ ...vis, isPublic: v })} label="عمومی" />
            </div>
            <Field label="سطح" optional hint="برای فیلتر کتابخانهٔ سایت">
              <select className="inp" value={vis.level} onChange={(e) => setVis({ ...vis, level: e.target.value })}>
                <option value="">بدون سطح</option>
                {CEFR_LEVELS.map((l) => (
                  <option key={l} value={l}>
                    {l}
                  </option>
                ))}
              </select>
            </Field>
            <p className="xs mut">فایل‌های عمومی را همه (حتی بدون ورود) می‌توانند دانلود کنند؛ فقط محتوایی را عمومی کنید که حق انتشارش را دارید.</p>
          </div>
        ) : null}
      </Modal>
    </DashShell>
  );
}
