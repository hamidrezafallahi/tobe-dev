"use client";

import { DragEvent, FormEvent, useMemo, useRef, useState } from "react";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import LibraryCard from "@components/molecules/LibraryCard";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { LibraryItem } from "@models/index";
import { useCUDDataMutation, useGetData } from "@services/apiService";

export default function DashboardLibraryPage() {
  const { data, refetch } = useGetData<LibraryItem[]>({ url: "Library" });
  const [cud, { isLoading }] = useCUDDataMutation();
  const items = Array.isArray(data?.data) ? data.data : [];
  const [title, setTitle] = useState("");
  const [fileUrl, setFileUrl] = useState("");
  const [description, setDescription] = useState("");
  const [mediaType, setMediaType] =
    useState<LibraryItem["mediaType"]>("pdf");
  const [file, setFile] = useState<File | null>(null);
  const [dragActive, setDragActive] = useState(false);
  const [message, setMessage] = useState("");
  const fileInputRef = useRef<HTMLInputElement>(null);

  const fileLabel = useMemo(() => {
    if (!file) return "فایل را بکشید اینجا یا انتخاب کنید";
    return `${file.name} · ${(file.size / 1024 / 1024).toFixed(2)} MB`;
  }, [file]);

  function inferMediaType(name: string, mime?: string): LibraryItem["mediaType"] {
    const value = `${mime || ""} ${name}`.toLowerCase();
    if (value.includes("pdf")) return "pdf";
    if (value.includes("audio") || /\.(mp3|wav|m4a|ogg)$/.test(value)) return "audio";
    if (value.includes("video") || /\.(mp4|webm|mov|mkv)$/.test(value)) return "video";
    return "other";
  }

  function pickFile(next: File | null) {
    setFile(next);
    if (!next) return;
    setFileUrl("");
    setMediaType(inferMediaType(next.name, next.type));
    if (!title.trim()) {
      setTitle(next.name.replace(/\.[^.]+$/, ""));
    }
  }

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    const trimmedTitle = title.trim();
    if (!trimmedTitle) {
      setMessage("عنوان لازم است.");
      return;
    }
    if (!file && !fileUrl.trim()) {
      setMessage("یا فایل انتخاب کنید یا آدرس فایل بدهید.");
      return;
    }

    const result = file
      ? await (async () => {
          const form = new FormData();
          form.append("title", trimmedTitle);
          form.append("description", description.trim());
          form.append("mediaType", mediaType);
          form.append("file", file);
          return cud({
            url: "Library/upload",
            method: "POST",
            body: form,
          });
        })()
      : await cud({
          url: "Library",
          method: "POST",
          body: {
            title: trimmedTitle,
            description: description.trim() || undefined,
            filePath: fileUrl.trim(),
            mediaType,
            mimeType: "application/octet-stream",
          },
        });

    if ("data" in result && result.data?.isSuccess) {
      setTitle("");
      setDescription("");
      setFileUrl("");
      setFile(null);
      setMessage(file ? "فایل آپلود شد." : "آیتم کتابخانه ثبت شد.");
      refetch();
      return;
    }

    setMessage(
      ("data" in result && result.data?.error) || "ثبت/آپلود ناموفق بود."
    );
  }

  return (
    <DashboardLayout title="کتابخانه (مدیریت)">
      <form
        onSubmit={onSubmit}
        className="mb-6 grid grid-cols-1 gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4 sm:grid-cols-2 md:grid-cols-4"
      >
        <Input
          label="عنوان"
          value={title}
          onChange={(e) => setTitle(e.target.value)}
          required
        />
        <Input
          label="آدرس فایل / آپلود URL"
          value={fileUrl}
          onChange={(e) => setFileUrl(e.target.value)}
          disabled={Boolean(file)}
        />
        <Input
          label="توضیح"
          value={description}
          onChange={(e) => setDescription(e.target.value)}
        />
        <label className="flex flex-col gap-1.5 text-sm">
          <span className="font-medium">نوع</span>
          <select
            className="rounded-lg border border-[var(--color-border)] px-3 py-2"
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
        <div className="flex items-end">
          <Button type="submit" className="w-full" disabled={isLoading}>
            {file ? "آپلود فایل" : "ثبت URL"}
          </Button>
        </div>
        <div className="sm:col-span-2 md:col-span-4">
          <div
            role="button"
            tabIndex={0}
            className={`rounded-xl border-2 border-dashed p-4 text-sm transition ${
              dragActive
                ? "border-[var(--color-teal)] bg-[var(--color-teal-soft)]/30"
                : "border-[var(--color-border)] bg-[var(--color-surface)]/40"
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
            <p className="font-medium text-[var(--color-ink)]">{fileLabel}</p>
            <p className="mt-1 text-[var(--color-ink-muted)]">
              Drag & drop یا انتخاب فایل. اگر فایل انتخاب شود، URL غیرفعال می‌شود.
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
                  onClick={(e) => {
                    e.stopPropagation();
                    pickFile(null);
                    if (fileInputRef.current) fileInputRef.current.value = "";
                  }}
                >
                  حذف فایل انتخاب‌شده
                </Button>
              </div>
            ) : null}
          </div>
        </div>
        {message ? (
          <p className="sm:col-span-2 md:col-span-4 text-sm text-[var(--color-ink-muted)]">
            {message}
          </p>
        ) : null}
      </form>
      <div className="grid gap-4 sm:grid-cols-2">
        {items.map((item) => (
          <LibraryCard key={item.id} item={item} />
        ))}
      </div>
    </DashboardLayout>
  );
}
