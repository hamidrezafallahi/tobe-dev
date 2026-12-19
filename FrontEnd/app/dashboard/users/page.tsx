"use client";

import { useMemo, useState, type FormEvent } from "react";

import PhoneCountrySelect from "@components/site/PhoneCountrySelect";
import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Av, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, SearchBox, Seg, Switch, Tabs } from "@components/ui/kit";
import { Drawer, useToast } from "@components/ui/overlay";
import { identityRequest, leaveChangedSession } from "@lib/identityClient";
import { downloadApiFile } from "@lib/download";
import { errorText, type ApiFailure } from "@lib/errors";
import { userPhoneInput, toLatinDigits } from "@lib/fa";
import { useI18n } from "@lib/i18n/useI18n";
import { isIranianNationalCode, isForeignUsername, normalizeLoginName } from "@lib/loginName";
import { useAction, useApi } from "@lib/useApi";
import { canAssignRole, hasDirectorAccess, hasStaffAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";

type User = { id: number; email: string; fullName: string; firstName: string; lastName: string; phone?: string | null; role: string; isActive: boolean; mustChangePassword: boolean; isDeleted?: boolean; deletedAt?: string | null };
type Form = { id?: number; firstName: string; lastName: string; phoneCountryCode?: string; email: string; phone: string; role: string; password: string; isActive: boolean; isForeignNational?: boolean; username?: string; identityEnabled?: boolean; originalUsername?: string | null; originalNationality?: boolean | null };
type Status = "all" | "active" | "inactive" | "must" | "deleted";
type DeletedPage = { items: User[]; total: number; page: number; take: number };
type SensitiveAction = { user: User; type: "permanent" };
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
  const [deletedPage, setDeletedPage] = useState(1);
  const [sensitive, setSensitive] = useState<SensitiveAction | null>(null);
  const [secretBusy, setSecretBusy] = useState(false);
  const [secretError, setSecretError] = useState("");
  const deleted = useApi<DeletedPage>(status === "deleted" ? `Users/lifecycle?state=deleted&page=${deletedPage}&take=50` : null, { fresh: true });
  const deletedData = deleted.currentData;
  const visibleLoading = status === "deleted" ? deleted.isLoading || (deleted.isFetching && !deletedData) : isLoading;
  const visibleError = status === "deleted" ? deleted.error : error;
  const [form, setForm] = useState<Form | null>(null);
  const [exporting, setExporting] = useState(false);
  const [importOpen, setImportOpen] = useState(false);
  const [importFile, setImportFile] = useState<File | null>(null);
  const [importResult, setImportResult] = useState<ImportResult | null>(null);

  const users = useMemo(() => data ?? [], [data]);
  const editingUser = form?.id ? users.find((u) => u.id === form.id) : undefined;
  const canResetPassword = Boolean(editingUser && !editingUser.isDeleted && Number(me?.id) !== editingUser.id && canAssignRole(myRole, editingUser.role));
  const count = (r: string) => users.filter((u) => u.role === r).length;
  const rows = (status === "deleted" ? deletedData?.items ?? [] : users)
    .filter((u) => tab === "all" || u.role === tab)
    .filter((u) => (status === "active" ? u.isActive : status === "inactive" ? !u.isActive : status === "must" ? u.mustChangePassword : true))
    .filter((u) => {
      const term = toLatinDigits(q.trim()).toLowerCase();
      return !term || String(u.id) === term || u.fullName.toLowerCase().includes(term) || u.email.toLowerCase().includes(term) || (u.phone ?? "").includes(term);
    });

  async function openEdit(u: User) {
    if (secretBusy || !canAssignRole(myRole, u.role)) return;
    setSecretBusy(true);
    try {
      const r = await identityRequest<{ isForeignNational: boolean | null; username: string | null }>(`Users/${u.id}/login-identity`, locale);
      if (!r.ok || !r.data) {
        toast(r.ok ? t("identityAdmin.identityReadFailed") : r.error, true);
        return;
      }
      setForm({ id:u.id, firstName:u.firstName, lastName:u.lastName, phoneCountryCode:"IR", email:u.email, phone:userPhoneInput(u.phone??""), role:u.role, password:"", isActive:u.isActive,
        identityEnabled: r.data.isForeignNational !== null,
        isForeignNational: r.data.isForeignNational ?? false, username:r.data.username ?? "",
        originalUsername:r.data.username, originalNationality:r.data.isForeignNational });
    } finally { setSecretBusy(false); }
  }

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!form) return;
    if(secretBusy) return;
    const phone = toLatinDigits(form.phone).trim();
    if ((!form.id || form.identityEnabled) && (form.username ?? "").trim() && !(form.isForeignNational
      ? isForeignUsername(form.username ?? "") : isIranianNationalCode(form.username ?? ""))) {
      toast(t(form.isForeignNational ? "identityAdmin.usernameInvalid" : "identityAdmin.nationalCodeInvalid"), true);
      return;
    }
    if (!phone) {
      toast(t("registration.invalidPhone"), true);
      return;
    }
    if (form.password && (form.password.trim().length === 0 || form.password.length < 8 || form.password.length > 256)) {
      toast(t("identityAdmin.resetPasswordInvalid"), true);
      return;
    }
    setSecretBusy(true);
    try {
      const self = form.id === Number(me?.id);
      const emailChanged = Boolean(editingUser && form.email.trim().toLowerCase() !== editingUser.email.trim().toLowerCase());
      const phoneChanged = Boolean(editingUser && form.phone !== userPhoneInput(editingUser.phone ?? ""));
      const username = normalizeLoginName(form.username ?? "") || null;
      const loginIdentityChanged = Boolean(form.id && form.identityEnabled &&
        (username !== form.originalUsername || (form.isForeignNational ?? false) !== form.originalNationality));
      const body = form.id
        ? { firstName:form.firstName.trim(),lastName:form.lastName.trim(),phoneCountryCode:form.phoneCountryCode ?? "IR", ...(emailChanged ? { email:form.email.trim() } : {}),
            ...(phoneChanged ? { phone } : {}),
            ...(loginIdentityChanged ? { username, isForeignNational: form.isForeignNational ?? false } : {}),
            ...(self ? {} : {role:form.role,isActive:form.isActive,
            ...(form.password ? { newPassword:form.password } : {})}) }
        : { firstName:form.firstName.trim(),lastName:form.lastName.trim(),phoneCountryCode:form.phoneCountryCode ?? "IR",email:form.email.trim(),password:form.password,role:form.role,phone,
            isForeignNational: form.isForeignNational ?? false, username: normalizeLoginName(form.username ?? "") || null };
      const r=await identityRequest(form.id ? `Users/${form.id}` : "Users",locale,body,form.id?"PUT":"POST");
      if(r.ok) {
        toast(form.id?t("usersAdmin.updated"):t("usersAdmin.created"));
        setForm(null);
        if (self && (emailChanged || phoneChanged || loginIdentityChanged)) { await leaveChangedSession(); return; }
        void refetch();
      }
      else toast(r.error,true);
    } finally { setSecretBusy(false); }
  }
  async function toggleActive(u: User) {
    if (u.isActive && !window.confirm(t("usersAdmin.confirmDeactivate", { name: u.fullName }))) return;
    const r = await run(`Users/lifecycle/${u.id}/${u.isActive ? "deactivate" : "activate"}`, "POST", {}, u.isActive ? t("usersAdmin.deactivated") : t("usersAdmin.activated"));
    if (r.ok) void refetch();
  }

  async function softDelete(u: User) {
    if(!window.confirm(t("identityAdmin.confirmDelete",{name:u.fullName}))) return;
    const r=await run(`Users/${u.id}`,"DELETE",undefined,t("identityAdmin.deletedOk"));
    if(r.ok) void refetch();
  }
  async function restore(u: User) {
    if(!window.confirm(t("identityAdmin.confirmRestore",{name:u.fullName}))) return;
    const r=await run(`Users/lifecycle/${u.id}/restore`,"POST",{},t("identityAdmin.restored"));
    if(r.ok) { void refetch(); if(deletedData?.items.length===1 && deletedPage>1) setDeletedPage(p=>p-1); else void deleted.refetch(); }
  }
  function openSensitive(u: User, type: SensitiveAction["type"]) {
    setSecretError("");
    setSensitive({user:u,type});
  }
  function closeSensitive() {
    if (secretBusy) return;
    setSensitive(null);setSecretError("");
  }
  async function submitSensitive(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    if(!sensitive || secretBusy) return;
    const fields=new FormData(e.currentTarget);
    setSecretError("");setSecretBusy(true);
    try {
      const r=await identityRequest(`Users/lifecycle/${sensitive.user.id}/hard-delete`,
        locale,{confirmed:fields.get("confirmed")==="on",currentPassword:String(fields.get("currentPassword")??"")});
      if(!r.ok) {
        setSecretError(r.status===503?t("identityAdmin.permanentUnavailable"):r.error);
        return;
      }
      toast(t("identityAdmin.permanentOk"));
      setSensitive(null);
      if(deletedData?.items.length===1 && deletedPage>1) setDeletedPage(p=>p-1); else void deleted.refetch();
      void refetch();
    } finally {setSecretBusy(false);}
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
            <button type="button" className="btn pri" onClick={() => setForm({ firstName: "", lastName: "", phoneCountryCode: "IR", email: "", phone: "", isForeignNational: false, username: "", role: tab !== "all" && canAssignRole(myRole, tab) ? tab : "Student", password: genPassword(), isActive: true })}>
              <Icon name="plus" size="s" />
              {t("usersAdmin.new")}
            </button>
          </>
        }
      />
          {status !== "deleted" && <Tabs<string>
            items={[{ value: "all", label: t("usersAdmin.all"), count: users.length }, ...ROLES.map((r) => ({ value: r, label: roleLabel(r), count: count(r) })), ...(count("Developer") ? [{ value: "Developer", label: roleLabel("Developer"), count: count("Developer") }] : [])]}
            value={tab}
            onChange={setTab}
            label={t("usersAdmin.role")}
          />}
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder={t(status === "deleted" ? "identityAdmin.searchPage" : "usersAdmin.search")} className="search" />
            <label className="inpw" style={{ maxWidth: 240 }}>
              <span className="sr-only">{t("usersAdmin.status")}</span>
              <select className="inp" value={status} onChange={(e) => { setStatus(e.target.value as Status); setDeletedPage(1); setTab("all"); setQ(""); }}>
                <option value="all">{t("usersAdmin.allStatuses")}</option>
                <option value="active">{t("usersAdmin.active")}</option>
                <option value="inactive">{t("usersAdmin.inactive")}</option>
                <option value="must">{t("usersAdmin.mustChange")}</option>
                <option value="deleted">{t("identityAdmin.deleted")}</option>
              </select>
            </label>
          </div>
      {visibleLoading ? (
        <LoadingCards n={3} />
      ) : visibleError ? (
        <ErrorNote text={visibleError} onRetry={() => void (status === "deleted" ? deleted.refetch() : refetch())} />
      ) : (
        <>
          <DataTable
            rows={rows} resetKey={JSON.stringify([tab, status, q, deletedPage])}
            rowKey={(u) => u.id}
            empty={<Empty icon="users" title={t("usersAdmin.emptyT")} />}
            columns={[
              {
                header: t("usersAdmin.colUser"),
                cell: (u) => (
                  <span className="flex items-center gap-2" style={{ minWidth: 0 }}>
                    <Av name={u.fullName} size="s" />
                    <span className="flex flex-col" style={{ gap: 0, minWidth: 0, flex: 1, overflow: "hidden" }}>
                      <b className="sm" style={{ overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" }}><bdi>{u.fullName}</bdi> <bdi dir="ltr">#{u.id}</bdi></b>
                      <span className="xs mut ltr" style={{ textAlign: "start", overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap", display: "block" }}>{u.email}</span>
                    </span>
                  </span>
                ),
              },
              { header: t("usersAdmin.colId"), cell: (u) => <span className="tabular-nums ltr">{u.id}</span> },
              { header: t("usersAdmin.role"), cell: (u) => <Pill tone={ROLE_TONE[u.role] ?? ""}>{roleLabel(u.role) || u.role}</Pill> },
              { header: t("usersAdmin.colPhone"), cell: (u) => <span className="tabular-nums ltr">{u.phone || "—"}</span> },
              {
                header: t("usersAdmin.status"),
                cell: (u) =>
                  u.isDeleted || status === "deleted" ? (
                    <Pill tone="out">{t("identityAdmin.deleted")}</Pill>
                  ) : !u.isActive ? (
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
                  !canAssignRole(myRole,u.role) ? null : status==="deleted" ? (
                    <div className="flex flex-wrap items-center justify-end gap-2">
                      <button type="button" className="btn sec sm" disabled={busy || secretBusy} onClick={()=>void restore(u)}>{t("identityAdmin.restore")}</button>
                      {hasDirectorAccess(myRole) && Number(me?.id)!==u.id && (
                        <button type="button" className="btn bad-o sm" disabled={busy || secretBusy} onClick={()=>openSensitive(u,"permanent")}>{t("identityAdmin.permanent")}</button>
                      )}
                    </div>
                  ) : (
                    <div className="flex flex-wrap items-center justify-end gap-2">
                      <button type="button" className="btn ghost sm" disabled={busy || secretBusy} onClick={()=>void openEdit(u)}>{t("usersAdmin.edit")}</button>
                      {Number(me?.id)!==u.id && <>
                        <button type="button" className="btn ghost sm" style={u.isActive?{color:"var(--bad)"}:undefined} disabled={busy || secretBusy} onClick={()=>void toggleActive(u)}>{u.isActive?t("usersAdmin.inactive"):t("usersAdmin.activate")}</button>
                        <button type="button" className="btn bad-o sm ic" disabled={busy || secretBusy} onClick={()=>void softDelete(u)} aria-label={t("identityAdmin.softDelete")} title={t("identityAdmin.softDelete")}><Icon name="trash" size="s" /></button>
                      </>}
                    </div>
                  ),
              },
            ]}
          />
          {status==="deleted" && deletedData && (
            <div className="flex flex-wrap items-center justify-between gap-2 sm">
              <span className="mut" role="status">{t("identityAdmin.page",{page:deletedPage,pages:Math.max(1,Math.ceil(deletedData.total/50)),total:deletedData.total})}</span>
              <div className="flex gap-2">
                <button type="button" className="btn sec sm" disabled={deletedPage<=1 || deleted.isFetching} onClick={()=>setDeletedPage(p=>p-1)}>{t("identityAdmin.previous")}</button>
                <button type="button" className="btn sec sm" disabled={deletedPage*50>=deletedData.total || deleted.isFetching} onClick={()=>setDeletedPage(p=>p+1)}>{t("identityAdmin.next")}</button>
              </div>
            </div>
          )}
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
            <p className="note navy sm">{t("identityAdmin.importIdentity")}</p>
            <button type="button" className="btn sec self-start" onClick={async () => {
              const failure = await downloadApiFile("Users/template.xlsx", "users-import-template.xlsx");
              if (failure) toast(errorText(failure), true);
            }}>
              {t("usersAdmin.downloadTemplate")}
            </button>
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
        open={form !== null && sensitive === null}
        onClose={() => { if(!secretBusy) setForm(null); }}
        title={form?.id ? t("usersAdmin.editTitle") : t("usersAdmin.new")}
        sub={editingUser ? `${editingUser.fullName} (#${editingUser.id})` : undefined}
        footer={
          <>
            <button type="button" className="btn sec min-w-0 flex-1" disabled={secretBusy} onClick={() => setForm(null)}>
              {t("common.cancel")}
            </button>
            <button type="submit" form="user-form" className="btn pri min-w-0 flex-1" disabled={busy || secretBusy}>
              {form?.id ? t("common.save") : t("usersAdmin.createUser")}
            </button>
          </>
        }
      >
        {form ? (
          <form method="post" id="user-form" className="flex flex-col gap-4" onSubmit={(e) => void save(e)}>
            <Field label={t("registration.firstName")}>
              <input className="inp" value={form.firstName} onChange={e => setForm({ ...form, firstName: e.target.value })} maxLength={100} required autoFocus autoComplete="given-name" />
            </Field>
            <Field label={t("registration.lastName")}>
              <input className="inp" value={form.lastName} onChange={e => setForm({ ...form, lastName: e.target.value })} maxLength={100} required autoComplete="family-name" />
            </Field>
            {form.id && form.originalNationality == null && <label className="flex items-center gap-2 sm">
              <input type="checkbox" checked={form.identityEnabled ?? false}
                onChange={e => setForm({ ...form, identityEnabled:e.target.checked, username:"", isForeignNational:false })} />
              {t("identityAdmin.completeIdentity")}
            </label>}
            {(!form.id || form.identityEnabled) && <>
              <label className="flex items-center gap-2 sm">
                <input type="checkbox" checked={form.isForeignNational ?? false}
                  onChange={e => setForm({ ...form, isForeignNational: e.target.checked, username: "" })} />
                {t("identityAdmin.foreignNational")}
              </label>
              <Field optional label={t(form.isForeignNational ? "identityAdmin.username" : "identityAdmin.nationalCode")}
                hint={t(form.isForeignNational ? "identityAdmin.usernameHint" : "identityAdmin.nationalCodeHint")}>
                <input className="inp ltr" dir="ltr" type="text" autoComplete="off" spellCheck={false}
                  inputMode={form.isForeignNational ? "text" : "numeric"}
                  maxLength={form.isForeignNational ? 64 : 10} value={form.username ?? ""}
                  aria-invalid={Boolean(form.username) && !(form.isForeignNational ? isForeignUsername(form.username ?? "") : isIranianNationalCode(form.username ?? ""))}
                  onChange={e => setForm({ ...form, username: toLatinDigits(e.target.value) })} />
              </Field>
            </>}
            <div className="fgrid">
              <Field label={t("usersAdmin.email")} optional>
                <input className="inp ltr" type="email" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} maxLength={256} placeholder="name@example.com" />
              </Field>
              <Field label={t("usersAdmin.phone")} hint={t("usersAdmin.mobileHint")}>
                <PhoneCountrySelect value={form.phoneCountryCode ?? "IR"} onChange={phoneCountryCode => setForm({ ...form, phoneCountryCode })} />
                <input className="inp ltr" dir="ltr" type="tel" inputMode="tel" autoComplete="tel" value={form.phone} onChange={(e) => setForm({ ...form, phone: toLatinDigits(e.target.value) })} placeholder="+98 912 *** ****" maxLength={128} required />
              </Field>
            </div>
            {Number(me?.id)!==form.id && <div className="flex flex-col gap-2">
              <span className="lbl">{t("usersAdmin.role")}</span>
              <Seg<string>
                items={ROLES.filter((r) => canAssignRole(myRole, r)).map((r) => ({ value: r, label: roleLabel(r) }))}
                value={form.role}
                onChange={(v) => { if(Number(me?.id)!==form.id) setForm({ ...form, role: v }); }}
                label={t("usersAdmin.role")}
                stretch
              />
            </div>}
            {(!form.id || canResetPassword) && <label className="fld">
              <span className="lbl">{t(form.id ? "usersAdmin.newPassword" : "usersAdmin.initialPassword")}</span>
              <span className="inp-act">
                <span className="inpw">
                  <Icon name="key" size="s" />
                  <input className="inp ltr" value={form.password} onChange={(e) => setForm({ ...form, password: e.target.value })} minLength={8} maxLength={256} required={!form.id} autoComplete="new-password" />
                </span>
                <button type="button" className="btn sec" onClick={() => setForm({ ...form, password: genPassword() })}>
                  {t("usersAdmin.makePassword")}
                </button>
              </span>
              <span className="hint">{t(form.id ? "identityAdmin.resetPasswordRules" : "usersAdmin.passwordHint")}</span>
            </label>}
            {form.id ? (
              <div className="flex items-center gap-3 justify-between sm m6">
                <span>{t("usersAdmin.isActive")}</span>
                <Switch on={form.isActive} onChange={(v) => setForm({ ...form, isActive: v })} label={t("usersAdmin.activeSwitch")} disabled={Number(me?.id) === form.id} />
              </div>
            ) : null}
          </form>
        ) : null}
      </Drawer>
      <Drawer open={sensitive!==null} onClose={closeSensitive}
        title={t("identityAdmin.permanent")} sub={sensitive?.user.fullName}
        footer={<>
          <button type="button" className="btn sec min-w-0 flex-1" disabled={secretBusy} onClick={closeSensitive}>{t("common.cancel")}</button>
          <button type="submit" form="sensitive-user-action" className="btn bad-o min-w-0 flex-1" disabled={secretBusy}>{t("identityAdmin.permanent")}</button>
        </>}>
        {sensitive && <form key={sensitive.user.id} id="sensitive-user-action" method="post" className="flex flex-col gap-4" onSubmit={submitSensitive}>
          <div className="note warn sm">{t("identityAdmin.permanentHint")}</div>
          <label className="flex items-start gap-2 sm"><input type="checkbox" name="confirmed" required disabled={secretBusy}/><span>{t("identityAdmin.permanentConfirm")}</span></label>
          <Field label={t("identityAdmin.password")}>
            <input className="inp ltr" type="password" name="currentPassword" autoComplete="current-password" required maxLength={256} disabled={secretBusy}/>
          </Field>
          {secretError && <p className="note bad sm" role="alert">{secretError}</p>}
        </form>}
      </Drawer>
    </DashShell>
  );
}
