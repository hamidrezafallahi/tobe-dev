import type { ElementInfo } from "livekit-client";

/**
 * Size and visibility of one classroom tile's <video>, reported to LiveKit's adaptive stream.
 * The SDK's own attach() would also take over the element's srcObject and muting, which the Tile manages
 * itself (audio goes through a separate <audio> for output routing), so the tile is only observed here.
 */
export class VideoElementInfo implements ElementInfo {
  readonly element: HTMLVideoElement;
  visible = true;
  pictureInPicture = false;
  visibilityChangedAt: number | undefined = 0;
  handleResize?: () => void;
  handleVisibilityChanged?: () => void;
  private intersection?: IntersectionObserver;
  private resize?: ResizeObserver;

  constructor(element: HTMLVideoElement) {
    this.element = element;
  }

  width() {
    return this.element.clientWidth;
  }

  height() {
    return this.element.clientHeight;
  }

  observe() {
    this.intersection = new IntersectionObserver((entries) => {
      for (const entry of entries) {
        if (entry.target !== this.element) continue;
        this.visible = entry.isIntersecting || this.pictureInPicture;
        this.visibilityChangedAt = Date.now();
        this.handleVisibilityChanged?.();
      }
    });
    this.intersection.observe(this.element);
    this.resize = new ResizeObserver(() => this.handleResize?.());
    this.resize.observe(this.element);
    this.element.addEventListener("enterpictureinpicture", this.onPip);
    this.element.addEventListener("leavepictureinpicture", this.onPip);
  }

  stopObserving() {
    this.intersection?.disconnect();
    this.resize?.disconnect();
    this.element.removeEventListener("enterpictureinpicture", this.onPip);
    this.element.removeEventListener("leavepictureinpicture", this.onPip);
  }

  private onPip = () => {
    this.pictureInPicture = document.pictureInPictureElement === this.element;
    if (this.pictureInPicture) this.visible = true;
    this.handleVisibilityChanged?.();
  };
}
