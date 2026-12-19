import type { FeePlanItem } from "../models/index";
export type FeeScope = "class" | "course";
export type FeeFilter = "all" | FeeScope;
export type FeeForm = { id?: number; scope: FeeScope; courseId: string; classId: string; termId: string; title: string; amount: string };
export const newFeeForm = (scope: FeeScope = "course", target = ""): FeeForm => ({
  scope, courseId: scope === "course" ? target : "", classId: scope === "class" ? target : "", termId: "", title: "", amount: ""
});
export function feeScope(plan: FeePlanItem): FeeScope | null {
  return plan.scope === "Class" ? "class" : plan.scope === "Course" ? "course" : null;
}
export function editFeeForm(plan: FeePlanItem): FeeForm | null {
  const scope = feeScope(plan); if (!scope) return null;
  return {...newFeeForm(scope), id:plan.id, courseId:String(plan.courseId ?? ""), classId:String(plan.classId ?? ""), termId:String(plan.termId ?? ""), title:plan.title, amount:String(plan.amount)};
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
  const target = positiveId(form.scope === "course" ? form.courseId : form.classId);
  const title = form.title.trim(); const amount = parseFeeAmount(form.amount);
  const termId = form.scope === "course" && form.termId ? positiveId(form.termId) : null;
  if (!target || !title || title.length > 200 || amount === null || (form.scope === "course" && form.termId && termId === null)) return null;
  return form.scope === "class" ? {title,amount,currency:"IRR",classId:target} : {title,amount,currency:"IRR",courseId:target,termId};
}
export function matchingFee(form: FeeForm, plans: FeePlanItem[]) {
  return plans.find(p => feeScope(p) === form.scope && String((form.scope === "class" ? p.classId : p.courseId) ?? "") === (form.scope === "class" ? form.classId : form.courseId) && (form.scope === "class" || String(p.termId ?? "") === form.termId));
}
export function feeFormFromQuery(query:string): FeeForm | null {
  const p = new URLSearchParams(query); const scopes = (["class","course"] as const).filter(s=>p.has(s+"Id"));
  if(scopes.length!==1) return null; const s=scopes[0]; const value=p.get(s+"Id")!;
  return positiveId(value) === null ? null : newFeeForm(s,value);
}