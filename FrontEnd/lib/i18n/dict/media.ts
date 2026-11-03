import type { Shape } from "@lib/i18n/shape";

/** Messages of the classroom media layer (LiveKit provider and the shared audio-output route). */
export const fa = {
  media: {
    permissionDenied: "مجوز دوربین/میکروفون رد شد. روی قفل کنار آدرس مرورگر اجازه دهید و دوباره تلاش کنید.",
    deviceUnavailable: "دسترسی به دوربین/میکروفون ممکن نشد. مجوز مرورگر و اتصال دستگاه را بررسی کنید.",
    noDevice: "دوربین یا میکروفونی پیدا نشد؛ بدون صدا و تصویر وارد شده‌اید و صدای کلاس را همچنان می‌شنوید.",
    micOnly: "میکروفون وصل شد؛ دوربین در دسترس نیست. می‌توانید فقط با صدا در کلاس بمانید.",
    screenUnsupported: "مرورگر شما اشتراک صفحه را پشتیبانی نمی‌کند.",
    screenFailed: "اشتراک صفحه انجام نشد. دوباره تلاش کنید.",
    serverUnreachable: "سرور صدا و تصویر در دسترس نیست؛ دوباره وصل می‌شویم.",
    notEnabled: "صدا و تصویر کلاس روی سرور فعال نیست. صفحه را دوباره باز کنید.",
    movedToOtherTab: "این کلاس در زبانه یا دستگاه دیگری باز شد و صدا و تصویر به آن‌جا رفت.",
    speakerHint:
      "برای پخش از بلندگوی اصلی، دکمهٔ بلندگو را بعد از ورود یک‌بار بزنید یا از کنترل صوتی گوشی Speaker را روشن کنید.",
  },
};

export const en: Shape<typeof fa> = {
  media: {
    permissionDenied: "Camera/microphone permission was denied. Allow it from the lock next to the address bar and try again.",
    deviceUnavailable: "The camera/microphone could not be opened. Check the browser permission and the device connection.",
    noDevice: "No camera or microphone was found. You joined without audio and video and can still hear the class.",
    micOnly: "Microphone connected; the camera is not available. You can stay in class with audio only.",
    screenUnsupported: "Your browser does not support screen sharing.",
    screenFailed: "Screen sharing did not start. Try again.",
    serverUnreachable: "The audio/video server cannot be reached; reconnecting.",
    notEnabled: "Class audio and video are not enabled on the server. Reload the page.",
    movedToOtherTab: "This class was opened in another tab or device, and audio and video moved there.",
    speakerHint:
      "To play through the main loudspeaker, tap the speaker button once after joining, or turn on Speaker in the phone's audio controls.",
  },
};
