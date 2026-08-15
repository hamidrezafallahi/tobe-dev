"use client";

import { FormEvent, useEffect, useRef, useState } from "react";

import Button from "@components/atoms/Button";
import type { ChatMessage } from "@models/index";

export default function ChatPanel({
  messages,
  onSend,
  disabled,
  canModerate = false,
  onHide,
  onDelete,
}: {
  messages: ChatMessage[];
  onSend: (text: string) => void;
  disabled?: boolean;
  canModerate?: boolean;
  onHide?: (messageId: string) => void;
  onDelete?: (messageId: string) => void;
}) {
  const [text, setText] = useState("");
  const endRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    endRef.current?.scrollIntoView({ behavior: "smooth" });
  }, [messages.length]);

  function submit(e: FormEvent) {
    e.preventDefault();
    const trimmed = text.trim();
    if (!trimmed) return;
    onSend(trimmed);
    setText("");
  }

  return (
    <div className="flex h-full min-h-[280px] flex-col rounded-xl border border-white/10 bg-[#0f1b28]">
      <div className="border-b border-white/10 px-3 py-2 text-sm font-medium text-white">
        گفتگو
      </div>
      <div className="flex-1 space-y-2 overflow-y-auto p-3">
        {messages.map((m) => (
          <div key={m.id} className="rounded-lg bg-white/5 px-2 py-1.5">
            <div className="flex items-start justify-between gap-2">
              <p className="text-[11px] text-teal-200">{m.userName}</p>
              {canModerate && !m.isHidden ? (
                <span className="flex shrink-0 gap-1">
                  <button
                    type="button"
                    className="text-[10px] text-amber-200/90 hover:underline"
                    onClick={() => onHide?.(m.id)}
                    title="پنهان کردن"
                  >
                    پنهان
                  </button>
                  <button
                    type="button"
                    className="text-[10px] text-red-300/90 hover:underline"
                    onClick={() => onDelete?.(m.id)}
                    title="حذف"
                  >
                    حذف
                  </button>
                </span>
              ) : null}
            </div>
            <p
              className={`text-sm ${
                m.isHidden ? "italic text-slate-400" : "text-slate-100"
              }`}
            >
              {m.isHidden ? "پیام توسط معلم پنهان شد." : m.text}
            </p>
          </div>
        ))}
        <div ref={endRef} />
      </div>
      <form onSubmit={submit} className="flex gap-2 border-t border-white/10 p-2">
        <input
          value={text}
          onChange={(e) => setText(e.target.value)}
          disabled={disabled}
          placeholder="پیام…"
          className="flex-1 rounded-lg border border-white/10 bg-black/20 px-3 py-2 text-sm text-white outline-none placeholder:text-slate-400"
        />
        <Button type="submit" size="sm" disabled={disabled}>
          ارسال
        </Button>
      </form>
    </div>
  );
}
