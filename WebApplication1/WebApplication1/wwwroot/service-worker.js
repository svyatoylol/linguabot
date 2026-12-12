const CACHE_NAME = 'linguabot-v42-cache';
const ASSETS_TO_CACHE = [
  '/',
  '/index.html',
  '/styles.css',
  '/styles.css?v=41',
  '/app.js',
  '/app.js?v=41',
  '/i18n.js',
  '/i18n.js?v=41',
  '/manifest.json',
  '/icon-192.png',
  '/icon-512.png'
];

self.addEventListener('install', event => {
  self.skipWaiting();
  event.waitUntil(
    caches.open(CACHE_NAME).then(cache => cache.addAll(ASSETS_TO_CACHE))
  );
});

self.addEventListener('activate', event => {
  event.waitUntil(
    caches.keys().then(keys => {
      return Promise.all(
        keys.filter(key => key !== CACHE_NAME).map(key => caches.delete(key))
      );
    }).then(() => self.clients.claim())
  );
});

// Network-first стратегия: всегда запрашиваем свежую версию из сети,
// а при отсутствии связи (офлайн-режим) используем кэш (API-запросы не перехватываем)
self.addEventListener('fetch', event => {
  if (event.request.method !== 'GET') return;
  if (!event.request.url.startsWith('http')) return;
  try {
    const reqUrl = new URL(event.request.url);
    if (reqUrl.pathname.startsWith('/api/') || reqUrl.pathname.startsWith('/ws/')) return;
  } catch {
    return;
  }

  event.respondWith(
    fetch(event.request)
      .then(response => {
        if (response && response.status === 200) {
          const clone = response.clone();
          caches.open(CACHE_NAME).then(cache => cache.put(event.request, clone));
        }
        return response;
      })
      .catch(() => caches.match(event.request))
  );
});

// Web Push: приём и отображение уведомлений о практике и прогрессе
self.addEventListener('push', event => {
  let data = {
    title: 'LinguaBot',
    body: 'Время для 15 минут языковой практики!',
    url: '/#today',
    type: 'daily_reminder'
  };

  if (event.data) {
    try {
      const parsed = event.data.json();
      data = { ...data, ...parsed };
    } catch {
      const txt = event.data.text();
      if (txt) data.body = txt;
    }
  }

  event.waitUntil(
    self.registration.showNotification(data.title || 'LinguaBot', {
      body: data.body || '',
      icon: '/icon-192.png',
      badge: '/icon-192.png',
      tag: data.type || 'linguabot-notif',
      data: { url: data.url || '/#today', id: data.id || null }
    })
  );
});

// Переход к нужному экрану при клике по уведомлению
self.addEventListener('notificationclick', event => {
  event.notification.close();
  const targetUrl = (event.notification.data && event.notification.data.url) || '/#today';

  event.waitUntil(
    clients.matchAll({ type: 'window', includeUncontrolled: true }).then(clientList => {
      for (const client of clientList) {
        if ('focus' in client) {
          client.navigate(targetUrl).catch(() => {});
          return client.focus();
        }
      }
      if (clients.openWindow) {
        return clients.openWindow(targetUrl);
      }
    })
  );
});
