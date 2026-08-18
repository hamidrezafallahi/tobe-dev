"use client";

import { useEffect, useRef, useState } from "react";

import Button from "@components/atoms/Button";

type Point = { x: number; y: number };

export type WhiteboardOp = {
  type?: string;
  seq?: number;
  data?: string;
  from?: Point;
  to?: Point;
  text?: string;
  strokes?: WhiteboardOp[];
  strokeId?: string;
  __snapshot?: boolean;
};

export default function Whiteboard({
  canEdit,
  canClear = false,
  remoteOps,
  onBroadcast,
  onClear,
}: {
  canEdit: boolean;
  canClear?: boolean;
  remoteOps: WhiteboardOp[];
  onBroadcast: (payload: string) => void;
  onClear?: () => void;
}) {
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const drawing = useRef(false);
  const last = useRef<Point | null>(null);
  const lastSeq = useRef(0);
  const processedCount = useRef(0);
  const notesRef = useRef("");
  const strokesRef = useRef<WhiteboardOp[]>([]);
  const activeStrokeId = useRef<string | null>(null);
  const [mode, setMode] = useState<"draw" | "text">("draw");
  const [notes, setNotes] = useState("");

  useEffect(() => {
    notesRef.current = notes;
  }, [notes]);

  function drawStroke(from: Point, to: Point) {
    const canvas = canvasRef.current;
    if (!canvas) return;
    const ctx = canvas.getContext("2d");
    if (!ctx) return;
    ctx.strokeStyle = "#5eead4";
    ctx.lineWidth = 2;
    ctx.lineCap = "round";
    ctx.beginPath();
    ctx.moveTo(from.x, from.y);
    ctx.lineTo(to.x, to.y);
    ctx.stroke();
  }

  function redrawBoard(strokes = strokesRef.current) {
    const canvas = canvasRef.current;
    if (!canvas) return;
    const ctx = canvas.getContext("2d");
    if (!ctx) return;
    ctx.clearRect(0, 0, canvas.width, canvas.height);
    for (const stroke of strokes) {
      if (stroke.from && stroke.to) drawStroke(stroke.from, stroke.to);
    }
  }

  function clearLocal() {
    const canvas = canvasRef.current;
    if (canvas) {
      const ctx = canvas.getContext("2d");
      ctx?.clearRect(0, 0, canvas.width, canvas.height);
    }
    strokesRef.current = [];
    setNotes("");
  }

  function broadcastSnapshot(nextStrokes = strokesRef.current, nextNotes = notesRef.current) {
    onBroadcast(
      JSON.stringify({
        __snapshot: true,
        text: nextNotes,
        strokes: nextStrokes,
      })
    );
  }

  function applyOp(op: WhiteboardOp) {
    if (typeof op.seq === "number") {
      if (op.seq <= lastSeq.current && op.type !== "clear") return;
      lastSeq.current = Math.max(lastSeq.current, op.seq);
    }

    if (op.__snapshot || (Array.isArray(op.strokes) && op.type == null && op.text != null)) {
      clearLocal();
      if (typeof op.seq === "number") lastSeq.current = op.seq;
      if (typeof op.text === "string") setNotes(op.text);
      strokesRef.current = (op.strokes ?? []).filter(
        (stroke) => stroke.from && stroke.to
      );
      for (const stroke of op.strokes ?? []) {
        if (stroke.from && stroke.to) drawStroke(stroke.from, stroke.to);
        if (typeof stroke.seq === "number")
          lastSeq.current = Math.max(lastSeq.current, stroke.seq);
      }
      return;
    }

    if (op.type === "text" && typeof op.data === "string") {
      setNotes(op.data);
      return;
    }

    if (op.type === "stroke" && op.from && op.to) {
      strokesRef.current = [...strokesRef.current, op];
      drawStroke(op.from, op.to);
      return;
    }

    if (op.type === "clear") {
      clearLocal();
    }
  }

  useEffect(() => {
    if (remoteOps.length <= processedCount.current) return;
    for (let i = processedCount.current; i < remoteOps.length; i++) {
      applyOp(remoteOps[i]);
    }
    processedCount.current = remoteOps.length;
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [remoteOps]);

  function pointFromEvent(e: React.PointerEvent<HTMLCanvasElement>): Point {
    const rect = e.currentTarget.getBoundingClientRect();
    return {
      x: ((e.clientX - rect.left) / rect.width) * e.currentTarget.width,
      y: ((e.clientY - rect.top) / rect.height) * e.currentTarget.height,
    };
  }

  function drawLine(from: Point, to: Point) {
    const stroke: WhiteboardOp = {
      type: "stroke",
      from,
      to,
      strokeId: activeStrokeId.current ?? undefined,
    };
    strokesRef.current = [...strokesRef.current, stroke];
    drawStroke(from, to);
    onBroadcast(JSON.stringify(stroke));
  }

  function clearBoard() {
    if (!canClear) return;
    clearLocal();
    if (onClear) onClear();
    else onBroadcast(JSON.stringify({ type: "clear" }));
  }

  function undoLastStroke() {
    if (!canEdit || strokesRef.current.length === 0) return;
    const lastStrokeId =
      strokesRef.current[strokesRef.current.length - 1]?.strokeId ?? null;
    const nextStrokes = lastStrokeId
      ? strokesRef.current.filter((stroke) => stroke.strokeId !== lastStrokeId)
      : strokesRef.current.slice(0, -1);
    strokesRef.current = nextStrokes;
    redrawBoard(nextStrokes);
    broadcastSnapshot(nextStrokes);
  }

  useEffect(() => {
    function onKeyDown(e: KeyboardEvent) {
      if (!canEdit) return;
      const target = e.target as HTMLElement | null;
      const isTextInput =
        target instanceof HTMLTextAreaElement ||
        target instanceof HTMLInputElement ||
        target?.isContentEditable;
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "z" && !isTextInput) {
        e.preventDefault();
        undoLastStroke();
      }
    }
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [canEdit]);

  return (
    <div className="flex h-full min-h-[280px] flex-col rounded-xl border border-white/10 bg-[#0f1b28]">
      <div className="flex items-center justify-between gap-2 border-b border-white/10 px-3 py-2">
        <span className="text-sm font-medium text-white">وایت‌بورد</span>
        <div className="flex gap-1">
          <Button
            size="sm"
            variant={mode === "draw" ? "primary" : "outline"}
            onClick={() => setMode("draw")}
            disabled={!canEdit}
          >
            رسم
          </Button>
          <Button
            size="sm"
            variant={mode === "text" ? "primary" : "outline"}
            onClick={() => setMode("text")}
            disabled={!canEdit}
          >
            متن
          </Button>
          <Button
            size="sm"
            variant="ghost"
            onClick={undoLastStroke}
            disabled={!canEdit || strokesRef.current.length === 0}
            title="Undo آخرین رسم (Ctrl+Z)"
          >
            Undo
          </Button>
          <Button
            size="sm"
            variant="ghost"
            onClick={clearBoard}
            disabled={!canClear}
            title={canClear ? "پاک کردن برای همه" : "فقط معلم می‌تواند پاک کند"}
          >
            پاک
          </Button>
        </div>
      </div>
      {/* Keep both mounted so remote strokes/text are not lost when switching mode. */}
      <canvas
        ref={canvasRef}
        width={640}
        height={360}
        className={`h-full w-full touch-none bg-[#081018] ${
          mode === "draw" ? "" : "hidden"
        }`}
        onPointerDown={(e) => {
          if (!canEdit) return;
          drawing.current = true;
          activeStrokeId.current = `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
          last.current = pointFromEvent(e);
          e.currentTarget.setPointerCapture(e.pointerId);
        }}
        onPointerMove={(e) => {
          if (!canEdit || !drawing.current || !last.current) return;
          const next = pointFromEvent(e);
          drawLine(last.current, next);
          last.current = next;
        }}
        onPointerUp={() => {
          drawing.current = false;
          last.current = null;
          activeStrokeId.current = null;
        }}
      />
      <textarea
        className={`h-full min-h-[220px] flex-1 resize-none bg-[#081018] p-3 text-sm text-slate-100 outline-none ${
          mode === "text" ? "" : "hidden"
        }`}
        value={notes}
        disabled={!canEdit}
        onChange={(e) => {
          setNotes(e.target.value);
          onBroadcast(JSON.stringify({ type: "text", data: e.target.value }));
        }}
        placeholder="یادداشت مشترک…"
      />
    </div>
  );
}
