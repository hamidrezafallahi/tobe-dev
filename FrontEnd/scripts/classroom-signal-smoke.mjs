/**
 * Smoke test: two SignalR clients join an open live session and exchange a signal.
 * Run: node scripts/classroom-signal-smoke.mjs
 */
import * as signalR from "@microsoft/signalr";

const API = process.env.API_URL || "http://localhost:8080";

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

async function ensureSession(token) {
  const headers = {
    Authorization: `Bearer ${token}`,
    "Content-Type": "application/json",
  };
  const active = await fetch(`${API}/api/LiveSessions/active`, { headers }).then((r) => r.json());
  if (active.isSuccess && Array.isArray(active.data) && active.data.length) {
    return active.data[0].id;
  }
  const classes = await fetch(`${API}/api/Classes`, { headers }).then((r) => r.json());
  const cls = classes.data?.[0];
  if (!cls) throw new Error("no class");
  const opened = await fetch(`${API}/api/LiveSessions/open`, {
    method: "POST",
    headers,
    body: JSON.stringify({ classId: cls.id }),
  }).then((r) => r.json());
  if (!opened.isSuccess) throw new Error(opened.error || "open failed");
  return opened.data.id;
}

function connect(token) {
  return new signalR.HubConnectionBuilder()
    .withUrl(`${API}/hubs/classroom`, {
      accessTokenFactory: () => token,
    })
    .configureLogging(signalR.LogLevel.Warning)
    .build();
}

async function main() {
  const teacherToken = await login("teacher@institute.local", "ChangeMe!123");
  const studentToken = await login("student@institute.local", "ChangeMe!123");
  const sessionId = await ensureSession(teacherToken);
  console.log("sessionId", sessionId);

  const teacher = connect(teacherToken);
  const student = connect(studentToken);

  let teacherRoom = null;
  let studentRoom = null;
  let teacherGotSignal = false;
  let studentGotSignal = false;

  teacher.on("RoomState", (s) => {
    teacherRoom = s;
  });
  student.on("RoomState", (s) => {
    studentRoom = s;
  });
  teacher.on("Signal", (msg) => {
    teacherGotSignal = true;
    console.log("teacher got signal from", msg.fromConnectionId, msg.payload?.type);
  });
  student.on("Signal", (msg) => {
    studentGotSignal = true;
    console.log("student got signal from", msg.fromConnectionId, msg.payload?.type);
  });
  teacher.on("UserJoined", (p) => console.log("teacher sees UserJoined", p.fullName, p.connectionId));

  await teacher.start();
  await teacher.invoke("JoinRoom", sessionId);
  await new Promise((r) => setTimeout(r, 500));

  await student.start();
  await student.invoke("JoinRoom", sessionId);
  await new Promise((r) => setTimeout(r, 800));

  if (!teacherRoom?.selfConnectionId) throw new Error("teacher RoomState missing");
  if (!studentRoom?.selfConnectionId) throw new Error("student RoomState missing");
  if (!studentRoom.peers?.length) throw new Error("student should see teacher as peer");

  // Exchange offer-like signal teacher -> student
  await teacher.invoke("SendSignal", studentRoom.selfConnectionId, {
    type: "offer",
    sdp: "v=0-smoke-test",
  });
  await new Promise((r) => setTimeout(r, 500));
  if (!studentGotSignal) throw new Error("student did not receive Signal");

  await student.invoke("SendSignal", teacherRoom.selfConnectionId, {
    type: "answer",
    sdp: "v=0-smoke-answer",
  });
  await new Promise((r) => setTimeout(r, 500));
  if (!teacherGotSignal) throw new Error("teacher did not receive Signal");

  // Chat
  await student.invoke("SendChat", "hello classroom");
  await new Promise((r) => setTimeout(r, 300));

  await teacher.invoke("LeaveRoom");
  await student.invoke("LeaveRoom");
  await teacher.stop();
  await student.stop();

  console.log("SMOKE_OK", {
    sessionId,
    teacherConn: teacherRoom.selfConnectionId,
    studentConn: studentRoom.selfConnectionId,
    studentPeers: studentRoom.peers.length,
  });
}

main().catch((err) => {
  console.error("SMOKE_FAIL", err);
  process.exit(1);
});
