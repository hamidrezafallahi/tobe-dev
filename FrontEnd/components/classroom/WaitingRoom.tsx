"use client";

import Link from "next/link";

import Flashcards from "@components/learn/Flashcards";
import { Icon } from "@components/ui/kit";
import type { WordBank } from "@models/redesign";
import { useApi } from "@lib/useApi";

/** Shown while the teacher has not admitted this student yet (waiting room enabled). */
export default function WaitingRoom({
  title,
  sub,
  name,
  micReady,
  onRecheck,
  onLeave,
}: {
  title: string;
  sub?: string;
  name: string;
  micReady: boolean;
  onRecheck: () => void;
  onLeave: () => void;
}) {
  const { data: bank } = useApi<WordBank>("WordBank?due=true&take=20", { id: "wordbank-due-waiting" });
  const due = bank?.items ?? [];

  return (
    <div className="room" style={{ gridTemplateRows: "auto minmax(0,1fr)" }}>
      <header className="rtop">
        <div className="rtitle">
          <b>{title}</b>
          {sub ? <span>{sub}</span> : null}
        </div>
        <span className="ms-auto" />
        <span className="rchip">
          <Icon name="door" />
          اتاق انتظار
        </span>
      </header>
      <div style={{ display: "grid", placeItems: "center", padding: 20, overflow: "auto" }}>
        <div className="flex flex-col gap-6" style={{ width: "100%", maxWidth: 560, alignItems: "center", textAlign: "center" }}>
          <div className="tile" style={{ width: "min(260px,70%)", aspectRatio: "4/3" }}>
            <span className="face" style={{ ["--av" as string]: "var(--av2)" }}>{name.trim()[0]}</span>
            <span className="tag">{name} (شما)</span>
          </div>
          <div className="flex flex-col gap-2" role="status" aria-live="polite">
            <h1 className="h2" style={{ color: "var(--stext)" }}>
              منتظر پذیرش استاد هستید
            </h1>
            <p style={{ color: "var(--smuted)" }}>استاد اتاق انتظار را فعال کرده است. به‌محض پذیرش، خودکار وارد کلاس می‌شوید.</p>
            <div className="flex items-center gap-2" style={{ justifyContent: "center" }}>
              <span className="rchip">
                <span className="lv" />
                در صف پذیرش
              </span>
              <span className="rchip">
                <Icon name={micReady ? "mic" : "micOff"} size="s" />
                {micReady ? "میکروفون آماده" : "بدون میکروفون"}
              </span>
            </div>
          </div>
          {due.length ? (
            <Flashcards words={due} quick title="تا آن موقع: مرور واژه‌های امروز" />
          ) : (
            <div className="card flex flex-col gap-2" style={{ width: "100%", color: "var(--text)" }}>
              <b className="sm">تا آن موقع</b>
              <span className="sm mut">واژه‌ای برای مرور امروز ندارید. می‌توانید تکلیف این هفته را ببینید.</span>
              <Link className="lnk sm" href="/dashboard/homework" target="_blank">
                تکلیف‌های من
              </Link>
            </div>
          )}
          <div className="flex items-center gap-2">
            <button type="button" className="btn sec" style={{ background: "var(--tile-2)", color: "var(--stext)", borderColor: "transparent" }} onClick={onRecheck}>
              بررسی دوباره دستگاه‌ها
            </button>
            <button type="button" className="btn bad-o" onClick={onLeave}>
              خروج
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}
