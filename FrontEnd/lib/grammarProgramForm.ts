export type GrammarProgramOption = { id: number; name: string; language: string | null; active: boolean };
type LinkForm = { relatedProgramId: string; originalProgramId: string; legacyCourseId: number | null };

// New associations are explicit; do not silently infer them from legacy IDs.
// An omitted field preserves an existing link, zero explicitly clears a direct link.
export function grammarProgramPayload(form: LinkForm): { relatedProgramId?: number } | null {
  if (form.relatedProgramId === form.originalProgramId) return {};
  if (form.legacyCourseId !== null) return null;
  if (!form.relatedProgramId) return { relatedProgramId: 0 };
  if (!/^[1-9]\d{0,9}$/.test(form.relatedProgramId)) return null;
  const id = Number(form.relatedProgramId);
  return id <= 2147483647 ? { relatedProgramId: id } : null;
}

export function grammarProgramOptions(items: GrammarProgramOption[], language: string | null) {
  return items.filter(p => p.active && (p.language == null ||
    (language != null && p.language.trim().toLowerCase() === language.trim().toLowerCase())));
}
