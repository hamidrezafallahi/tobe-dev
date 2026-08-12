"use client";

import Button from "@components/atoms/Button";
import Badge from "@components/atoms/Badge";

export type RemotePeer = {
  peerId: string;
  userName: string;
  stream?: MediaStream;
  canAudio: boolean;
  canVideo: boolean;
};

export default function VideoGrid({
  localStream,
  remotes,
  isTeacher,
  onTogglePermission,
  localLabel = "شما",
}: {
  localStream: MediaStream | null;
  remotes: RemotePeer[];
  isTeacher: boolean;
  onTogglePermission?: (
    peerId: string,
    kind: "audio" | "video",
    enabled: boolean
  ) => void;
  localLabel?: string;
}) {
  const tiles = [
    { key: "local", name: localLabel, stream: localStream, local: true },
    ...remotes.slice(0, 9).map((r) => ({
      key: r.peerId,
      name: r.userName,
      stream: r.stream,
      local: false,
      peer: r,
    })),
  ];

  return (
    <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 xl:grid-cols-3">
      {tiles.map((tile) => (
        <div
          key={tile.key}
          className="relative aspect-video overflow-hidden rounded-xl bg-[#0b1520] ring-1 ring-white/10"
        >
          <video
            className="h-full w-full object-cover"
            autoPlay
            playsInline
            muted={tile.local}
            ref={(el) => {
              if (el && tile.stream && el.srcObject !== tile.stream) {
                el.srcObject = tile.stream;
              }
            }}
          />
          <div className="absolute inset-x-0 bottom-0 flex items-center justify-between gap-2 bg-gradient-to-t from-black/70 to-transparent p-2">
            <span className="truncate text-xs text-white">{tile.name}</span>
            {tile.local ? <Badge tone="teal">محلی</Badge> : null}
          </div>
          {isTeacher && !tile.local && "peer" in tile && tile.peer ? (
            <div className="absolute left-2 top-2 flex gap-1">
              <Button
                size="sm"
                variant={tile.peer.canAudio ? "primary" : "outline"}
                className="!px-2 !py-1 text-[10px]"
                onClick={() =>
                  onTogglePermission?.(
                    tile.peer!.peerId,
                    "audio",
                    !tile.peer!.canAudio
                  )
                }
              >
                صدا
              </Button>
              <Button
                size="sm"
                variant={tile.peer.canVideo ? "primary" : "outline"}
                className="!px-2 !py-1 text-[10px]"
                onClick={() =>
                  onTogglePermission?.(
                    tile.peer!.peerId,
                    "video",
                    !tile.peer!.canVideo
                  )
                }
              >
                تصویر
              </Button>
            </div>
          ) : null}
        </div>
      ))}
    </div>
  );
}
