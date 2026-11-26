import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { test } from 'node:test'
import { Buffer } from 'node:buffer'
import { base64UrlToBytes, pushSupport, sameKey } from '../src/pushClient.js'

test('VAPID public keys decode from base64url to the 65-byte uncompressed point', () => {
  const bytes = Uint8Array.from({ length: 65 }, (_, index) => (index === 0 ? 4 : (index * 37) % 256))
  const key = Buffer.from(bytes).toString('base64url')
  assert.ok(!key.includes('=') && !key.includes('+') && !key.includes('/'))
  assert.deepEqual(base64UrlToBytes(key), bytes)
  assert.equal(sameKey(bytes.buffer, key), true)
  const other = bytes.slice()
  other[10] ^= 1
  assert.equal(sameKey(other.buffer, key), false)
  assert.equal(sameKey(null, key), false)
})

test('push is offered only in a secure context with service workers, PushManager and Notification', () => {
  const navigator = { serviceWorker: {} }
  assert.equal(pushSupport({ isSecureContext: false, navigator, PushManager: {}, Notification: {} }), 'insecure')
  assert.equal(pushSupport({ isSecureContext: true, navigator: {}, PushManager: {}, Notification: {} }), 'unsupported')
  assert.equal(pushSupport({ isSecureContext: true, navigator, Notification: {} }), 'unsupported')
  assert.equal(pushSupport({ isSecureContext: true, navigator, PushManager: {}, Notification: {} }), 'supported')
})

test('the service worker never caches requests and only opens same-origin pages', () => {
  const worker = readFileSync(join(import.meta.dirname, '..', 'public', 'sw.js'), 'utf8')
  assert.doesNotMatch(worker, /addEventListener\(\s*['"]fetch['"]/)
  assert.doesNotMatch(worker, /caches\./)
  assert.match(worker, /url\.origin === self\.location\.origin/)
  assert.match(worker, /userVisibleOnly|showNotification/)
})

test('permission is requested only from an explicit action, never on load', () => {
  const client = readFileSync(join(import.meta.dirname, '..', 'src', 'pushClient.js'), 'utf8')
  const panel = readFileSync(join(import.meta.dirname, '..', 'src', 'PushNotificationsPanel.jsx'), 'utf8')
  assert.match(client, /export async function enablePush\(\)[\s\S]*Notification\.requestPermission\(\)/)
  assert.equal((client.match(/requestPermission/g) ?? []).length, 1)
  assert.doesNotMatch(panel, /useEffect\([^)]*enablePush/)
  assert.match(client, /userVisibleOnly: true/)
})
