"use client";

import { useEffect, useRef, useState, type ReactNode } from "react";

import { Icon, cx } from "@components/ui/kit";
import type { WhiteboardOp } from "@lib/whiteboard";

type Point = { x: number; y: number };
type Tool = "pen" | "hilite" | "shape" | "eraser" | "text";
type Stroke = WhiteboardOp & { color?: string; width?: number; tool?: string };

const W = 1280;
const H = 720;
const COLORS = ["#0B2340", "#0E7A70", "#D92D20"];

function strokeStyle(s: Stroke) {
  if (s.tool === "eraser") return { color: "#FFFFFF", width: 28, alpha: 1 };
  if (s.tool === "hilite") return { color: "#F7D154", width: 22, alpha: 0.35 };
  return { color: s.color || "#0B2340", width: s.width || 4, alpha: 1 };
}

/**
 * Shared whiteboard (P075 sync): every stroke is broadcast; joiners get a snapshot. Tools: pen, highlighter,
 * rectangle, eraser, shared text notes, undo (own last stroke) and clear-all (teacher only).
 */
export default function Board({
  canEdit,
  canClear,
  remoteOps,
  onBroadcast,
  onClear,
  writerName,
  toolbarEnd,
}: {
  canEdit: boolean;
  canClear: boolean;
  remoteOps: WhiteboardOp[];
  onBroadcast: (payload: string) => void;
  onClear: () => void;
  writerName?: string | null;
  toolbarEnd?: ReactNode;
}) {
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const strokesRef = useRef<Stroke[]>([]);
  const processed = useRef(0);
  const lastSeq = useRef(0);
  const drawing = useRef(false);
  const last = useRef<Point | null>(null);
  const shapeStart = useRef<Point | null>(null);
  const strokeId = useRef<string | null>(null);
  const [tool, setTool] = useState<Tool>("pen");
  const [color, setColor] = useState(COLORS[0]);
  const [notes, setNotes] = useState("");
  const [count, setCount] = useState(0);
  const notesRef = useRef("");
  notesRef.current = notes;

  function drawSeg(s: Stroke) {
    const ctx = canvasRef.current?.getContext("2d");
    if (!ctx || !s.from || !s.to) return;
    const st = strokeStyle(s);
    ctx.save();
    ctx.globalAlpha = st.alpha;
    ctx.strokeStyle = st.color;
    ctx.lineWidth = st.width;
    ctx.lineCap = "round";
    ctx.lineJoin = "round";
    ctx.beginPath();
    ctx.moveTo(s.from.x, s.from.y);
    ctx.lineTo(s.to.x, s.to.y);
    ctx.stroke();
    ctx.restore();
  }

  function redraw() {
    const ctx = canvasRef.current?.getContext("2d");
    if (!ctx) return;
    ctx.clearRect(0, 0, W, H);
    for (const s of strokesRef.current) drawSeg(s);
  }

  function clearLocal() {
    strokesRef.current = [];
    setCount(0);
    setNotes("");
    canvasRef.current?.getContext("2d")?.clearRect(0, 0, W, H);
  }

  function apply(op: WhiteboardOp) {
    if (typeof op.seq === "number") {
      if (op.seq <= lastSeq.current && op.type !== "clear") return;
      lastSeq.current = Math.max(lastSeq.current, op.seq);
    }
    if (op.__snapshot || (Array.isArray(op.strokes) && op.type == null && op.text != null)) {
      strokesRef.current = ((op.strokes ?? []) as Stroke[]).filter((s) => s.from && s.to);
      setCount(strokesRef.current.length);
      setNotes(typeof op.text === "string" ? op.text : "");
      for (const s of op.strokes ?? []) if (typeof s.seq === "number") lastSeq.current = Math.max(lastSeq.current, s.seq);
      redraw();
      return;
    }
    if (op.type === "text" && typeof op.data === "string") {
      setNotes(op.data);
      return;
    }
    if (op.type === "stroke" && op.from && op.to) {
      strokesRef.current = [...strokesRef.current, op as Stroke];
      setCount(strokesRef.current.length);
      drawSeg(op as Stroke);
      return;
    }
    if (op.type === "clear") clearLocal();
  }

  useEffect(() => {
    if (remoteOps.length < processed.current) processed.current = 0;
    for (let i = processed.current; i < remoteOps.length; i++) apply(remoteOps[i]);
    processed.current = remoteOps.length;
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [remoteOps]);

  function pt(e: React.PointerEvent<HTMLCanvasElement>): Point {
    const r = e.currentTarget.getBoundingClientRect();
    return { x: ((e.clientX - r.left) / r.width) * W, y: ((e.clientY - r.top) / r.height) * H };
  }

  function emit(from: Point, to: Point) {
    const s: Stroke = { type: "stroke", from, to, strokeId: strokeId.current ?? undefined, color, tool, width: tool === "pen" || tool === "shape" ? 4 : undefined };
    strokesRef.current = [...strokesRef.current, s];
    setCount(strokesRef.current.length);
    drawSeg(s);
    onBroadcast(JSON.stringify(s));
  }

  function undo() {
    if (!canEdit || strokesRef.current.length === 0) return;
    const lastId = strokesRef.current[strokesRef.current.length - 1]?.strokeId ?? null;
    strokesRef.current = lastId ? strokesRef.current.filter((s) => s.strokeId !== lastId) : strokesRef.current.slice(0, -1);
    setCount(strokesRef.current.length);
    redraw();
    onBroadcast(JSON.stringify({ __snapshot: true, text: notesRef.current, strokes: strokesRef.current }));
  }

  useEffect(() => {
    function onKey(e: KeyboardEvent) {
      const t = e.target as HTMLElement | null;
      if (t instanceof HTMLInputElement || t instanceof HTMLTextAreaElement || t?.isContentEditable) return;
      if (canEdit && (e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "z") {
        e.preventDefault();
        undo();
      }
    }
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [canEdit]);

  const tools: Array<[Tool, Parameters<typeof Icon>[0]["name"], string, string]> = [
    ["pen", "pen", "قلم", "wb-draw"],
    ["hilite", "hilite", "هایلایت", "wb-hilite"],
    ["text", "type", "متن", "wb-text"],
    ["shape", "shape", "مستطیل", "wb-shape"],
    ["eraser", "eraser", "پاک‌کن", "wb-eraser"],
  ];

  return (
    <div className="board">
      <div className="btools" role="toolbar" aria-label="ابزار وایت‌برد">
        {tools.map(([t, icon, label, testId]) => (
          <button key={t} type="button" data-testid={testId} className={cx(tool === t && "on")} aria-label={label} title={label} aria-pressed={tool === t} disabled={!canEdit} onClick={() => setTool(t)}>
            <Icon name={icon} />
          </button>
        ))}
        <button type="button" data-testid="wb-undo" aria-label="برگشت (Ctrl+Z)" title="برگشت (Ctrl+Z)" disabled={!canEdit || count === 0} onClick={undo}>
          <Icon name="undo" />
        </button>
        <span className="hr" style={{ margin: 4 }} />
        {COLORS.map((c) => (
          <button key={c} type="button" aria-label="رنگ" aria-pressed={color === c} className={cx(color === c && tool === "pen" && "on")} disabled={!canEdit} onClick={() => { setColor(c); setTool("pen"); }}>
            <span className="swatch" style={{ background: c }} />
          </button>
        ))}
        <button type="button" data-testid="wb-clear" aria-label={canClear ? "پاک کردن همه (فقط استاد)" : "فقط استاد می‌تواند پاک کند"} title={canClear ? "پاک کردن برای همه" : "فقط استاد می‌تواند پاک کند"} style={{ color: "var(--bad)" }} disabled={!canClear} onClick={() => { clearLocal(); onClear(); }}>
          <Icon name="trash" />
        </button>
      </div>
      {toolbarEnd ? <div style={{ position: "absolute", top: 12, insetInlineEnd: 12, zIndex: 3 }}>{toolbarEnd}</div> : null}
      <canvas
        ref={canvasRef}
        width={W}
        height={H}
        data-testid="wb-canvas"
        aria-label="وایت‌برد"
        style={{ position: "absolute", inset: 0, width: "100%", height: "100%", touchAction: "none", cursor: canEdit ? (tool === "eraser" ? "cell" : "crosshair") : "default" }}
        onPointerDown={(e) => {
          if (!canEdit || tool === "text") return;
          drawing.current = true;
          strokeId.current = `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
          last.current = pt(e);
          shapeStart.current = last.current;
          e.currentTarget.setPointerCapture(e.pointerId);
        }}
        onPointerMove={(e) => {
          if (!canEdit || !drawing.current || !last.current || tool === "shape") return;
          const next = pt(e);
          emit(last.current, next);
          last.current = next;
        }}
        onPointerUp={(e) => {
          if (drawing.current && tool === "shape" && shapeStart.current) {
            const a = shapeStart.current;
            const b = pt(e);
            emit(a, { x: b.x, y: a.y });
            emit({ x: b.x, y: a.y }, b);
            emit(b, { x: a.x, y: b.y });
            emit({ x: a.x, y: b.y }, a);
          }
          drawing.current = false;
          last.current = null;
          shapeStart.current = null;
          strokeId.current = null;
        }}
      />
      {tool === "text" && canEdit ? (
        <textarea
          className="ltr lat"
          value={notes}
          onChange={(e) => {
            setNotes(e.target.value);
            onBroadcast(JSON.stringify({ type: "text", data: e.target.value }));
          }}
          placeholder="متن مشترک روی وایت‌برد…"
          aria-label="متن مشترک وایت‌برد"
          style={{ position: "absolute", top: 56, insetInlineEnd: 20, insetInlineStart: 76, height: "38%", zIndex: 2, border: "1.5px dashed var(--teal)", borderRadius: 12, padding: 12, fontSize: 18, background: "rgba(255,255,255,.92)", resize: "none", outline: "none", color: "#0B2340", direction: "ltr" }}
        />
      ) : notes ? (
        <div className="lat ltr" style={{ position: "absolute", top: 56, insetInlineEnd: 20, insetInlineStart: 76, zIndex: 1, fontSize: "clamp(15px,1.6vw,22px)", whiteSpace: "pre-wrap", pointerEvents: "none", color: "#0B2340", direction: "ltr", textAlign: "left" }}>
          {notes}
        </div>
      ) : null}
      {writerName ? (
        <div className="row gap-s xs" style={{ position: "absolute", bottom: 12, insetInlineStart: 70, color: "#526372" }}>
          {writerName}
        </div>
      ) : null}
    </div>
  );
}
