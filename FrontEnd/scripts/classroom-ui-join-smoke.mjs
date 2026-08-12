/**
 * UI flow: login as teacher → open/join live class → assert hub connected + local A/V.
 * Run: node scripts/classroom-ui-join-smoke.mjs
 */
import { chromium } from "playwright";

const SITE = process.env.SITE_URL || "http://localhost:8088";

async function main() {
  const browser = await chromium.launch({
    channel: "chrome",
    headless: true,
    args: [
      "--use-fake-ui-for-media-stream",
      "--use-fake-device-for-media-stream",
      "--autoplay-policy=no-user-gesture-required",
    ],
  });
  const page = await browser.newPage();
  page.setDefaultTimeout(45000);

  await page.goto(`${SITE}/login`, { waitUntil: "networkidle" });
  await page.fill('input[name="email"], input[type="email"]', "teacher@institute.local");
  await page.fill('input[name="password"], input[type="password"]', "ChangeMe!123");
  await page.click('button[type="submit"]');
  await page.waitForURL(/\/dashboard/, { timeout: 30000 });

  await page.goto(`${SITE}/dashboard/classes`, { waitUntil: "networkidle" });

  // Prefer join existing open session, else open first class
  const joinLive = page.getByRole("link", { name: /ورود به کلاس|ورود زنده/ });
  await joinLive.first().waitFor({ state: "visible", timeout: 30000 }).catch(() => undefined);
  if (await joinLive.count()) {
    await joinLive.first().click();
  } else {
    const openBtn = page.getByRole("button", { name: /شروع کلاس آنلاین/ });
    await openBtn.first().waitFor({ state: "visible", timeout: 15000 }).catch(() => undefined);
    if (await openBtn.count()) {
      await openBtn.first().click();
    } else {
      const body = (await page.innerText("body")).slice(0, 600);
      throw new Error(`No open session or open-session button found. Body: ${body}`);
    }
  }

  await page.waitForURL(/\/classroom\/\d+/, { timeout: 30000 });
  await page.waitForSelector("text=متصل", { timeout: 45000 });

  const media = await page.evaluate(async () => {
    const wait = (ms) => new Promise((r) => setTimeout(r, ms));
    for (let i = 0; i < 30; i++) {
      const videos = [...document.querySelectorAll("video")];
      const streams = videos
        .map((v) => v.srcObject)
        .filter((s) => s instanceof MediaStream);
      const hasAv = streams.some(
        (s) =>
          s.getAudioTracks().some((t) => t.readyState === "live") &&
          s.getVideoTracks().some((t) => t.readyState === "live")
      );
      if (hasAv) {
        return { ok: true, videos: videos.length, streams: streams.length };
      }
      await wait(400);
    }
    return { ok: false, body: document.body.innerText.slice(0, 400) };
  });

  console.log("UI_JOIN", media, "url", page.url());
  if (!media.ok) throw new Error("UI join did not get local A/V");
  console.log("UI_JOIN_OK");
  await browser.close();
}

main().catch((e) => {
  console.error("UI_JOIN_FAIL", e);
  process.exit(1);
});
