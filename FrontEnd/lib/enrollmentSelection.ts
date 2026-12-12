export type EnrollmentStudent = { id: number | string; fullName: string; email: string; phone?: string | null; role: string };

function normalize(value: string): string {
  return value.normalize("NFKC").replace(/[۰-۹٠-٩]/g, (digit) => String(digit.charCodeAt(0) - (digit >= "۰" ? 1776 : 1632)))
    .replace(/ي/g, "ی").replace(/ك/g, "ک").replace(/\u200c/g, " ").trim().replace(/\s+/g, " ").toLowerCase();
}

function phoneDigits(value: string): string {
  return normalize(value).replace(/\D/g, "").replace(/^(?:0098|98)(?=9\d{0,9}$)/, "0");
}

export function matchesEnrollmentStudent(student: EnrollmentStudent, query: string): boolean {
  if (student.role !== "Student") return false;
  const q = normalize(query);
  if (!q) return true;
  if ([student.fullName, student.email, String(student.id)].some((value) => normalize(value).includes(q))) return true;
  return /^[\d+\s().-]+$/.test(q) && Boolean(phoneDigits(q)) && phoneDigits(student.phone ?? "").includes(phoneDigits(q));
}

type Outcome = { ok: boolean; error?: string | null };

export async function submitEnrollmentSelection(students: EnrollmentStudent[], submit: (student: EnrollmentStudent) => Promise<Outcome>) {
  const succeeded: EnrollmentStudent[] = [];
  const failed: { student: EnrollmentStudent; error?: string | null }[] = [];
  const seen = new Set<number>();
  // Sequential requests preserve the existing server capacity, billing and audit checks.
  for (const student of students) {
    const id = Number(student.id);
    if (seen.has(id)) continue;
    seen.add(id);
    try {
      const result = await submit(student);
      if (result.ok) succeeded.push(student);
      else failed.push({ student, error: result.error });
    } catch {
      failed.push({ student });
    }
  }
  return { succeeded, failed };
}
