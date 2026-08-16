import { chromium } from "playwright";

const BASE = process.env.BASE_URL || "http://localhost:3000";

async function main() {
  const browser = await chromium.launch({ headless: true, channel: "msedge" });
  const context = await browser.newContext({
    viewport: { width: 390, height: 844 },
    isMobile: true,
    hasTouch: true,
  });
  const page = await context.newPage();

  await page.goto(`${BASE}/login`, { waitUntil: "domcontentloaded" });
  await page.fill('input[type="email"]', "developer@institute.local");
  await page.fill('input[type="password"]', "ChangeMe!123");
  await Promise.all([
    page.waitForURL(/dashboard|account/, { timeout: 30000 }).catch(() => null),
    page.click('button[type="submit"]'),
  ]);

  await page.goto(`${BASE}/dashboard`, { waitUntil: "networkidle" });
  await page.waitForTimeout(700);

  const before = await page.evaluate(() => ({
    delta:
      document.documentElement.scrollWidth -
      document.documentElement.clientWidth,
    hasToggle: Boolean(
      document.querySelector('[aria-controls="dashboard-mobile-nav"]')
    ),
  }));
  console.log("before", JSON.stringify(before));

  await page.click('[aria-controls="dashboard-mobile-nav"]');
  await page.waitForTimeout(300);

  const after = await page.evaluate(() => {
    const nav = document.getElementById("dashboard-mobile-nav");
    return {
      delta:
        document.documentElement.scrollWidth -
        document.documentElement.clientWidth,
      open: Boolean(nav),
      links: nav ? nav.querySelectorAll("a").length : 0,
    };
  });
  console.log("after", JSON.stringify(after));

  const ok =
    before.delta <= 1 &&
    before.hasToggle &&
    after.delta <= 1 &&
    after.open &&
    after.links > 5;
  console.log(ok ? "DASHBOARD_MOBILE_OK" : "DASHBOARD_MOBILE_FAIL");
  await browser.close();
  process.exit(ok ? 0 : 1);
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
