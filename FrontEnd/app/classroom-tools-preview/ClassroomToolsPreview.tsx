"use client";

import { useState } from "react";

import PeerAvControls from "@components/molecules/PeerAvControls";
import Whiteboard, { type WhiteboardOp } from "@components/organisms/Whiteboard";

export default function ClassroomToolsPreview() {
  const [ops, setOps] = useState<WhiteboardOp[]>([]);
  const [hasAudio, setHasAudio] = useState(false);
  const [hasVideo, setHasVideo] = useState(false);

  return (
    <div className="min-h-screen space-y-4 bg-[#0b0f14] p-4 text-slate-100">
      <h1 className="text-lg font-semibold">پیش‌نمایش ابزار معلم</h1>
      <div className="relative aspect-video w-full max-w-md overflow-hidden rounded-2xl bg-[#1a1a1a] ring-1 ring-white/10">
        <div className="absolute inset-0 flex items-center justify-center bg-gradient-to-br from-[#1e293b] to-[#0f172a]">
          <div className="flex h-16 w-16 items-center justify-center rounded-full bg-teal-600/90 text-xl font-semibold text-white">
            د
          </div>
        </div>
        <PeerAvControls
          hasAudio={hasAudio}
          hasVideo={hasVideo}
          requestedAv={!hasAudio && !hasVideo}
          canModerate
          onToggleAudio={() => setHasAudio((v) => !v)}
          onToggleVideo={() => setHasVideo((v) => !v)}
          onKick={() => undefined}
        />
        <div className="absolute inset-x-0 bottom-0 bg-gradient-to-t from-black/80 to-transparent px-3 py-2 text-sm font-medium">
          دانشجوی نمونه
        </div>
      </div>
      <p className="text-sm text-slate-300">
        اجازه صدا: {hasAudio ? "فعال" : "قطع"} · اجازه تصویر:{" "}
        {hasVideo ? "فعال" : "قطع"}
      </p>
      <div className="h-[420px]">
        <Whiteboard
          canEdit
          canClear
          remoteOps={ops}
          onBroadcast={(payload) => {
            try {
              setOps((prev) => [...prev, JSON.parse(payload) as WhiteboardOp]);
            } catch {
              // ignore malformed preview ops
            }
          }}
          onClear={() => setOps([{ type: "clear" }])}
        />
      </div>
    </div>
  );
}
