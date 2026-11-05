/**
 * Smoke for P094 accessibility baseline: skip link, focus, labels, contrast.
 * Run: node scripts/a11y-smoke.mjs
 */

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const repo = join(root, "..");

const css = readFileSync(join(root, "app/tobe.css"), "utf8");
const dashShell = readFileSync(join(root, "components/shell/DashShell.tsx"), "utf8");
const publicShell = readFileSync(join(root, "components/shell/PublicShell.tsx"), "utf8");
const publicHeader = readFileSync(join(root, "components/shell/PublicHeader.tsx"), "utf8");
const bell = readFileSync(join(root, "components/shell/NotificationsMenu.tsx"), "utf8");
const kit = readFileSync(join(root, "components/ui/kitClient.tsx"), "utf8");
const login = readFileSync(join(root, "components/site/LoginForm.tsx"), "utf8");
const messages = readFileSync(join(root, "lib/i18n/dict/core.ts"), "utf8");
const checklist = readFileSync(join(repo, "A11Y.md"), "utf8");

assert.match(css, /:focus-visible\{/);
assert.match(css, /\.skip-link\{/);
assert.match(css, /\.skip-link:focus\{/);
for (const [name, src] of [
  ["DashShell", dashShell],
  ["PublicShell", publicShell],
]) {
  assert.match(src, /className="skip-link" href="#main"/, `${name} skip link`);
  assert.match(src, /<main[^>]*id="main"/, `${name} main landmark`);
}
assert.match(dashShell, /<nav aria-label=/);
assert.match(publicHeader, /<nav aria-label=/);
assert.match(publicHeader, /aria-expanded=\{menu\}/);
// Field wraps its control in a <label>, so every Field input is labelled.
assert.match(kit, /export function Field[\s\S]{0,600}<label className=\{cx\("fld"/);
assert.match(login, /role="alert"/);
assert.match(login, /<Field label=\{t\("login\.email"\)\}>/);
// The password label must point at the input: it sits next to the "forgot password" button.
assert.match(login, /htmlFor="login-password"/);
assert.match(login, /id="login-password"/);
assert.match(bell, /aria-expanded/);
assert.match(bell, /Escape/);
assert.match(bell, /aria-label=/);
assert.match(messages, /a11y:\s*\{/);
assert.match(messages, /skip:\s*"Skip to main content"/);
assert.match(messages, /skip:\s*"پرش به محتوای اصلی"/);
assert.match(checklist, /keyboard/i);
assert.match(checklist, /labels/i);
assert.match(checklist, /contrast/i);
assert.match(checklist, /skip-link/);

function srgbToLin(c) {
  const v = c / 255;
  return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4;
}

function hexLum(hex) {
  const n = hex.replace("#", "");
  const r = parseInt(n.slice(0, 2), 16);
  const g = parseInt(n.slice(2, 4), 16);
  const b = parseInt(n.slice(4, 6), 16);
  return 0.2126 * srgbToLin(r) + 0.7152 * srgbToLin(g) + 0.0722 * srgbToLin(b);
}

function contrast(a, b) {
  const l1 = hexLum(a);
  const l2 = hexLum(b);
  const [hi, lo] = l1 > l2 ? [l1, l2] : [l2, l1];
  return (hi + 0.05) / (lo + 0.05);
}

/** Light-theme tokens from the first :root block of tobe.css. */
const rootBlock = css.match(/:root\{([^}]*)\}/)?.[1] ?? "";
const token = (name) => {
  const m = rootBlock.match(new RegExp(`--${name}:(#[0-9A-Fa-f]{6})`));
  assert.ok(m, `token --${name} missing in tobe.css :root`);
  return m[1];
};

const pairs = [
  ["text", "paper", "text on page"],
  ["text", "card", "text on card"],
  ["muted", "paper", "muted on page"],
  ["muted", "card", "muted on card"],
  ["card", "teal", "white on teal"],
  ["card", "navy", "white on navy"],
  ["card", "bad", "white on danger"],
  ["teal-7", "teal-1", "teal-dark on teal-soft"],
  ["warn", "warn-1", "warn on warn-soft"],
  ["ok", "ok-1", "ok on ok-soft"],
  ["bad", "bad-1", "bad on bad-soft"],
];

for (const [fg, bg, label] of pairs) {
  const ratio = contrast(token(fg), token(bg));
  assert.ok(ratio >= 4.5, `${label} contrast ${ratio.toFixed(2)} < 4.5 (--${fg} on --${bg})`);
}

console.log("P094_A11Y_OK");
