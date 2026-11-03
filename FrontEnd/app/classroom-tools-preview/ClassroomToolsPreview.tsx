"use client";

import { useState } from "react";

import Board from "@components/classroom/Board";
import { FilesTab, type SessionFile } from "@components/classroom/Panels";
import { PersonalPlayer } from "@components/classroom/SyncedMedia";
import Tile from "@components/classroom/Tile";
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
        uploadError={canModerate ? null : "«big.mkv»: حجم فایل بیشتر از حدی است که سرور می‌پذیرد (خطای ۴۱۳)."}
      />
    </aside>
  );
  return (
    <div className="row wrap-r gap-m" style={{ alignItems: "flex-start" }}>
      {panel(true)}
      {panel(false)}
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
      <div className="col gap-m" style={{ padding: 16 }}>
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
