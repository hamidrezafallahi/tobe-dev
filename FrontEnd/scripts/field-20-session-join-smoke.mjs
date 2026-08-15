/**
 * P083 — 20 internal session Join success smoke against a live API.
 * Run: API_URL=http://localhost:8080 SESSIONS=20 npm run smoke:field-20-join
 *
 * Does not replace FieldSessionJoinTests (CI). Use for staging after deploy.
 */
import * as signalR from "@microsoft/signalr";

const API = process.env.API_URL || "http://localhost:8080";
const SESSIONS = Math.min(Math.max(Number(process.env.SESSIONS || 20), 1), 20);

async function login(email, password) {
  const res = await fetch(`${API}/api/Identity/login`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ email, password }),
  });
  const data = await res.json();
  if (!data.isSuccess) throw new Error(`login failed ${email}: ${data.error}`);
  return data.data.accessToken;
}

async function api(token, method, path, body) {
  const res = await fetch(`${API}${path}`, {
    method,
    headers: {
      Authorization: `Bearer ${token}`,
      "Content-Type": "application/json",
    },
    body: body == null ? undefined : JSON.stringify(body),
  });
  const data = await res.json().catch(() => ({}));
  if (!res.ok || data.isSuccess === false) {
    throw new Error(`${method} ${path}: ${data.error || res.status}`);
  }
  return data.data;
}

function connect(token) {
  return new signalR.HubConnectionBuilder()
    .withUrl(`${API}/hubs/classroom`, { accessTokenFactory: () => token })
    .configureLogging(signalR.LogLevel.None)
    .build();
}

async function nextOccurrenceId(token, classId) {
  const slotHour = 8 + (Math.floor(Math.random() * 8) % 8);
  const day = new Date().getUTCDay();
  await api(token, "POST", "/api/Schedules", {
    classId,
    dayOfWeek: day,
    startTime: `${String(slotHour).padStart(2, "0")}:00:00`,
    endTime: `${String(slotHour + 1).padStart(2, "0")}:00:00`,
  });
  const gen = await api(token, "POST", "/api/Occurrences/generate", {
    classId,
    weeksAhead: 4,
  });
  const occ = gen.occurrences?.[0] || gen.Occurrences?.[0];
  if (!occ?.id && !occ?.Id) throw new Error("no occurrence");
  return occ.id ?? occ.Id;
}

async function runOne(teacherToken, studentToken, classId, index) {
  const occurrenceId = await nextOccurrenceId(teacherToken, classId);
  const session = await api(teacherToken, "POST", "/api/LiveSessions/open", {
    classId,
    occurrenceId,
  });
  const sessionId = session.id ?? session.Id;
  const teacherHub = connect(teacherToken);
  const studentHub = connect(studentToken);
  const teacherOk = new Promise((resolve, reject) => {
    const t = setTimeout(() => reject(new Error("teacher RoomState timeout")), 8000);
    teacherHub.on("RoomState", () => {
      clearTimeout(t);
      resolve(true);
    });
  });
  const studentOk = new Promise((resolve, reject) => {
    const t = setTimeout(() => reject(new Error("student RoomState timeout")), 8000);
    studentHub.on("RoomState", () => {
      clearTimeout(t);
      resolve(true);
    });
  });
  await teacherHub.start();
  await studentHub.start();
  await teacherHub.invoke("JoinRoom", sessionId);
  await studentHub.invoke("JoinRoom", sessionId);
  await Promise.all([teacherOk, studentOk]);
  try {
    await teacherHub.invoke("LeaveRoom");
    await studentHub.invoke("LeaveRoom");
  } catch {
    /* ignore */
  }
  await teacherHub.stop();
  await studentHub.stop();
  await api(teacherToken, "POST", `/api/LiveSessions/${sessionId}/close`, {});
  return { index, sessionId, ok: true };
}

async function main() {
  const teacherToken = await login("teacher@institute.local", "ChangeMe!123");
  const directorToken = await login("director@institute.local", "ChangeMe!123");
  const ice = await api(teacherToken, "GET", "/api/LiveSessions/ice-servers");
  const urls = (ice.iceServers || ice.IceServers || []).map((s) => s.urls || s.Urls || "");
  if (!urls.some((u) => String(u).toLowerCase().startsWith("stun:"))) {
    throw new Error("ice-servers missing stun");
  }
  if (!urls.some((u) => String(u).toLowerCase().startsWith("turn:"))) {
    throw new Error("ice-servers missing turn");
  }

  const classes = await api(directorToken, "GET", "/api/Classes");
  const list = Array.isArray(classes) ? classes : [];
  let classId = list[0]?.id ?? list[0]?.Id;
  if (!classId) throw new Error("no class");

  const students = await api(directorToken, "GET", "/api/Users?role=Student");
  const student = (Array.isArray(students) ? students : [])[0];
  if (!student) throw new Error("no student");
  const studentId = student.id ?? student.Id;
  try {
    await api(directorToken, "POST", `/api/Classes/${classId}/enroll`, {
      studentUserId: studentId,
    });
  } catch {
    /* may already be enrolled */
  }
  const studentToken = await login(
    student.email || student.Email,
    "ChangeMe!123"
  ).catch(() => login(student.email || student.Email, "Student#12345"));

  let succeeded = 0;
  const failures = [];
  for (let i = 0; i < SESSIONS; i++) {
    try {
      await runOne(teacherToken, studentToken, classId, i + 1);
      succeeded++;
    } catch (err) {
      failures.push(`#${i + 1}: ${err instanceof Error ? err.message : String(err)}`);
      // try a fresh class if open conflicted
      if (/open|occurrence|exists/i.test(String(err))) {
        const created = await api(directorToken, "POST", "/api/Classes", {
          title: `F83smoke ${Date.now()}`.slice(0, 20),
          level: "B1",
          termId: (await api(directorToken, "GET", "/api/Terms"))[0]?.id,
          teacherUserId: (await api(directorToken, "GET", "/api/Users?role=Teacher"))[0]?.id,
          capacity: 10,
        });
        classId = created.id ?? created.Id;
        await api(directorToken, "POST", `/api/Classes/${classId}/enroll`, {
          studentUserId: studentId,
        }).catch(() => undefined);
      }
    }
  }

  const rate = SESSIONS === 0 ? 0 : (succeeded / SESSIONS) * 100;
  const report = {
    phase: "P083",
    sessionAttempts: SESSIONS,
    joinSuccesses: succeeded,
    joinSuccessRatePercent: Number(rate.toFixed(2)),
    failures,
  };
  console.log("P083_JOIN_SUCCESS_REPORT", JSON.stringify(report));
  if (succeeded < SESSIONS) {
    console.error("FIELD_20_JOIN_FAIL", report);
    process.exit(1);
  }
  console.log("P083_FIELD_20_JOIN_OK");
}

main().catch((err) => {
  console.error("FIELD_20_JOIN_FAIL", err);
  process.exit(1);
});
