"use client";

import { FormEvent, useState } from "react";
import { useRouter } from "next/navigation";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import type { UserRole } from "@models/index";
import { setSession } from "@store/authSlice";
import { useAppDispatch } from "@store/index";

export default function LoginForm() {
  const router = useRouter();
  const dispatch = useAppDispatch();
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
        setError(data.error || data.message || "ورود ناموفق بود");
        return;
      }
      const role = (data.data?.role as UserRole) || "Student";
      dispatch(
        setSession({
          role,
          user: {
            id: String(data.data?.userId || ""),
            fullName: String(data.data?.fullName || email.split("@")[0] || "کاربر"),
            email: String(data.data?.email || email),
            role,
          },
        })
      );
      router.push(data.data?.mustChangePassword ? "/account/password" : "/dashboard");
    } catch {
      setError("خطا در ارتباط با سرور");
    } finally {
      setLoading(false);
    }
  }

  return (
    <form
      onSubmit={onSubmit}
      className="mx-auto w-full max-w-md space-y-4 rounded-2xl border border-[var(--color-border)] bg-white p-6 shadow-sm"
    >
      <div>
        <h1 className="font-[family-name:var(--font-display)] text-2xl font-bold text-[var(--color-navy)]">
          ورود به سامانه
        </h1>
        <p className="mt-1 text-sm text-[var(--color-ink-muted)]">
          با حساب مؤسسه وارد شوید
        </p>
      </div>
      <Input
        label="ایمیل"
        type="email"
        name="email"
        autoComplete="username"
        value={email}
        onChange={(e) => setEmail(e.target.value)}
        required
      />
      <Input
        label="رمز عبور"
        type="password"
        name="password"
        autoComplete="current-password"
        value={password}
        onChange={(e) => setPassword(e.target.value)}
        required
      />
      {error ? (
        <p className="text-sm text-[var(--color-danger)]">{error}</p>
      ) : null}
      <Button type="submit" className="w-full" disabled={loading}>
        {loading ? "در حال ورود…" : "ورود"}
      </Button>
    </form>
  );
}
