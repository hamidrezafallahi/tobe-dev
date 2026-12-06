"use client";

import { useEffect, useState } from "react";

import Board from "@components/classroom/Board";
import { FilesTab, type SessionFile } from "@components/classroom/Panels";
import SyncedMedia, { PersonalPlayer } from "@components/classroom/SyncedMedia";
import Tile from "@components/classroom/Tile";
import type { LibraryPlaybackState } from "@hooks/useClassroomHub";
import type { WhiteboardOp } from "@lib/whiteboard";

const PREVIEW_FILES: SessionFile[] = [
  { id: "1", title: "Airport dialogue", mediaType: "audio", fileUrl: "", uploadedByName: "استاد نمونه" },
  { id: "2", title: "Unit 4 video", mediaType: "video", fileUrl: "", uploadedByName: "دانشجوی نمونه" },
  { id: "3", title: "Worksheet", mediaType: "pdf", fileUrl: "", uploadedByName: "استاد نمونه" },
];

/** Files panel as the teacher (left) and a student (right) see it, without a server. */
function FilesPreview() {
  const [active, setActive] = useState<{ id: string; synced: boolean } | null>(null);
  const [personal, setPersonal] = useState<SessionFile | null>(null);
  const panel = (canModerate: boolean) => (
    <aside className="rpanel" style={{ height: 560 }}>
      <FilesTab
        items={PREVIEW_FILES}
        canModerate={canModerate}
        activeId={active?.id ?? null}
        activeSynced={Boolean(active?.synced)}
        personal={!canModerate && personal ? <PersonalPlayer item={personal} onClose={() => setPersonal(null)} /> : null}
        onPlayForAll={(item) => setActive({ id: item.id, synced: true })}
        onGiveToAll={(item) => setActive({ id: item.id, synced: false })}
        onPlayForMe={(item) => setPersonal(item as SessionFile)}
        onStop={() => setActive(null)}
        onDelete={() => undefined}
        onUpload={() => undefined}
        upload={canModerate ? { name: "Unit 4 video.mp4", percent: 42 } : null}
        uploadError={canModerate ? null : "«big.mkv»: حجم فایل بیشتر از حدی است که سرور می‌پذیرد."}
      />
    </aside>
  );
  return (
    <div className="flex items-center flex-wrap gap-4" style={{ alignItems: "flex-start" }}>
      {panel(true)}
      {panel(false)}
    </div>
  );
}

/** A 40-second tone as a WAV file made in the page: the shared player needs a real, seekable media file. */
function toneWavUrl(): string {
  const rate = 8000;
  const samples = rate * 40;
  const view = new DataView(new ArrayBuffer(44 + samples * 2));
  const text = (at: number, s: string) => [...s].forEach((c, i) => view.setUint8(at + i, c.charCodeAt(0)));
  text(0, "RIFF");
  view.setUint32(4, 36 + samples * 2, true);
  text(8, "WAVEfmt ");
  view.setUint32(16, 16, true);
  view.setUint16(20, 1, true);
  view.setUint16(22, 1, true);
  view.setUint32(24, rate, true);
  view.setUint32(28, rate * 2, true);
  view.setUint16(32, 2, true);
  view.setUint16(34, 16, true);
  text(36, "data");
  view.setUint32(40, samples * 2, true);
  for (let i = 0; i < samples; i++) view.setInt16(44 + i * 2, Math.sin((2 * Math.PI * 440 * i) / rate) * 3000, true);
  return URL.createObjectURL(new Blob([view], { type: "audio/wav" }));
}

/**
 * Class media as a student sees it (SyncedMedia, synchronized, no controls), with buttons standing in for the
 * teacher. `?autoplay` sends "play" on load without a tap, which browsers block: the page must offer a tap.
 */
