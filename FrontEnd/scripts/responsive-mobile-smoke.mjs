/**
 * Mobile overflow smoke — public + auth pages at 390×844.
 * Run (with next already up):
 *   node scripts/responsive-mobile-smoke.mjs
 * Optional: BASE_URL=http://localhost:3000 EMAIL=... PASS=...
 */
import { chromium, devices } from "playwright";

const BASE = process.env.BASE_URL || "http://localhost:3000";
const EMAIL = process.env.EMAIL || "developer@institute.local";
const PASS = process.env.PASS || "ChangeMe!123";

const PUBLIC = [
  "/",
  "/login",
  "/schedule",
  "/grammar",
  "/library",
  "/verify",
  "/courses",
  "/teachers",
  "/placement-request",
  "/about",
];
const DASH = [
  "/dashboard",
  "/dashboard/classes",
  "/dashboard/calendar",
  "/dashboard/users",
  "/dashboard/schedules",
  "/dashboard/terms",
  "/dashboard/programs",
  "/dashboard/fees",
  "/dashboard/library",
  "/dashboard/grammar",
  "/dashboard/placement",
  "/dashboard/question-bank",
  "/dashboard/homework",
  "/dashboard/invoices",
  "/dashboard/debtors",
  "/dashboard/revenue",
  "/dashboard/director",
  "/dashboard/features",
  "/dashboard/audit",
  "/dashboard/session-quality",
  "/dashboard/placement-requests",
  "/dashboard/reviews",
  "/dashboard/teacher-profiles",
  "/dashboard/course-pages",
];

async function overflowDelta(page) {
  return page.evaluate(() => {
    const doc = document.documentElement;
    const body = document.body;
    const scrollW = Math.max(doc.scrollWidth, body.scrollWidth);
    const clientW = doc.clientWidth;
    return {
      scrollW,
      clientW,
      delta: scrollW - clientW,
    };
  });
}

async function checkPath(page, path) {
  const url = `${BASE}${path}`;
  const res = await page.goto(url, { waitUntil: "domcontentloaded", timeout: 45000 });
  await page.waitForTimeout(500);
  const ov = await overflowDelta(page);
  const status = res?.status() ?? 0;
  return { path, status, ...ov, ok: ov.delta <= 1 && status < 500 };
}

async function login(page) {
  await page.goto(`${BASE}/login`, { waitUntil: "domcontentloaded" });
  await page.fill('input[name="email"], input[type="email"]', EMAIL);
  await page.fill('input[name="password"], input[type="password"]', PASS);
  await Promise.all([
    page.waitForURL(/\/(dashboard|account)/, { timeout: 30000 }).catch(() => null),
    page.click('button[type="submit"]'),
  ]);
  await page.waitForTimeout(800);
}

async function main() {
  const browser = await chromium.launch({
    headless: true,
    channel: process.env.PW_CHANNEL || "msedge",
  });
  const context = await browser.newContext({
    ...devices["iPhone 12"],
    locale: "fa-IR",
  });
  const page = await context.newPage();
  const results = [];

  for (const path of PUBLIC) {
    results.push(await checkPath(page, path));
  }

  await login(page);
  for (const path of DASH) {
    results.push(await checkPath(page, path));
  }

  // classroom shell (may redirect if not open) — still check layout overflow if reachable
  results.push(await checkPath(page, "/classroom/4"));

  await browser.close();

  const bad = results.filter((r) => !r.ok);
  for (const r of results) {
    const mark = r.ok ? "OK" : "FAIL";
    console.log(
      `${mark} ${r.path} status=${r.status} scroll=${r.scrollW} client=${r.clientW} delta=${r.delta}`
    );
  }
  if (bad.length) {
    console.error(`\nRESPONSIVE_FAIL ${bad.length}/${results.length}`);
    process.exit(1);
  }
  console.log(`\nRESPONSIVE_OK ${results.length}/${results.length}`);
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
