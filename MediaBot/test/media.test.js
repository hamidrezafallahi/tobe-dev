import assert from "node:assert/strict";
import path from "node:path";
import { test } from "node:test";

import { ffmpegArgs, i420Size, outputLayout, parseRate, readProbe, resolveMediaPath, videoBitrate } from "../src/media.js";
import { sign, verify } from "../src/auth.js";

test("stored paths stay under the media root", () => {
  const root = path.resolve("/media");
  assert.equal(resolveMediaPath(root, "/uploads/library/a.mp4"), path.join(root, "uploads", "library", "a.mp4"));
  assert.equal(resolveMediaPath(root, String.raw`uploads\library\a.mp4`), path.join(root, "uploads", "library", "a.mp4"));
  for (const bad of ["", "   ", "/", "../etc/passwd", "/uploads/../../etc/passwd", "C:/x.mp4", null, 7]) {
    assert.equal(resolveMediaPath(root, bad), null, String(bad));
  }
});

test("frame rates parse", () => {
  assert.equal(parseRate("25/1"), 25);
  assert.ok(Math.abs(parseRate("30000/1001") - 29.97) < 0.01);
  assert.equal(parseRate("0/0"), null);
  assert.equal(parseRate(undefined), null);
});

test("probe ignores cover art and reads duration", () => {
  const info = readProbe({
    streams: [
      { codec_type: "audio", codec_name: "mp3" },
      { codec_type: "video", width: 600, height: 600, disposition: { attached_pic: 1 } },
    ],
    format: { duration: "61.5" },
  });
  assert.deepEqual(info, { durationSec: 61.5, hasAudio: true, video: null });
});

test("layout never upscales, fits 1080p, keeps even sides", () => {
  assert.deepEqual(outputLayout({ width: 640, height: 360, fps: 25 }), { width: 640, height: 360, fps: 25 });
  assert.deepEqual(outputLayout({ width: 3840, height: 2160, fps: 60 }), { width: 1920, height: 1080, fps: 30 });
  const odd = outputLayout({ width: 1001, height: 563, fps: null });
  assert.equal(odd.width % 2, 0);
  assert.equal(odd.height % 2, 0);
  assert.equal(odd.fps, 25);
  assert.equal(outputLayout(null), null);
});

test("I420 frame size and bitrate bounds", () => {
  assert.equal(i420Size(640, 360), 640 * 360 * 1.5);
  assert.equal(videoBitrate({ width: 320, height: 180, fps: 15 }), 600_000);
  assert.equal(videoBitrate({ width: 1920, height: 1080, fps: 30 }), 4_000_000);
});

test("ffmpeg args: real time, seek, both outputs; still frame has no audio", () => {
  const layout = { width: 640, height: 360, fps: 25 };
  const play = ffmpegArgs({ file: "f.mp4", position: 12.5, layout, hasAudio: true });
  assert.ok(play.includes("-re"));
  assert.equal(play[play.indexOf("-ss") + 1], "12.500");
  assert.ok(play.includes("pipe:1") && play.includes("pipe:3"));
  const still = ffmpegArgs({ file: "f.mp4", position: 3, layout, hasAudio: true, stillFrame: true });
  assert.ok(!still.includes("-re") && !still.includes("pipe:3"));
  assert.equal(still[still.indexOf("-frames:v") + 1], "1");
  const audioOnly = ffmpegArgs({ file: "a.mp3", position: 0, layout: null, hasAudio: true });
  assert.ok(!audioOnly.includes("-ss") && !audioOnly.includes("pipe:1"));
});

test("requests are signed and recent", () => {
  const now = 1_800_000_000;
  const body = '{"room":"tobe-ls-1"}';
  const signature = sign("s".repeat(32), String(now), "POST", "/players/stop", body);
  const base = { timestamp: String(now), signature, method: "POST", pathname: "/players/stop", body, nowSeconds: now };
  assert.ok(verify("s".repeat(32), base));
  assert.ok(!verify("t".repeat(32), base));
  assert.ok(!verify("s".repeat(32), { ...base, body: '{"room":"tobe-ls-2"}' }));
  assert.ok(!verify("s".repeat(32), { ...base, pathname: "/players/start" }));
  assert.ok(!verify("s".repeat(32), { ...base, nowSeconds: now + 600 }));
  assert.ok(!verify("", base));
  assert.ok(!verify("s".repeat(32), { ...base, signature: "zz" }));
});
