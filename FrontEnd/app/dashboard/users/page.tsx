"use client";

import { useMemo, useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Av, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, SearchBox, Seg, Switch, Tabs } from "@components/ui/kit";
import { Drawer, useToast } from "@components/ui/overlay";
import { downloadApiFile } from "@lib/download";
import { errorText, type ApiFailure } from "@lib/errors";
import { toLatinDigits } from "@lib/fa";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { canAssignRole, hasStaffAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";

type User = { id: number; email: string; fullName: string; phone?: string | null; role: string; isActive: boolean; mustChangePassword: boolean };
type Form = { id?: number; fullName: string; email: string; phone: string; role: string; password: string; isActive: boolean };
type Status = "all" | "active" | "inactive" | "must";
type ImportResult = {
  created: number;
  updated: number;
  errors: (Pick<ApiFailure, "code" | "args" | "fieldErrors"> & { row: number })[];
};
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
  const { t, locale, roleLabel } = useI18n();
  const toast = useToast();
  const me = useAppSelector((s) => s.auth.user);
  const myRole = useAppSelector((s) => s.auth.role);
  const { data, isLoading, error, refetch } = useApi<User[]>("Users", { id: "users-all" });
  const { run, busy } = useAction();
  const { run: importWorkbook, busy: importing } = useAction();
  const [tab, setTab] = useState("all");
  const [status, setStatus] = useState<Status>("all");
  const [q, setQ] = useState("");
  const [form, setForm] = useState<Form | null>(null);
  const [exporting, setExporting] = useState(false);
  const [importOpen, setImportOpen] = useState(false);
  const [importFile, setImportFile] = useState<File | null>(null);
  const [importResult, setImportResult] = useState<ImportResult | null>(null);

  const users = useMemo(() => data ?? [], [data]);
  const count = (r: string) => users.filter((u) => u.role === r).length;
  const rows = users
    .filter((u) => tab === "all" || u.role === tab)
    .filter((u) => (status === "active" ? u.isActive : status === "inactive" ? !u.isActive : status === "must" ? u.mustChangePassword : true))
    .filter((u) => {
      const term = toLatinDigits(q.trim()).toLowerCase();
      return !term || String(u.id) === term || u.fullName.toLowerCase().includes(term) || u.email.toLowerCase().includes(term) || (u.phone ?? "").includes(term);
    });

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!form) return;
    const phone = toLatinDigits(form.phone.trim()) || null;
    const r = form.id
      ? await run(`Users/${form.id}`, "PUT", { fullName: form.fullName.trim(), phone, role: form.role, isActive: form.isActive, newPassword: form.password.trim() || null }, t("usersAdmin.updated"))
      : await run("Users", "POST", { fullName: form.fullName.trim(), email: form.email.trim(), password: form.password, role: form.role, phone }, t("usersAdmin.created"));
    if (r.ok) {
      setForm(null);
      void refetch();
    }
  }
  async function toggleActive(u: User) {
    if (u.isActive && !window.confirm(t("usersAdmin.confirmDeactivate", { name: u.fullName }))) return;
    const r = await run(`Users/${u.id}`, "PUT", { fullName: u.fullName, phone: u.phone ?? null, role: u.role, isActive: !u.isActive, newPassword: null }, u.isActive ? t("usersAdmin.deactivated") : t("usersAdmin.activated"));
    if (r.ok) void refetch();
  }

  async function exportUsers() {
    setExporting(true);
    const failure = await downloadApiFile("Users/export.xlsx", "users.xlsx");
    setExporting(false);
    if (failure) toast(errorText(failure, locale), true);
  }

  async function submitImport(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    if (!importFile || importing) return;
    const importForm = e.currentTarget;
    const body = new FormData();
    body.append("file", importFile);
    setImportResult(null);
    const result = await importWorkbook<ImportResult>("Users/import", "POST", body);
    if (result.ok && result.data) {
      setImportResult(result.data);
      setImportFile(null);
      importForm.reset();
      if (result.data.created || result.data.updated) void refetch();
    }
  }

  function closeImport() {
    if (importing) return;
    setImportOpen(false);
    setImportFile(null);
    setImportResult(null);
  }

  return (
    <DashShell title={t("usersAdmin.title")}>
      <PageHead
        title={t("usersAdmin.title")}
        sub={t("usersAdmin.sub")}
        actions={
          <>
            {hasStaffAccess(myRole) && (
              <button type="button" className="btn sec" disabled={exporting} onClick={() => void exportUsers()}>
                <Icon name="download" size="s" />
                {exporting ? t("usersAdmin.exporting") : t("usersAdmin.exportAll")}
              </button>
            )}
            <button type="button" className="btn sec" onClick={() => setImportOpen(true)}>
              <Icon name="upload" size="s" />
              {t("usersAdmin.importExcel")}
            </button>
            <button type="button" className="btn pri" onClick={() => setForm({ fullName: "", email: "", phone: "", role: tab !== "all" && canAssignRole(myRole, tab) ? tab : "Student", password: genPassword(), isActive: true })}>
              <Icon name="plus" size="s" />
              {t("usersAdmin.new")}
            </button>
          </>
        }
      />
      {isLoading ? (
        <LoadingCards n={3} />
      ) : error ? (
        <ErrorNote text={error} onRetry={() => void refetch()} />
      ) : (
        <>
          <Tabs<string>
            items={[{ value: "all", label: t("usersAdmin.all"), count: users.length }, ...ROLES.map((r) => ({ value: r, label: roleLabel(r), count: count(r) })), ...(count("Developer") ? [{ value: "Developer", label: roleLabel("Developer"), count: count("Developer") }] : [])]}
            value={tab}
            onChange={setTab}
            label={t("usersAdmin.role")}
          />
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder={t("usersAdmin.search")} className="search" />
            <label className="inpw" style={{ maxWidth: 240 }}>
              <span className="sr-only">{t("usersAdmin.status")}</span>
              <select className="inp" value={status} onChange={(e) => setStatus(e.target.value as Status)}>
                <option value="all">{t("usersAdmin.allStatuses")}</option>
                <option value="active">{t("usersAdmin.active")}</option>
                <option value="inactive">{t("usersAdmin.inactive")}</option>
                <option value="must">{t("usersAdmin.mustChange")}</option>
              </select>
            </label>
          </div>
          <DataTable
            rows={rows} resetKey={JSON.stringify([tab, status, q])}
            rowKey={(u) => u.id}
            empty={<Empty icon="users" title={t("usersAdmin.emptyT")} />}
            columns={[
              { header: t("usersAdmin.colId"), cell: (u) => <span className="tabular-nums ltr">{u.id}</span> },
              {
                header: t("usersAdmin.colUser"),
                cell: (u) => (
                  <span className="flex items-center gap-2" style={{ minWidth: 0 }}>
                    <Av name={u.fullName} size="s" />
                    <span className="flex flex-col" style={{ gap: 0, minWidth: 0, flex: 1, overflow: "hidden" }}>
                      <b className="sm" style={{ overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" }}>{u.fullName}</b>
                      <span className="xs mut ltr" style={{ textAlign: "start", overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap", display: "block" }}>{u.email}</span>
                    </span>
                  </span>
                ),
              },
              { header: t("usersAdmin.role"), cell: (u) => <Pill tone={ROLE_TONE[u.role] ?? ""}>{roleLabel(u.role) || u.role}</Pill> },
              { header: t("usersAdmin.colPhone"), cell: (u) => <span className="tabular-nums ltr">{u.phone || "—"}</span> },
              {
                header: t("usersAdmin.status"),
                cell: (u) =>
                  !u.isActive ? (
                    <Pill tone="out">{t("usersAdmin.inactive")}</Pill>
                  ) : u.mustChangePassword ? (
                    <Pill tone="warn">{t("usersAdmin.mustChange")}</Pill>
                  ) : (
                    <Pill tone="ok" dot>
                      {t("usersAdmin.active")}
                    </Pill>
                  ),
              },
              {
                header: "",
                end: true,
                cell: (u) =>
                  !canAssignRole(myRole, u.role) ? null : (
                    <span className="flex items-center gap-1" style={{ justifyContent: "flex-end" }}>
                      <button type="button" className="btn ghost xs" onClick={() => setForm({ id: u.id, fullName: u.fullName, email: u.email, phone: u.phone ?? "", role: u.role, password: "", isActive: u.isActive })}>
                        {t("usersAdmin.edit")}
                      </button>
                      {Number(me?.id) !== u.id ? (
                        <button type="button" className="btn ghost xs" style={u.isActive ? { color: "var(--bad)" } : undefined} disabled={busy} onClick={() => void toggleActive(u)}>
                          {u.isActive ? t("usersAdmin.inactive") : t("usersAdmin.activate")}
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
        open={importOpen}
        onClose={closeImport}
        title={t("usersAdmin.importExcel")}
        footer={
          <button type="submit" form="users-import" className="btn pri flex-1" disabled={importing || !importFile}>
            {importing ? t("usersAdmin.importing") : t("usersAdmin.importExcel")}
          </button>
        }
      >
        {importOpen && (
          <form id="users-import" className="flex flex-col gap-4" onSubmit={(e) => void submitImport(e)}>
            <p className="sm mut">{t("usersAdmin.importHint")}</p>
            <a className="btn sec self-start" href="/users-import-template.xlsx" download>
              {t("usersAdmin.downloadTemplate")}
            </a>
            <Field label={t("usersAdmin.importFile")} hint={t("usersAdmin.importLimit")}>
              <input
                className="inp"
                name="file"
                type="file"
                accept=".xlsx"
                disabled={importing}
                required
                onChange={(e) => setImportFile(e.target.files?.[0] ?? null)}
              />
            </Field>
            {importResult && (
              <div role="status" className="flex flex-col gap-2 sm">
                <b>{t("usersAdmin.importSummary", {
                  created: importResult.created,
                  updated: importResult.updated,
                  failed: importResult.errors.length,
                })}</b>
                {importResult.errors.length > 0 && (
                  <>
                    <p className="mut">{t("usersAdmin.importRetry")}</p>
                    <ul className="list-disc ps-5">
                      {importResult.errors.map(({ row, ...failure }) => (
                        <li key={row}>{t("usersAdmin.importRow", {
                          row,
                          error: errorText({ kind: "server", status: 400, ...failure }, locale),
                        })}</li>
                      ))}
                    </ul>
                  </>
                )}
              </div>
            )}
          </form>
        )}
      </Drawer>

      <Drawer
        open={form !== null}
        onClose={() => setForm(null)}
        title={form?.id ? t("usersAdmin.editTitle") : t("usersAdmin.new")}
        footer={
          <>
            <button type="button" className="btn sec min-w-0 flex-1" onClick={() => setForm(null)}>
              {t("common.cancel")}
            </button>
            <button type="submit" form="user-form" className="btn pri min-w-0 flex-1" disabled={busy}>
              {form?.id ? t("common.save") : t("usersAdmin.createUser")}
            </button>
          </>
        }
      >
        {form ? (
          <form id="user-form" className="flex flex-col gap-4" onSubmit={(e) => void save(e)}>
            <Field label={t("usersAdmin.fullName")}>
              <input className="inp" value={form.fullName} onChange={(e) => setForm({ ...form, fullName: e.target.value })} maxLength={150} required autoFocus />
            </Field>
            <div className="fgrid">
              <Field label={t("usersAdmin.email")} hint={form.id ? t("usersAdmin.emailLocked") : undefined}>
                <input className="inp ltr" type="email" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} required disabled={Boolean(form.id)} placeholder="name@example.com" />
              </Field>
              <Field label={t("usersAdmin.phone")} optional>
                <input className="inp ltr" type="tel" value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} placeholder="09…" maxLength={20} />
              </Field>
            </div>
            <div className="flex flex-col gap-2">
              <span className="lbl">{t("usersAdmin.role")}</span>
              <Seg<string>
                items={ROLES.filter((r) => canAssignRole(myRole, r)).map((r) => ({ value: r, label: roleLabel(r) }))}
                value={form.role}
                onChange={(v) => setForm({ ...form, role: v })}
                label={t("usersAdmin.role")}
                stretch
              />
            </div>
            <label className="fld">
              <span className="lbl">{form.id ? t("usersAdmin.newPassword") : t("usersAdmin.initialPassword")}</span>
              <span className="inp-act">
                <span className="inpw">
                  <Icon name="key" size="s" />
                  <input className="inp ltr" value={form.password} onChange={(e) => setForm({ ...form, password: e.target.value })} minLength={form.id && !form.password ? 0 : 8} required={!form.id} autoComplete="new-password" />
                </span>
                <button type="button" className="btn sec" onClick={() => setForm({ ...form, password: genPassword() })}>
                  {t("usersAdmin.makePassword")}
                </button>
              </span>
              <span className="hint">{t("usersAdmin.passwordHint")}</span>
            </label>
            {form.id ? (
              <div className="flex items-center gap-3 justify-between sm m6">
                <span>{t("usersAdmin.isActive")}</span>
                <Switch on={form.isActive} onChange={(v) => setForm({ ...form, isActive: v })} label={t("usersAdmin.activeSwitch")} disabled={Number(me?.id) === form.id} />
              </div>
            ) : null}
          </form>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
