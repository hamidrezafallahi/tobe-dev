"use client";

import { useEffect, useLayoutEffect, useRef, useState, type CSSProperties, type ReactNode, type RefObject } from "react";
import { createPortal } from "react-dom";

import { Icon, avatarColor, cx } from "@components/ui/kit";
import { overlayClass, scrimClass, sheetClass } from "@components/ui/overlay";
import type { RemotePeer } from "@hooks/useWebRtcMesh";
import { supportsMediaSinkId, type AudioOutputMode } from "@lib/audioOutputRoute";
import { applyMediaSink, playMediaElement, prepareRemoteAudioElement, streamHasEnabledVideo } from "@lib/classroomAudio";

export type TileModel = {
  key: string;
  connectionId?: string;
  userId: number;
  name: string;
  stream?: MediaStream;
  isLocal: boolean;
  isTeacher: boolean;
  micOff: boolean;
  /** Teacher permission state (students): may publish audio / video. */
  hasAudio: boolean;
  hasVideo: boolean;
  linkState?: RemotePeer["linkState"];
  handRaised?: boolean;
  requestedAv?: boolean;
  /** Show the screen-share stream (contain, not mirrored). */
  screen?: boolean;
  /** LiveKit adaptive stream: report this tile's video size and visibility; returns the cleanup. */
  observeVideo?: (el: HTMLVideoElement) => () => void;
};

const MENU_GAP = 6;
const VIEW_GUTTER = 8;

/**
 * The teacher's per-student menu. It is portalled to <body> so the tile's rounded clip and the narrow
 * filmstrip cannot cut it: next to the button (below it when there is room, else above), kept inside the
 * screen on desktop, and a bottom sheet on phones.
 */
function TileMenu({ anchor, name, onClose, children }: { anchor: RefObject<HTMLButtonElement | null>; name: string; onClose: () => void; children: ReactNode }) {
  const ref = useRef<HTMLDivElement>(null);
  const [phone] = useState(() => window.matchMedia("(max-width: 639px)").matches);
  const [pos, setPos] = useState<{ top: number; left: number } | null>(null);

  useLayoutEffect(() => {
    if (phone) return;
    function place() {
      const a = anchor.current?.getBoundingClientRect();
      const m = ref.current;
      if (!a || !m) return;
      const w = m.offsetWidth;
      const h = m.offsetHeight;
      const below = a.bottom + MENU_GAP + h <= window.innerHeight - VIEW_GUTTER;
      const top = below ? a.bottom + MENU_GAP : Math.max(VIEW_GUTTER, a.top - MENU_GAP - h);
      // RTL: the menu's right edge lines up with the button's right edge, then it is kept on screen.
      const left = Math.min(Math.max(VIEW_GUTTER, a.right - w), window.innerWidth - VIEW_GUTTER - w);
      setPos({ top, left });
    }
    place();
    window.addEventListener("resize", place);
    return () => window.removeEventListener("resize", place);
  }, [anchor, phone]);

  useEffect(() => {
    function onDown(e: PointerEvent) {
      const t = e.target as Node;
      if (ref.current?.contains(t) || anchor.current?.contains(t)) return;
      onClose();
    }
    function onKey(e: KeyboardEvent) {
      if (e.key === "Escape") onClose();
    }
    // The strip scrolls sideways; a menu left behind would point at another tile.
    function onScroll(e: Event) {
      if (!ref.current?.contains(e.target as Node)) onClose();
    }
    document.addEventListener("pointerdown", onDown);
    document.addEventListener("keydown", onKey);
    if (!phone) window.addEventListener("scroll", onScroll, true);
    return () => {
      document.removeEventListener("pointerdown", onDown);
      document.removeEventListener("keydown", onKey);
      window.removeEventListener("scroll", onScroll, true);
    };
  }, [anchor, onClose, phone]);

  if (phone) {
    return createPortal(
      <div className={overlayClass} role="dialog" aria-modal="true" aria-label={`گزینه‌های ${name}`}>
        <div className={scrimClass} onClick={onClose} />
        <div className={cx(sheetClass, "tsheet")} ref={ref}>
          <b className="sm" style={{ display: "block", marginBottom: 8 }}>{name}</b>
          {children}
        </div>
      </div>,
      document.body
    );
  }
  return createPortal(
    <div ref={ref} className="tpop" role="menu" aria-label={`گزینه‌های ${name}`} style={pos ? { top: pos.top, left: pos.left } : { top: -9999, left: -9999 }}>
      {children}
    </div>,
    document.body
  );
}

