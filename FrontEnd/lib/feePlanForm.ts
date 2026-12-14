import type { FeePlanItem } from "../models/index";
export type FeeScope = "program" | "class" | "course";
export type FeeFilter = "all" | FeeScope;
export type FeeForm = { id?: number; scope: FeeScope; programId: string; courseId: string; classId: string; termId: string; title: string; amount: string };

export const newFeeForm = (scope: FeeScope = "program", target = ""): FeeForm => ({
  scope, programId: scope === "program" ? target : "", courseId: scope === "course" ? target : "",
  classId: scope === "class" ? target : "", termId: "", title: "", amount: "",
});
export function feeScope(plan: FeePlanItem): FeeScope | null {
  return plan.scope === "Program" ? "program" : plan.scope === "Class" ? "class" : (plan.scope === "Course" || plan.scope === "ArchivedCourse") ? "course" : null;
}
export function editFeeForm(plan: FeePlanItem): FeeForm | null {
  const scope = feeScope(plan);
  if (!scope || scope === "course") return null;
  return { ...newFeeForm(scope), id: plan.id, programId: String(plan.programId ?? ""), courseId: String(plan.courseId ?? ""),
    classId: String(plan.classId ?? ""), termId: String(plan.termId ?? ""), title: plan.title, amount: String(plan.amount) };
}
export function positiveId(value: string) {
  if (!/^[1-9]\d*$/.test(value)) return null;
  const n = Number(value);
  return Number.isInteger(n) && n <= 2147483647 ? n : null;
}
// Preserve cents and reject ambiguous or malformed values instead of stripping signs/letters.
export function parseFeeAmount(raw: string): number | null {
  const text = raw.trim().replace(/[۰-۹٠-٩]/g, c => String(c.charCodeAt(0) - (c.charCodeAt(0) >= 1776 ? 1776 : 1632)))
    .replace(/٬/g, ",").replace(/٫/g, ".");
  if (!/^(?:\d+|\d{1,3}(?:,\d{3})+)(?:\.\d{1,2})?$/.test(text)) return null;
  const [whole, fraction = ""] = text.replace(/,/g, "").split(".");
  if (whole.length > 16) return null;
  const cents = BigInt(whole) * BigInt(100) + BigInt(fraction.padEnd(2, "0"));
  if (cents > BigInt(Number.MAX_SAFE_INTEGER)) return null;
  const amount = Number(cents) / 100;
  // Check the actual JSON number spelling, not just toFixed (which can hide rounding).
  const [w, f = ""] = String(amount).split(".");
  return /^\d+$/.test(w) && /^\d{0,2}$/.test(f) && BigInt(w) * BigInt(100) + BigInt(f.padEnd(2, "0")) === cents ? amount : null;
}
export function feePayload(form: FeeForm) {
  if (form.scope === "course") return null;
  const target = positiveId(form.scope === "program" ? form.programId : form.classId);
  const title = form.title.trim();
  const amount = parseFeeAmount(form.amount);
  const termId = form.scope !== "class" && form.termId ? positiveId(form.termId) : null;
  if (!target || !title || title.length > 200 || amount === null || (form.scope !== "class" && form.termId && termId === null)) return null;
  const common = { title, amount, currency: "IRR" };
  return form.scope === "class" ? { ...common, classId: target }
    : { ...common, programId: target, termId };
}
export function matchingFee(form: FeeForm, plans: FeePlanItem[]) {
  const target = form.scope === "program" ? form.programId : form.scope === "class" ? form.classId : form.courseId;
  return plans.find(p => feeScope(p) === form.scope &&
    String((form.scope === "program" ? p.programId : form.scope === "class" ? p.classId : p.courseId) ?? "") === target &&
    (form.scope === "class" || String(p.termId ?? "") === form.termId));
}
export function feeFormFromQuery(query: string): FeeForm | null {
  const params = new URLSearchParams(query);
  const targets = (["program", "class", "course"] as const).filter(scope => params.has(scope + "Id"));
  if (targets.length !== 1) return null;
  const scope = targets[0];
  if (scope === "course") return null;
  const value = params.get(scope + "Id") ?? "";
  return positiveId(value) === null ? null : newFeeForm(scope, value);
}
