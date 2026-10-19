"use client";

import type { ReactNode } from "react";

import Tile, { type TileModel } from "@components/classroom/Tile";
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

function gridCols(n: number) {
  if (n <= 1) return 1;
  if (n <= 4) return 2;
  if (n <= 9) return 3;
  return 4;
}

/**
 * The video stage. Focus content (screen share, board, synced media) takes the stage with a filmstrip;
 * otherwise gallery (3×3 for 9) or speaker view. Phones always use speaker view + self PIP + filmstrip.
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

  if (isPhone) {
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

  if (layout === "speaker") {
    return (
      <>
        {render(main, false, { flex: 1 })}
        {strip(tiles.filter((t) => t.key !== main.key))}
      </>
    );
  }

  return (
    <div className="gal" style={{ ["--gc" as string]: gridCols(tiles.length) }}>
      {tiles.map((p) => render(p, false))}
    </div>
  );
}
