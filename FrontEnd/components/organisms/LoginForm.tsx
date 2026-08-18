"use client";

import { FormEvent, useState } from "react";
import { useRouter } from "next/navigation";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import { useI18n } from "@lib/i18n/useI18n";
import type { UserRole } from "@models/index";
import { setSession } from "@store/authSlice";
import { useAppDispatch } from "@store/index";

export default function LoginForm() {
  const router = useRouter();
  const dispatch = useAppDispatch();
  const { t } = useI18n();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setError("");
    setLoading(true);
    try {
      const res = await fetch("/auth/login", {
        method: "POST",
        credentials: "include",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ email, password }),
      });
      const data = await res.json();
      if (!res.ok || !data.isSuccess) {
        setError(data.error || data.message || t("auth.failed"));
        return;
      }
      const role = (data.data?.role as UserRole) || "Student";
      dispatch(
        setSession({
          role,
          user: {
            id: String(data.data?.userId || ""),
            fullName: String(
              data.data?.fullName || email.split("@")[0] || t("auth.userFallback")
            ),
            email: String(data.data?.email || email),
            role,
          },
        })
      );
      router.push(data.data?.mustChangePassword ? "/account/password" : "/dashboard");
    } catch {
      setError(t("auth.networkError"));
    } finally {
      setLoading(false);
    }
  }

  return (
    <form
      onSubmit={onSubmit}
      className="mx-auto w-full max-w-md space-y-4 rounded-2xl border border-[var(--color-border)] bg-white p-4 shadow-sm sm:p-6"
    >
      <div>
        <h1 className="font-[family-name:var(--font-display)] text-2xl font-bold text-[var(--color-navy)]">
          {t("auth.title")}
        </h1>
        <p className="mt-1 text-sm text-[var(--color-ink-muted)]">
          {t("auth.subtitle")}
        </p>
      </div>
      <Input
        label={t("auth.email")}
        type="email"
        name="email"
        autoComplete="username"
        value={email}
        onChange={(e) => setEmail(e.target.value)}
        required
      />
      <Input
        label={t("auth.password")}
        type="password"
        name="password"
        autoComplete="current-password"
        value={password}
        onChange={(e) => setPassword(e.target.value)}
        required
      />
      {error ? (
        <p className="text-sm text-[var(--color-danger)]" role="alert">
          {error}
        </p>
      ) : null}
      <Button type="submit" className="w-full" disabled={loading}>
        {loading ? t("auth.submitting") : t("auth.submit")}
      </Button>
    </form>
  );
}
