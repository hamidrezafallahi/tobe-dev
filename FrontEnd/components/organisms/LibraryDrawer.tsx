"use client";

import { DragEvent, useMemo, useRef, useState } from "react";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import LibraryCard from "@components/molecules/LibraryCard";
import MediaPlayer from "@components/organisms/MediaPlayer";
import { libraryDownloadUrl, type LibraryItem } from "@models/index";
import { useCUDDataMutation } from "@services/apiService";
import type { LibraryPlaybackState } from "@hooks/useClassroomHub";
import type { AudioOutputMode } from "@lib/audioOutputRoute";

type LiveSessionRef = {
  id: number;
  classId: number;
  status?: string;
};

function inferMediaType(name: string, mime?: string): LibraryItem["mediaType"] {
  const value = `${mime || ""} ${name}`.toLowerCase();
  if (value.includes("pdf")) return "pdf";
  if (value.includes("audio") || /\.(mp3|wav|m4a|ogg)$/.test(value)) return "audio";
  if (value.includes("video") || /\.(mp4|webm|mov|mkv)$/.test(value)) return "video";
  return "other";
}

function mutationErrorMessage(error: unknown) {
  if (!error) return null;
  if (typeof error !== "object") return null;
  const candidate = error as {
    data?: unknown;
    error?: string;
  };
  if (typeof candidate.data === "string") return candidate.data;
  if (candidate.data && typeof candidate.data === "object") {
    const payload = candidate.data as { error?: string; message?: string };
    return payload.error || payload.message || candidate.error || null;
  }
  return candidate.error || null;
}

