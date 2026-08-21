/**
 * End-to-end AV smoke: two browsers join classroom with fake cam/mic,
 * assert local + remote MediaStreams have live audio and video tracks.
 *
 * Run: npx playwright install chromium && node scripts/classroom-av-smoke.mjs
 */
import { chromium, firefox } from "playwright";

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
  const engine = (process.env.WEBRTC_BROWSER || "chrome").toLowerCase();
  const context = await browser.newContext({
    locale: "fa-IR",
    ...(engine === "firefox" ? {} : { permissions: ["camera", "microphone"] }),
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
  const logs = [];
  page.on("pageerror", (e) => errors.push(String(e)));
  page.on("console", (msg) => {
    const text = msg.text();
    if (msg.type() === "error") errors.push(text);
    if (text.includes("[webrtc]") || text.includes("handleSignal") || text.includes("ICE") || text.includes("SignalR")) {
      logs.push(text);
    }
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
  await page
    .waitForFunction(
      () => /[۲2]\s*\/\s*[۱1]0/.test(document.body.innerText),
      null,
      { timeout: 30000 }
    )
    .catch(() => undefined);
  return { page, context, errors, logs };
}

async function probePeerMedia(page, { minLiveAudio = 1, minLiveVideo = 1, minStreams = 2 } = {}) {
  return page.evaluate(
    async ({ minLiveAudio, minLiveVideo, minStreams }) => {
      const wait = (ms) => new Promise((r) => setTimeout(r, ms));
      const summarize = () => {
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
          x.audio.some((t) => t.readyState === "live" && t.enabled && !t.muted)
        ).length;
        const liveVideo = summary.filter((x) =>
          x.video.some((t) => t.readyState === "live" && t.enabled && !t.muted)
        ).length;
        return { videos: videos.length, streams: summary, liveAudio, liveVideo };
      };

      for (let i = 0; i < 60; i++) {
        const snap = summarize();
        if (
          snap.streams.length >= minStreams &&
          snap.liveAudio >= minLiveAudio &&
          snap.liveVideo >= minLiveVideo
        ) {
          return { ok: true, ...snap };
        }
        await wait(500);
      }
      return { ok: false, hubText: document.body.innerText.slice(0, 500), ...summarize() };
    },
    { minLiveAudio, minLiveVideo, minStreams }
  );
}

async function clickFirst(page, name) {
  const btn = page.getByRole("button", { name });
  await btn.waitFor({ state: "visible", timeout: 15000 }).catch(() => undefined);
  if (await btn.count()) await btn.first().click();
}

async function grantAv(page) {
  const alreadyAudio = page.getByRole("button", { name: "قطع صدای این نفر" });
  if (!(await alreadyAudio.count())) {
    await clickFirst(page, "اجازه صدا");
  }
  const alreadyVideo = page.getByRole("button", { name: "قطع تصویر این نفر" });
  if (!(await alreadyVideo.count())) {
    await clickFirst(page, "اجازه تصویر");
  }
}

async function enableDock(page) {
  await page
    .waitForFunction(() => {
      const mic = [...document.querySelectorAll("button")].find((b) =>
        /وصل میکروفون|قطع میکروفون/.test(b.getAttribute("aria-label") || "")
      );
      return Boolean(mic && !mic.disabled);
    }, { timeout: 20000 })
    .catch(() => undefined);
  const micOn = page.getByRole("button", { name: "قطع میکروفون" });
  if (!(await micOn.count())) {
    await clickFirst(page, "وصل میکروفون");
  }
  const camOn = page.getByRole("button", { name: "قطع دوربین" });
  if (!(await camOn.count())) {
    await clickFirst(page, "وصل دوربین");
  }
}

async function main() {
  const teacherToken = await loginApi("teacher@institute.local");
  const sessionId = await ensureSession(teacherToken);
  console.log("sessionId", sessionId, "site", SITE);

  const engine = (process.env.WEBRTC_BROWSER || "chrome").toLowerCase();
  const browser =
    engine === "firefox"
      ? await firefox.launch({
          headless: true,
          firefoxUserPrefs: {
            "media.navigator.streams.fake": true,
            "media.navigator.permission.disabled": true,
          },
        })
      : await chromium.launch({
          channel: "chrome",
          headless: true,
          args: [
            "--use-fake-ui-for-media-stream",
            "--use-fake-device-for-media-stream",
            "--autoplay-policy=no-user-gesture-required",
          ],
        });
  console.log("browser", engine);

  try {
    const teacherP = openClassroom(
      browser,
      "teacher@institute.local",
      sessionId
    );
    await new Promise((r) => setTimeout(r, 4000));
    const studentP = openClassroom(
      browser,
      "student@institute.local",
      sessionId
    );

    const [teacher, student] = await Promise.all([teacherP, studentP]);

    const teacherToStudent = await probePeerMedia(student.page, {
      minLiveAudio: 1,
      minLiveVideo: 1,
    });
    console.log("teacher → student", JSON.stringify(teacherToStudent, null, 2));
    console.log("teacher errors", JSON.stringify(teacher.errors.slice(0, 20), null, 2));
    console.log("student errors", JSON.stringify(student.errors.slice(0, 20), null, 2));
    console.log("teacher webrtc", JSON.stringify(teacher.logs.slice(0, 40), null, 2));
    console.log("student webrtc", JSON.stringify(student.logs.slice(0, 40), null, 2));
    if (!teacherToStudent.ok) {
      throw new Error("AV_SMOKE_FAIL: teacher camera/mic did not reach the student");
    }

    await grantAv(teacher.page);
    await new Promise((r) => setTimeout(r, 1500));
    await enableDock(student.page);
    await new Promise((r) => setTimeout(r, 2000));

    const studentDock = await student.page.evaluate(() => {
      const videos = [...document.querySelectorAll("video")];
      const local = videos.find((v) => v.muted && v.srcObject instanceof MediaStream);
      const s = local?.srcObject;
      return s instanceof MediaStream
        ? {
            audio: s.getAudioTracks().map((t) => ({ enabled: t.enabled, muted: t.muted })),
            video: s.getVideoTracks().map((t) => ({ enabled: t.enabled, muted: t.muted })),
          }
        : null;
    });
    console.log("student local after dock", JSON.stringify(studentDock));

    const studentToTeacher = await probePeerMedia(teacher.page, {
      minLiveAudio: 2,
      minLiveVideo: 2,
    });
    console.log("student → teacher", JSON.stringify(studentToTeacher, null, 2));
    if (!studentToTeacher.ok) {
      throw new Error("AV_SMOKE_FAIL: student camera/mic did not reach the teacher");
    }

    if (teacher.errors.length)
      console.log("teacher page errors", teacher.errors.slice(0, 10));
    if (student.errors.length)
      console.log("student page errors", student.errors.slice(0, 10));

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
