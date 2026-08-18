/**
 * Viewport screenshots + overflow measurements for UI audit.
 * Run from FrontEnd/: node scripts/ui-visual-audit.mjs
 */
import { mkdirSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const out = join(root, ".ui-audit");
const site = process.env.SITE_URL?.trim() || "http://localhost:8088";
const email = process.env.AUDIT_EMAIL || "director@institute.local";
const password = process.env.AUDIT_PASSWORD || "ChangeMe!123";

mkdirSync(out, { recursive: true });

const viewports = [
  { name: "desktop-tall", width: 1440, height: 900 },
  { name: "desktop-short", width: 1280, height: 720 },
  { name: "tablet", width: 768, height: 1024 },
  { name: "mobile", width: 390, height: 844 },
  { name: "mobile-sm", width: 360, height: 640 },
];

const publicPages = [
  ["home", "/"],
  ["login", "/login"],
  ["schedule", "/schedule"],
  ["grammar", "/grammar"],
  ["library", "/library"],
  ["verify", "/verify"],
];

function slug(page, vp) {
  return `${page}--${vp}`;
}

async function measure(page) {
  return page.evaluate(() => {
    const doc = document.documentElement;
    const aside = document.querySelector("aside");
    const asideRect = aside?.getBoundingClientRect();
    return {
      scrollWidth: doc.scrollWidth,
      clientWidth: doc.clientWidth,
      scrollHeight: doc.scrollHeight,
      clientHeight: innerHeight,
      horizontalOverflow: doc.scrollWidth - doc.clientWidth,
      asideBottom: asideRect ? Math.round(asideRect.bottom) : null,
      asideHeight: asideRect ? Math.round(asideRect.height) : null,
      viewportHeight: innerHeight,
      asideOverflowsViewport:
        asideRect != null ? asideRect.bottom > innerHeight + 1 : false,
    };
  });
}

const notes = [];

const browser = await chromium.launch({ channel: "msedge" });
const context = await browser.newContext();
const page = await context.newPage();

for (const vp of viewports) {
  await page.setViewportSize({ width: vp.width, height: vp.height });
  for (const [name, path] of publicPages) {
    await page.goto(`${site}${path}`, { waitUntil: "networkidle", timeout: 60000 });
    await page.waitForTimeout(400);
    const file = join(out, `${slug(name, vp.name)}.png`);
    await page.screenshot({ path: file, fullPage: true });
    const m = await measure(page);
    notes.push({ page: name, viewport: vp.name, ...m, file: `${slug(name, vp.name)}.png` });
  }
}

await page.setViewportSize({ width: 1440, height: 900 });
await page.goto(`${site}/login`, { waitUntil: "networkidle", timeout: 60000 });
await page.locator('input[name="email"]').fill(email);
await page.locator('input[name="password"]').fill(password);
await page.locator('form button[type="submit"]').click();
await page.waitForURL(/\/dashboard/, { timeout: 30000 });
await page.waitForTimeout(800);

const dashPages = [
  ["dashboard", "/dashboard"],
  ["users", "/dashboard/users"],
  ["classes", "/dashboard/classes"],
  ["calendar", "/dashboard/calendar"],
];

for (const vp of viewports) {
  await page.setViewportSize({ width: vp.width, height: vp.height });
  for (const [name, path] of dashPages) {
    await page.goto(`${site}${path}`, { waitUntil: "networkidle", timeout: 60000 });
    await page.waitForTimeout(500);
    const file = join(out, `${slug(name, vp.name)}.png`);
    await page.screenshot({ path: file, fullPage: true });
    const clip = join(out, `${slug(name, vp.name)}-fold.png`);
    await page.screenshot({ path: clip, fullPage: false });
    const m = await measure(page);
    notes.push({ page: name, viewport: vp.name, ...m, file: `${slug(name, vp.name)}.png` });
    if (vp.width < 1024) {
      const opener = page.getByRole("button", {
        name: /فهرست داشبورد|Dashboard menu/,
      });
      if (await opener.isVisible()) {
        await opener.click();
        await page.waitForTimeout(300);
        await page.screenshot({
          path: join(out, `${slug(name, vp.name)}-drawer.png`),
          fullPage: false,
        });
        await page.keyboard.press("Escape");
        await page.waitForTimeout(200);
      }
    }
  }
}

writeFileSync(join(out, "metrics.json"), JSON.stringify(notes, null, 2));
await browser.close();
console.log(`UI_AUDIT_OK ${notes.length} shots → ${out}`);
