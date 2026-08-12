"use client";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import UserCard from "@components/molecules/UserCard";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { AuthUser } from "@models/index";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { FormEvent, useState } from "react";

const sampleUsers: AuthUser[] = [
  {
    id: "u1",
    fullName: "مدیر نمونه",
    email: "director@institute.local",
    role: "Director",
  },
  {
    id: "u2",
    fullName: "مدرس نمونه",
    email: "teacher@institute.local",
    role: "Teacher",
  },
];

export default function DashboardUsersPage() {
  const { data, refetch } = useGetData<AuthUser[]>({ url: "Users" });
  const [cud, { isLoading }] = useCUDDataMutation();
  const users =
    Array.isArray(data?.data) && data.data.length > 0 ? data.data : sampleUsers;
  const [fullName, setFullName] = useState("");
  const [email, setEmail] = useState("");
  const [role, setRole] = useState("Student");

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    await cud({
      url: "Users",
      method: "POST",
      body: { fullName, email, role },
    });
    setFullName("");
    setEmail("");
    refetch();
  }

  return (
    <DashboardLayout title="کاربران">
      <form
        onSubmit={onSubmit}
        className="mb-6 grid gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4 md:grid-cols-4"
      >
        <Input
          label="نام"
          value={fullName}
          onChange={(e) => setFullName(e.target.value)}
          required
        />
        <Input
          label="ایمیل"
          type="email"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          required
        />
        <label className="flex flex-col gap-1.5 text-sm">
          <span className="font-medium">نقش</span>
          <select
            className="rounded-lg border border-[var(--color-border)] px-3 py-2"
            value={role}
            onChange={(e) => setRole(e.target.value)}
          >
            {["Director", "Staff", "Developer", "Teacher", "Student"].map(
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
      <div className="space-y-3">
        {users.map((user) => (
          <UserCard key={user.id} user={user} />
        ))}
      </div>
    </DashboardLayout>
  );
}
