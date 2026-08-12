"use client";

import { useEffect, useRef, useState } from "react";

import Button from "@components/atoms/Button";

type Point = { x: number; y: number };

export default function Whiteboard({
  canEdit,
  remotePayload,
  onBroadcast,
}: {
  canEdit: boolean;
  remotePayload?: string | null;
  onBroadcast: (payload: string) => void;
}) {
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const drawing = useRef(false);
  const last = useRef<Point | null>(null);
  const [mode, setMode] = useState<"draw" | "text">("draw");
  const [notes, setNotes] = useState("");

  useEffect(() => {
    if (!remotePayload) return;
    try {
      const parsed = JSON.parse(remotePayload) as {
        type: string;
        data?: string;
        from?: Point;
        to?: Point;
      };
      if (parsed.type === "text" && typeof parsed.data === "string") {
        setNotes(parsed.data);
      }
      if (
        parsed.type === "stroke" &&
        parsed.from &&
        parsed.to &&
        canvasRef.current
      ) {
        const ctx = canvasRef.current.getContext("2d");
        if (!ctx) return;
        ctx.strokeStyle = "#5eead4";
        ctx.lineWidth = 2;
        ctx.lineCap = "round";
        ctx.beginPath();
        ctx.moveTo(parsed.from.x, parsed.from.y);
        ctx.lineTo(parsed.to.x, parsed.to.y);
        ctx.stroke();
      }
      if (parsed.type === "clear" && canvasRef.current) {
        const ctx = canvasRef.current.getContext("2d");
        ctx?.clearRect(0, 0, canvasRef.current.width, canvasRef.current.height);
        setNotes("");
      }
    } catch {
      // ignore malformed
    }
  }, [remotePayload]);

  function pointFromEvent(e: React.PointerEvent<HTMLCanvasElement>): Point {
    const rect = e.currentTarget.getBoundingClientRect();
    return {
      x: ((e.clientX - rect.left) / rect.width) * e.currentTarget.width,
      y: ((e.clientY - rect.top) / rect.height) * e.currentTarget.height,
    };
  }

  function drawLine(from: Point, to: Point) {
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
    onBroadcast(JSON.stringify({ type: "stroke", from, to }));
  }

  function clearBoard() {
    const canvas = canvasRef.current;
    if (canvas) {
      const ctx = canvas.getContext("2d");
      ctx?.clearRect(0, 0, canvas.width, canvas.height);
    }
    setNotes("");
    onBroadcast(JSON.stringify({ type: "clear" }));
  }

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
          <Button size="sm" variant="ghost" onClick={clearBoard} disabled={!canEdit}>
            پاک
          </Button>
        </div>
      </div>
      {mode === "draw" ? (
        <canvas
          ref={canvasRef}
          width={640}
          height={360}
          className="h-full w-full touch-none bg-[#081018]"
          onPointerDown={(e) => {
            if (!canEdit) return;
            drawing.current = true;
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
          }}
        />
      ) : (
        <textarea
          className="h-full min-h-[220px] flex-1 resize-none bg-[#081018] p-3 text-sm text-slate-100 outline-none"
          value={notes}
          disabled={!canEdit}
          onChange={(e) => {
            setNotes(e.target.value);
            onBroadcast(
              JSON.stringify({ type: "text", data: e.target.value })
            );
          }}
          placeholder="یادداشت مشترک…"
        />
      )}
    </div>
  );
}
