"use client";

import { FormEvent, useState } from "react";
import { useRouter } from "next/navigation";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import PublicLayout from "@components/templates/PublicLayout";

export default function ChangePasswordPage() {
  const router = useRouter();
  const [currentPassword, setCurrentPassword] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setError("");
    setLoading(true);
    try {
      const res = await fetch("/auth/bff/Identity/change-password", {
        method: "POST",
        credentials: "include",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ currentPassword, newPassword }),
      });
      const data = await res.json();
      if (!res.ok || !data.isSuccess) {
        setError(data.error || "تغییر رمز ناموفق بود");
        return;
      }
      router.push("/dashboard");
    } catch {
      setError("خطا در ارتباط با سرور");
    } finally {
      setLoading(false);
    }
  }

  return (
    <PublicLayout>
      <form
        onSubmit={onSubmit}
        className="mx-auto mt-12 w-full max-w-md space-y-4 rounded-2xl border border-[var(--color-border)] bg-white p-6 shadow-sm"
      >
        <h1 className="font-[family-name:var(--font-display)] text-2xl font-bold text-[var(--color-navy)]">
          تغییر رمز عبور
        </h1>
        <p className="text-sm text-[var(--color-ink-muted)]">
          حساب seed باید قبل از کار عملیاتی رمز را عوض کند.
        </p>
        <Input
          label="رمز فعلی"
          type="password"
          value={currentPassword}
          onChange={(e) => setCurrentPassword(e.target.value)}
          required
        />
        <Input
          label="رمز جدید (حداقل ۸ کاراکتر)"
          type="password"
          value={newPassword}
          onChange={(e) => setNewPassword(e.target.value)}
          minLength={8}
          required
        />
        {error ? (
          <p className="text-sm text-[var(--color-danger)]">{error}</p>
        ) : null}
        <Button type="submit" className="w-full" disabled={loading}>
          {loading ? "در حال ذخیره…" : "ذخیره رمز"}
        </Button>
      </form>
    </PublicLayout>
  );
}
