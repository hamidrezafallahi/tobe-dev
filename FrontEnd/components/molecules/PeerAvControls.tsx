import { MouseEvent, ReactNode } from "react";

function RoundIconButton({
  active,
  pending,
  danger,
  disabled,
  compact,
  label,
  onClick,
  children,
}: {
  active?: boolean;
  pending?: boolean;
  danger?: boolean;
  disabled?: boolean;
  compact?: boolean;
  label: string;
  onClick?: () => void;
  children: ReactNode;
}) {
  let tone = "bg-white/15 text-white ring-white/20";
  if (danger) tone = "bg-red-600 text-white ring-red-300/40";
  else if (pending) tone = "bg-sky-500 text-slate-950 ring-sky-200/70";
  else if (active) tone = "bg-emerald-500 text-slate-950 ring-emerald-200/60";

  return (
    <button
      type="button"
      title={label}
      aria-label={label}
      disabled={disabled || !onClick}
      onClick={onClick}
      className={`flex shrink-0 items-center justify-center rounded-full shadow-lg ring-1 transition ${
        compact ? "h-8 w-8" : "h-9 w-9"
      } ${tone} ${
        disabled || !onClick
          ? "cursor-default opacity-80"
          : "hover:brightness-110"
      } ${pending ? "animate-pulse" : ""}`}
    >
      {children}
    </button>
  );
}

function MicGlyph({ off }: { off?: boolean }) {
  if (off) {
    return (
      <svg width="16" height="16" viewBox="0 0 24 24" fill="currentColor">
        <path d="M19 11h-2a5 5 0 0 1-.3 1.7l1.5 1.5A6.9 6.9 0 0 0 19 11ZM4.3 3 3 4.3l5.1 5.1V11a3.99 3.99 0 0 0 5.6 3.64l1.5 1.5A6.96 6.96 0 0 1 5 11H3a8.96 8.96 0 0 0 7 8.72V23h2v-3.28c1.1-.25 2.12-.74 3-1.4l4.7 4.68L21 22 4.3 3ZM12 4a2 2 0 0 1 2 2v.17l-4 4V6a2 2 0 0 1 2-2Z" />
      </svg>
    );
  }
  return (
    <svg width="16" height="16" viewBox="0 0 24 24" fill="currentColor">
      <path d="M12 14a3 3 0 0 0 3-3V6a3 3 0 1 0-6 0v5a3 3 0 0 0 3 3Zm5-3a5 5 0 0 1-10 0H5a7 7 0 0 0 6 6.92V21h2v-3.08A7 7 0 0 0 19 11h-2Z" />
    </svg>
  );
}

function CamGlyph({ off }: { off?: boolean }) {
  if (off) {
    return (
      <svg width="16" height="16" viewBox="0 0 24 24" fill="currentColor">
        <path d="m3.3 2.1 17.8 17.8-1.4 1.4-2.1-2.1A2 2 0 0 1 15 21H4a2 2 0 0 1-2-2V7c0-.5.2-1 .5-1.3L1.9 3.5 3.3 2.1ZM17 10.5l5-4v11l-2.2-1.76L17 12.94V10.5ZM7.2 5H15a2 2 0 0 1 2 2v.17L7.2 5Z" />
      </svg>
    );
  }
  return (
    <svg width="16" height="16" viewBox="0 0 24 24" fill="currentColor">
      <path d="M17 10.5V7a2 2 0 0 0-2-2H4a2 2 0 0 0-2 2v10a2 2 0 0 0 2 2h11a2 2 0 0 0 2-2v-3.5l5 4v-11l-5 4Z" />
    </svg>
  );
}

function KickGlyph() {
  return (
    <svg width="16" height="16" viewBox="0 0 24 24" fill="currentColor">
      <path d="M10 3h4v2h5v2h-2.1l-1.2 14.2A2 2 0 0 1 13.71 23H10.3a2 2 0 0 1-1.99-1.8L7.1 7H5V5h5V3Zm1.1 4-.9 12h3.6l-.9-12h-1.8Z" />
    </svg>
  );
}

function RequestGlyph() {
  return (
    <svg width="16" height="16" viewBox="0 0 24 24" fill="currentColor">
      <path d="M12 2a7 7 0 0 1 7 7v3.28l1.4 2.52A1 1 0 0 1 19.5 16H4.5a1 1 0 0 1-.9-1.2L5 12.28V9a7 7 0 0 1 7-7Zm0 20a3 3 0 0 0 3-3H9a3 3 0 0 0 3 3Z" />
    </svg>
  );
}

export default function PeerAvControls({
  compact,
  isLocal,
  canModerate,
  hasAudio,
  hasVideo,
  requestedAv,
  needsRequest,
  requestPending,
  onToggleAudio,
  onToggleVideo,
  onKick,
  onRequestAv,
}: {
  compact?: boolean;
  isLocal?: boolean;
  canModerate?: boolean;
  hasAudio?: boolean;
  hasVideo?: boolean;
  requestedAv?: boolean;
  needsRequest?: boolean;
  requestPending?: boolean;
  onToggleAudio?: () => void;
  onToggleVideo?: () => void;
  onKick?: () => void;
  onRequestAv?: () => void;
}) {
  const showTeacher = Boolean(canModerate && !isLocal);
  const showSelfRequest = Boolean(isLocal && needsRequest);

  if (!showTeacher && !showSelfRequest) return null;

  function stopTileClick(e: MouseEvent) {
    e.stopPropagation();
  }

  return (
    <div
      data-testid="peer-av-controls"
      className="absolute end-2 top-2 z-10 flex items-center gap-1"
      onClick={stopTileClick}
    >
      {showSelfRequest ? (
        <RoundIconButton
          compact={compact}
          pending={requestPending || requestedAv}
          active={false}
          disabled={requestPending || requestedAv}
          label={
            requestPending || requestedAv
              ? "منتظر تأیید معلم"
              : "درخواست صدا و تصویر"
          }
          onClick={requestPending || requestedAv ? undefined : onRequestAv}
        >
          <RequestGlyph />
        </RoundIconButton>
      ) : null}
      {showTeacher ? (
        <>
          <RoundIconButton
            compact={compact}
            active={hasAudio}
            pending={requestedAv && !hasAudio}
            label={hasAudio ? "قطع صدای این نفر" : "اجازه صدا"}
            onClick={onToggleAudio}
          >
            <MicGlyph off={!hasAudio} />
          </RoundIconButton>
          <RoundIconButton
            compact={compact}
            active={hasVideo}
            pending={requestedAv && !hasVideo}
            label={hasVideo ? "قطع تصویر این نفر" : "اجازه تصویر"}
            onClick={onToggleVideo}
          >
            <CamGlyph off={!hasVideo} />
          </RoundIconButton>
          <RoundIconButton
            compact={compact}
            danger
            label="اخراج از کلاس"
            onClick={onKick}
          >
            <KickGlyph />
          </RoundIconButton>
        </>
      ) : null}
    </div>
  );
}
