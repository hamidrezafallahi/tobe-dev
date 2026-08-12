/**
 * Capacity smoke: up to 10 distinct users join; last sees N-1 peers; signals deliver; 11th rejected.
 */
import * as signalR from "@microsoft/signalr";

const API = process.env.API_URL || "http://localhost:8080";
const N = Math.min(Number(process.env.PEER_COUNT || 10), 10);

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
  if (active.isSuccess && active.data?.length) return active.data[0].id;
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
    .withUrl(`${API}/hubs/classroom`, { accessTokenFactory: () => token })
    .configureLogging(signalR.LogLevel.None)
    .build();
}

async function main() {
  const teacherToken = await login("teacher@institute.local", "ChangeMe!123");
  const sessionId = await ensureSession(teacherToken);
  const directorToken = await login("director@institute.local", "ChangeMe!123");

  const seedEmails = [
    "teacher@institute.local",
    "student@institute.local",
    "staff@institute.local",
    "developer@institute.local",
    "director@institute.local",
  ];

  const headers = {
    Authorization: `Bearer ${directorToken}`,
    "Content-Type": "application/json",
  };

  const emails = [...seedEmails];
  for (let i = emails.length; i < N; i++) {
    const email = `cappeer${i}@test.local`;
    emails.push(email);
    await fetch(`${API}/api/Users`, {
      method: "POST",
      headers,
      body: JSON.stringify({
        email,
        password: "ChangeMe!123",
        fullName: `Capacity Peer ${i}`,
        role: "Student",
      }),
    });
  }

  const tokens = [];
  for (const email of emails.slice(0, N)) {
    tokens.push(await login(email, "ChangeMe!123"));
  }

  const clients = [];
  for (let i = 0; i < tokens.length; i++) {
    const conn = connect(tokens[i]);
    const state = {
      room: null,
      signals: 0,
      joinedSeen: 0,
      peersByConn: new Set(),
    };
    conn.on("RoomState", (s) => {
      state.room = s;
      for (const p of s.peers || []) state.peersByConn.add(p.connectionId);
    });
    conn.on("Signal", () => {
      state.signals += 1;
    });
    conn.on("UserJoined", (p) => {
      state.joinedSeen += 1;
      if (p.connectionId) state.peersByConn.add(p.connectionId);
    });
    await conn.start();
    await conn.invoke("JoinRoom", sessionId);
    clients.push({ conn, state, email: emails[i] });
    await new Promise((r) => setTimeout(r, 250));
  }

  await new Promise((r) => setTimeout(r, 1200));

  const count = clients.length;
  const last = clients[count - 1];
  if ((last.state.room?.peers?.length ?? 0) !== count - 1) {
    throw new Error(
      `last joiner expected ${count - 1} peers in RoomState, got ${last.state.room?.peers?.length}`
    );
  }

  for (const c of clients) {
    if (c.state.peersByConn.size !== count - 1) {
      throw new Error(
        `${c.email} knows ${c.state.peersByConn.size} peers, expected ${count - 1}`
      );
    }
  }

  const from = clients[0];
  for (let i = 1; i < clients.length; i++) {
    const to = clients[i].state.room.selfConnectionId;
    await from.conn.invoke("SendSignal", to, { type: "offer", sdp: `cap-${i}` });
  }
  await new Promise((r) => setTimeout(r, 1000));
  for (let i = 1; i < clients.length; i++) {
    if (clients[i].state.signals < 1) throw new Error(`client ${i} got no signal`);
  }

  // 11th reject
  const overflowEmail = `overflow${Date.now()}@test.local`;
  await fetch(`${API}/api/Users`, {
    method: "POST",
    headers,
    body: JSON.stringify({
      email: overflowEmail,
      password: "ChangeMe!123",
      fullName: "Overflow",
      role: "Student",
    }),
  });
  const overflowTok = await login(overflowEmail, "ChangeMe!123");
  const overflow = connect(overflowTok);
  await overflow.start();
  let rejected = false;
  try {
    await overflow.invoke("JoinRoom", sessionId);
  } catch {
    rejected = true;
  }
  await overflow.stop();
  if (count >= 10 && !rejected) throw new Error("11th join should be rejected");

  for (const c of clients) {
    try {
      await c.conn.invoke("LeaveRoom");
    } catch {}
    await c.conn.stop();
  }

  console.log("CAPACITY_OK", { joined: count, sessionId, eleventhRejected: rejected });
}

main().catch((err) => {
  console.error("CAPACITY_FAIL", err);
  process.exit(1);
});
