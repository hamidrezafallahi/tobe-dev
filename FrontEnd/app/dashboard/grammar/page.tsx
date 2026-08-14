"use client";

import { FormEvent, useMemo, useState } from "react";
import Link from "next/link";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { GrammarItem } from "@models/index";
import { hasStaffAccess } from "@lib/utils";
import { renderGrammarMarkdown } from "@lib/markdown";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

const emptyForm = {
  title: "",
  slug: "",
  summary: "",
  level: "B1",
  contentMd: "",
};

export default function DashboardGrammarPage() {
  const role = useAppSelector((s) => s.auth.role);
  const canAuthor = hasStaffAccess(role) || role === "Teacher";
  const canPublish = hasStaffAccess(role);

  const { data, refetch, isLoading } = useGetData<GrammarItem[]>({
    url: "Grammar/admin/all",
    id: "grammar-authoring",
    skip: !canAuthor,
  });
  const [cud, { isLoading: saving }] = useCUDDataMutation();
  const items = Array.isArray(data?.data) ? data.data : [];
  const [form, setForm] = useState(emptyForm);
  const [editingId, setEditingId] = useState<string | number | null>(null);
  const [message, setMessage] = useState("");
  const preview = useMemo(() => renderGrammarMarkdown(form.contentMd), [form.contentMd]);

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    if (!canAuthor) return;
    setMessage("");
    const current = items.find((i) => String(i.id) === String(editingId));
    const body = {
      title: form.title.trim(),
      slug: form.slug.trim(),
      summary: form.summary.trim(),
      level: form.level.trim(),
      contentMd: form.contentMd,
      contentHtml: null,
      pdfPath: null,
      isPublished: Boolean(current?.isPublished),
    };
    const result = await cud({
      url: editingId != null ? `Grammar/${editingId}` : "Grammar",
      method: editingId != null ? "PUT" : "POST",
      body,
      id: "grammar-authoring",
    });
    if ("data" in result && result.data?.isSuccess) {
      setForm(emptyForm);
      setEditingId(null);
      setMessage(editingId != null ? "پیش‌نویس ذخیره شد." : "پیش‌نویس ایجاد شد.");
      await refetch();
    } else {
      const err = "data" in result ? result.data?.error : null;
      setMessage(err || "ذخیره ناموفق بود.");
    }
  }

  async function publishItem(id: string | number) {
    if (!canPublish) return;
    setMessage("");
    const result = await cud({
      url: `Grammar/${id}/publish`,
      method: "POST",
      body: {},
      id: "grammar-authoring",
    });
    if ("data" in result && result.data?.isSuccess) {
      setMessage("درس منتشر شد.");
      await refetch();
    } else {
      const err = "data" in result ? result.data?.error : null;
      setMessage(err || "انتشار ناموفق بود.");
    }
  }

  async function removeItem(id: string | number) {
    if (!canPublish) return;
    setMessage("");
    const result = await cud({
      url: `Grammar/${id}`,
      method: "DELETE",
      id: "grammar-authoring",
    });
    if ("data" in result && result.data?.isSuccess) {
      await refetch();
    } else {
      const err = "data" in result ? result.data?.error : null;
      setMessage(err || "حذف ناموفق بود.");
    }
  }

  function startEdit(item: GrammarItem) {
    setEditingId(item.id);
    setForm({
      title: item.title,
      slug: item.slug,
      summary: item.summary ?? "",
      level: item.level ?? "B1",
      contentMd: item.contentMd ?? "",
    });
    setMessage("");
  }

  if (!canAuthor) {
    return (
      <DashboardLayout title="گرامر">
        <p className="text-sm text-[var(--color-danger)]">
          فقط معلم یا Staff می‌تواند درس گرامر بنویسد.
        </p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title="نگارش گرامر">
      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        معلم پیش‌نویس می‌نویسد. انتشار فقط با Staff/Director است. دانش‌آموز فقط درس
        منتشرشده را می‌بیند.
      </p>

      <form
        onSubmit={onSubmit}
        className="mb-6 space-y-3 rounded-xl border border-[var(--color-border)] bg-white p-4"
      >
        <div className="grid gap-3 md:grid-cols-4">
          <Input
            label="عنوان"
            value={form.title}
            onChange={(e) => setForm((f) => ({ ...f, title: e.target.value }))}
            required
          />
          <Input
            label="Slug"
            value={form.slug}
            onChange={(e) => setForm((f) => ({ ...f, slug: e.target.value }))}
            required
          />
          <Input
            label="سطح"
            value={form.level}
            onChange={(e) => setForm((f) => ({ ...f, level: e.target.value }))}
            required
          />
          <Input
            label="خلاصه"
            value={form.summary}
            onChange={(e) => setForm((f) => ({ ...f, summary: e.target.value }))}
            required
          />
        </div>
        <div className="grid gap-3 md:grid-cols-2">
          <label className="block text-sm">
            <span className="mb-1 block text-[var(--color-ink-muted)]">Markdown</span>
            <textarea
              className="min-h-48 w-full rounded-lg border border-[var(--color-border)] px-3 py-2 font-mono text-sm"
              value={form.contentMd}
              onChange={(e) => setForm((f) => ({ ...f, contentMd: e.target.value }))}
              placeholder={"# عنوان\n\n**نکته** و یک فهرست:\n- مورد یک"}
            />
          </label>
          <div>
            <p className="mb-1 text-sm text-[var(--color-ink-muted)]">پیش‌نمایش</p>
            <div
              className="min-h-48 rounded-lg border border-[var(--color-border)] bg-[var(--color-surface)] p-3 text-sm text-[var(--color-ink)]"
              dangerouslySetInnerHTML={{
                __html: preview || "<p class='text-[var(--color-ink-muted)]'>پیش‌نمایش خالی است.</p>",
              }}
            />
          </div>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Button type="submit" size="sm" disabled={saving}>
            {editingId != null ? "ذخیره پیش‌نویس" : "ایجاد پیش‌نویس"}
          </Button>
          {editingId != null ? (
            <Button
              type="button"
              size="sm"
              variant="outline"
              onClick={() => {
                setEditingId(null);
                setForm(emptyForm);
              }}
            >
              انصراف
            </Button>
          ) : null}
        </div>
      </form>

      {message ? (
        <p className="mb-4 text-sm text-[var(--color-ink-muted)]">{message}</p>
      ) : null}

      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : (
        <div className="space-y-2">
          {items.map((item) => (
            <div
              key={item.id}
              className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[var(--color-border)] bg-white p-4"
            >
              <div>
                <p className="font-medium">{item.title}</p>
                <p className="text-sm text-[var(--color-ink-muted)]">
                  {item.slug} · {item.level} ·{" "}
                  {item.isPublished ? "منتشرشده" : "پیش‌نویس"}
                </p>
              </div>
              <div className="flex flex-wrap gap-2">
                {item.isPublished ? (
                  <Link href={`/grammar/${item.slug}`}>
                    <Button size="sm" variant="outline">
                      مشاهده
                    </Button>
                  </Link>
                ) : null}
                {!item.isPublished || canPublish ? (
                  <Button size="sm" variant="outline" onClick={() => startEdit(item)}>
                    ویرایش
                  </Button>
                ) : null}
                {canPublish && !item.isPublished ? (
                  <Button size="sm" onClick={() => void publishItem(item.id)}>
                    انتشار
                  </Button>
                ) : null}
                {canPublish ? (
                  <Button size="sm" variant="danger" onClick={() => void removeItem(item.id)}>
                    حذف
                  </Button>
                ) : null}
              </div>
            </div>
          ))}
        </div>
      )}
    </DashboardLayout>
  );
}
