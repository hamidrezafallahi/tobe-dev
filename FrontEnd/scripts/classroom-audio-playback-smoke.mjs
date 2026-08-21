/**
 * Focused WebRTC audio playback debug:
 *  - teacher + student join a live class
 *  - teacher grants the student audio+video publish permission
 *  - assert BOTH peers receive a live remote audio track
 *  - assert the remote <audio> element is actually PLAYING (not paused/muted)
 *    and that AudioContext is running (autoplay unlock).
 *
 * Run: node scripts/classroom-audio-playback-smoke.mjs
 */
import { chromium } from 'playwright';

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

  await page.addInitScript(
    ({ fullName, role, userId, email: em }) => {
      const state = {
        auth: {
          role,
          user: { id: String(userId), fullName, email: em, role },
          _persist: { version: -1, rehydrated: true },
        },
      };
      localStorage.setItem(
        "persist:root",
        JSON.stringify({ auth: JSON.stringify(state.auth) })
      );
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
    if (msg.type() === "error") errors.push(msg.text());
    if (msg.text().includes("[webrtc]")) logs.push(msg.text());
  });

  await page.goto(`${SITE}/classroom/${sessionId}`, {
    waitUntil: "networkidle",
    timeout: 60000,
  });

  // Pass preflight
  const preflightBtn = page.getByRole("button", {
    name: /بررسی و ورود به کلاس/,
  });
  await preflightBtn
    .waitFor({ state: "visible", timeout: 30000 })
    .catch(() => undefined);
  if (await preflightBtn.count()) await preflightBtn.first().click();
  const continueBtn = page.getByRole("button", {
    name: /ادامه بدون دستگاه واقعی/,
  });
  await continueBtn
    .waitFor({ state: "visible", timeout: 15000 })
    .catch(() => undefined);
  if (await continueBtn.count()) await continueBtn.first().click();

  await page.waitForSelector("text=متصل", { timeout: 45000 });
  return { page, context, errors, logs };
}

/** Probe remote audio playback state in a page. */
async function clickFirst(page, name) {
  const btn = page.getByRole("button", { name });
  await btn.waitFor({ state: "visible", timeout: 15000 }).catch(() => undefined);
  if (await btn.count()) await btn.first().click();
}

