"use client";

import { useMemo, useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Av, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, SearchBox, Seg, Switch, Tabs } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { ROLE_FA, toLatinDigits } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import { canAssignRole } from "@lib/utils";
import { useAppSelector } from "@store/index";

type User = { id: number; email: string; fullName: string; phone?: string | null; role: string; isActive: boolean; mustChangePassword: boolean };
type Form = { id?: number; fullName: string; email: string; phone: string; role: string; password: string; isActive: boolean };
type Status = "all" | "active" | "inactive" | "must";
const ROLES = ["Student", "Teacher", "Staff", "Director"] as const;
const ROLE_TONE: Record<string, "" | "teal" | "navy" | "warn"> = { Student: "", Teacher: "teal", Staff: "navy", Director: "warn", Developer: "navy" };

function genPassword() {
  const alpha = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ";
  const digits = "23456789";
  const pick = (s: string, n: number) => Array.from(crypto.getRandomValues(new Uint32Array(n)), (v) => s[v % s.length]).join("");
  return `Tobe-${pick(alpha + digits, 4)}-${pick(digits, 2)}${pick(alpha, 2)}`;
}

/** Accounts for every role: create (with an initial password), edit, deactivate. */
export default function UsersPage() {
  const me = useAppSelector((s) => s.auth.user);
  const myRole = useAppSelector((s) => s.auth.role);
  const { data, isLoading, error, refetch } = useApi<User[]>("Users", { id: "users-all" });
  const { run, busy } = useAction();
  const [tab, setTab] = useState("all");
  const [status, setStatus] = useState<Status>("all");
  const [q, setQ] = useState("");
  const [form, setForm] = useState<Form | null>(null);

  const users = useMemo(() => data ?? [], [data]);
  const count = (r: string) => users.filter((u) => u.role === r).length;
  const rows = users
    .filter((u) => tab === "all" || u.role === tab)
    .filter((u) => (status === "active" ? u.isActive : status === "inactive" ? !u.isActive : status === "must" ? u.mustChangePassword : true))
    .filter((u) => {
      const t = toLatinDigits(q.trim()).toLowerCase();
      return !t || u.fullName.toLowerCase().includes(t) || u.email.toLowerCase().includes(t) || (u.phone ?? "").includes(t);
    })
    .sort((a, b) => a.fullName.localeCompare(b.fullName));

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!form) return;
    const phone = toLatinDigits(form.phone.trim()) || null;
    const r = form.id
      ? await run(`Users/${form.id}`, "PUT", { fullName: form.fullName.trim(), phone, role: form.role, isActive: form.isActive, newPassword: form.password.trim() || null }, "کاربر به‌روز شد")
      : await run("Users", "POST", { fullName: form.fullName.trim(), email: form.email.trim(), password: form.password, role: form.role, phone }, "کاربر ساخته شد");
    if (r.ok) {
      setForm(null);
      void refetch();
    }
  }
  async function toggleActive(u: User) {
    if (u.isActive && !window.confirm(`حساب ${u.fullName} غیرفعال شود؟ دیگر نمی‌تواند وارد شود.`)) return;
    const r = await run(`Users/${u.id}`, "PUT", { fullName: u.fullName, phone: u.phone ?? null, role: u.role, isActive: !u.isActive, newPassword: null }, u.isActive ? "حساب غیرفعال شد" : "حساب فعال شد");
    if (r.ok) void refetch();
  }

  return (
    <DashShell title="کاربران">
      <PageHead
        title="کاربران"
        sub="حساب‌های زبان‌آموز، استاد و کارمند"
        actions={
          <button type="button" className="btn pri" onClick={() => setForm({ fullName: "", email: "", phone: "", role: tab !== "all" && canAssignRole(myRole, tab) ? tab : "Student", password: genPassword(), isActive: true })}>
            <Icon name="plus" size="s" />
            کاربر تازه
          </button>
        }
      />
      {isLoading ? (
        <LoadingCards n={3} />
      ) : error ? (
        <ErrorNote onRetry={() => void refetch()} />
      ) : (
        <>
          <Tabs<string>
            items={[{ value: "all", label: "همه", count: users.length }, ...ROLES.map((r) => ({ value: r, label: ROLE_FA[r] ?? r, count: count(r) })), ...(count("Developer") ? [{ value: "Developer", label: ROLE_FA.Developer ?? "توسعه‌دهنده", count: count("Developer") }] : [])]}
            value={tab}
            onChange={setTab}
            label="نقش"
          />
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder="نام، ایمیل یا تلفن" className="search" />
            <label className="inpw" style={{ maxWidth: 240 }}>
              <span className="sr">وضعیت</span>
              <select className="inp" value={status} onChange={(e) => setStatus(e.target.value as Status)}>
                <option value="all">همهٔ وضعیت‌ها</option>
                <option value="active">فعال</option>
                <option value="inactive">غیرفعال</option>
                <option value="must">باید رمز را عوض کند</option>
              </select>
            </label>
          </div>
          <DataTable
            rows={rows}
            rowKey={(u) => u.id}
            empty={<Empty icon="users" title="کاربری پیدا نشد" />}
            columns={[
              {
                header: "کاربر",
                cell: (u) => (
                  <span className="row gap-s">
                    <Av name={u.fullName} size="s" />
                    <span className="col" style={{ gap: 0, minWidth: 0 }}>
                      <b className="sm">{u.fullName}</b>
                      <span className="xs mut ltr" style={{ textAlign: "start" }}>{u.email}</span>
                    </span>
                  </span>
                ),
              },
              { header: "نقش", cell: (u) => <Pill tone={ROLE_TONE[u.role] ?? ""}>{ROLE_FA[u.role] ?? u.role}</Pill> },
              { header: "تلفن", cell: (u) => <span className="num ltr">{u.phone || "—"}</span> },
              {
                header: "وضعیت",
                cell: (u) =>
                  !u.isActive ? (
                    <Pill tone="out">غیرفعال</Pill>
                  ) : u.mustChangePassword ? (
                    <Pill tone="warn">باید رمز را عوض کند</Pill>
                  ) : (
                    <Pill tone="ok" dot>
                      فعال
                    </Pill>
                  ),
              },
              {
                header: "",
                end: true,
                cell: (u) =>
                  // The server refuses these for accounts above the caller's role.
                  !canAssignRole(myRole, u.role) ? null : (
                    <span className="row gap-xs" style={{ justifyContent: "flex-end" }}>
                      <button type="button" className="btn ghost xs" onClick={() => setForm({ id: u.id, fullName: u.fullName, email: u.email, phone: u.phone ?? "", role: u.role, password: "", isActive: u.isActive })}>
                        ویرایش
                      </button>
                      {Number(me?.id) !== u.id ? (
                        <button type="button" className="btn ghost xs" style={u.isActive ? { color: "var(--bad)" } : undefined} disabled={busy} onClick={() => void toggleActive(u)}>
                          {u.isActive ? "غیرفعال" : "فعال‌سازی"}
                        </button>
                      ) : null}
                    </span>
                  ),
              },
            ]}
          />
        </>
      )}

      <Drawer
        open={form !== null}
        onClose={() => setForm(null)}
        title={form?.id ? "ویرایش کاربر" : "کاربر تازه"}
        footer={
          <>
            <button type="button" className="btn sec grow" onClick={() => setForm(null)}>
              انصراف
            </button>
            <button type="submit" form="user-form" className="btn pri grow" disabled={busy}>
              {form?.id ? "ذخیره" : "ساخت کاربر"}
            </button>
          </>
        }
      >
        {form ? (
          <form id="user-form" className="col gap-m" onSubmit={(e) => void save(e)}>
            <Field label="نام و نام خانوادگی">
              <input className="inp" value={form.fullName} onChange={(e) => setForm({ ...form, fullName: e.target.value })} maxLength={150} required autoFocus />
            </Field>
            <div className="fgrid">
              <Field label="ایمیل" hint={form.id ? "ایمیل قابل تغییر نیست" : undefined}>
                <input className="inp ltr" type="email" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} required disabled={Boolean(form.id)} placeholder="name@example.com" />
              </Field>
              <Field label="تلفن" optional>
                <input className="inp ltr" type="tel" value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} placeholder="09…" maxLength={20} />
              </Field>
            </div>
            <div className="col gap-s">
              <span className="lbl">نقش</span>
              <Seg<string>
                items={ROLES.filter((r) => canAssignRole(myRole, r)).map((r) => ({ value: r, label: ROLE_FA[r] ?? r }))}
                value={form.role}
                onChange={(v) => setForm({ ...form, role: v })}
                label="نقش"
                stretch
              />
            </div>
            <label className="fld">
              <span className="lbl">{form.id ? "رمز تازه (اختیاری)" : "رمز اولیه"}</span>
              <span className="inp-act">
                <span className="inpw">
                  <Icon name="key" size="s" />
                  <input className="inp ltr" value={form.password} onChange={(e) => setForm({ ...form, password: e.target.value })} minLength={form.id && !form.password ? 0 : 8} required={!form.id} autoComplete="new-password" />
                </span>
                <button type="button" className="btn sec" onClick={() => setForm({ ...form, password: genPassword() })}>
                  ساخت رمز
                </button>
              </span>
              <span className="hint">حداقل ۸ نویسه. کاربر در اولین ورود باید رمز را عوض کند؛ رمز را از راه امن به او بدهید.</span>
            </label>
            {form.id ? (
              <div className="row between sm m6">
                <span>حساب فعال است</span>
                <Switch on={form.isActive} onChange={(v) => setForm({ ...form, isActive: v })} label="فعال بودن حساب" disabled={Number(me?.id) === form.id} />
              </div>
            ) : null}
          </form>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
