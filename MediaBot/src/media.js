/*
 * Pure helpers for the media bot: where a stored file lives, what ffprobe says about it, how big the published
 * picture is, and the ffmpeg command that decodes it to raw frames. No I/O here except runFfprobe, so the rules
 * are unit-tested (test/media.test.js).
 */
import { spawn } from "node:child_process";
import path from "node:path";

/** Audio sent into the room: 48 kHz, stereo, 16-bit; one frame every 10 ms (what WebRTC's Opus encoder takes). */
export const AUDIO = { sampleRate: 48_000, channels: 2, frameMs: 10 };
export const AUDIO_FRAME_SAMPLES = (AUDIO.sampleRate * AUDIO.frameMs) / 1000;
export const AUDIO_FRAME_BYTES = AUDIO_FRAME_SAMPLES * AUDIO.channels * 2;

/** Largest picture published, and the highest frame rate. Smaller files keep their own size. */
export const VIDEO_LIMITS = { maxWidth: 1920, maxHeight: 1080, maxFps: 30, defaultFps: 25 };

/**
 * A stored library path ("/uploads/library/x.mp4") as a path under the media root, or null when it is empty or
 * would leave the root ("..", absolute tricks). Same rule as the API's LibraryPlayback.FullPath.
 */
export function resolveMediaPath(mediaRoot, storedPath) {
  if (typeof storedPath !== "string" || !storedPath.trim()) return null;
  const segments = storedPath.split(/[\\/]+/).filter(Boolean);
  if (!segments.length || segments.some((s) => s === "." || s === ".." || s.includes(":"))) return null;
  const root = path.resolve(mediaRoot);
  const full = path.resolve(root, ...segments);
  return full.startsWith(root + path.sep) ? full : null;
}

/** "30000/1001" → 29.97; nonsense → null. */
export function parseRate(rate) {
  if (typeof rate !== "string") return null;
  const [n, d] = rate.split("/").map(Number);
  const fps = d ? n / d : n;
  return Number.isFinite(fps) && fps > 0 ? fps : null;
}

/** The facts the player needs from ffprobe's JSON (-show_streams -show_format). */
export function readProbe(json) {
  const streams = Array.isArray(json?.streams) ? json.streams : [];
  // Cover art in an MP3/M4A is a "video" stream too; it is not something to play.
  const video = streams.find((s) => s.codec_type === "video" && !(s.disposition && s.disposition.attached_pic === 1));
  const audio = streams.find((s) => s.codec_type === "audio");
  const duration = Number(json?.format?.duration);
  return {
    durationSec: Number.isFinite(duration) && duration > 0 ? duration : null,
    hasAudio: Boolean(audio),
    video: video && video.width > 0 && video.height > 0
      ? { width: video.width, height: video.height, fps: parseRate(video.avg_frame_rate) ?? parseRate(video.r_frame_rate) }
      : null,
  };
}

/** Fit the picture inside the limits, keep its shape, even sides (I420 needs them). Never scaled up. */
export function outputLayout(video, limits = VIDEO_LIMITS) {
  if (!video) return null;
  const scale = Math.min(1, limits.maxWidth / video.width, limits.maxHeight / video.height);
  const even = (x) => Math.max(2, Math.floor((x * scale) / 2) * 2);
  const fps = Math.min(limits.maxFps, Math.round(video.fps ?? limits.defaultFps)) || limits.defaultFps;
  return { width: even(video.width), height: even(video.height), fps };
}

/** Bytes of one I420 frame. */
export function i420Size(width, height) {
  return width * height + 2 * ((width / 2) * (height / 2));
}

/** Video bitrate cap for the published track: about 0.08 bits per pixel per frame, between 600 kbps and 4 Mbps. */
export function videoBitrate(layout) {
  if (!layout) return 0;
  return Math.round(Math.min(4_000_000, Math.max(600_000, layout.width * layout.height * layout.fps * 0.08)));
}

/**
 * ffmpeg arguments: decode from `position`, at real-time speed (-re), raw I420 video to stdout and raw PCM audio
 * to fd 3. `stillFrame` decodes a single picture (shown after a seek while paused) and no sound.
 */
export function ffmpegArgs({ file, position, layout, hasAudio, stillFrame = false }) {
  const args = ["-hide_banner", "-loglevel", "error", "-nostdin"];
  if (!stillFrame) args.push("-re");
  if (position > 0) args.push("-ss", position.toFixed(3));
  args.push("-i", file);
  if (layout) {
    args.push(
      "-map", "0:v:0",
      "-vf", `scale=${layout.width}:${layout.height}:flags=bicubic,fps=${layout.fps},format=yuv420p`,
      "-f", "rawvideo", "-pix_fmt", "yuv420p"
    );
    if (stillFrame) args.push("-frames:v", "1");
    args.push("pipe:1");
  }
  if (hasAudio && !stillFrame) {
    args.push(
      "-map", "0:a:0",
      "-ac", String(AUDIO.channels), "-ar", String(AUDIO.sampleRate),
      "-f", "s16le", "-acodec", "pcm_s16le",
      "pipe:3"
    );
  }
  return args;
}

/** ffprobe the file; rejects when ffprobe fails or the file has nothing to play. */
export function runFfprobe(ffprobe, file) {
  return new Promise((resolve, reject) => {
    const child = spawn(ffprobe, ["-v", "error", "-print_format", "json", "-show_streams", "-show_format", file], {
      stdio: ["ignore", "pipe", "pipe"],
    });
    let out = "";
    let err = "";
    child.stdout.on("data", (d) => (out += d));
    child.stderr.on("data", (d) => (err += d));
    child.on("error", reject);
    child.on("close", (code) => {
      if (code !== 0) return reject(new Error(`ffprobe failed (${code}): ${err.trim().slice(-300)}`));
      try {
        const info = readProbe(JSON.parse(out));
        if (!info.hasAudio && !info.video) return reject(new Error("The file has no audio or video to play."));
        resolve(info);
      } catch (e) {
        reject(e);
      }
    });
  });
}
