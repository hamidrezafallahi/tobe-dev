"use client";

import { FormEvent, useState } from "react";
import Link from "next/link";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { GrammarItem } from "@models/index";
import { useCUDDataMutation, useGetData } from "@services/apiService";

export default function DashboardGrammarPage() {
  const { data, refetch } = useGetData<GrammarItem[]>({ url: "Grammar" });
  const [cud, { isLoading }] = useCUDDataMutation();
  const items = Array.isArray(data?.data) ? data.data : [];
  const [title, setTitle] = useState("");
  const [slug, setSlug] = useState("");
  const [level, setLevel] = useState("");

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    await cud({
      url: "Grammar",
      method: "POST",
      body: { title, slug, level },
    });
    setTitle("");
    setSlug("");
    setLevel("");
    refetch();
  }

  async function removeItem(id: string) {
    await cud({ url: `Grammar/${id}`, method: "DELETE", id });
    refetch();
  }

  return (
    <DashboardLayout title="گرامر (CRUD)">
      <form
        onSubmit={onSubmit}
        className="mb-6 grid gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4 md:grid-cols-4"
      >
        <Input
          label="عنوان"
          value={title}
          onChange={(e) => setTitle(e.target.value)}
          required
        />
        <Input
          label="Slug"
          value={slug}
          onChange={(e) => setSlug(e.target.value)}
          required
        />
        <Input
          label="سطح"
          value={level}
          onChange={(e) => setLevel(e.target.value)}
        />
        <div className="flex items-end">
          <Button type="submit" className="w-full" disabled={isLoading}>
            ایجاد
          </Button>
        </div>
      </form>
      <div className="space-y-2">
        {items.map((item) => (
          <div
            key={item.id}
            className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[var(--color-border)] bg-white p-4"
          >
            <div>
              <p className="font-medium">{item.title}</p>
              <p className="text-sm text-[var(--color-ink-muted)]">
                {item.slug} · {item.level}
              </p>
            </div>
            <div className="flex gap-2">
              <Link href={`/grammar/${item.slug}`}>
                <Button size="sm" variant="outline">
                  مشاهده
                </Button>
              </Link>
              <Button
                size="sm"
                variant="danger"
                onClick={() => removeItem(item.id)}
              >
                حذف
              </Button>
            </div>
          </div>
        ))}
      </div>
    </DashboardLayout>
  );
}
