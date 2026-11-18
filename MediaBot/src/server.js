/*
 * Media bot: plays a classroom's shared file into its LiveKit room (Media__SharedPlayback=server).
 * Commanded only by the API over the internal Docker network; every request is signed (src/auth.js).
 *
 *   POST /players/start    { room, token, file, position, playing } → { durationSec, hasAudio, hasVideo }
 *   POST /players/command  { room, action: "play"|"pause"|"seek", position }
 *   POST /players/stop     { room }
 *   GET  /health
 *
 * Environment:
 *   PORT                (default 8090)
 *   LIVEKIT_URL         LiveKit signaling URL as seen from this container, e.g. ws://livekit:7880
 *   LIVEKIT_API_SECRET  same secret the API signs with (also verifies the API's requests)
 *   MEDIA_ROOT          folder that holds "uploads/…" (the API's wwwroot), mounted read-only
 *   FFMPEG_PATH / FFPROBE_PATH (default: on PATH)
 */
import http from "node:http";

import { verify } from "./auth.js";
import { resolveMediaPath, runFfprobe } from "./media.js";
import { RoomPlayer } from "./player.js";

const config = {
  port: Number(process.env.PORT || 8090),
  livekitUrl: process.env.LIVEKIT_URL || "",
  secret: process.env.LIVEKIT_API_SECRET || "",
  mediaRoot: process.env.MEDIA_ROOT || "/media",
  ffmpeg: process.env.FFMPEG_PATH || "ffmpeg",
  ffprobe: process.env.FFPROBE_PATH || "ffprobe",
};

const MAX_BODY_BYTES = 64 * 1024;
const ROOM_NAME = /^[A-Za-z0-9_-]{1,128}$/;

function log(level, message) {
  const line = `${new Date().toISOString()} ${level.toUpperCase()} ${message}`;
  (level === "error" ? console.error : console.log)(line);
}

/** room name → player */
const players = new Map();
/** room name → tail of that room's command chain, so commands for one room run one after another */
const queues = new Map();

function serially(room, task) {
  const prev = queues.get(room) ?? Promise.resolve();
  const next = prev.catch(() => {}).then(task);
  queues.set(room, next);
  void next.finally(() => {
    if (queues.get(room) === next) queues.delete(room);
  }).catch(() => {});
  return next;
}

class HttpError extends Error {
  constructor(status, message) {
    super(message);
    this.status = status;
  }
}

async function start({ room, token, file, position, playing }) {
  if (typeof token !== "string" || !token) throw new HttpError(400, "token is required");
  const full = resolveMediaPath(config.mediaRoot, file);
  if (!full) throw new HttpError(400, "file is not a stored media path");

  let info;
  try {
    info = await runFfprobe(config.ffprobe, full);
  } catch (err) {
    throw new HttpError(422, err.message);
  }

  await players.get(room)?.close();
  const player = new RoomPlayer({
    roomName: room,
    livekitUrl: config.livekitUrl,
    token,
    file: full,
    info,
    ffmpeg: config.ffmpeg,
    log,
    onClosed: (p) => {
      if (players.get(room) === p) players.delete(room);
    },
  });
  players.set(room, player);
  try {
    await player.open();
  } catch (err) {
    await player.close();
    throw new HttpError(502, `could not join the LiveKit room: ${err.message}`);
  }
  player.apply(playing ? "play" : "seek", Number(position) || 0);
  return { durationSec: info.durationSec, hasAudio: info.hasAudio, hasVideo: Boolean(player.layout) };
}

function command({ room, action, position }) {
  if (!["play", "pause", "seek"].includes(action)) throw new HttpError(400, "unknown action");
  const player = players.get(room);
  if (!player) throw new HttpError(404, "no player in this room");
  player.apply(action, Number(position) || 0);
  return { position: player.currentPosition(), playing: player.playing };
}

async function stop({ room }) {
  await players.get(room)?.close();
  return { stopped: true };
}

const routes = { "/players/start": start, "/players/command": command, "/players/stop": stop };

function send(res, status, body) {
  const json = JSON.stringify(body);
  res.writeHead(status, { "Content-Type": "application/json", "Content-Length": Buffer.byteLength(json) });
  res.end(json);
}

function readBody(req) {
  return new Promise((resolve, reject) => {
    let size = 0;
    const chunks = [];
    req.on("data", (c) => {
      size += c.length;
      if (size > MAX_BODY_BYTES) {
        reject(new HttpError(413, "body too large"));
        req.destroy();
        return;
      }
      chunks.push(c);
    });
    req.on("end", () => resolve(Buffer.concat(chunks).toString("utf8")));
    req.on("error", reject);
  });
}

const server = http.createServer(async (req, res) => {
  const url = new URL(req.url ?? "/", "http://bot");
  try {
    if (req.method === "GET" && url.pathname === "/health") {
      return send(res, 200, { ok: true, players: players.size });
    }
    const handler = routes[url.pathname];
    if (req.method !== "POST" || !handler) throw new HttpError(404, "not found");

    const body = await readBody(req);
    const signed = verify(config.secret, {
      timestamp: req.headers["x-mediabot-timestamp"],
      signature: req.headers["x-mediabot-signature"],
      method: req.method,
      pathname: url.pathname,
      body,
    });
    if (!signed) throw new HttpError(401, "bad signature");

    let input;
    try {
      input = JSON.parse(body);
    } catch {
      throw new HttpError(400, "body must be JSON");
    }
    if (typeof input?.room !== "string" || !ROOM_NAME.test(input.room)) throw new HttpError(400, "room is required");

    const result = await serially(input.room, () => handler(input));
    send(res, 200, result);
  } catch (err) {
    const status = err instanceof HttpError ? err.status : 500;
    if (status >= 500) log("error", `${req.method} ${url.pathname}: ${err.stack || err.message}`);
    send(res, status, { error: err.message });
  }
});

if (!config.secret || !config.livekitUrl) {
  log("error", "LIVEKIT_URL and LIVEKIT_API_SECRET are required.");
  process.exit(1);
}

server.listen(config.port, () => log("info", `media bot listening on :${config.port} (LiveKit ${config.livekitUrl})`));

async function shutdown() {
  log("info", "shutting down");
  server.close();
  await Promise.allSettled([...players.values()].map((p) => p.close()));
  process.exit(0);
}
process.on("SIGTERM", shutdown);
process.on("SIGINT", shutdown);