export default function LibraryDrawer({
  items,
  sharedItem,
  sharedPlayback,
  classroomItem,
  classroomPlayback,
  onShare,
  onClearShared,
  onStopClassroom,
  onClassShare,
  open,
  onClose,
  canShare = false,
  canControlShared = false,
  canUpload = false,
  audioSinkId,
  audioOutputMode,
  session,
  onUploaded,
  onSharedPlaybackChange,
  onClassroomPlaybackChange,
}: {
  items: LibraryItem[];
  sharedItem?: LibraryItem | null;
  sharedPlayback?: LibraryPlaybackState | null;
  classroomItem?: LibraryItem | null;
  classroomPlayback?: LibraryPlaybackState | null;
  onShare: (item: LibraryItem) => void;
  onClearShared?: () => void;
  onStopClassroom?: () => void;
  onClassShare?: (item: LibraryItem) => void;
  open: boolean;
  onClose: () => void;
  canShare?: boolean;
  canUpload?: boolean;
  session?: LiveSessionRef | null;
  onUploaded?: () => Promise<void> | void;
  canControlShared?: boolean;
  audioSinkId?: string | null;
  audioOutputMode?: AudioOutputMode;
  onSharedPlaybackChange?: (
    action: LibraryPlaybackState["action"],
    position: number
  ) => void;
  onClassroomPlaybackChange?: (
    action: LibraryPlaybackState["action"],
    position: number
  ) => void;
}) {
  const [active, setActive] = useState<LibraryItem | null>(null);
  const [cud, { isLoading }] = useCUDDataMutation();
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [mediaType, setMediaType] = useState<LibraryItem["mediaType"]>("pdf");
  const [file, setFile] = useState<File | null>(null);
  const [dragActive, setDragActive] = useState(false);
  const [message, setMessage] = useState("");
  const fileInputRef = useRef<HTMLInputElement>(null);

  const fileLabel = useMemo(() => {
    if (!file) return "فایل را انتخاب کنید";
    return `${file.name} · ${(file.size / 1024 / 1024).toFixed(2)} MB`;
  }, [file]);

  function pickFile(next: File | null) {
    setFile(next);
    if (!next) return;
    setMediaType(inferMediaType(next.name, next.type));
    if (!title.trim()) {
      setTitle(next.name.replace(/\.[^.]+$/, ""));
    }
  }

  async function downloadItem(item: LibraryItem) {
    try {
      const response = await fetch(libraryDownloadUrl(item.id), {
        credentials: "include",
      });
      const contentType = response.headers.get("content-type") ?? "";
      if (!response.ok || contentType.includes("text/html")) {
        throw new Error("فایل در سایت موجود نیست.");
      }

      const blob = await response.blob();
      const link = document.createElement("a");
      link.href = URL.createObjectURL(blob);
      link.download = item.title;
      document.body.appendChild(link);
      link.click();
      link.remove();
      URL.revokeObjectURL(link.href);
    } catch {
      setMessage("فایل در سایت موجود نیست یا دسترسی به آن ممکن نیست.");
    }
  }

  async function uploadToLibrary() {
    setMessage("");
    const trimmedTitle = title.trim();
    if (!trimmedTitle) {
      setMessage("عنوان لازم است.");
      return;
    }
    if (!file) {
      setMessage("فایل لازم است.");
      return;
    }

    const form = new FormData();
    form.append("title", trimmedTitle);
    form.append("description", description.trim());
    form.append("mediaType", mediaType);
    form.append("file", file);

    const upload = await cud({
      url: "Library/upload",
      method: "POST",
      body: form,
    });
    if (!("data" in upload) || !upload.data?.isSuccess || !upload.data.data) {
      setMessage(
        ("data" in upload && upload.data?.error) ||
          ("error" in upload && mutationErrorMessage(upload.error)) ||
          "آپلود فایل ناموفق بود."
      );
      return;
    }

    const itemId = Number(
      (upload.data.data as { id?: number; Id?: number }).id ??
        (upload.data.data as { id?: number; Id?: number }).Id
    );
    if (session?.classId && Number.isFinite(itemId) && itemId > 0) {
      const linked = await cud({
        url: `Classes/${session.classId}/materials`,
        method: "POST",
        body: { libraryItemId: itemId },
      });
      if (!("data" in linked) || !linked.data?.isSuccess) {
        setMessage(
          ("data" in linked && linked.data?.error) ||
            ("error" in linked && mutationErrorMessage(linked.error)) ||
            "فایل آپلود شد ولی به کلاس لینک نشد."
        );
        await onUploaded?.();
        return;
      }
    }

    setTitle("");
    setDescription("");
    setFile(null);
    if (fileInputRef.current) fileInputRef.current.value = "";
    setMessage("فایل در کتابخانهٔ کلاس ثبت شد.");
    await onUploaded?.();
  }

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
        {canUpload ? (
          <section className="rounded-2xl border border-white/10 bg-white/5 p-3">
            <div className="mb-3">
              <h3 className="font-medium text-white">آپلود فایل داخل کلاس</h3>
              <p className="mt-1 text-xs text-slate-400">
                فایل بعد از آپلود، خودکار به کتابخانه و همین کلاس وصل می‌شود.
              </p>
            </div>
            <div className="space-y-3">
              <Input
                label="عنوان"
                className="!border-white/10 !bg-white !text-[var(--color-ink)]"
                value={title}
                onChange={(e) => setTitle(e.target.value)}
              />
              <Input
                label="توضیح"
                className="!border-white/10 !bg-white !text-[var(--color-ink)]"
                value={description}
                onChange={(e) => setDescription(e.target.value)}
              />
              <label className="flex flex-col gap-1.5 text-sm">
                <span className="font-medium text-slate-100">نوع</span>
                <select
                  className="w-full rounded-lg border border-white/10 bg-white px-3 py-2 text-[var(--color-ink)]"
                  value={mediaType}
                  onChange={(e) =>
                    setMediaType(e.target.value as LibraryItem["mediaType"])
                  }
                >
                  <option value="pdf">PDF</option>
                  <option value="audio">صوت</option>
                  <option value="video">ویدیو</option>
                  <option value="other">سایر</option>
                </select>
              </label>
              <div
                role="button"
                tabIndex={0}
                className={`rounded-2xl border-2 border-dashed p-3 text-sm transition ${
                  dragActive
                    ? "border-teal-400 bg-teal-500/10"
                    : "border-white/15 bg-black/10"
                }`}
                onDragOver={(e: DragEvent<HTMLDivElement>) => {
                  e.preventDefault();
                  setDragActive(true);
                }}
                onDragLeave={() => setDragActive(false)}
                onDrop={(e: DragEvent<HTMLDivElement>) => {
                  e.preventDefault();
                  setDragActive(false);
                  pickFile(e.dataTransfer.files?.[0] ?? null);
                }}
                onKeyDown={(e) => {
                  if (e.key === "Enter" || e.key === " ") {
                    e.preventDefault();
                    fileInputRef.current?.click();
                  }
                }}
                onClick={() => fileInputRef.current?.click()}
              >
                <p className="font-medium text-white">{fileLabel}</p>
                <p className="mt-1 text-xs text-slate-400">
                  روی موبایل لمس کنید و روی دسکتاپ فایل را بکشید یا انتخاب کنید.
                </p>
                <input
                  ref={fileInputRef}
                  type="file"
                  className="hidden"
                  onChange={(e) => pickFile(e.target.files?.[0] ?? null)}
                />
                {file ? (
                  <div className="mt-3">
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      className="!border-white/15 !text-white"
                      onClick={(e) => {
                        e.stopPropagation();
                        pickFile(null);
                        if (fileInputRef.current) fileInputRef.current.value = "";
                      }}
                    >
                      حذف فایل
                    </Button>
                  </div>
                ) : null}
              </div>
              <Button
                type="button"
                className="min-h-11 w-full"
                disabled={isLoading}
                onClick={() => void uploadToLibrary()}
              >
                آپلود در کتابخانه کلاس
              </Button>
              {message ? (
                <p className="text-xs text-slate-300">{message}</p>
              ) : null}
            </div>
          </section>
        ) : null}
        {classroomItem || sharedItem ? (
          <section className="rounded-2xl border border-teal-500/30 bg-[#10252a] p-3">
            <div className="mb-2 flex items-center justify-between gap-2">
              <p className="min-w-0 truncate text-sm text-teal-100">
                {classroomItem ? "پخش برای کلاس" : "در حال اشتراک"}: {(classroomItem ?? sharedItem)?.title}
              </p>
              {canControlShared ? (
                <button
                  type="button"
                  className="shrink-0 rounded-md bg-white/10 px-2 py-1 text-xs text-white hover:bg-white/20"
                  onClick={classroomItem ? onStopClassroom : onClearShared}
                >
                  {classroomItem ? "توقف پخش" : "توقف اشتراک"}
                </button>
              ) : null}
            </div>
            <MediaPlayer
              item={classroomItem ?? sharedItem ?? null}
              canControl={canControlShared}
              synchronized={Boolean(classroomItem)}
              playback={classroomPlayback ?? sharedPlayback}
              audioSinkId={audioSinkId}
              audioOutputMode={audioOutputMode}
              onPlaybackChange={
                classroomItem
                  ? onClassroomPlaybackChange
                  : onSharedPlaybackChange
              }
            />
          </section>
        ) : (
          <MediaPlayer item={active} />
        )}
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
              onOpen={() => void downloadItem(item)}
              onShare={canShare ? () => {
                setActive(item);
                onShare(item);
              } : undefined}
              onClassShare={canShare && onClassShare ? () => {
                setActive(item);
                onClassShare(item);
              } : undefined}
            />
          ))}
        </div>
      </div>
    </aside>
  );
}
