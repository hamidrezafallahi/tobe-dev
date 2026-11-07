"use client";

import { browserApiBaseUrl } from "@lib/api";

/** What this device can do about native notifications right now. */
export type PushState =
  /** This browser has no Web Push. */
  | "unsupported"
  /** The browser could, but the server has no VAPID keys yet or can't be reached. */
  | "unavailable"
  /** iPhone/iPad: Web Push exists only in the app added to the home screen. */
  | "needs-install"
  | "denied"
  /** Never asked: the browser's own permission question is still ahead. */
  | "ask"
  /** Permission given, but this device is switched off. */
  | "off"
  | "on";

type PushConfig = { enabled: boolean; publicKey?: string | null };
type InstallPromptEvent = Event & { prompt: () => Promise<void>; userChoice: Promise<{ outcome: string }> };

const OFF_KEY = "tobe.push.off";
const ASKED_KEY = "tobe.push.asked";
const CONFIG_URL = `${browserApiBaseUrl}/PushSubscriptions/config`;
const SAVE_URL = `${browserApiBaseUrl}/PushSubscriptions`;
const REMOVE_URL = `${browserApiBaseUrl}/PushSubscriptions/remove`;
const LOGOUT_WAIT_MS = 1500;

export const INSTALLABLE_EVENT = "tobe:installable";
/** This device's answer changed, wherever the change came from: every card and switch on the page reads it again. */
export const PUSH_CHANGED_EVENT = "tobe:push-changed";

/** True once this device's subscription is saved on the server, so the service worker shows new notifications. */
let deliveringHere = false;
let installEvent: InstallPromptEvent | null = null;
let askingOnArrival = false;

function announcePushChange() {
  window.dispatchEvent(new Event(PUSH_CHANGED_EVENT));
}

function askedThisVisit() {
  try {
    return sessionStorage.getItem(ASKED_KEY) === "1";
  } catch {
    return false;
  }
}

function storeAsked(asked: boolean) {
  try {
    if (asked) sessionStorage.setItem(ASKED_KEY, "1");
    else sessionStorage.removeItem(ASKED_KEY);
  } catch {
    // Private mode: the worst case is one more question from the browser.
  }
}

export function isDeliveringToThisDevice() {
  return deliveringHere;
}

function storedOff() {
  try {
    return localStorage.getItem(OFF_KEY) === "1";
  } catch {
    return false;
  }
}

function storeOff(off: boolean) {
  try {
    if (off) localStorage.setItem(OFF_KEY, "1");
    else localStorage.removeItem(OFF_KEY);
  } catch {
    // Private mode: the choice lasts for this visit only.
  }
}

export function isIos() {
  const { userAgent, platform, maxTouchPoints } = navigator;
  return /iPad|iPhone|iPod/.test(userAgent) || (platform === "MacIntel" && maxTouchPoints > 1);
}

export function isStandalone() {
  const iosStandalone = (navigator as Navigator & { standalone?: boolean }).standalone === true;
  return iosStandalone || window.matchMedia("(display-mode: standalone)").matches;
}

function browserHasPush() {
  return "serviceWorker" in navigator && "PushManager" in window && "Notification" in window;
}

async function fetchConfig(): Promise<PushConfig | null> {
  try {
    const res = await fetch(CONFIG_URL, { credentials: "include" });
    if (!res.ok) return null;
    const body = (await res.json()) as { data?: PushConfig };
    return body.data ?? null;
  } catch {
    return null;
  }
}

function keyBytes(base64Url: string) {
  const padded = base64Url.replace(/-/g, "+").replace(/_/g, "/").padEnd(Math.ceil(base64Url.length / 4) * 4, "=");
  return Uint8Array.from(atob(padded), (c) => c.charCodeAt(0));
}

function sameKey(subscription: PushSubscription, key: Uint8Array) {
  const current = subscription.options.applicationServerKey;
  if (!current) return false;
  const bytes = new Uint8Array(current);
  return bytes.length === key.length && bytes.every((b, i) => b === key[i]);
}

async function saveOnServer(subscription: PushSubscription) {
  const { endpoint, keys } = subscription.toJSON();
  const res = await fetch(SAVE_URL, {
    method: "POST",
    credentials: "include",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ endpoint, p256dh: keys?.p256dh, auth: keys?.auth }),
  });
  return res.ok;
}

/** Subscribes this browser (replacing one made with an old server key) and saves it for the signed-in user. */
async function subscribeHere(publicKey: string) {
  const registration = await navigator.serviceWorker.ready;
  const key = keyBytes(publicKey);
  let subscription = await registration.pushManager.getSubscription();
  if (subscription && !sameKey(subscription, key)) {
    await subscription.unsubscribe();
    subscription = null;
  }
  subscription ??= await registration.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: key });
  deliveringHere = await saveOnServer(subscription);
  return deliveringHere;
}

