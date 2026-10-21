"use client";

import { useEffect, useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Empty, ErrorNote, Field, Icon, LoadingCards, Money, PageHead, Pill, SearchBox, Seg } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { grp, toLatinDigits } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import type { FeePlanItem, ResolvedFeePlan } from "@models/index";

type Course = { id: number; name: string; levelCode: string };
type ClassRow = { id: number; title: string; courseName?: string | null };
type Term = { id: number; name: string };
type Form = { scope: "course" | "class"; courseId: string; classId: string; termId: string; title: string; amount: string };
const SOURCE_FA: Record<string, string> = { Class: "شهریهٔ خود کلاس", CourseTerm: "شهریهٔ دوره در این ترم", Course: "شهریهٔ عمومی دوره", None: "شهریه‌ای تعریف نشده" };

/** Course or class fees per term; changes never touch invoices already issued. */
export default function FeesPage() {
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
    const r = await run("FeePlans", "PUT", body, "شهریه ذخیره شد");
    if (r.ok) {
      setForm(null);
      void plans.refetch();
      if (resolveId) void resolved.refetch();
    }
  }
  const edit = (p: FeePlanItem) =>
    setForm({ scope: String(p.scope) === "Class" ? "class" : "course", courseId: p.courseId ? String(p.courseId) : "", classId: p.classId ? String(p.classId) : "", termId: p.termId ? String(p.termId) : "", title: p.title, amount: String(p.amount) });

  return (
    <DashShell title="شهریه">
      <PageHead
        title="شهریه"
        sub="مبالغ به ریال"
        actions={
          <button type="button" className="btn pri" onClick={() => setForm({ scope: "course", courseId: "", classId: "", termId: "", title: "", amount: "" })}>
            <Icon name="plus" size="s" />
            طرح شهریهٔ تازه
          </button>
        }
      />
      <div className="row wrap-r gap-m">
        <div className="note navy grow" style={{ minWidth: 260 }}>
          <Icon name="info" />
          <span className="sm">تغییر شهریه روی فاکتورهای صادرشده اثری ندارد؛ اقلام فاکتور در لحظهٔ صدور ثابت می‌شود. شهریهٔ کلاس بر شهریهٔ دوره مقدم است.</span>
        </div>
        <div className="card s row gap-m wrap-r">
          <span className="sm">فعال‌سازی ثبت‌نام با پرداخت</span>
          <Pill tone={policy.data?.activateOnPay ? "teal" : "out"}>{policy.data?.activateOnPay ? "روشن" : "خاموش"} · از تنظیمات سرور</Pill>
        </div>
      </div>
      {plans.isLoading ? (
        <LoadingCards n={2} />
      ) : plans.error ? (
        <ErrorNote onRetry={() => void plans.refetch()} />
      ) : (
        <>
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder="جستجوی دوره، کلاس یا عنوان" className="search" />
          </div>
          <DataTable
            rows={rows}
            rowKey={(p) => p.id}
            empty={<Empty icon="card" title="هنوز شهریه‌ای تعریف نشده است" />}
            columns={[
              { header: "دامنه", cell: (p) => <Pill tone={String(p.scope) === "Class" ? "navy" : ""}>{String(p.scope) === "Class" ? "کلاس" : "دوره"}</Pill> },
              {
                header: "نام",
                cell: (p) => (
                  <span className="col" style={{ gap: 0 }}>
                    <b className="sm">{p.classTitle ?? p.courseName ?? "—"}</b>
                    {p.title ? <span className="xs mut">{p.title}</span> : null}
                  </span>
                ),
              },
              { header: "ترم", cell: (p) => <span className="xs">{String(p.scope) === "Class" ? "—" : p.termName ?? "همهٔ ترم‌ها"}</span> },
              { header: "مبلغ", end: true, cell: (p) => <Money amount={p.amount} currency={p.currency} /> },
              {
                header: "",
                end: true,
                cell: (p) => (
                  <button type="button" className="btn ghost xs" onClick={() => edit(p)}>
                    ویرایش
                  </button>
                ),
              },
            ]}
          />
          <section className="card col gap-m" style={{ maxWidth: 620 }}>
            <b className="h4">شهریهٔ کدام طرح روی کلاس اعمال می‌شود؟</b>
            <label className="inpw">
              <span className="sr">کلاس</span>
              <select className="inp" value={resolveId} onChange={(e) => setResolveId(e.target.value)}>
                <option value="">انتخاب کلاس</option>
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
                <div className="row between wrap-r gap-s well">
                  <span className="sm">{SOURCE_FA[String(resolved.data.source)] ?? resolved.data.source}</span>
                  <b>
                    <Money amount={resolved.data.amount} currency={resolved.data.currency} />
                  </b>
                </div>
              ) : (
                <div className="note warn">
                  <Icon name="alert" />
                  <span className="sm">برای این کلاس شهریه‌ای تعریف نشده است؛ صدور فاکتور ممکن نیست.</span>
                </div>
              )
            ) : null}
          </section>
        </>
      )}

      <Drawer
        open={form !== null}
        onClose={() => setForm(null)}
        title="طرح شهریه"
        footer={
          <button type="submit" form="fee-form" className="btn pri grow" disabled={busy}>
            ذخیره
          </button>
        }
      >
        {form ? (
          <form id="fee-form" className="col gap-m" onSubmit={(e) => void save(e)}>
            <Seg<Form["scope"]>
              items={[
                { value: "course", label: "شهریهٔ دوره" },
                { value: "class", label: "شهریهٔ یک کلاس" },
              ]}
              value={form.scope}
              onChange={(v) => setForm({ ...form, scope: v })}
              label="دامنه"
              stretch
            />
            {form.scope === "course" ? (
              <div className="fgrid">
                <Field label="دوره">
                  <select className="inp" value={form.courseId} onChange={(e) => setForm({ ...form, courseId: e.target.value })} required>
                    <option value="">انتخاب دوره</option>
                    {(courses.data ?? []).map((c) => (
                      <option key={c.id} value={c.id}>
                        {c.name} · {c.levelCode}
                      </option>
                    ))}
                  </select>
                </Field>
                <Field label="ترم" optional hint="خالی = همهٔ ترم‌ها">
                  <select className="inp" value={form.termId} onChange={(e) => setForm({ ...form, termId: e.target.value })}>
                    <option value="">همهٔ ترم‌ها</option>
                    {(terms.data ?? []).map((t) => (
                      <option key={t.id} value={t.id}>
                        {t.name}
                      </option>
                    ))}
                  </select>
                </Field>
              </div>
            ) : (
              <Field label="کلاس">
                <select className="inp" value={form.classId} onChange={(e) => setForm({ ...form, classId: e.target.value })} required>
                  <option value="">انتخاب کلاس</option>
                  {(classes.data ?? []).map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.title}
                    </option>
                  ))}
                </select>
              </Field>
            )}
            <Field label="عنوان" optional hint="در فاکتور نمایش داده می‌شود؛ مثلاً «شهریهٔ ترم پاییز»">
              <input className="inp" value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} maxLength={150} />
            </Field>
            <Field label="مبلغ (ریال)" hint={form.amount ? `${grp(Number(toLatinDigits(form.amount).replace(/[^\d]/g, "")) || 0)} ریال` : undefined}>
              <input className="inp num ltr" inputMode="numeric" value={form.amount} onChange={(e) => setForm({ ...form, amount: e.target.value })} required />
            </Field>
            <p className="xs mut">اگر برای همین دامنه قبلاً شهریه‌ای ثبت شده باشد، جایگزین می‌شود.</p>
          </form>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
