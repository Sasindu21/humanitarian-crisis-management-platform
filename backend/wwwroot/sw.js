/* Rakawarana service worker: displays browser push notifications only.
   It deliberately has no fetch handler, so it never caches pages or API responses and cannot
   serve stale data during an emergency. Payloads arrive end-to-end encrypted (RFC 8291) and are
   decrypted by the browser before this script sees them. */

self.addEventListener('install', () => self.skipWaiting())
self.addEventListener('activate', (event) => event.waitUntil(self.clients.claim()))

function sameOriginUrl(value) {
  try {
    const url = new URL(typeof value === 'string' ? value : '/', self.location.origin)
    return url.origin === self.location.origin ? url.href : self.location.origin + '/'
  } catch {
    return self.location.origin + '/'
  }
}

function text(value, limit) {
  return typeof value === 'string' ? value.slice(0, limit) : ''
}

self.addEventListener('push', (event) => {
  let data
  try {
    data = event.data ? event.data.json() : {}
  } catch {
    data = { body: event.data ? event.data.text() : '' }
  }
  const title = text(data.title, 120) || 'Rakawarana'
  const options = {
    body: text(data.body, 600),
    icon: '/favicon.svg',
    badge: '/favicon.svg',
    lang: ['en', 'si', 'ta'].includes(data.lang) ? data.lang : 'en',
    tag: text(data.tag, 64) || undefined,
    renotify: Boolean(data.tag),
    data: { url: sameOriginUrl(data.url) },
  }
  event.waitUntil(self.registration.showNotification(title, options))
})

self.addEventListener('notificationclick', (event) => {
  event.notification.close()
  const target = sameOriginUrl(event.notification.data && event.notification.data.url)
  event.waitUntil(
    self.clients.matchAll({ type: 'window', includeUncontrolled: true }).then((windows) => {
      for (const client of windows) {
        if (new URL(client.url).origin === self.location.origin && 'focus' in client) return client.focus()
      }
      return self.clients.openWindow(target)
    }),
  )
})
