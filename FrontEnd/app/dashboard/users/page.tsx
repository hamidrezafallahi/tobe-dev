"use client";

import { FormEvent, useState } from "react";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import UserCard from "@components/molecules/UserCard";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { AuthUser, UserRole } from "@models/index";
import { useCUDDataMutation, useGetData } from "@services/apiService";

type UserRow = {
  id: number | string;
  fullName: string;
  email: string;
  role: UserRole;
};

export default function DashboardUsersPage() {
  const { data, isLoading: listLoading, refetch } = useGetData<UserRow[]>({
    url: "Users",
  });
  const [cud, { isLoading }] = useCUDDataMutation();
  const users = Array.isArray(data?.data) ? data.data : [];
  const [fullName, setFullName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [role, setRole] = useState("Student");
  const [message, setMessage] = useState("");

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    if (password.trim().length < 8) {
      setMessage("رمز باید حداقل ۸ نویسه باشد.");
      return;
    }
    try {
      const res = await cud({
        url: "Users",
        method: "POST",
        body: { fullName, email, password, role },
      }).unwrap();
      if (!res.isSuccess) {
        setMessage(res.error || "ایجاد کاربر ناموفق بود.");
        return;
      }
      setFullName("");
      setEmail("");
      setPassword("");
      setRole("Student");
      setMessage("کاربر ایجاد شد. همین رمز را برای ورود اول به او بدهید.");
      await refetch();
    } catch (err) {
      const error =
        err && typeof err === "object" && "data" in err
          ? (err as { data?: { error?: string } }).data?.error
          : undefined;
      setMessage(error || "ایجاد کاربر ناموفق بود.");
    }
  }

  return (
    <DashboardLayout title="کاربران">
      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        قدم ۱ مسیر PRODUCT: Staff کاربر می‌سازد. بدون رمز، ورود دانش‌آموز ممکن
        نیست.
      </p>
      <form
        onSubmit={onSubmit}
        className="mb-6 grid grid-cols-1 gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4 sm:grid-cols-2 lg:grid-cols-5"
      >
        <Input
          label="نام"
          name="fullName"
          autoComplete="name"
          value={fullName}
          onChange={(e) => setFullName(e.target.value)}
          required
        />
        <Input
          label="ایمیل"
          type="email"
          name="email"
          autoComplete="off"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          required
        />
        <Input
          label="رمز ورود"
          type="password"
          name="password"
          autoComplete="new-password"
          minLength={8}
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          required
        />
        <label className="flex w-full flex-col gap-1.5 text-sm">
          <span className="font-medium text-[var(--color-ink)]">نقش</span>
          <select
            className="box-border w-full min-w-0 max-w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
            value={role}
            onChange={(e) => setRole(e.target.value)}
            name="role"
          >
            {["Student", "Teacher", "Staff", "Director", "Developer"].map(
              (r) => (
                <option key={r} value={r}>
                  {r}
                </option>
              )
            )}
          </select>
        </label>
        <div className="flex items-end">
          <Button type="submit" disabled={isLoading} className="w-full">
            افزودن
          </Button>
        </div>
      </form>
      {message ? (
        <p className="mb-4 text-sm text-[var(--color-navy)]">{message}</p>
      ) : null}
      {listLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : users.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">کاربری نیست.</p>
      ) : (
        <div className="space-y-3">
          {users.map((user) => {
            const card: AuthUser = {
              id: String(user.id),
              fullName: user.fullName,
              email: user.email,
              role: user.role,
            };
            return <UserCard key={card.id} user={card} />;
          })}
        </div>
      )}
    </DashboardLayout>
  );
}