function ClassMediaPreview() {
  const [url, setUrl] = useState("");
  const [playback, setPlayback] = useState<LibraryPlaybackState | null>(null);
  const now = (p: LibraryPlaybackState | null) =>
    p ? p.position + (p.playing && p.receivedAt ? (Date.now() - p.receivedAt) / 1000 : 0) : 0;
  const send = (action: LibraryPlaybackState["action"], position: number, playing: boolean) =>
    setPlayback({ action, position, playing, revision: Date.now(), receivedAt: Date.now() });

  useEffect(() => {
    const made = toneWavUrl();
    setUrl(made);
    if (new URLSearchParams(window.location.search).has("autoplay")) send("play", 5, true);
    return () => URL.revokeObjectURL(made);
  }, []);

  if (!url) return null;
  return (
    <div className="flex flex-col gap-2" data-testid="class-media-preview">
      <div className="flex items-center gap-2 flex-wrap">
        <button type="button" className="btn sec sm" onClick={() => send("play", now(playback), true)}>
          استاد: پخش
        </button>
        <button type="button" className="btn sec sm" onClick={() => send("pause", now(playback), false)}>
          استاد: توقف
        </button>
        <button type="button" className="btn sec sm" onClick={() => send("seek", now(playback) + 10, Boolean(playback?.playing))}>
          استاد: ۱۰ ثانیه جلو
        </button>
      </div>
      <div style={{ height: 260, display: "flex" }}>
        <SyncedMedia
          item={{ id: "tone", title: "Listening track", mediaType: "audio", fileUrl: url, playbackStatus: "Ready" }}
          canControl={false}
          synchronized
          playback={playback}
        />
      </div>
    </div>
  );
}

/** Local-only preview of the teacher's tile controls and the whiteboard (used by classroom-teacher-tools-smoke). */
export default function ClassroomToolsPreview() {
  const [ops, setOps] = useState<WhiteboardOp[]>([]);
  const [hasAudio, setHasAudio] = useState(false);
  const [hasVideo, setHasVideo] = useState(false);
  // Off by default: the smoke test expects one tile. On = the room with the board open (filmstrip on top).
  const [strip, setStrip] = useState(false);

  return (
    <div className="room" style={{ gridTemplateRows: "auto minmax(0,1fr)", height: "auto", minHeight: "100dvh", overflow: "auto" }}>
      <header className="rtop">
        <div className="rtitle">
          <b>پیش‌نمایش ابزار استاد</b>
          <span>
            اجازه صدا: {hasAudio ? "فعال" : "قطع"} · اجازه تصویر: {hasVideo ? "فعال" : "قطع"}
          </span>
        </div>
      </header>
      <div className="flex flex-col gap-4" style={{ padding: 16 }}>
        <div style={{ width: "min(420px,100%)", aspectRatio: "16/10", display: "flex" }}>
          <Tile
            p={{ key: "demo", userId: 2, name: "دانشجوی نمونه", isLocal: false, isTeacher: false, micOff: !hasAudio, hasAudio, hasVideo, requestedAv: !hasAudio && !hasVideo }}
            canModerate
            style={{ flex: 1 }}
            onToggleAudio={() => setHasAudio((v) => !v)}
            onToggleVideo={() => setHasVideo((v) => !v)}
            onKick={() => undefined}
            onSpotlight={() => undefined}
          />
        </div>
        <FilesPreview />
        <ClassMediaPreview />
        <button type="button" className="btn sec sm" style={{ alignSelf: "flex-start" }} onClick={() => setStrip((v) => !v)} aria-pressed={strip}>
          {strip ? "بدون نوار کارت‌ها" : "نوار کارت‌ها بالای وایت‌برد"}
        </button>
        {strip ? (
          <div className="strip" data-testid="preview-strip">
            {["سارا محمدی", "علی رضایی", "مینا کریمی", "رضا احمدی"].map((name, i) => (
              <Tile
                key={name}
                small
                p={{ key: `s${i}`, userId: 10 + i, name, isLocal: false, isTeacher: false, micOff: i % 2 === 0, hasAudio: i !== 1, hasVideo: i !== 2 }}
                canModerate
                onToggleAudio={() => undefined}
                onToggleVideo={() => undefined}
                onKick={() => undefined}
                onSpotlight={() => undefined}
              />
            ))}
          </div>
        ) : null}
        <div style={{ height: 420, display: "flex" }}>
          <Board
            canEdit
            canClear
            remoteOps={ops}
            onBroadcast={(payload) => {
              try {
                const op = JSON.parse(payload) as WhiteboardOp;
                if (op.__snapshot) setOps((prev) => [...prev, op]);
              } catch {
                // ignore malformed preview ops
              }
            }}
            onClear={() => setOps((prev) => [...prev, { type: "clear" }])}
          />
        </div>
      </div>
    </div>
  );
}
