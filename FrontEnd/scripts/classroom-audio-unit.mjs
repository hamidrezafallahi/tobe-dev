/**
 * Keep in sync with FrontEnd/lib/classroomAudio.ts + audioOutputRoute.ts
 * Run: node scripts/classroom-audio-unit.mjs
 */

const SPEAKER_RE =
  /speakerphone|\bspeaker\b|loudspeaker|بلندگو|اسپیکر/i;
const EARPIECE_RE =
  /earpiece|headset earpiece|ear piece|receiver|گوشی|هندزفری گوشی/i;
const HEADSET_RE =
  /headset|headphone|earphone|earbud|airpods|buds|bluetooth|wired|usb|هدفون|هدست|هندزفری/i;

function classifyAudioInputLabel(label) {
  const t = String(label || "").trim();
  if (!t) return null;
  if (SPEAKER_RE.test(t) && !EARPIECE_RE.test(t)) return "speaker";
  if (EARPIECE_RE.test(t)) return "earpiece";
  if (HEADSET_RE.test(t)) return "headset";
  return null;
}

function mergeIncomingTrack(existing, track, inboundStreams) {
  const fromEvent = inboundStreams[0];
  const source = existing ?? fromEvent ?? new FakeStream();
  const tracks = [];
  const add = (next) => {
    if (!tracks.some((t) => t.id === next.id)) tracks.push(next);
  };
  source.getTracks().forEach(add);
  add(track);
  fromEvent?.getTracks().forEach(add);
  return new FakeStream(tracks);
}

function offerReceiveOptions(iceRestart) {
  return {
    offerToReceiveAudio: true,
    offerToReceiveVideo: true,
    ...(iceRestart ? { iceRestart: true } : {}),
  };
}

function assert(cond, msg) {
  if (!cond) throw new Error(msg);
}

assert(classifyAudioInputLabel("Speakerphone") === "speaker", "speakerphone");
assert(classifyAudioInputLabel("Earpiece") === "earpiece", "earpiece");
assert(classifyAudioInputLabel("Built-in Microphone") == null, "generic mic");
assert(classifyAudioInputLabel("Headset earpiece") === "earpiece", "android earpiece");
assert(classifyAudioInputLabel("Wired headset") === "headset", "wired headset");
assert(classifyAudioInputLabel("Bluetooth headset") === "headset", "bluetooth headset");
assert(classifyAudioInputLabel("Headphones (Realtek(R) Audio)") === "headset", "windows headphones");
assert(classifyAudioInputLabel("Speakers (Realtek(R) Audio)") == null, "windows speakers");
assert(offerReceiveOptions(false).offerToReceiveAudio === true, "recv audio");
assert(offerReceiveOptions(true).iceRestart === true, "ice restart");

class FakeTrack {
  constructor(id, kind) {
    this.id = id;
    this.kind = kind;
  }
}

class FakeStream {
  constructor(tracks = []) {
    this._tracks = [...tracks];
  }
  getTracks() {
    return [...this._tracks];
  }
  addTrack(track) {
    this._tracks.push(track);
  }
}

const audio = new FakeTrack("a1", "audio");
const video = new FakeTrack("v1", "video");
const first = new FakeStream([audio]);
const merged = mergeIncomingTrack(first, video, [new FakeStream([video])]);
assert(merged.getTracks().length === 2, "merge keeps audio+video");
assert(
  merged.getTracks().some((t) => t.kind === "audio") &&
    merged.getTracks().some((t) => t.kind === "video"),
  "both kinds present"
);

const again = mergeIncomingTrack(merged, audio, [first]);
assert(again.getTracks().length === 2, "no duplicate tracks");

console.log("AUDIO_UNIT_OK");