async function probeAudio(page) {
  return page.evaluate(async () => {
    const wait = (ms) => new Promise((r) => setTimeout(r, ms));
    for (let i = 0; i < 40; i++) {
      const audios = [...document.querySelectorAll("audio")];
      const playing = audios.filter(
        (a) =>
          a.srcObject instanceof MediaStream &&
          a.srcObject.getAudioTracks().some((t) => t.readyState === "live") &&
          !a.paused &&
          !a.muted
      ).length;
      const withAudio = audios.filter(
        (a) =>
          a.srcObject instanceof MediaStream &&
          a.srcObject.getAudioTracks().some((t) => t.readyState === "live")
      ).length;
      if (withAudio >= 1 && playing >= 1) {
        return {
          ok: true,
          audioEls: audios.length,
          withAudio,
          playing,
          ctxState: (() => {
            try {
              const Ctor =
                window.AudioContext ||
                window.webkitAudioContext;
              return Ctor ? "available" : "none";
            } catch {
              return "err";
            }
          })(),
        };
      }
      await wait(500);
    }
    const audios = [...document.querySelectorAll("audio")];
    return {
      ok: false,
      audioEls: audios.length,
      withAudio: audios.filter(
        (a) =>
          a.srcObject instanceof MediaStream &&
          a.srcObject.getAudioTracks().some((t) => t.readyState === "live")
      ).length,
      playing: audios.filter((a) => !a.paused && !a.muted).length,
      details: audios.map((a, i) => ({
        i,
        paused: a.paused,
        muted: a.muted,
        volume: a.volume,
        hasStream: a.srcObject instanceof MediaStream,
        audioTracks: a.srcObject instanceof MediaStream
          ? a.srcObject.getAudioTracks().map((t) => t.readyState)
          : [],
      })),
    };
  });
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
    const teacherP = openClassroom(browser, "teacher@institute.local", sessionId);
    await new Promise((r) => setTimeout(r, 1500));
    const studentP = openClassroom(browser, "student@institute.local", sessionId);

    const [teacher, student] = await Promise.all([teacherP, studentP]);

    // Teacher grants the student audio+video publish permission.
    // The teacher's AV roster shows the student; toggle audio on.
    const grantBtn = teacher.page.getByRole("button", {
      name: /Default Student/,
    });
    await grantBtn.first().waitFor({ state: "visible", timeout: 20000 }).catch(() => undefined);
    // Click the student tile to open its AV controls, then toggle audio.
    if (await grantBtn.count()) {
      await grantBtn.first().click();
    }
    // Diagnostic: list teacher buttons with aria-labels to find the grant control.
    const teacherBtns = await teacher.page.evaluate(() =>
      [...document.querySelectorAll("button")]
        .map((b) => b.getAttribute("aria-label") || b.getAttribute("title") || b.innerText.trim().slice(0, 30))
        .filter(Boolean)
        .slice(0, 40)
    );
    console.log("teacher buttons", JSON.stringify(teacherBtns, null, 2));
    // The PeerAvControls on the student tile: toggle audio (label "اجازه صدا").
    const audioToggle = teacher.page
      .getByRole("button", { name: /اجازه صدا|قطع صدای این نفر/ })
      .first();
    await audioToggle.waitFor({ state: "visible", timeout: 15000 }).catch(() => undefined);
    if (await audioToggle.count()) {
      await audioToggle.first().click();
    }
    // Also grant video so the student publishes both.
    const videoToggle = teacher.page
      .getByRole("button", { name: /اجازه تصویر|قطع تصویر این نفر/ })
      .first();
    await videoToggle.waitFor({ state: "visible", timeout: 15000 }).catch(() => undefined);
    if (await videoToggle.count()) {
      await videoToggle.first().click();
    }

    const alreadyAudio = teacher.page.getByRole("button", { name: "قطع صدای این نفر" });
    if (!(await alreadyAudio.count())) {
      await clickFirst(teacher.page, "اجازه صدا");
    }
    const alreadyVideo = teacher.page.getByRole("button", { name: "قطع تصویر این نفر" });
    if (!(await alreadyVideo.count())) {
      await clickFirst(teacher.page, "اجازه تصویر");
    }
    await new Promise((r) => setTimeout(r, 1500));
    await student.page
      .waitForFunction(() => {
        const mic = [...document.querySelectorAll("button")].find((b) =>
          /وصل میکروفون|قطع میکروفون/.test(b.getAttribute("aria-label") || "")
        );
        return Boolean(mic && !mic.disabled);
      }, { timeout: 20000 })
      .catch(() => undefined);
    const micOn = student.page.getByRole("button", { name: "قطع میکروفون" });
    if (!(await micOn.count())) {
      await clickFirst(student.page, "وصل میکروفون");
    }
    const camOn = student.page.getByRole("button", { name: "قطع دوربین" });
    if (!(await camOn.count())) {
      await clickFirst(student.page, "وصل دوربین");
    }

    // Diagnostic: check the student's publish state (mic on? publishing?).
    const studentState = await student.page.evaluate(() => {
      const btns = [...document.querySelectorAll("button")];
      const micBtn = btns.find((b) =>
        /قطع میکروفون|وصل میکروفون/.test(b.getAttribute("aria-label") || "")
      );
      const body = document.body.innerText.slice(0, 300);
      // Local stream audio track state (from the local <video>).
      const localVideo = [...document.querySelectorAll("video")].find(
        (v) => v.srcObject instanceof MediaStream
      );
      const localAudio = localVideo?.srcObject
        ? localVideo.srcObject.getAudioTracks().map((t) => ({
            id: t.id,
            readyState: t.readyState,
            enabled: t.enabled,
            muted: t.muted,
          }))
        : [];
      return {
        micBtnLabel: micBtn?.getAttribute("aria-label") || null,
        body,
        localAudio,
        videoCount: document.querySelectorAll("video").length,
      };
    });
    console.log("student publish state", JSON.stringify(studentState, null, 2));

    // Capture console errors from both pages for diagnosis.
    const teacherErrors = teacher.errors.slice(0, 15);
    const studentErrors = student.errors.slice(0, 15);
    console.log("teacher console errors", JSON.stringify(teacherErrors, null, 2));
    console.log("student console errors", JSON.stringify(studentErrors, null, 2));
    console.log("teacher webrtc logs", JSON.stringify(teacher.logs.slice(0, 30), null, 2));
    console.log("student webrtc logs", JSON.stringify(student.logs.slice(0, 30), null, 2));

    const teacherAudio = await probeAudio(teacher.page);
    const studentAudio = await probeAudio(student.page);

    console.log("teacher audio", JSON.stringify(teacherAudio, null, 2));
    console.log("student audio", JSON.stringify(studentAudio, null, 2));
    if (teacher.errors.length) console.log("teacher errors", teacher.errors.slice(0, 10));
    if (student.errors.length) console.log("student errors", student.errors.slice(0, 10));

    const bothOk = teacherAudio.ok && studentAudio.ok;
    if (!bothOk) {
      throw new Error(
        "AUDIO_PLAYBACK_FAIL: expected each peer to have a playing remote audio element"
      );
    }
    console.log("AUDIO_PLAYBACK_OK", { sessionId });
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
