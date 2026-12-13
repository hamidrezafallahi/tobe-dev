export type ProgramCard = {
  id: number; name: string; language: string; shortDescription: string | null;
  imageUrl: string | null; levels: string[]; openClassCount: number; sortOrder: number;
};
export type ProgramClass = {
  id: number; title: string; level: string; termName: string; termStartDate: string; termEndDate: string;
  teacherName: string | null; teacherProfileId?: number | null; capacity: number; seatsLeft: number; deliveryMode: string; format: string;
  sessionCount: number | null; durationMinutes: number | null; syllabusSummary: string | null;
  feeAmount: number | null; feeCurrency: string | null; slots: { dayOfWeek: number; start: string; end: string }[];
};
export type ProgramDetail = Pick<ProgramCard, "id" | "name" | "language" | "shortDescription" | "imageUrl"> & {
  description: string | null; highlights: string[]; audience: string | null; openClasses: ProgramClass[];
};
export type ProgramProfile = {
  programId: number; programName: string; programIsActive: boolean;
  language: string | null; shortDescription: string | null; description: string | null;
  highlights: string | null; audience: string | null; imageUrl: string | null; isPublished: boolean; sortOrder: number;
};
export type ProfileForm = {
  language: string; shortDescription: string; description: string; highlights: string;
  audience: string; imageUrl: string; isPublished: boolean; sortOrder: string;
};
export const profileLimits = { language: 60, shortDescription: 500, description: 8000, highlights: 2000, audience: 1000, imageUrl: 500 } as const;
export function profileForm(p: ProgramProfile): ProfileForm {
  return { language: p.language ?? "", shortDescription: p.shortDescription ?? "", description: p.description ?? "",
    highlights: p.highlights ?? "", audience: p.audience ?? "", imageUrl: p.imageUrl ?? "",
    isPublished: p.isPublished, sortOrder: String(p.sortOrder) };
}
export function safeProgramImage(value?: string | null): string | null {
  const v = value?.trim();
  if (!v || v.length > 500 || /[\\\u0000-\u0020\u007f]/.test(v)) return null;
  if (v.startsWith("/") && !v.startsWith("//")) return v;
  if (!/^https?:\/\//i.test(v)) return null;
  try { const u = new URL(v); return u.hostname && !u.username && !u.password ? v : null; } catch { return null; }
}
export function profilePayload(f: ProfileForm, active: boolean) {
  const fields = Object.keys(profileLimits) as (keyof typeof profileLimits)[];
  if (fields.some(k => f[k].trim().length > profileLimits[k])) return null;
  const sort = f.sortOrder.trim().replace(/[۰-۹٠-٩]/g, c => String(c.charCodeAt(0) - (c.charCodeAt(0)>=1776?1776:1632)));
  if (!/^\d+$/.test(sort) || Number(sort)>2147483647) return null;
  if (f.isPublished && (!active || !f.language.trim())) return null;
  if (f.imageUrl.trim() && !safeProgramImage(f.imageUrl)) return null;
  const clean = (s: string) => s.trim() || null;
  return { language: clean(f.language), shortDescription: clean(f.shortDescription), description: clean(f.description),
    highlights: clean(f.highlights.replace(/\r/g,"")), audience: clean(f.audience), imageUrl: safeProgramImage(f.imageUrl),
    isPublished: f.isPublished, sortOrder: Number(sort) };
}
export function filterPrograms(items: ProgramCard[], language: string, level: string, search: string, openOnly: boolean) {
  const q = search.trim().toLowerCase();
  return items.filter(p => (!language || p.language === language) && (!level || p.levels.includes(level)) &&
    (!openOnly || p.openClassCount > 0) && (!q || [p.name,p.language,p.shortDescription,...p.levels].join(" ").toLowerCase().includes(q)))
    .sort((a,b)=>a.sortOrder-b.sortOrder || a.id-b.id);
}

export type PlacementClass = { classId:number; title:string; level:string; language:string; termName:string; programId:number|null; programName:string|null; courseId:number|null; deliveryMode:string; format:string; seatsLeft:number };
export function parsePublicClassId(value:unknown):number|null { return typeof value==="string"&&/^[1-9]\d{0,9}$/.test(value)&&Number(value)<=2147483647?Number(value):null; }
export function placementClassHref(id:number){return `/placement-request?classId=${id}`;}
