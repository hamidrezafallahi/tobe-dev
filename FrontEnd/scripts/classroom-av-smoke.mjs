/**
 * End-to-end AV smoke: two browsers join classroom with fake cam/mic,
 * assert local + remote MediaStreams have live audio and video tracks.
 *
 * Run: npx playwright install chromium && node scripts/classroom-av-smoke.mjs
 */
import { chromium } from "playwright";

const SITE = process.env.SITE_URL || "http://localhost:8088";
const API = process.env.API_URL || "http://localhost:8080";
const PASS = "ChangeMe!123";

async function loginApi(email) {
  const res = await fetch(`${API}/api/Identity/login`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ email, password: PASS }),
  });
  const data = await res.json();
  if (!data.isSuccess) throw new Error(`login ${email}: ${data.error}`);
  return data.data.accessToken;
}

async function ensureSession(token) {
  const headers = {
    Authorization: `Bearer ${token}`,
    "Content-Type": "application/json",
  };
  const active = await fetch(`${API}/api/LiveSessions/active`, { headers }).then(
    (r) => r.json()
  );
  if (active.isSuccess && active.data?.length) return active.data[0].id;
  const classes = await fetch(`${API}/api/Classes`, { headers }).then((r) =>
    r.json()
  );
  const cls = classes.data?.[0];
  if (!cls) throw new Error("no class to open");
  const opened = await fetch(`${API}/api/LiveSessions/open`, {
    method: "POST",
    headers,
    body: JSON.stringify({ classId: cls.id }),
  }).then((r) => r.json());
  if (!opened.isSuccess) throw new Error(opened.error || "open failed");
  return opened.data.id;
}

async function openClassroom(browser, email, sessionId) {
  const context = await browser.newContext({
    locale: "fa-IR",
    permissions: ["camera", "microphone"],
  });
  const page = await context.newPage();

  const loginRes = await page.request.post(`${SITE}/auth/login`, {
    data: { email, password: PASS },
  });
  if (!loginRes.ok()) {
    throw new Error(`BFF login failed ${email}: ${loginRes.status()}`);
  }

  // Seed Redux persist so ClassroomShell has user/role without full login UI
  await page.addInitScript(
    ({ fullName, role, userId, email: em }) => {
      const state = {
        auth: {
          role,
          user: { id: String(userId), fullName, email: em, role },
          _persist: { version: -1, rehydrated: true },
        },
      };
      localStorage.setItem("persist:root", JSON.stringify({
        auth: JSON.stringify(state.auth),
      }));
    },
    {
      fullName: email.split("@")[0],
      role: email.startsWith("teacher") ? "Teacher" : "Student",
      userId: email.startsWith("teacher") ? "2" : "3",
      email,
    }
  );

  const errors = [];
  page.on("pageerror", (e) => errors.push(String(e)));
  page.on("console", (msg) => {
    if (msg.type() === "error") errors.push(msg.text());
  });

  await page.goto(`${SITE}/classroom/${sessionId}`, {
    waitUntil: "networkidle",
    timeout: 60000,
  });

  // Pass the preflight device check (fake cam/mic are present in this harness).
  const preflightBtn = page.getByRole("button", {
    name: /بررسی و ورود به کلاس/,
  });
  await preflightBtn.waitFor({ state: "visible", timeout: 30000 }).catch(() => undefined);
  if (await preflightBtn.count()) {
    await preflightBtn.first().click();
  }
  // If the device check failed (no fake device), fall back to "Continue anyway".
  const continueBtn = page.getByRole("button", { name: /ادامه بدون دستگاه واقعی/ });
  await continueBtn.waitFor({ state: "visible", timeout: 15000 }).catch(() => undefined);
  if (await continueBtn.count()) {
    await continueBtn.first().click();
  }

  // Wait for hub connected badge
  await page.waitForSelector("text=متصل", { timeout: 45000 });

  // Expose media probe
  const media = await page.evaluate(async () => {
    const wait = (ms) => new Promise((r) => setTimeout(r, ms));
    for (let i = 0; i < 40; i++) {
      const videos = [...document.querySelectorAll("video")];
      const streams = videos
        .map((v) => v.srcObject)
        .filter((s) => s instanceof MediaStream);
      const summary = streams.map((s, idx) => ({
        idx,
        audio: s.getAudioTracks().map((t) => ({
          id: t.id,
          readyState: t.readyState,
          enabled: t.enabled,
          muted: t.muted,
        })),
        video: s.getVideoTracks().map((t) => ({
          id: t.id,
          readyState: t.readyState,
          enabled: t.enabled,
          muted: t.muted,
        })),
      }));
      const liveAudio = summary.filter((x) =>
        x.audio.some((t) => t.readyState === "live" && t.enabled)
      ).length;
      const liveVideo = summary.filter((x) =>
        x.video.some((t) => t.readyState === "live" && t.enabled)
      ).length;
      if (streams.length >= 2 && liveAudio >= 2 && liveVideo >= 2) {
        return { ok: true, videoCount: videos.length, streams: summary };
      }
      await wait(500);
    }
    const videos = [...document.querySelectorAll("video")];
    return {
      ok: false,
      videoCount: videos.length,
      hubText: document.body.innerText.slice(0, 500),
      streams: videos.map((v, idx) => {
        const s = v.srcObject;
        if (!(s instanceof MediaStream)) return { idx, empty: true };
        return {
          idx,
          audio: s.getAudioTracks().map((t) => t.readyState),
          video: s.getVideoTracks().map((t) => t.readyState),
        };
      }),
    };
  });

  return { page, context, media, errors };
}

async function main() {
  const teacherToken = await loginApi("teacher@institute.local");
  const sessionId = await ensureSession(teacherToken);
  console.log("sessionId", sessionId, "site", SITE);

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
    const teacherP = openClassroom(
      browser,
      "teacher@institute.local",
      sessionId
    );
    // Stagger so first peer establishes room before second joins
    await new Promise((r) => setTimeout(r, 1500));
    const studentP = openClassroom(
      browser,
      "student@institute.local",
      sessionId
    );

    const [teacher, student] = await Promise.all([teacherP, studentP]);

    console.log("teacher media", JSON.stringify(teacher.media, null, 2));
    console.log("student media", JSON.stringify(student.media, null, 2));
    if (teacher.errors.length)
      console.log("teacher page errors", teacher.errors.slice(0, 10));
    if (student.errors.length)
      console.log("student page errors", student.errors.slice(0, 10));

    const bothOk = teacher.media.ok && student.media.ok;
    if (!bothOk) {
      throw new Error("AV_SMOKE_FAIL: expected 2+ live audio and video streams per peer");
    }

    console.log("AV_SMOKE_OK", { sessionId });
    await teacher.context.close();
    await student.context.close();
  } finally {
    await browser.close();
  }
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
