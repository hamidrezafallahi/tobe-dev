import type { MessageKey } from "@lib/i18n/messages";

/** Teaching-mode code → label key (modes.*). */
export const MODE_KEY: Record<string, MessageKey> = {
  Online: "modes.Online",
  Group: "modes.Group",
  Private: "modes.Private",
  SemiPrivate: "modes.SemiPrivate",
  Any: "modes.Any",
};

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
