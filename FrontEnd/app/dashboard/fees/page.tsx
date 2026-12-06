"use client";

import { useEffect, useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Empty, ErrorNote, Field, Icon, LoadingCards, Money, PageHead, Pill, SearchBox, Seg } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { toLatinDigits } from "@lib/fa";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import type { FeePlanItem, ResolvedFeePlan } from "@models/index";

type Course = { id: number; name: string; levelCode: string };
type ClassRow = { id: number; title: string; courseName?: string | null };
type Term = { id: number; name: string };
type Form = { scope: "course" | "class"; courseId: string; classId: string; termId: string; title: string; amount: string };
const SOURCE_KEY: Record<string, MessageKey> = { Class: "fees.source.Class", CourseTerm: "fees.source.CourseTerm", Course: "fees.source.Course", None: "fees.source.None" };

/** Course or class fees per term; changes never touch invoices already issued. */
export default function FeesPage() {
  const { t, grp } = useI18n();
  const plans = useApi<FeePlanItem[]>("FeePlans", { id: "fee-plans" });
  const courses = useApi<Course[]>("Courses", { id: "courses" });
  const classes = useApi<ClassRow[]>("Classes", { id: "classes-all" });
  const terms = useApi<Term[]>("Terms", { id: "terms" });
  const policy = useApi<{ activateOnPay: boolean; onlineGatewayEnabled: boolean }>("Invoices/billing-policy", { id: "billing-policy" });
  const { run, busy } = useAction();
  const [q, setQ] = useState("");
  const [form, setForm] = useState<Form | null>(null);
  const [resolveId, setResolveId] = useState("");
  const resolved = useApi<ResolvedFeePlan>(resolveId ? `FeePlans/resolve?classId=${resolveId}` : null, { id: `fee-resolve-${resolveId}` });

  useEffect(() => {
    const p = new URLSearchParams(window.location.search);
    const course = p.get("courseId");
    const cls = p.get("classId");
    if (course || cls) setForm({ scope: cls ? "class" : "course", courseId: course ?? "", classId: cls ?? "", termId: "", title: "", amount: "" });
    if (cls) setResolveId(cls);
  }, []);

  const rows = (plans.data ?? []).filter((p) => !q.trim() || `${p.title} ${p.courseName ?? ""} ${p.classTitle ?? ""}`.includes(q.trim()));

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!form) return;
    const amount = Number(toLatinDigits(form.amount).replace(/[^\d]/g, ""));
    if (!Number.isFinite(amount)) return;
    const body =
      form.scope === "class"
        ? { classId: Number(form.classId), title: form.title.trim(), amount, currency: "IRR" }
        : { courseId: Number(form.courseId), termId: form.termId ? Number(form.termId) : null, title: form.title.trim(), amount, currency: "IRR" };
    const r = await run("FeePlans", "PUT", body, t("fees.saved"));
    if (r.ok) {
      setForm(null);
      void plans.refetch();
      if (resolveId) void resolved.refetch();
    }
  }
  const edit = (p: FeePlanItem) =>
    setForm({ scope: String(p.scope) === "Class" ? "class" : "course", courseId: p.courseId ? String(p.courseId) : "", classId: p.classId ? String(p.classId) : "", termId: p.termId ? String(p.termId) : "", title: p.title, amount: String(p.amount) });

  return (
    <DashShell title={t("fees.title")}>
      <PageHead
        title={t("fees.title")}
        sub={t("fees.sub")}
        actions={
          <button type="button" className="btn pri" onClick={() => setForm({ scope: "course", courseId: "", classId: "", termId: "", title: "", amount: "" })}>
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
      {plans.isLoading ? (
        <LoadingCards n={2} />
      ) : plans.error ? (
        <ErrorNote text={plans.error} onRetry={() => void plans.refetch()} />
      ) : (
        <>
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder={t("fees.search")} className="search" />
          </div>
          <DataTable
            rows={rows}
            rowKey={(p) => p.id}
            empty={<Empty icon="card" title={t("fees.empty")} />}
            columns={[
              { header: t("fees.colScope"), cell: (p) => <Pill tone={String(p.scope) === "Class" ? "navy" : ""}>{String(p.scope) === "Class" ? t("fees.scopeClass") : t("fees.scopeCourse")}</Pill> },
              {
                header: t("fees.colName"),
                cell: (p) => (
                  <span className="flex flex-col gap-3" style={{ gap: 0 }}>
                    <b className="sm">{p.classTitle ?? p.courseName ?? "—"}</b>
                    {p.title ? <span className="xs mut">{p.title}</span> : null}
                  </span>
                ),
              },
              { header: t("fees.colTerm"), cell: (p) => <span className="xs">{String(p.scope) === "Class" ? "—" : p.termName ?? t("fees.allTerms")}</span> },
              { header: t("fees.colAmount"), end: true, cell: (p) => <Money amount={p.amount} currency={p.currency} /> },
              {
                header: "",
                end: true,
                cell: (p) => (
                  <button type="button" className="btn ghost xs" onClick={() => edit(p)}>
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
              <select className="inp" value={resolveId} onChange={(e) => setResolveId(e.target.value)}>
                <option value="">{t("fees.pickClass")}</option>
                {(classes.data ?? []).map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.title}
                    {c.courseName ? ` · ${c.courseName}` : ""}
                  </option>
                ))}
              </select>
            </label>
            {resolveId && resolved.data ? (
              resolved.data.exists ? (
                <div className="flex items-center justify-between flex-wrap gap-2 well">
                  <span className="sm">{SOURCE_KEY[String(resolved.data.source)] ? t(SOURCE_KEY[String(resolved.data.source)]) : resolved.data.source}</span>
                  <b>
                    <Money amount={resolved.data.amount} currency={resolved.data.currency} />
                  </b>
                </div>
              ) : (
                <div className="note warn">
                  <Icon name="alert" />
                  <span className="sm">{t("fees.noPlan")}</span>
                </div>
              )
            ) : null}
          </section>
        </>
      )}

      <Drawer
        open={form !== null}
        onClose={() => setForm(null)}
        title={t("fees.drawer")}
        footer={
          <button type="submit" form="fee-form" className="btn pri min-w-0 flex-1" disabled={busy}>
            {t("common.save")}
          </button>
        }
      >
        {form ? (
          <form id="fee-form" className="flex flex-col gap-4" onSubmit={(e) => void save(e)}>
            <Seg<Form["scope"]>
              items={[
                { value: "course", label: t("fees.courseFee") },
                { value: "class", label: t("fees.classFee") },
              ]}
              value={form.scope}
              onChange={(v) => setForm({ ...form, scope: v })}
              label={t("fees.colScope")}
              stretch
            />
            {form.scope === "course" ? (
              <div className="fgrid">
                <Field label={t("fees.course")}>
                  <select className="inp" value={form.courseId} onChange={(e) => setForm({ ...form, courseId: e.target.value })} required>
                    <option value="">{t("fees.pickCourse")}</option>
                    {(courses.data ?? []).map((c) => (
                      <option key={c.id} value={c.id}>
                        {c.name} · {c.levelCode}
                      </option>
                    ))}
                  </select>
                </Field>
                <Field label={t("fees.term")} optional hint={t("fees.termHint")}>
                  <select className="inp" value={form.termId} onChange={(e) => setForm({ ...form, termId: e.target.value })}>
                    <option value="">{t("fees.allTerms")}</option>
                    {(terms.data ?? []).map((term) => (
                      <option key={term.id} value={term.id}>
                        {term.name}
                      </option>
                    ))}
                  </select>
                </Field>
              </div>
            ) : (
              <Field label={t("fees.class")}>
                <select className="inp" value={form.classId} onChange={(e) => setForm({ ...form, classId: e.target.value })} required>
                  <option value="">{t("fees.pickClass")}</option>
                  {(classes.data ?? []).map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.title}
                    </option>
                  ))}
                </select>
              </Field>
            )}
            <Field label={t("fees.titleLabel")} optional hint={t("fees.titleHint")}>
              <input className="inp" value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} maxLength={150} />
            </Field>
            <Field label={t("fees.amount")} hint={form.amount ? t("fees.amountHint", { amount: grp(Number(toLatinDigits(form.amount).replace(/[^\d]/g, "")) || 0) }) : undefined}>
              <input className="inp tabular-nums ltr" inputMode="numeric" value={form.amount} onChange={(e) => setForm({ ...form, amount: e.target.value })} required />
            </Field>
            <p className="xs mut">{t("fees.replaces")}</p>
          </form>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