export async function getPushState(): Promise<PushState> {
  if (!browserHasPush()) return isIos() && !isStandalone() ? "needs-install" : "unsupported";
  const config = await fetchConfig();
  if (!config?.enabled || !config.publicKey) return "unavailable";
  if (Notification.permission === "denied") return "denied";
  if (Notification.permission === "default") return "ask";
  if (storedOff()) return "off";
  // Permission alone delivers nothing: subscribing can still fail, and then the device must offer a retry, not claim to be on.
  const registration = await navigator.serviceWorker.getRegistration();
  return (await registration?.pushManager.getSubscription()) ? "on" : "off";
}

/** Safari and Firefox refuse a permission question nobody clicked for, so every button leads here. */
export async function enablePush(): Promise<boolean> {
  if (!browserHasPush()) return false;
  try {
    const permission = await Notification.requestPermission();
    if (permission !== "granted") return false;
    const config = await fetchConfig();
    if (!config?.enabled || !config.publicKey) return false;
    storeOff(false);
    return await subscribeHere(config.publicKey);
  } finally {
    announcePushChange();
  }
}

/**
 * The moment a signed-in user reaches the dashboard: Chrome and Edge open their question without a click. Safari and
 * Firefox ignore this, so the card and the button under the bell remain the way in there. Once a visit, so a dismissed
 * question doesn't come back on every page.
 */
export async function askOnArrival() {
  if (askingOnArrival || !browserHasPush() || Notification.permission !== "default" || askedThisVisit()) return;
  askingOnArrival = true;
  try {
    if ((await getPushState()) !== "ask") return;
    storeAsked(true);
    await enablePush();
  } catch {
    // The card and the button still offer it, and they report a failure to someone who pressed them.
  } finally {
    askingOnArrival = false;
  }
}

export async function disablePush() {
  storeOff(true);
  deliveringHere = false;
  try {
    await releaseDevice();
    const registration = await navigator.serviceWorker.ready;
    const subscription = await registration.pushManager.getSubscription();
    await subscription?.unsubscribe();
  } finally {
    announcePushChange();
  }
}

/** On every sign-in and visit: a device that already agreed stays subscribed, for whoever is signed in now. */
export async function syncPush() {
  if (!browserHasPush() || Notification.permission !== "granted" || storedOff()) return;
  const config = await fetchConfig();
  if (!config?.enabled || !config.publicKey) return;
  await subscribeHere(config.publicKey).catch(() => undefined);
  announcePushChange();
}

/** Before signing out: this device must stop receiving the leaving user's notifications. */
export async function releaseDevice() {
  deliveringHere = false;
  // Whoever signs in next is asked again.
  storeAsked(false);
  if (!("serviceWorker" in navigator) || !navigator.serviceWorker.controller) return;
  const release = (async () => {
    const registration = await navigator.serviceWorker.ready;
    const subscription = await registration.pushManager?.getSubscription();
    if (!subscription) return;
    await fetch(REMOVE_URL, {
      method: "POST",
      credentials: "include",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ endpoint: subscription.endpoint }),
    });
  })().catch(() => undefined);
  // A slow network must not hold the sign-out; the next user signing in here takes the subscription over anyway.
  await Promise.race([release, new Promise((done) => setTimeout(done, LOGOUT_WAIT_MS))]);
}

export function setUnreadBadge(count: number) {
  const nav = navigator as Navigator & { setAppBadge?: (n: number) => Promise<void>; clearAppBadge?: () => Promise<void> };
  if (!nav.setAppBadge || !nav.clearAppBadge) return;
  void (count > 0 ? nav.setAppBadge(count) : nav.clearAppBadge()).catch(() => undefined);
}

export function canInstall() {
  return installEvent !== null;
}

/** Shows the browser's own install dialog (Android and desktop Chrome/Edge). */
export async function promptInstall() {
  const event = installEvent;
  if (!event) return false;
  installEvent = null;
  await event.prompt();
  const { outcome } = await event.userChoice;
  return outcome === "accepted";
}

// Listens from the moment the bundle loads: the browser fires this once, possibly before any component mounts.
if (typeof window !== "undefined") {
  window.addEventListener("beforeinstallprompt", (event) => {
    event.preventDefault();
    installEvent = event as InstallPromptEvent;
    window.dispatchEvent(new Event(INSTALLABLE_EVENT));
  });
  window.addEventListener("appinstalled", () => {
    installEvent = null;
    window.dispatchEvent(new Event(INSTALLABLE_EVENT));
  });
}
