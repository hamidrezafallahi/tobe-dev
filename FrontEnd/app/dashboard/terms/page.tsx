"use client";

import { FormEvent, useState } from "react";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import DashboardLayout from "@components/templates/DashboardLayout";
import { formatJalaliDate } from "@lib/jalali";
import { useCUDDataMutation, useGetData } from "@services/apiService";

type TermItem = {
  id: number;
  name: string;
  code: string;
  startDate: string;
  endDate: string;
  status: string;
};

function todayIso() {
  return new Date().toISOString().slice(0, 10);
}

function plusMonthsIso(months: number) {
  const d = new Date();
  d.setMonth(d.getMonth() + months);
  return d.toISOString().slice(0, 10);
}

export default function DashboardTermsPage() {
  const { data, refetch, isLoading } = useGetData<TermItem[]>({ url: "Terms" });
  const [cud, { isLoading: saving }] = useCUDDataMutation();
  const terms = Array.isArray(data?.data) ? data.data : [];
  const [name, setName] = useState("");
  const [code, setCode] = useState("");
  const [startDate, setStartDate] = useState(todayIso());
  const [endDate, setEndDate] = useState(plusMonthsIso(4));
  const [message, setMessage] = useState("");

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    const result = await cud({
      url: "Terms",
      method: "POST",
      body: { name, code, startDate, endDate },
      id: "All",
    });
    if ("data" in result && result.data?.isSuccess) {
      setName("");
      setCode("");
      setMessage("ترم ذخیره شد");
      refetch();
    } else {
      const err =
        "data" in result ? result.data?.error : "ذخیره ناموفق بود";
      setMessage(err || "ذخیره ناموفق بود");
    }
  }

  async function setStatus(id: number, open: boolean) {
    setMessage("");
    const result = await cud({
      url: `Terms/${id}/${open ? "open" : "close"}`,
      method: "POST",
      body: {},
      id,
    });
    if ("data" in result && result.data?.isSuccess) {
      refetch();
    } else {
      setMessage("تغییر وضعیت ناموفق بود");
    }
  }

  return (
    <DashboardLayout title="ترم‌ها">
      <form
        onSubmit={onSubmit}
        className="mb-6 grid grid-cols-1 gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4 sm:grid-cols-2 lg:grid-cols-5"
      >
        <Input
          label="نام"
          value={name}
          onChange={(e) => setName(e.target.value)}
          placeholder="مثلاً تابستان ۱۴۰۵"
          required
        />
        <Input
          label="کد"
          value={code}
          onChange={(e) => setCode(e.target.value)}
          placeholder="مثلاً 1405-SUM"
          required
        />
        <div>
          <Input
            label="شروع"
            type="date"
            value={startDate}
            onChange={(e) => setStartDate(e.target.value)}
            required
          />
          <p className="mt-1 text-xs text-[var(--color-ink-muted)]">
            شمسی: {formatJalaliDate(startDate)}
          </p>
        </div>
        <div>
          <Input
            label="پایان"
            type="date"
            value={endDate}
            onChange={(e) => setEndDate(e.target.value)}
            required
          />
          <p className="mt-1 text-xs text-[var(--color-ink-muted)]">
            شمسی: {formatJalaliDate(endDate)}
          </p>
        </div>
        <div className="flex items-end">
          <Button type="submit" className="w-full" disabled={saving}>
            ایجاد ترم باز
          </Button>
        </div>
      </form>
      {message ? (
        <p className="mb-3 text-sm text-[var(--color-ink-muted)]">{message}</p>
      ) : null}
      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : terms.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">هنوز ترمی ثبت نشده.</p>
      ) : (
        <div className="space-y-2">
          {terms.map((term) => (
            <div
              key={term.id}
              className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4"
            >
              <div>
                <p className="font-medium">{term.name}</p>
                <p className="text-sm text-[var(--color-ink-muted)]">
                  {term.code} · {formatJalaliDate(term.startDate)} →{" "}
                  {formatJalaliDate(term.endDate)} ·{" "}
                  {term.status === "Closed" ? "بسته" : "باز"}
                </p>
              </div>
              {term.status === "Closed" ? (
                <Button
                  size="sm"
                  variant="outline"
                  onClick={() => void setStatus(term.id, true)}
                >
                  باز کردن
                </Button>
              ) : (
                <Button
                  size="sm"
                  variant="danger"
                  onClick={() => void setStatus(term.id, false)}
                >
                  بستن ترم
                </Button>
              )}
            </div>
          ))}
        </div>
      )}
    </DashboardLayout>
  );
}
