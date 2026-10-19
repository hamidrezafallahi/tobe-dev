"use client";

import { useState } from "react";

import Board from "@components/classroom/Board";
import Tile from "@components/classroom/Tile";
import type { WhiteboardOp } from "@lib/whiteboard";

/** Local-only preview of the teacher's tile controls and the whiteboard (used by classroom-teacher-tools-smoke). */
export default function ClassroomToolsPreview() {
  const [ops, setOps] = useState<WhiteboardOp[]>([]);
  const [hasAudio, setHasAudio] = useState(false);
  const [hasVideo, setHasVideo] = useState(false);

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
