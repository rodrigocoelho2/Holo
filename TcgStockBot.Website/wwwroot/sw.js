/* Holo service worker: makes the app installable, shows the push notifications, and has a page for when there is no
   connection. Only that page and what it needs is kept — prices and stock are always live, and nothing behind the
   login is ever stored. Registered only on HTTPS (or localhost), where browsers allow it.
   Change VERSION when the offline page or its files change: phones then drop the old copy. */
const VERSION = "holo-prism-1";
const OFFLINE = "/offline.html";
const KEPT = [OFFLINE, "/css/offline.css", "/fonts/gabarito-latin-wght-normal.woff2", "/fonts/instrument-sans-latin-400-normal.woff2"];

self.addEventListener("install", (event) => {
  event.waitUntil(caches.open(VERSION).then((cache) => cache.addAll(KEPT.map((url) => new Request(url, { cache: "reload" })))).then(() => self.skipWaiting()));
});

self.addEventListener("activate", (event) => {
  event.waitUntil(caches.keys()
    .then((names) => Promise.all(names.filter((name) => name.startsWith("holo-") && name !== VERSION).map((name) => caches.delete(name))))
    .then(() => self.clients.claim()));
});

/* Everything goes to the network as usual; without one, a page becomes the offline page. */
self.addEventListener("fetch", (event) => {
  const { request } = event;
  if (request.mode === "navigate") {
    event.respondWith(fetch(request).catch(() => caches.match(OFFLINE)));
  } else if (KEPT.includes(new URL(request.url).pathname)) {
    event.respondWith(fetch(request).catch(() => caches.match(request, { ignoreSearch: true })));
  }
});

/* A push from the bot: { title, body, url, tag }. Same tag = the newer one replaces the older one. */
self.addEventListener("push", (event) => {
  let data = {};
  try {
    data = event.data ? event.data.json() : {};
  } catch {
    data = { body: event.data ? event.data.text() : "" };
  }
  const title = data.title || "Holo";
  event.waitUntil(self.registration.showNotification(title, {
    body: data.body || "",
    tag: data.tag || undefined,
    renotify: Boolean(data.tag),
    icon: "/img/icon-192.png",
    badge: "/img/badge-96.png",
    data: { url: data.url || "/" },
  }));
});

/* A tap opens the store page of the product (or Holo), reusing an open Holo tab for Holo links. */
self.addEventListener("notificationclick", (event) => {
  event.notification.close();
  const target = new URL(event.notification.data?.url || "/", self.location.origin);
  event.waitUntil((async () => {
    if (target.origin === self.location.origin) {
      const tabs = await self.clients.matchAll({ type: "window", includeUncontrolled: true });
      const tab = tabs.find((client) => new URL(client.url).origin === self.location.origin);
      if (tab) {
        await tab.focus();
        if (tab.url !== target.href && "navigate" in tab) await tab.navigate(target.href).catch(() => {});
        return;
      }
    }
    await self.clients.openWindow(target.href);
  })());
});

/* The browser replaced the subscription (keys rotated): tell the bot about the new one. */
self.addEventListener("pushsubscriptionchange", (event) => {
  event.waitUntil((async () => {
    const tabs = await self.clients.matchAll({ type: "window", includeUncontrolled: true });
    for (const tab of tabs) tab.postMessage({ type: "push-resubscribe" });
  })());
});
