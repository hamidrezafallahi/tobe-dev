import type { MessageKey } from "@lib/i18n/messages";

/** Teaching-mode code → label key (modes.*). */
export const MODE_KEY: Record<string, MessageKey> = {
  Online: "modes.Online",
  InPerson: "modes.InPerson",
  Group: "modes.Group",
  Private: "modes.Private",
  SemiPrivate: "modes.SemiPrivate",
  Any: "modes.Any",
};

/** What sets a class apart from the default online group, so an ordinary class needs no label. */
export function classModeKeys(c: { deliveryMode?: string | null; format?: string | null }): MessageKey[] {
  const keys: MessageKey[] = [];
  if (c.deliveryMode === "InPerson") keys.push("modes.InPerson");
  if (c.format === "SemiPrivate" || c.format === "Private") keys.push(`modes.${c.format}`);
  return keys;
}

/** CEFR levels with their name and "can do" keys (levels.<code>.name / .can). */
export const CANDO: Array<[level: string, name: MessageKey, can: MessageKey]> = (["A1", "A2", "B1", "B2", "C1", "C2"] as const).map((l) => [
  l,
  `levels.${l}.name` as const,
  `levels.${l}.can` as const,
]);

/** "Can do" key for a level code (B1+, Pre-A1 → their base level). */
export function canDo(level?: string | null): MessageKey | null {
  if (!level) return null;
  const base = level.replace("+", "").replace("Pre-", "");
  return CANDO.find(([l]) => l === base)?.[2] ?? null;
}
