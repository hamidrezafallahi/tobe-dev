import { mkdirSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const out = join(root, ".ui-audit");
const site = process.env.SITE_URL?.trim() || "http://localhost:8088";
mkdirSync(out, { recursive: true });

const browser = await chromium.launch({ channel: "msedge" });
const page = await browser.newPage();

for (const vp of [
  { name: "after-desktop", width: 1440, height: 900 },
  { name: "after-short", width: 1280, height: 720 },
  { name: "after-mobile", width: 390, height: 844 },
]) {
  await page.setViewportSize({ width: vp.width, height: vp.height });
  await page.goto(`${site}/`, { waitUntil: "networkidle", timeout: 60000 });
  await page.waitForTimeout(400);
  await page.screenshot({ path: join(out, `home--${vp.name}.png`), fullPage: true });
  await page.goto(`${site}/login`, { waitUntil: "networkidle", timeout: 60000 });
  await page.waitForTimeout(300);
  await page.screenshot({ path: join(out, `login--${vp.name}.png`), fullPage: false });
  if (vp.width < 768) {
    await page.getByRole("button", { name: /منو|Menu/ }).click();
    await page.waitForTimeout(250);
    await page.screenshot({ path: join(out, `login--${vp.name}-menu.png`), fullPage: false });
  }
}

await browser.close();
console.log("UI_AFTER_OK");
