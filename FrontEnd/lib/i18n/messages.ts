import { fa as toFaDigits } from "@lib/fa";
import * as core from "@lib/i18n/dict/core";
import * as common from "@lib/i18n/dict/common";
import * as shell from "@lib/i18n/dict/shell";
import * as site from "@lib/i18n/dict/site";
import * as pages from "@lib/i18n/dict/pages";
import * as dash from "@lib/i18n/dict/dash";
import * as dash2 from "@lib/i18n/dict/dash2";
import * as media from "@lib/i18n/dict/media";
import * as surveys from "@lib/i18n/dict/surveys";
import * as errors from "@lib/i18n/dict/errors";
import * as identity from "@lib/i18n/dict/identity";
import * as programPublic from "@lib/i18n/dict/programPublic";
import type { Locale } from "@lib/i18n/locale";
import type { Leaves, Shape } from "@lib/i18n/shape";

/*
 * The UI dictionary. Each area lives in lib/i18n/dict/<area>.ts as a Persian tree (`fa`) and an English tree
 * typed from it (`en: Shape<typeof fa>`), so tsc rejects a key that exists in one locale and not the other;
 * scripts/i18n-locale-smoke.mjs checks the same thing and every literal t("…") key used in the code.
 */

const faMessages = {
  ...core.fa,
  ...common.fa,
  ...shell.fa,
  ...site.fa,
  ...pages.fa,
  ...dash.fa,
  ...dash2.fa,
  ...media.fa,
  ...surveys.fa,
  ...errors.fa,
  ...identity.fa,
  ...programPublic.fa,
};

const enMessages = {
  ...core.en,
  ...common.en,
  ...shell.en,
  ...site.en,
  ...pages.en,
  ...dash.en,
  ...dash2.en,
  ...media.en,
  ...surveys.en,
  ...errors.en,
  ...identity.en,
  ...programPublic.en,
};

export type MessageKey = Leaves<typeof faMessages>;

/** Nested message map. */
export type MessageTree = {
  readonly [key: string]: string | MessageTree;
};

export const messages: Record<Locale, MessageTree> = {
  fa: faMessages,
  // Typed from the Persian tree: a namespace missing (or extra) in English fails tsc here.
  en: enMessages satisfies Shape<typeof faMessages>,
};

export function lookupMessage(tree: MessageTree, path: string): string | undefined {
  const parts = path.split(".").filter(Boolean);
  let cur: string | MessageTree | undefined = tree;
  for (const part of parts) {
    if (cur == null || typeof cur === "string") return undefined;
    cur = cur[part];
  }
  return typeof cur === "string" ? cur : undefined;
}

export type MessageVars = Record<string, string | number>;

/**
 * Looks a key up and fills its {placeholders}. Numbers are written in the locale's digits; `{count|one|other}`
 * picks a word by the number (English plurals: "{count} {count|session|sessions}").
 */
export function translate(locale: Locale, path: string, vars?: MessageVars): string {
  const raw = lookupMessage(messages[locale], path) ?? lookupMessage(messages.fa, path) ?? path;
  if (!vars) return raw;
  return raw
    .replace(/\{(\w+)\|([^|}]*)\|([^}]*)\}/g, (_, k: string, one: string, other: string) =>
      Number(vars[k]) === 1 ? one : other
    )
    .replace(/\{(\w+)\}/g, (whole, k: string) => {
      const v = vars[k];
      if (v === undefined) return whole;
      return typeof v === "number" && locale === "fa" ? toFaDigits(v) : String(v);
    });
}

/** Pure helpers for smoke tests (no DOM). */
export function resolveLocaleSwitch(current: Locale, next: Locale): Locale {
  return next === current ? current : next;
}