/**
 * One participant tile. Remote audio plays through a hidden <audio> (setSinkId on Chrome/Android);
 * on iOS the <video> element itself stays unmuted. Breakout focus can mute a remote tile locally.
 */
export default function Tile({
  p,
  speaking,
  talkPct,
  lowTalk,
  canModerate,
  small,
  selected,
  audioMuted,
  audioSinkId,
  audioOutputMode,
  style,
  className,
  onSelect,
  onToggleAudio,
  onToggleVideo,
  onKick,
  onAckHand,
  onSpotlight,
}: {
  p: TileModel;
  speaking?: boolean;
  talkPct?: number | null;
  lowTalk?: boolean;
  canModerate?: boolean;
  small?: boolean;
  selected?: boolean;
  audioMuted?: boolean;
  audioSinkId?: string | null;
  audioOutputMode?: AudioOutputMode;
  style?: CSSProperties;
  className?: string;
  onSelect?: () => void;
  onToggleAudio?: () => void;
  onToggleVideo?: () => void;
  onKick?: () => void;
  onAckHand?: () => void;
  onSpotlight?: () => void;
}) {
  const videoRef = useRef<HTMLVideoElement>(null);
  const audioRef = useRef<HTMLAudioElement>(null);
  const moreRef = useRef<HTMLButtonElement>(null);
  const [menu, setMenu] = useState(false);
  const muted = audioMuted || audioOutputMode === "muted";

  useEffect(() => {
    const video = videoRef.current;
    const audio = audioRef.current;
    if (!video) return;
    video.playsInline = true;
    video.setAttribute("playsinline", "true");
    video.setAttribute("webkit-playsinline", "true");
    if (p.stream && video.srcObject !== p.stream) video.srcObject = p.stream;
    if (!p.stream) video.srcObject = null;

    if (p.isLocal || p.screen) {
      video.muted = true;
      playMediaElement(video);
      return;
    }
    const canSink = Boolean(audio && supportsMediaSinkId(audio));
    video.muted = (canSink && !muted) || muted;
    playMediaElement(video);
    if (!audio) return;
    if (canSink && !muted) {
      prepareRemoteAudioElement(audio);
      audio.muted = false;
      if (p.stream && audio.srcObject !== p.stream) audio.srcObject = p.stream;
      if (!p.stream) audio.srcObject = null;
      playMediaElement(audio);
    } else {
      audio.muted = true;
      audio.srcObject = null;
    }
  }, [p.stream, p.isLocal, p.screen, muted]);

  useEffect(() => {
    const audio = audioRef.current;
    if (!audio || p.isLocal || p.screen) return;
    if (muted) {
      audio.muted = true;
      return;
    }
    audio.muted = false;
    void applyMediaSink(audio, audioSinkId ?? null);
  }, [audioSinkId, p.isLocal, p.screen, p.stream, muted]);

  const observeVideo = p.observeVideo;
  useEffect(() => {
    const video = videoRef.current;
    if (!video || !observeVideo) return;
    return observeVideo(video);
  }, [observeVideo]);

  const showFace = !p.stream || !streamHasEnabledVideo(p.stream);
  const linkIssue = p.linkState === "reconnecting" || p.linkState === "failed";
  const remoteStudent = canModerate && !p.isLocal && !p.isTeacher;

  return (
    <div
      className={cx("tile", small && "small", menu && "menu-open", speaking && !p.screen && "spk", selected && "sel", className)}
      style={{ ["--av" as string]: avatarColor(p.name), ...style }}
      onClick={onSelect}
      role={onSelect ? "button" : undefined}
      tabIndex={onSelect ? 0 : undefined}
      aria-label={onSelect ? `${p.name}${p.isLocal ? " (شما)" : ""}` : undefined}
      onKeyDown={(e) => {
        if (onSelect && (e.key === "Enter" || e.key === " ")) {
          e.preventDefault();
          onSelect();
        }
      }}
    >
      <video
        ref={videoRef}
        className={cx(p.isLocal && !p.screen && "mirror", p.screen && "contain")}
        style={{ opacity: showFace ? 0 : linkIssue ? 0.6 : 1 }}
        autoPlay
        playsInline
        muted={p.isLocal || p.screen}
      />
      {!p.isLocal && !p.screen ? <audio ref={audioRef} autoPlay playsInline style={{ position: "absolute", width: 1, height: 1, opacity: 0, pointerEvents: "none" }} /> : null}
      {showFace ? <span className="face">{(p.name || "?").trim()[0]}</span> : null}
      {linkIssue ? <span className="rec">{p.linkState === "failed" ? "اتصال صدا و تصویر قطع شد" : "در حال بازیابی اتصال…"}</span> : null}

      {p.handRaised ? (
        canModerate && onAckHand ? (
          <button
            type="button"
            className="tbadge hand"
            onClick={(e) => {
              e.stopPropagation();
              onAckHand();
            }}
            aria-label={`تأیید دست ${p.name}`}
            title="تأیید دست"
          >
            <Icon name="hand" size="s" />
            {small ? null : "دست"}
          </button>
        ) : (
          <span className="tbadge hand">
            <Icon name="hand" size="s" />
            {small ? null : "دست"}
          </span>
        )
      ) : p.requestedAv && canModerate && !p.isLocal ? (
        <span className="tbadge req" title="درخواست صدا و تصویر">
          <Icon name="mic" size="s" />
          {small ? null : "درخواست"}
        </span>
      ) : p.micOff && !p.screen ? (
        <span className="tbadge" aria-label="میکروفون بسته">
          <Icon name="micOff" size="s" />
        </span>
      ) : null}

      <span className="tag">
        {p.screen ? (
          <Icon name="share" size="s" />
        ) : speaking ? (
          <span className="eq" aria-label="در حال صحبت" role="img">
            <i />
            <i />
            <i />
          </span>
        ) : null}
        <span className="tn">
          {p.screen ? `صفحهٔ ${p.name}` : p.name}
          {p.isLocal && !p.screen ? " (شما)" : p.isTeacher && !p.screen ? " · استاد" : ""}
        </span>
        {talkPct != null && !p.isTeacher && !p.screen ? (
          <span className={cx("tt", lowTalk && "lo")} title="سهم صحبت">
            <i style={{ ["--v" as string]: `${Math.min(100, talkPct * 4)}%` }} />
          </span>
        ) : null}
      </span>

      {remoteStudent && !p.screen ? (
        <span className="tmenu" data-testid="peer-av-controls" onClick={(e) => e.stopPropagation()}>
          <button type="button" className={cx("av", !p.hasAudio && "off")} onClick={onToggleAudio} aria-label={p.hasAudio ? "قطع صدای این نفر" : "اجازه صدا"} title={p.hasAudio ? "قطع صدای این نفر" : "اجازه صدا"}>
            <Icon name={p.hasAudio ? "mic" : "micOff"} />
          </button>
          <button type="button" className={cx("av", !p.hasVideo && "off")} onClick={onToggleVideo} aria-label={p.hasVideo ? "قطع تصویر این نفر" : "اجازه تصویر"} title={p.hasVideo ? "قطع تصویر این نفر" : "اجازه تصویر"}>
            <Icon name={p.hasVideo ? "video" : "videoOff"} />
          </button>
          <button ref={moreRef} type="button" onClick={() => setMenu((m) => !m)} aria-label={`گزینه‌های بیشتر برای ${p.name}`} aria-haspopup="menu" aria-expanded={menu} title="گزینه‌های بیشتر">
            <Icon name="moreV" />
          </button>
          {menu ? (
            <TileMenu anchor={moreRef} name={p.name} onClose={() => setMenu(false)}>
              <button type="button" role="menuitem" onClick={() => { setMenu(false); onToggleAudio?.(); }}>
                <Icon name={p.hasAudio ? "micOff" : "mic"} size="s" />
                {p.hasAudio ? "بستن میکروفون" : "اجازهٔ میکروفون"}
              </button>
              <button type="button" role="menuitem" onClick={() => { setMenu(false); onToggleVideo?.(); }}>
                <Icon name={p.hasVideo ? "videoOff" : "video"} size="s" />
                {p.hasVideo ? "بستن دوربین" : "اجازهٔ دوربین"}
              </button>
              {onSpotlight ? (
                <button type="button" role="menuitem" onClick={() => { setMenu(false); onSpotlight(); }}>
                  <Icon name="spotlight" size="s" />
                  نمایش برای همه
                </button>
              ) : null}
              {onKick ? (
                <button type="button" role="menuitem" className="bad" onClick={() => { setMenu(false); onKick(); }}>
                  <Icon name="door" size="s" />
                  اخراج از کلاس
                </button>
              ) : null}
            </TileMenu>
          ) : null}
        </span>
      ) : null}
    </div>
  );
}
