"use client";

import { useState } from "react";

import TeacherAvBar from "@components/organisms/TeacherAvBar";
import Whiteboard, { type WhiteboardOp } from "@components/organisms/Whiteboard";

const demoStudent = {
  userId: 9,
  name: "دانشجوی نمونه",
  isSelf: false,
  hasAudio: false,
  hasVideo: false,
  requested: true,
};

export default function ClassroomToolsPreview() {
  const [ops, setOps] = useState<WhiteboardOp[]>([]);

  return (
    <div className="min-h-screen space-y-4 bg-[#0b0f14] p-4 text-slate-100">
      <h1 className="text-lg font-semibold">پیش‌نمایش ابزار معلم</h1>
      <TeacherAvBar
        focused={demoStudent}
        roster={[demoStudent]}
        onGrant={() => undefined}
      />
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
