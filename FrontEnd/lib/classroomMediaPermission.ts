function pick(record: Record<string, unknown>, ...keys: string[]): unknown {
  for (const key of keys) {
    if (record[key] !== undefined && record[key] !== null) return record[key];
  }
  return undefined;
}

function asNumber(value: unknown): number {
  const n = Number(value);
  return Number.isFinite(n) ? n : 0;
}

/** Hub grants are JSON booleans. Truthy leftovers (objects, "false") must not unlock AV. */
export function isGrantedFlag(value: unknown): boolean {
  return value === true;
}

export function sameUserId(a: unknown, b: unknown): boolean {
  const left = Number(a);
  const right = Number(b);
  return Number.isFinite(left) && Number.isFinite(right) && left > 0 && left === right;
}

export function studentCanPublish(isModerator: boolean, granted: unknown): boolean {
  return isModerator || isGrantedFlag(granted);
}

export function readMediaPermissionPayload(payload: unknown): {
  userId: number;
  hasAudio: boolean;
  hasVideo: boolean;
} {
  const record =
    payload && typeof payload === "object"
      ? (payload as Record<string, unknown>)
      : {};
  return {
    userId: asNumber(pick(record, "userId", "UserId")),
    hasAudio: isGrantedFlag(pick(record, "hasAudio", "HasAudio")),
    hasVideo: isGrantedFlag(pick(record, "hasVideo", "HasVideo")),
  };
}

export type MediaAvRequest = {
  userId: number;
  audio: boolean;
  video: boolean;
  fullName: string;
};

export function flagForUser(
  map: Record<number, boolean> | undefined,
  userId: unknown
): boolean {
  if (!map) return false;
  const direct = Number(userId);
  if (Number.isFinite(direct) && map[direct] === true) return true;
  return Object.entries(map).some(
    ([id, value]) => value === true && sameUserId(id, userId)
  );
}

function asRecord(payload: unknown): Record<string, unknown> {
  let value: unknown = payload;
  if (typeof value === "string") {
    try {
      value = JSON.parse(value);
    } catch {
      return {};
    }
  }
  if (!value || typeof value !== "object") return {};
  const record = value as Record<string, unknown>;
  const nested = pick(record, "payload", "Payload");
  if (
    nested &&
    typeof nested === "object" &&
    pick(record, "userId", "UserId") == null
  ) {
    return nested as Record<string, unknown>;
  }
  return record;
}

export function readMediaRequestPayload(payload: unknown): MediaAvRequest {
  const record = asRecord(payload);
  return {
    userId: asNumber(pick(record, "userId", "UserId")),
    audio: isGrantedFlag(pick(record, "audio", "Audio")),
    video: isGrantedFlag(pick(record, "video", "Video")),
    fullName: String(pick(record, "fullName", "FullName") ?? "").trim(),
  };
}
