"use client";

import { useRef, useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Chips, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, SearchBox, Switch, cx, type IconName } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { CEFR_LEVELS, libraryDownloadUrl } from "@models/index";
import { MEDIA_KEY, mediaKind, type LibraryAdminItem } from "@models/redesign";
import { useAppSelector } from "@store/index";

type Kind = ReturnType<typeof mediaKind>;
type ClassLite = { id: number; title: string; level?: string };
const KIND_ICON: Record<Kind, IconName> = { pdf: "file", audio: "audio", video: "play", doc: "note", sheet: "note" };
const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

/** Upload class media; downloads are limited to members of linked classes unless the file is public. */
export default function LibraryAdminPage() {
  const { t, fmtDayDate, fileSize } = useI18n();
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
    const r = await run(`Classes/${linking.classId}/materials`, "POST", { libraryItemId: linking.item.id }, t("libAdmin.linked"));
    if (r.ok) {
      setLinking(null);
      void refetch();
    }
  }
  async function saveVisibility() {
    if (!vis) return;
    const r = await run(`Library/${vis.item.id}/visibility`, "PUT", { isPublic: vis.isPublic, level: vis.level || null }, t("libAdmin.visUpdated"));
    if (r.ok) {
      setVis(null);
      void refetch();
    }
  }
  async function remove(i: LibraryAdminItem) {
    if (!window.confirm(t("libAdmin.confirmDelete", { title: i.title }))) return;
    const r = await run(`Library/${i.id}`, "DELETE", undefined, t("libAdmin.deleted"));
    if (r.ok) void refetch();
  }

  return (
    <DashShell title={t("libAdmin.title")}>
      <PageHead title={t("libAdmin.title")} sub={t("libAdmin.sub")} />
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
        <b>{uploading ? t("libAdmin.uploading", { count: uploading }) : t("libAdmin.dropHere")}</b>
        <span className="xs mut">{t("libAdmin.types")}</span>
        <input ref={inputRef} type="file" multiple hidden accept=".pdf,.mp3,.m4a,.wav,.ogg,.mp4,.webm,.doc,.docx,.ppt,.pptx,.xls,.xlsx,audio/*,video/*,application/pdf" onChange={(e) => { if (e.target.files?.length) void upload(e.target.files); e.target.value = ""; }} />
        <button type="button" className="btn pri sm" disabled={uploading > 0} onClick={() => inputRef.current?.click()}>
          {t("libAdmin.pick")}
        </button>
      </div>
      {isLoading ? (
        <LoadingCards n={2} />
      ) : error ? (
        <ErrorNote text={error} onRetry={() => void refetch()} />
      ) : (
        <>
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder={t("libAdmin.search")} className="search" />
            <Chips<"all" | Kind>
              items={[{ value: "all", label: t("libAdmin.all"), count: items.length }, ...(Object.keys(MEDIA_KEY) as Kind[]).filter((k) => counts[k]).map((k) => ({ value: k, label: t(MEDIA_KEY[k]), count: counts[k] }))]}
              value={kind}
              onChange={setKind}
              scroll
              label={t("libAdmin.kind")}
            />
          </div>
          <DataTable
            rows={rows} resetKey={JSON.stringify([kind, q])}
            rowKey={(i) => i.id}
            empty={<Empty icon="folder" title={items.length ? t("libAdmin.noneFilter") : t("libAdmin.noneYet")} />}
            columns={[
              {
                header: t("libAdmin.colFile"),
                cell: (i) => {
                  const k = mediaKind(i.mediaType);
                  return (
                    <a className="flex items-center gap-2 min-w-0 wrap-anywhere" href={libraryDownloadUrl(i.id)} target="_blank" rel="noopener noreferrer">
                      <span className={cx("ico", k !== "audio" && "navy")} style={{ width: 32, height: 32, borderRadius: 8 }}>
                        <Icon name={KIND_ICON[k]} size="s" />
                      </span>
                      <b className={cx("sm min-w-0 wrap-anywhere", isLatin(i.title) && "lat ltr")}>{i.title}</b>
                    </a>
                  );
                },
              },
              { header: t("libAdmin.colKind"), cell: (i) => t(MEDIA_KEY[mediaKind(i.mediaType)]) },
              { header: t("libAdmin.colSize"), cell: (i) => <span className="tabular-nums">{i.sizeBytes ? fileSize(i.sizeBytes) : "—"}</span> },
              {
                header: t("libAdmin.colClasses"),
                cell: (i) =>
                  i.classes.length ? (
                    <span className="flex items-center flex-wrap gap-1">
                      {i.classes.map((c) => (
                        <Pill key={c.classId} tone="navy">
                          {c.title}
                        </Pill>
                      ))}
                    </span>
                  ) : (
                    <span className="xs mut">{t("libAdmin.noClass")}</span>
                  ),
              },
              {
                header: t("libAdmin.colAccess"),
                cell: (i) =>
                  i.isPublic ? (
                    <Pill tone="teal" icon="globe">
                      {t("libAdmin.public")}
                      {i.level ? ` · ${i.level}` : ""}
                    </Pill>
                  ) : (
                    <Pill tone="out" icon="lock">
                      {t("libAdmin.classOnly")}
                    </Pill>
                  ),
              },
              { header: t("libAdmin.colUpload"), hideOnCard: true, cell: (i) => <span className="xs mut">{i.uploadedByName} · {fmtDayDate(i.createdAt)}</span> },
              {
                header: "",
                end: true,
                cell: (i) => (
                  <span className="flex items-center gap-1" style={{ justifyContent: "flex-end" }}>
                    <button type="button" className="btn ghost xs" onClick={() => setLinking({ item: i, classId: "" })}>
                      <Icon name="link" size="s" />
                      {t("libAdmin.link")}
                    </button>
                    <button type="button" className="btn ghost xs" onClick={() => setVis({ item: i, isPublic: i.isPublic, level: i.level ?? "" })}>
                      <Icon name="globe" size="s" />
                      {t("libAdmin.access")}
                    </button>
                    {staff ? (
                      <button type="button" className="btn ghost xs ic" aria-label={t("libAdmin.deleteFile", { title: i.title })} style={{ color: "var(--bad)" }} onClick={() => void remove(i)}>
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
        title={t("libAdmin.linkTitle")}
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setLinking(null)}>
              {t("common.cancel")}
            </button>
            <button type="button" className="btn pri" disabled={busy || !linking?.classId} onClick={() => void link()}>
              {t("libAdmin.link")}
            </button>
          </>
        }
      >
        {linking ? (
          <div className="flex flex-col gap-4">
            <p className="sm">
              <b className={cx(isLatin(linking.item.title) && "lat")}>{linking.item.title}</b> {t("libAdmin.linkText")}
            </p>
            <Field label={t("libAdmin.class")}>
              <select className="inp" value={linking.classId} onChange={(e) => setLinking({ ...linking, classId: e.target.value })}>
                <option value="">{t("libAdmin.pickClass")}</option>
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
        title={t("libAdmin.visTitle")}
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setVis(null)}>
              {t("common.cancel")}
            </button>
            <button type="button" className="btn pri" disabled={busy} onClick={() => void saveVisibility()}>
              {t("common.save")}
            </button>
          </>
        }
      >
        {vis ? (
          <div className="flex flex-col gap-4">
            <div className="flex items-center gap-3 justify-between sm m6">
              <span>{t("libAdmin.showPublic")}</span>
              <Switch on={vis.isPublic} onChange={(v) => setVis({ ...vis, isPublic: v })} label={t("libAdmin.public")} />
            </div>
            <Field label={t("libAdmin.level")} optional hint={t("libAdmin.levelHint")}>
              <select className="inp" value={vis.level} onChange={(e) => setVis({ ...vis, level: e.target.value })}>
                <option value="">{t("libAdmin.noLevel")}</option>
                {CEFR_LEVELS.map((l) => (
                  <option key={l} value={l}>
                    {l}
                  </option>
                ))}
              </select>
            </Field>
            <p className="xs mut">{t("libAdmin.publicNote")}</p>
          </div>
        ) : null}
      </Modal>
    </DashShell>
  );
}
