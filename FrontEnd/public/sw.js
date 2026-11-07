// Service worker of the site: native notifications, an offline page, and a cache of files that never change.
// Written by hand on purpose: pages, API calls, class media and files are personal or live, so nothing but the
// paths in isStaticFile() is ever stored here. Raise VERSION when a precached file changes.
const VERSION = "v1";
const CACHE_PREFIX = "tobe-static-";
const CACHE = `${CACHE_PREFIX}${VERSION}`;
const OFFLINE_URL = "/offline.html";
const ICON = "/icons/icon-192.png";
const BADGE = "/icons/badge-96.png";
const PRECACHE = [OFFLINE_URL, ICON, BADGE];
const MAX_CACHED_FILES = 200;
const DEFAULT_TITLE = "کالج زبان tobe";
const DEFAULT_URL = "/dashboard";

self.addEventListener("install", (event) => {
  event.waitUntil(
    (async () => {
      const cache = await caches.open(CACHE);
      await cache.addAll(PRECACHE);
      await self.skipWaiting();
    })()
  );
});

self.addEventListener("activate", (event) => {
  event.waitUntil(
    (async () => {
      const names = await caches.keys();
      await Promise.all(names.filter((n) => n.startsWith(CACHE_PREFIX) && n !== CACHE).map((n) => caches.delete(n)));
      if (self.registration.navigationPreload) await self.registration.navigationPreload.enable();
      await self.clients.claim();
    })()
  );
});

/** Next.js names these files by content, so a stored copy can never be out of date. */
function isStaticFile(url) {
  return url.pathname.startsWith("/_next/static/") || PRECACHE.includes(url.pathname);
}

async function fromNetworkOrOfflinePage(event) {
  try {
    const preloaded = await event.preloadResponse;
    return preloaded || (await fetch(event.request));
  } catch {
    const offline = await caches.match(OFFLINE_URL);
    return offline || Response.error();
  }
}

async function trimCache(cache) {
  const keys = await cache.keys();
  const extra = keys.filter((k) => !PRECACHE.includes(new URL(k.url).pathname)).slice(0, Math.max(0, keys.length - MAX_CACHED_FILES));
  await Promise.all(extra.map((k) => cache.delete(k)));
}

async function fromCacheFirst(event) {
  const cached = await caches.match(event.request);
  if (cached) return cached;
  const response = await fetch(event.request);
  // `immutable` marks a real build file: next dev serves these paths too, and they change there.
  if (response.ok && (response.headers.get("cache-control") || "").includes("immutable")) {
    const copy = response.clone();
    event.waitUntil(
      (async () => {
        const cache = await caches.open(CACHE);
        await cache.put(event.request, copy);
        await trimCache(cache);
      })()
    );
  }
  return response;
}

self.addEventListener("fetch", (event) => {
  const { request } = event;
  if (request.method !== "GET" || request.headers.has("range")) return;
  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;

  if (request.mode === "navigate") {
    event.respondWith(fromNetworkOrOfflinePage(event));
    return;
  }
  if (isStaticFile(url)) event.respondWith(fromCacheFirst(event));
});

async function setAppBadge(count) {
  if (!("setAppBadge" in self.navigator)) return;
  try {
    if (count > 0) await self.navigator.setAppBadge(count);
    else await self.navigator.clearAppBadge();
  } catch {
    // The badge is a nicety; the notification itself must still show.
  }
}

async function tellOpenPages() {
  const pages = await self.clients.matchAll({ type: "window", includeUncontrolled: true });
  for (const page of pages) page.postMessage({ type: "notification-received" });
}

