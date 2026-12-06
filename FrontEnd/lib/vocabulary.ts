export const VOCABULARY_PAGE_SIZE = 30;

/** Query string for GET /api/Vocabulary, shared by the server page and the client search. */
export function vocabularyQuery(q: string, level: string, page?: number): string {
  const p = new URLSearchParams();
  if (q) p.set("q", q);
  if (level) p.set("level", level);
  if (page !== undefined) p.set("page", String(page));
  p.set("pageSize", String(VOCABULARY_PAGE_SIZE));
  return p.toString();
}
