/**
 * CI deploy trigger: keep FrontEnd path dirty for Actions filter.
 *
 * Guarantees the classroom never shows the device-busy / not-found error UI.
 * Forces getUserMedia failures (NotReadableError + NotFoundError) and asserts
 * banned copy is absent while the user still reaches the live classroom shell.
 *
 * Run: node scripts/classroom-media-fail-smoke.mjs
 */
import { chromium } from "playwright";

const SITE = process.env.SITE_URL || "http://localhost:3000";
const PASS = process.env.SMOKE_PASSWORD || "ChangeMe!123";
const EMAIL = process.env.SMOKE_TEACHER_EMAIL || "teacher@institute.local";

const BANNED = [
  "دوربین یا میکروفون پیدا نشد یا درگیر برنامهٔ دیگر است",
  "No camera/microphone was found, or another app is using it",
  "دوربین یا میکروفون در اختیار برنامهٔ دیگری است",
  "دستگاه واقعی پیدا نشد؛ از دوربین/میک شبیه‌سازی‌شده",
  "مجوز دوربین یا میکروفون رد شد",
  "ادامه بدون دستگاه واقعی",
  "Continue anyway",
];

async function openWithForcedMediaError(browser, errorName) {
  const context = await browser.newContext({
    locale: "fa-IR",
    permissions: ["camera", "microphone"],
  });
  const page = await context.newPage();

  await page.addInitScript((name) => {
    const fail = () => {
      const err = new Error(name);
      err.name = name;
      return Promise.reject(err);
    };
    const install = () => {
      if (!navigator.mediaDevices) return;
      navigator.mediaDevices.getUserMedia = fail;
      if (typeof navigator.mediaDevices.getDisplayMedia === "function") {
        navigator.mediaDevices.getDisplayMedia = fail;
      }
    };
    install();
    document.addEventListener("DOMContentLoaded", install);
  }, errorName);

  const loginRes = await page.request.post(`${SITE}/auth/login`, {
    data: { email: EMAIL, password: PASS },
  });
  if (!loginRes.ok()) {
    throw new Error(`BFF login failed: ${loginRes.status()}`);
  }

  await page.addInitScript(
    ({ fullName, role, userId, email }) => {
      const auth = {
        role,
        user: { id: String(userId), fullName, email, role },
        _persist: { version: -1, rehydrated: true },
      };
      localStorage.setItem(
        "persist:root",
        JSON.stringify({ auth: JSON.stringify(auth) })
      );
    },
    {
      fullName: "teacher",
      role: "Teacher",
      userId: "2",
      email: EMAIL,
    }
  );

  // Resolve a live session id via BFF if available; otherwise probe dashboard.
  let sessionId = process.env.SMOKE_SESSION_ID || "";
  if (!sessionId) {
    const active = await page.request.get(
      `${SITE}/auth/bff/LiveSessions/active`
    );
    if (active.ok()) {
      const json = await active.json();
      sessionId = String(json?.data?.[0]?.id || "");
    }
  }
  if (!sessionId) {
    await page.goto(`${SITE}/dashboard/classes`, { waitUntil: "domcontentloaded" });
    const join = page.getByRole("link", { name: /ورود به کلاس|ورود زنده/ });
    if (await join.count()) {
      await join.first().click();
      await page.waitForURL(/\/classroom\/\d+/, { timeout: 30000 });
    } else {
      const openBtn = page.getByRole("button", { name: /شروع کلاس آنلاین/ });
      await openBtn.first().click({ timeout: 15000 });
      await page.waitForURL(/\/classroom\/\d+/, { timeout: 30000 });
    }
  } else {
    await page.goto(`${SITE}/classroom/${sessionId}`, {
      waitUntil: "domcontentloaded",
      timeout: 60000,
    });
  }

  // Dump page text on failure to make CI failures actionable.
  try {
    await page.waitForSelector("text=کلاس زنده", { timeout: 45000 });
  } catch (err) {
    const body = (await page.innerText("body").catch(() => "")).slice(0, 800);
    throw new Error(
      `CLASSROOM_SHELL_NOT_REACHED (${errorName}) url=${page.url()} body=${body}`
    );
  }

  // Give soft-fail media path time to settle.
  await page.waitForTimeout(1500);

  const body = await page.innerText("body");
  const hits = BANNED.filter((s) => body.includes(s));
  if (hits.length) {
    throw new Error(
      `BANNED_COPY_VISIBLE (${errorName}): ${hits.join(" | ")}`
    );
  }

  // Local video tile should exist (real or simulated stream).
  const hasVideo = await page.evaluate(() => {
    const videos = [...document.querySelectorAll("video")];
    return videos.some((v) => v.srcObject instanceof MediaStream);
  });
  if (!hasVideo) {
    throw new Error(`NO_LOCAL_VIDEO_STREAM (${errorName})`);
  }

  await context.close();
  return { errorName, ok: true };
}

async function main() {
  console.log("SITE", SITE);
  const browser = await chromium.launch({
    channel: "chrome",
    headless: true,
    args: [
      "--use-fake-ui-for-media-stream",
      "--use-fake-device-for-media-stream",
      "--autoplay-policy=no-user-gesture-required",
    ],
  });

  try {
    for (const name of ["NotReadableError", "NotFoundError", "NotAllowedError"]) {
      const result = await openWithForcedMediaError(browser, name);
      console.log("CASE_OK", result);
    }
    console.log("MEDIA_FAIL_SMOKE_OK");
  } finally {
    await browser.close();
  }
}

main().catch((err) => {
  console.error("MEDIA_FAIL_SMOKE_FAIL", err);
  process.exit(1);
});
