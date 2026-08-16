"use client";

import { FormEvent, useState } from "react";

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
  const [mediaType, setMediaType] =
    useState<LibraryItem["mediaType"]>("pdf");

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    await cud({
      url: "Library",
      method: "POST",
      body: { title, fileUrl, mediaType },
    });
    setTitle("");
    setFileUrl("");
    refetch();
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
          required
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
            ثبت / آپلود متادیتا
          </Button>
        </div>
      </form>
      <div className="grid gap-4 sm:grid-cols-2">
        {items.map((item) => (
          <LibraryCard key={item.id} item={item} />
        ))}
      </div>
    </DashboardLayout>
  );
}
