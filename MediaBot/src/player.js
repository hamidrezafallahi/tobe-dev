/*
 * One class's media player: joins the class's LiveKit room as a participant of its own, decodes the file with
 * ffmpeg and publishes it as a screen-share video track and a screen-share-audio track. The teacher's
 * play / pause / seek reach it through the API; pause stops sending (the picture stays on its last frame) and
 * keeps the position, seek restarts decoding at the new moment.
 */
import { spawn } from "node:child_process";
import {
  AudioFrame,
  AudioSource,
  LocalAudioTrack,
  LocalVideoTrack,
  Room,
  RoomEvent,
  TrackPublishOptions,
  TrackSource,
  VideoBufferType,
  VideoCodec,
  VideoFrame,
  VideoSource,
} from "@livekit/rtc-node";

import {
  AUDIO,
  AUDIO_FRAME_BYTES,
  AUDIO_FRAME_SAMPLES,
  ffmpegArgs,
  i420Size,
  outputLayout,
  videoBitrate,
} from "./media.js";

/** Opus for a shared file: stereo-capable 128 kbps, no DTX (music has no silence to skip), no RED doubling. */
const AUDIO_MAX_BITRATE = 128_000n;
/** Leave the room when nobody else has been in it this long (everyone left without stopping the file). */
const LONELY_TIMEOUT_MS = 120_000;

export class RoomPlayer {
  constructor({ roomName, livekitUrl, token, file, info, ffmpeg, log, onClosed }) {
    this.roomName = roomName;
    this.livekitUrl = livekitUrl;
    this.token = token;
    this.file = file;
    this.info = info;
    this.layout = outputLayout(info.video);
    this.ffmpeg = ffmpeg;
    this.log = log;
    this.onClosed = onClosed;

    this.room = new Room();
    this.audioSource = null;
    this.videoSource = null;
    this.child = null;
    this.generation = 0;
    this.playing = false;
    this.position = 0;
    this.playStartedAt = 0;
    this.closed = false;
    this.lonelySince = null;
    this.lonelyTimer = null;
  }

  /** Where playback is now, in seconds. */
  currentPosition() {
    if (!this.playing) return this.position;
    const pos = this.position + (Date.now() - this.playStartedAt) / 1000;
    return this.info.durationSec ? Math.min(pos, this.info.durationSec) : pos;
  }

  async open() {
    this.room
      .on(RoomEvent.Disconnected, (reason) => {
        this.log("info", `room ${this.roomName} disconnected (${reason}); stopping its player`);
        void this.close();
      })
      .on(RoomEvent.ParticipantConnected, () => (this.lonelySince = null));

    await this.room.connect(this.livekitUrl, this.token, { autoSubscribe: false, dynacast: true });

    const lp = this.room.localParticipant;
    if (this.info.hasAudio) {
      this.audioSource = new AudioSource(AUDIO.sampleRate, AUDIO.channels, 1000);
      const track = LocalAudioTrack.createAudioTrack("class-media-audio", this.audioSource);
      await lp.publishTrack(
        track,
        new TrackPublishOptions({
          source: TrackSource.SOURCE_SCREENSHARE_AUDIO,
          audioEncoding: { maxBitrate: AUDIO_MAX_BITRATE },
          dtx: false,
          red: false,
        })
      );
    }
    if (this.layout) {
      this.videoSource = new VideoSource(this.layout.width, this.layout.height);
      const track = LocalVideoTrack.createVideoTrack("class-media-video", this.videoSource);
      await lp.publishTrack(
        track,
        new TrackPublishOptions({
          source: TrackSource.SOURCE_SCREENSHARE,
          videoCodec: VideoCodec.VP8,
          simulcast: true,
          videoEncoding: { maxBitrate: BigInt(videoBitrate(this.layout)), maxFramerate: this.layout.fps },
        })
      );
    }

    this.lonelyTimer = setInterval(() => this.checkLonely(), 15_000);
    this.log(
      "info",
      `room ${this.roomName}: publishing ${this.info.hasAudio ? "audio" : ""}${this.layout ? ` video ${this.layout.width}x${this.layout.height}@${this.layout.fps}` : ""}`
    );
  }

  checkLonely() {
    if (this.closed) return;
    if (this.room.remoteParticipants.size > 0) {
      this.lonelySince = null;
      return;
    }
    this.lonelySince ??= Date.now();
    if (Date.now() - this.lonelySince >= LONELY_TIMEOUT_MS) {
      this.log("info", `room ${this.roomName}: nobody left in the class; stopping its player`);
      void this.close();
    }
  }