self.addEventListener("push", (event) => {
  let data = {};
  try {
    data = event.data ? event.data.json() : {};
  } catch {
    data = { body: event.data ? event.data.text() : "" };
  }

  // Shown even when the site is open: Safari ends a subscription whose pushes show nothing.
  const shown = self.registration.showNotification(data.title || DEFAULT_TITLE, {
    body: data.body || "",
    icon: ICON,
    badge: BADGE,
    dir: "rtl",
    lang: "fa",
    tag: data.tag || undefined,
    renotify: Boolean(data.tag),
    // Urgent ones (a class that just started, a cancelled session) wait on screen until dismissed.
    requireInteraction: Boolean(data.urgent),
    vibrate: data.urgent ? [200, 100, 200, 100, 200] : [120, 60, 120],
    actions: data.actionLabel ? [{ action: "open", title: data.actionLabel }] : [],
    data: {
      url: data.url || DEFAULT_URL,
      relatedEntityType: data.relatedEntityType || null,
      relatedEntityId: data.relatedEntityId || null,
    },
  });
  event.waitUntil(Promise.all([shown, setAppBadge(Number(data.badge) || 0), tellOpenPages()]));
});

/** A notification only ever opens a page of this site. */
function targetOf(notification) {
  try {
    const target = new URL((notification.data && notification.data.url) || DEFAULT_URL, self.location.origin);
    return target.origin === self.location.origin ? target.href : new URL(DEFAULT_URL, self.location.origin).href;
  } catch {
    return new URL(DEFAULT_URL, self.location.origin).href;
  }
}

async function openTarget(target) {
  const pages = await self.clients.matchAll({ type: "window", includeUncontrolled: true });

  // Someone in a live class stays in it: leaving the page would drop them out of the room.
  const inClass = pages.find((page) => new URL(page.url).pathname.startsWith("/classroom/"));
  if (inClass) {
    await inClass.focus();
    return;
  }

  const page = pages.find((p) => p.focused) || pages[0];
  if (!page) {
    await self.clients.openWindow(target);
    return;
  }
  await page.focus();
  if (page.url === target) return;
  try {
    await page.navigate(target);
  } catch {
    await self.clients.openWindow(target);
  }
}

/** The reader has seen it: clear its row in the bell and bring the app badge down with it. Fails quietly when signed out. */
async function markRead(notification) {
  const { relatedEntityType, relatedEntityId } = notification.data || {};
  if (!relatedEntityType || !relatedEntityId) return;
  try {
    const response = await fetch("/auth/bff/Notifications/read-related", {
      method: "POST",
      credentials: "include",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ relatedEntityType, relatedEntityId }),
    });
    if (!response.ok) return;
    const result = await response.json();
    await setAppBadge(Number(result.data && result.data.unreadCount) || 0);
    await tellOpenPages();
  } catch {
    // The row stays unread until the reader opens the bell.
  }
}

self.addEventListener("notificationclick", (event) => {
  event.notification.close();
  event.waitUntil(Promise.all([openTarget(targetOf(event.notification)), markRead(event.notification)]));
});

function keyBytes(base64Url) {
  const raw = atob(base64Url.replace(/-/g, "+").replace(/_/g, "/").padEnd(Math.ceil(base64Url.length / 4) * 4, "="));
  return Uint8Array.from(raw, (c) => c.charCodeAt(0));
}

/** The browser replaced the subscription while no page was open: register the new one. Fails quietly when signed out. */
async function renewSubscription(event) {
  const response = await fetch("/auth/bff/PushSubscriptions/config", { credentials: "include" });
  if (!response.ok) return;
  const config = (await response.json()).data;
  if (!config || !config.enabled || !config.publicKey) return;

  const subscription =
    event.newSubscription ||
    (await self.registration.pushManager.subscribe({
      userVisibleOnly: true,
      applicationServerKey: keyBytes(config.publicKey),
    }));
  const { endpoint, keys } = subscription.toJSON();
  await fetch("/auth/bff/PushSubscriptions", {
    method: "POST",
    credentials: "include",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ endpoint, p256dh: keys.p256dh, auth: keys.auth }),
  });
}

self.addEventListener("pushsubscriptionchange", (event) => {
  event.waitUntil(renewSubscription(event).catch(() => undefined));
});
