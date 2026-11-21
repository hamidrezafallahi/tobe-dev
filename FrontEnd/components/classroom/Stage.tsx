"use client";

import { useLayoutEffect, useRef, useState, type ReactNode } from "react";

import Tile, { type TileModel } from "@components/classroom/Tile";
import { cx } from "@components/ui/kit";
import type { AudioOutputMode } from "@lib/audioOutputRoute";

export type StageLayout = "grid" | "speaker";

type TileProps = {
  speaking: Record<string, boolean>;
  talkPct: Record<number, number>;
  lowTalk: Record<number, boolean>;
  canModerate: boolean;
  selectedUserId: number | null;
  mutedUserIds: Set<number>;
  audioSinkId?: string | null;
  audioOutputMode?: AudioOutputMode;
  onSelect: (userId: number) => void;
  onToggleAudio: (userId: number) => void;
  onToggleVideo: (userId: number) => void;
  onKick: (userId: number, connectionId?: string) => void;
  onAckHand: (userId: number) => void;
  onSpotlight?: (userId: number) => void;
};

const GAP = 8;

/**
 * Google Meet–style gallery: every tile gets the same size, as large as the stage allows, within an
 * aspect range (landscape on desktop, up to portrait on phones). The last row is centred.
 * Returns the tile width/height in px, or null before the stage is measured.
 */
function fitGrid(W: number, H: number, n: number, phone: boolean) {
  const minAR = phone ? 9 / 16 : 4 / 3;
  const maxAR = phone ? 4 / 3 : 16 / 9;
  let best = { cols: 1, w: 0, h: 0 };
  for (let cols = 1; cols <= n; cols++) {
    const rows = Math.ceil(n / cols);
    const cw = (W - GAP * (cols - 1)) / cols;
    const ch = (H - GAP * (rows - 1)) / rows;
    if (cw <= 0 || ch <= 0) continue;
    let w = cw;
    let h = ch;
    if (cw / ch > maxAR) w = ch * maxAR;
    else if (cw / ch < minAR) h = cw / minAR;
    if (w * h > best.w * best.h) best = { cols, w, h };
  }
  // Too many people to fit legibly on a phone: two columns of portrait tiles that scroll.
  if (phone && best.h < 120 && n > 2) {
    const w = (W - GAP) / 2;
    return { cols: 2, w, h: w / 0.8, scroll: true };
  }
  return { ...best, scroll: false };
}

function Gallery({ tiles, isPhone, render }: { tiles: TileModel[]; isPhone: boolean; render: (p: TileModel, small: boolean, style?: React.CSSProperties) => ReactNode }) {
  const ref = useRef<HTMLDivElement>(null);
  const [box, setBox] = useState<{ w: number; h: number } | null>(null);
  useLayoutEffect(() => {
    const el = ref.current;
    if (!el) return;
    const measure = () => setBox((b) => (b && b.w === el.clientWidth && b.h === el.clientHeight ? b : { w: el.clientWidth, h: el.clientHeight }));
    measure();
    const ro = new ResizeObserver(measure);
    ro.observe(el);
    return () => ro.disconnect();
  }, []);
  const fit = box ? fitGrid(box.w, box.h, tiles.length, isPhone) : null;
  return (
    <div ref={ref} className={cx("gal", fit?.scroll && "scroll")} data-testid="gallery">
      {fit ? tiles.map((p) => render(p, fit.w < 200, { width: Math.floor(fit.w), height: Math.floor(fit.h), flex: "none" })) : null}
    </div>
  );
}

/**
 * The video stage. Focus content (screen share, board, synced media) takes the stage with a filmstrip;
 * otherwise an equal-size gallery (Google Meet style) or speaker view. On phones a one-to-one call is the
 * other person full screen with a self PIP; a picked/spotlighted person gets speaker view.
 */
export default function Stage({
  tiles,
  layout,
  isPhone,
  focus,
  focusUserId,
  screenTile,
  ...tp
}: TileProps & {
  tiles: TileModel[];
  layout: StageLayout;
  isPhone: boolean;
  /** Board / synced media / shared document. */
  focus?: ReactNode;
  /** Spotlighted (or speaking teacher) participant for speaker view. */
  focusUserId: number | null;
  screenTile?: TileModel | null;
}) {
  const render = (p: TileModel, small: boolean, style?: React.CSSProperties) => (
    <Tile
      key={p.key}
      p={p}
      small={small}
      style={style}
      speaking={tp.speaking[p.key]}
      talkPct={tp.canModerate ? tp.talkPct[p.userId] ?? 0 : null}
      lowTalk={tp.lowTalk[p.userId]}
      canModerate={tp.canModerate}
      selected={tp.selectedUserId === p.userId}
      audioMuted={tp.mutedUserIds.has(p.userId)}
      audioSinkId={tp.audioSinkId}
      audioOutputMode={tp.audioOutputMode}
      onSelect={() => tp.onSelect(p.userId)}
      onToggleAudio={() => tp.onToggleAudio(p.userId)}
      onToggleVideo={() => tp.onToggleVideo(p.userId)}
      onKick={() => tp.onKick(p.userId, p.connectionId)}
      onAckHand={() => tp.onAckHand(p.userId)}
      onSpotlight={tp.onSpotlight ? () => tp.onSpotlight?.(p.userId) : undefined}
    />
  );

  const strip = (list: TileModel[]) =>
    list.length ? (
      <div className="strip" data-testid="participant-strip">
        {list.map((p) => render(p, true))}
      </div>
    ) : null;

  // Screen share or board/media focus: content on stage, faces in a strip.
  if (screenTile || focus) {
    const main = screenTile ? render(screenTile, false, { flex: 1 }) : <div style={{ flex: 1, minHeight: 0, display: "flex" }}>{focus}</div>;
    return isPhone ? (
      <>
        {main}
        {strip(tiles)}
      </>
    ) : (
      <>
        {strip(tiles)}
        {main}
      </>
    );
  }

  const main = tiles.find((t) => t.userId === focusUserId) ?? tiles.find((t) => t.isTeacher && !t.isLocal) ?? tiles.find((t) => !t.isLocal) ?? tiles[0];
  if (!main) return null;

  // Phone: one-to-one call, or a pinned/spotlighted person → full screen with self PIP + filmstrip.
  if (isPhone && (tiles.length === 2 || layout === "speaker" || tp.selectedUserId != null)) {
    const self = tiles.find((t) => t.isLocal);
    const rest = tiles.filter((t) => t.key !== main.key && !t.isLocal);
    return (
      <>
        <div style={{ flex: 1, minHeight: 0, position: "relative", display: "flex" }}>
          {render(main, false, { flex: 1 })}
          {self && self.key !== main.key ? <div className="pip">{render(self, true, { position: "absolute", inset: 0, borderRadius: 12 })}</div> : null}
        </div>
        {strip(rest)}
      </>
    );
  }

  if (layout === "speaker" && !isPhone) {
    return (
      <>
        {render(main, false, { flex: 1 })}
        {strip(tiles.filter((t) => t.key !== main.key))}
      </>
    );
  }

  return <Gallery tiles={tiles} isPhone={isPhone} render={render} />;
}