  /** Apply the teacher's command. A position past the end is held at the end. */
  apply(action, position) {
    if (this.closed) return;
    const at = this.clamp(position);
    if (action === "play") return this.startAt(at);
    if (action === "pause") return this.pauseAt(at);
    if (action === "seek") return this.playing ? this.startAt(at) : this.pauseAt(at, true);
  }

  clamp(position) {
    const p = Number.isFinite(position) && position > 0 ? position : 0;
    return this.info.durationSec ? Math.min(p, this.info.durationSec) : p;
  }

  startAt(position) {
    this.stopPipeline();
    this.position = position;
    this.playing = true;
    this.playStartedAt = Date.now();
    this.runPipeline({ position, stillFrame: false });
  }

  pauseAt(position, showFrame = false) {
    this.stopPipeline();
    this.playing = false;
    this.position = position;
    // After a seek while paused, show the picture at the new moment.
    if (showFrame && this.layout) this.runPipeline({ position, stillFrame: true });
  }

  stopPipeline() {
    this.generation += 1;
    if (this.child) {
      this.child.kill("SIGKILL");
      this.child = null;
    }
    this.audioSource?.clearQueue();
  }

  runPipeline({ position, stillFrame }) {
    const gen = this.generation;
    const args = ffmpegArgs({ file: this.file, position, layout: this.layout, hasAudio: this.info.hasAudio, stillFrame });
    const child = spawn(this.ffmpeg, args, { stdio: ["ignore", "pipe", "pipe", "pipe"] });
    this.child = child;
    let stderr = "";
    child.stderr.on("data", (d) => (stderr = (stderr + d).slice(-2000)));
    child.on("error", (err) => this.log("error", `room ${this.roomName}: ffmpeg did not start: ${err.message}`));
    child.on("close", (code, signal) => {
      if (gen !== this.generation) return;
      this.child = null;
      if (code !== 0 && signal !== "SIGKILL") {
        this.log("error", `room ${this.roomName}: ffmpeg exited ${code}: ${stderr.trim()}`);
      }
      if (!stillFrame && this.playing) {
        // The file ended: hold at the end, paused, like a <video> element does.
        this.playing = false;
        this.position = this.info.durationSec ?? this.currentPosition();
      }
    });

    if (this.layout) void this.pumpVideo(child.stdout, gen);
    else child.stdout.resume();
    if (this.info.hasAudio && !stillFrame) void this.pumpAudio(child.stdio[3], gen);
    else child.stdio[3]?.resume();
  }

  async pumpVideo(stream, gen) {
    const size = i420Size(this.layout.width, this.layout.height);
    let frame = new Uint8Array(size);
    let filled = 0;
    try {
      for await (const chunk of stream) {
        let offset = 0;
        while (offset < chunk.length) {
          const n = Math.min(size - filled, chunk.length - offset);
          frame.set(chunk.subarray(offset, offset + n), filled);
          filled += n;
          offset += n;
          if (filled === size) {
            if (gen !== this.generation || this.closed) return;
            this.videoSource.captureFrame(new VideoFrame(frame, this.layout.width, this.layout.height, VideoBufferType.I420));
            frame = new Uint8Array(size);
            filled = 0;
          }
        }
      }
    } catch (err) {
      if (gen === this.generation && !this.closed) this.log("error", `room ${this.roomName}: video: ${err.message}`);
    }
  }

  async pumpAudio(stream, gen) {
    let frame = Buffer.alloc(AUDIO_FRAME_BYTES);
    let filled = 0;
    try {
      for await (const chunk of stream) {
        let offset = 0;
        while (offset < chunk.length) {
          const n = Math.min(AUDIO_FRAME_BYTES - filled, chunk.length - offset);
          chunk.copy(frame, filled, offset, offset + n);
          filled += n;
          offset += n;
          if (filled === AUDIO_FRAME_BYTES) {
            if (gen !== this.generation || this.closed) return;
            const samples = new Int16Array(frame.buffer, frame.byteOffset, AUDIO_FRAME_BYTES / 2);
            // captureFrame waits while the source's queue is full, which keeps reading at real-time speed.
            await this.audioSource.captureFrame(new AudioFrame(samples, AUDIO.sampleRate, AUDIO.channels, AUDIO_FRAME_SAMPLES));
            frame = Buffer.alloc(AUDIO_FRAME_BYTES);
            filled = 0;
          }
        }
      }
    } catch (err) {
      if (gen === this.generation && !this.closed) this.log("error", `room ${this.roomName}: audio: ${err.message}`);
    }
  }

  async close() {
    if (this.closed) return;
    this.closed = true;
    clearInterval(this.lonelyTimer);
    this.stopPipeline();
    try {
      await this.room.disconnect();
    } catch {
      /* already gone */
    }
    await this.audioSource?.close().catch(() => {});
    await this.videoSource?.close().catch(() => {});
    this.onClosed?.(this);
  }
}
