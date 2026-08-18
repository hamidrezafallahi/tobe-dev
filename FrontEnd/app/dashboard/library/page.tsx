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
    setMediaType(inferMediaType(next.name, next.type));
    if (!title.trim()) {
      setTitle(next.name.replace(/\.[^.]+$/, ""));
    }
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

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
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
    const result = await cud({
      url: "Library/upload",
      method: "POST",
      body: form,
    });

    if ("data" in result && result.data?.isSuccess) {
      setTitle("");
      setDescription("");
      setFile(null);
      setMessage("فایل آپلود شد.");
      refetch();
      return;
    }

    setMessage(
      ("data" in result && result.data?.error) ||
        ("error" in result && mutationErrorMessage(result.error)) ||
        "ثبت/آپلود ناموفق بود."
    );
  }

  return (
    <DashboardLayout title="کتابخانه (مدیریت)">
      <form
        onSubmit={onSubmit}
        className="mb-6 space-y-4 rounded-2xl border border-[var(--color-border)] bg-white p-4 sm:p-5"
      >
        <div className="grid grid-cols-1 gap-3 md:grid-cols-2 xl:grid-cols-[minmax(0,1.2fr)_minmax(0,1.2fr)_14rem]">
          <Input
            label="عنوان"
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            required
          />
          <Input
            label="توضیح"
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />
          <label className="flex min-w-0 flex-col gap-1.5 text-sm">
            <span className="font-medium text-[var(--color-ink)]">نوع</span>
            <select
              className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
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
        </div>
        <div>
          <div
            role="button"
            tabIndex={0}
            className={`rounded-2xl border-2 border-dashed p-4 text-sm transition sm:p-5 ${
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
              فقط آپلود فایل فعال است. روی گوشی لمس کنید و روی دسکتاپ فایل را
              بکشید یا انتخاب کنید.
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
        <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <p className="text-sm text-[var(--color-ink-muted)]">
            ورودی URL حذف شد و این بخش فقط فایل می‌گیرد.
          </p>
          <Button
            type="submit"
            className="min-h-11 w-full sm:w-auto"
            disabled={isLoading}
          >
            آپلود فایل
          </Button>
        </div>
        {message ? (
          <p className="text-sm text-[var(--color-ink-muted)]">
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
