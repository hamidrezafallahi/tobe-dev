"use client";

import { useEffect, useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, SearchBox, Seg } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { editFeeForm, feeFormFromQuery, feePayload, feeScope, matchingFee, newFeeForm, parseFeeAmount, type FeeFilter, type FeeForm } from "@lib/feePlanForm";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import type { FeePlanItem, ResolvedFeePlan } from "@models/index";

type Course = { id: number; name: string; levelCode: string };
type Program = { id: number; name: string; isActive: boolean };
type ClassRow = { id: number; title: string; courseName?: string | null; programName?: string | null; courseId?: number | null; programId?: number | null; level?: string; termName?: string | null };
type Term = { id: number; name: string };

const SOURCE_KEY: Record<string, MessageKey> = { Class: "fees.source.Class", ProgramTerm: "fees.source.ProgramTerm", Program: "fees.source.Program", CourseTerm: "fees.source.CourseTerm", Course: "fees.source.Course", None: "fees.source.None" };

/** Program/class tuition; legacy course tariffs remain isolated until migration review. */
export default function FeesPage() {
  const { t, locale, currencyLabel } = useI18n();
  const formatAmount = (n: number) => new Intl.NumberFormat(locale === "fa" ? "fa-IR" : "en-US", { maximumFractionDigits: 2 }).format(n);
  const money = (n?: number | null, currency?: string | null) => n == null ? "—" : `${formatAmount(n)} ${currencyLabel(currency)}`;
  const plans = useApi<FeePlanItem[]>("FeePlans", { id: "fee-plans", fresh: true });
  const programs = useApi<Program[]>("Programs", { id: "programs" });
  const courses = useApi<Course[]>("Courses", { id: "courses" });
  const classes = useApi<ClassRow[]>("Classes", { id: "classes-all" });
  const terms = useApi<Term[]>("Terms", { id: "terms" });
  const policy = useApi<{ activateOnPay: boolean; onlineGatewayEnabled: boolean }>("Invoices/billing-policy", { id: "billing-policy" });
  const { run, busy } = useAction();
  const [q, setQ] = useState("");
  const [form, setForm] = useState<FeeForm | null>(null);
  const [filter, setFilter] = useState<FeeFilter>("all");
  const [confirmedVersion, setConfirmedVersion] = useState<string | null>(null);
  const [resolveId, setResolveId] = useState("");
  const resolved = useApi<ResolvedFeePlan>(resolveId ? `FeePlans/resolve?classId=${resolveId}` : null, { id: `fee-resolve-${resolveId}`, fresh: true });
  const effective = resolved.currentData?.classId === Number(resolveId) ? resolved.currentData : undefined;

  useEffect(() => {
    const initial = feeFormFromQuery(window.location.search);
    if (!initial) return;
    setForm(initial);
    setFilter(initial.scope === "course" ? "course" : "all");
    if (initial.classId) setResolveId(initial.classId);
  }, []);

  const allPlans = plans.data ?? [];
  const rows = allPlans.filter(p => (filter === "all" ? feeScope(p) !== "course" : feeScope(p) === filter)
    && (!q.trim() || [p.title, p.programName, p.courseName, p.classTitle, p.termName].join(" ").toLowerCase().includes(q.trim().toLowerCase())));
  const legacyCount = allPlans.filter(p => feeScope(p) === "course").length;
  const currentClass = (classes.data ?? []).find(c => String(c.id) === resolveId);
  const selectedProgram = form && (programs.data ?? []).find(p => String(p.id) === form.programId);
  const selectedClass = form && (classes.data ?? []).find(p => String(p.id) === form.classId);
  const selectedCourse = form && (courses.data ?? []).find(p => String(p.id) === form.courseId);
  const match = form ? matchingFee(form, allPlans) : undefined;
  const matchVersion = match ? JSON.stringify([match.id, match.title, match.amount, match.currency]) : null;
  const confirmReplace = matchVersion !== null && confirmedVersion === matchVersion;
  const payload = form ? feePayload(form) : null;
  const scopeReady = Boolean(form && (form.scope === "program" ? selectedProgram && !programs.error
    : form.scope === "class" ? selectedClass && !classes.error : selectedCourse && !courses.error)
    && (form.scope === "class" || !form.termId || (!terms.error && (terms.data ?? []).some(t => String(t.id) === form.termId))));
  const canSave = Boolean(payload && scopeReady && !plans.error && !plans.isFetching && plans.data
    && (!form?.id || match?.id === form.id) && (!match || match.id === form?.id || confirmReplace));

  function changeForm(next: FeeForm | null) {
    setConfirmedVersion(null);
    setForm(next);
  }
  async function save(e: FormEvent) {
    e.preventDefault();
    if (!form || !payload || !canSave || busy) return;
    const r = await run<FeePlanItem>("FeePlans", "PUT", payload, t("fees.saved"));
    if (r.ok) {
      changeForm(null);
      setFilter(form.scope === "course" ? "course" : "all");
      void plans.refetch();
      if (resolveId) void resolved.refetch();
    }
  }
  const edit = (p: FeePlanItem) => changeForm(editFeeForm(p));
  const scopeKey = (p: FeePlanItem): MessageKey => p.scope === "Class" ? "fees.scopeClass" : p.scope === "Program"
    ? (p.termId == null ? "fees.scopeProgram" : "fees.scopeProgramTerm") : "fees.scopeCourse";
  const amount = form ? parseFeeAmount(form.amount) : null;

  return (
    <DashShell title={t("fees.title")}>
      <PageHead
        title={t("fees.title")}
        sub={t("fees.sub")}
        actions={
          <button type="button" className="btn pri" data-testid="new-fee" onClick={() => changeForm(newFeeForm())}>
            <Icon name="plus" size="s" />
            {t("fees.newPlan")}
          </button>
        }
      />
      <div className="flex items-center flex-wrap gap-4">
        <div className="note navy min-w-0 flex-1" style={{ minWidth: 260 }}>
          <Icon name="info" />
          <span className="sm">{t("fees.note")}</span>
        </div>
        <div className="card s flex items-center gap-4 flex-wrap">
          <span className="sm">{t("fees.activateOnPay")}</span>
          <Pill tone={policy.data?.activateOnPay ? "teal" : "out"}>{t("fees.fromServer", { state: policy.data?.activateOnPay ? t("fees.on") : t("fees.off") })}</Pill>
        </div>
      </div>
      {policy.error ? <ErrorNote text={policy.error} onRetry={() => void policy.refetch()} /> : null}
      {plans.isLoading ? (
        <LoadingCards n={2} />
      ) : plans.error ? (
        <ErrorNote text={plans.error} onRetry={() => void plans.refetch()} />
      ) : (
        <>
          <div className="toolbar">
            <label className="inpw">
              <span className="sr-only">{t("fees.colScope")}</span>
              <select data-testid="fee-filter" className="inp" value={filter} onChange={e => setFilter(e.target.value as FeeFilter)}>
                <option value="all">{t("fees.modernPlans")}</option>
                <option value="program">{t("fees.scopeProgram")}</option>
                <option value="class">{t("fees.scopeClass")}</option>
                <option value="course">{t("fees.legacyPlans")} ({legacyCount})</option>
              </select>
            </label>
            <SearchBox value={q} onChange={setQ} placeholder={t("fees.search")} className="search" />
          </div>
          {filter === "course" ? <div className="note sm flex flex-wrap gap-2"><span className="flex-1">{t("fees.legacyNote")}</span><button type="button" className="btn sec xs" onClick={() => changeForm(newFeeForm("course"))}>{t("fees.legacyNew")}</button></div> : null}
          <DataTable
            resetKey={filter + q}
            rows={rows}
            rowKey={(p) => p.id}
            empty={<Empty icon="card" title={t("fees.empty")} />}
            columns={[
              { header: t("fees.colScope"), cell: (p) => <Pill tone={String(p.scope) === "Class" ? "navy" : ""}>{t(scopeKey(p))}</Pill> },
              {
                header: t("fees.colName"),
                cell: (p) => (
                  <span className="flex flex-col gap-3" style={{ gap: 0 }}>
                    <b className="sm">{p.classTitle ?? p.programName ?? p.courseName ?? "—"}</b>
                    {p.title ? <span className="xs mut">{p.title}</span> : null}
                  </span>
                ),
              },
              { header: t("fees.colTerm"), cell: (p) => <span className="xs">{String(p.scope) === "Class" ? "—" : p.termName ?? t("fees.allTerms")}</span> },
              { header: t("fees.colAmount"), end: true, cell: (p) => <span className="tabular-nums">{money(p.amount, p.currency)}</span> },
              {
                header: "",
                end: true,
                cell: (p) => (
                  <button type="button" data-testid={`edit-fee-${p.id}`} className="btn ghost xs" disabled={!feeScope(p)} onClick={() => edit(p)}>
                    {t("fees.edit")}
                  </button>
                ),
              },
            ]}
          />
          <section className="card flex flex-col gap-4" style={{ maxWidth: 620 }}>
            <b className="h4">{t("fees.whichPlan")}</b>
            <label className="inpw">
              <span className="sr-only">{t("fees.class")}</span>
              <select data-testid="resolve-class" className="inp" value={resolveId} onChange={(e) => setResolveId(e.target.value)}>
                <option value="">{t("fees.pickClass")}</option>
                {(classes.data ?? []).map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.title}
                    {[c.programName ?? c.courseName, c.level, c.termName].filter(Boolean).map(v => ` · ${v}`).join("")}
                  </option>
                ))}
              </select>
            </label>
            {classes.error ? <ErrorNote text={classes.error} onRetry={() => void classes.refetch()} /> : null}
            {currentClass?.courseId != null ? <p className="xs mut">{t("fees.legacyResolveNote")}</p> : null}
            {resolveId && resolved.error ? <ErrorNote text={resolved.error} onRetry={() => void resolved.refetch()} /> : null}
            {resolveId && resolved.isFetching ? <LoadingCards n={1} /> : null}
            {resolveId && !resolved.isFetching && !resolved.error && effective ? (
              effective.exists ? (
                <div data-testid="effective-fee" data-source={effective.source} className="flex items-center justify-between flex-wrap gap-2 well">
                  <span className="flex flex-col gap-1"><span className="sm">{SOURCE_KEY[String(effective.source)] ? t(SOURCE_KEY[String(effective.source)]) : effective.source}</span><span className="xs mut">{effective.title}</span></span>
                  <b className="tabular-nums">{money(effective.amount, effective.currency)}</b>
                  <button type="button" className="btn ghost xs" onClick={() => changeForm(newFeeForm("class", resolveId))}>{t("fees.classFee")}</button>
                </div>
              ) : (
                <div data-testid="effective-fee" data-source="None" className="note warn flex flex-wrap">
                  <Icon name="alert" />
                  <span className="sm flex-1">{t("fees.noPlan")}</span>
                  <button type="button" className="btn ghost xs" onClick={() => changeForm(newFeeForm("class", resolveId))}>{t("fees.classFee")}</button>
                </div>
              )
            ) : null}
          </section>
        </>
      )}

      <Drawer
        open={form !== null}
        onClose={() => changeForm(null)}
        title={t("fees.drawer")}
        footer={
          <button type="submit" data-testid="save-fee" form="fee-form" className="btn pri min-w-0 flex-1" disabled={busy || !canSave}>
            {t("common.save")}
          </button>
        }
      >
        {form ? (
          <form id="fee-form" className="flex flex-col gap-4" onSubmit={(e) => void save(e)}>
            {form.id ? <p className="well sm">{t("fees.editScopeLocked")}</p> : form.scope === "course" ? <p className="note warn sm">{t("fees.legacyNote")}</p> : (
              <Seg<"program" | "class">
                items={[{ value: "program", label: t("fees.programFee") }, { value: "class", label: t("fees.classFee") }]}
                value={form.scope}
                onChange={v => changeForm({ ...newFeeForm(v), title: form.title, amount: form.amount })}
                label={t("fees.colScope")} stretch
              />
            )}
            {form.scope === "program" ? (
              <Field label={t("fees.program")}>
                <select data-testid="fee-program" className="inp" value={form.programId} disabled={Boolean(form.id) || busy || !!programs.error} onChange={e => changeForm({ ...form, programId: e.target.value })} required>
                  <option value="">{t("fees.pickProgram")}</option>
                  {(programs.data ?? []).map(p => <option key={p.id} value={p.id}>{p.name}{p.isActive ? "" : t("classesAdmin.inactiveParen")}</option>)}
                </select>
                {programs.error ? <ErrorNote text={programs.error} onRetry={() => void programs.refetch()} /> : null}
              </Field>
            ) : form.scope === "course" ? (
              <Field label={t("fees.course")}>
                <select data-testid="fee-course" className="inp" value={form.courseId} disabled={Boolean(form.id) || busy || !!courses.error} onChange={e => changeForm({ ...form, courseId: e.target.value })} required>
                  <option value="">{t("fees.pickCourse")}</option>
                  {(courses.data ?? []).map(c => <option key={c.id} value={c.id}>{c.name} · {c.levelCode}</option>)}
                </select>
                {courses.error ? <ErrorNote text={courses.error} onRetry={() => void courses.refetch()} /> : null}
              </Field>
            ) : (
              <Field label={t("fees.class")}>
                <select data-testid="fee-class" className="inp" value={form.classId} disabled={Boolean(form.id) || busy || !!classes.error} onChange={e => changeForm({ ...form, classId: e.target.value })} required>
                  <option value="">{t("fees.pickClass")}</option>
                  {(classes.data ?? []).map(c => <option key={c.id} value={c.id}>{[c.title, c.programName ?? c.courseName, c.level, c.termName].filter(Boolean).join(" · ")}</option>)}
                </select>
                {classes.error ? <ErrorNote text={classes.error} onRetry={() => void classes.refetch()} /> : null}
              </Field>
            )}
            {form.scope !== "class" ? (
              <Field label={t("fees.term")} optional hint={t("fees.termHint")}>
                <select data-testid="fee-term" className="inp" value={form.termId} disabled={Boolean(form.id) || busy || !!terms.error} onChange={e => changeForm({ ...form, termId: e.target.value })}>
                  <option value="">{t("fees.allTerms")}</option>
                  {(terms.data ?? []).map(term => <option key={term.id} value={term.id}>{term.name}</option>)}
                </select>
                {terms.error ? <ErrorNote text={terms.error} onRetry={() => void terms.refetch()} /> : null}
              </Field>
            ) : null}
            {form.scope === "program" ? <p className="xs mut">{t(form.termId ? "fees.programTermHint" : "fees.programDefaultHint")}</p> : null}
            <Field label={t("fees.titleLabel")} hint={t("fees.titleHint")}>
              <input data-testid="fee-title" className="inp" value={form.title} onChange={e => setForm({ ...form, title: e.target.value })} maxLength={200} required />
            </Field>
            <Field label={t("fees.amount")} hint={amount !== null ? t("fees.amountHint", { amount: formatAmount(amount) }) : t("fees.amountValidation")}>
              <input data-testid="fee-amount" className="inp tabular-nums ltr" inputMode="decimal" aria-invalid={Boolean(form.amount && amount === null)} value={form.amount} onChange={e => setForm({ ...form, amount: e.target.value })} required />
            </Field>
            {match && match.id !== form.id ? <div className="note warn flex flex-col gap-2">
              <span>{t("fees.existingPlan", { title: match.title, amount: money(match.amount, match.currency) })}</span>
              <button type="button" className="btn sec xs" onClick={() => edit(match)}>{t("fees.edit")}</button>
              <label className="flex items-center gap-2"><input data-testid="replace-fee" type="checkbox" checked={confirmReplace} onChange={e => setConfirmedVersion(e.target.checked ? matchVersion : null)} />{t("fees.confirmReplace")}</label>
            </div> : null}
            {form.id && plans.data && match?.id !== form.id ? <p className="note bad sm">{t("fees.changedScope")}</p> : null}
            <p className="xs mut">{t("fees.replaces")}</p>
          </form>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
