import { authenticatedFetch } from './authApi.js'

// Browser push: the service worker is registered and permission is requested only after the
// person presses "Turn on", never automatically on page load.

export function base64UrlToBytes(value) {
  const base64 = (value + '='.repeat((4 - (value.length % 4)) % 4)).replace(/-/g, '+').replace(/_/g, '/')
  const binary = atob(base64)
  return Uint8Array.from(binary, (character) => character.charCodeAt(0))
}

export function sameKey(buffer, publicKey) {
  if (!buffer || !publicKey) return false
  const current = new Uint8Array(buffer)
  const expected = base64UrlToBytes(publicKey)
  return current.length === expected.length && current.every((byte, index) => byte === expected[index])
}

export function pushSupport(scope = globalThis) {
  if (!scope.isSecureContext) return 'insecure'
  if (!('serviceWorker' in (scope.navigator ?? {})) || !('PushManager' in scope) || !('Notification' in scope)) return 'unsupported'
  return 'supported'
}

async function json(response) {
  const payload = await response.json().catch(() => undefined)
  if (!response.ok) {
    const validation = Object.values(payload?.errors || {}).flat().join(' ')
    throw new Error(validation || payload?.message || payload?.title || `HTTP ${response.status}`)
  }
  return payload
}

async function currentSubscription() {
  const registration = await navigator.serviceWorker.getRegistration('/')
  return registration ? registration.pushManager.getSubscription() : null
}

export async function readPushState() {
  const support = pushSupport()
  if (support !== 'supported') return { support, permission: 'default', subscribed: false, enabled: false }
  const config = await json(await authenticatedFetch('/api/push/config'))
  const subscription = await currentSubscription()
  return {
    support,
    enabled: Boolean(config?.enabled),
    permission: Notification.permission,
    subscribed: Boolean(subscription && config?.enabled && sameKey(subscription.options?.applicationServerKey, config.publicKey)),
  }
}

async function register(subscription) {
  return json(await authenticatedFetch('/api/push/subscriptions', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(subscription.toJSON()),
  }))
}

export async function enablePush() {
  const config = await json(await authenticatedFetch('/api/push/config'))
  if (!config?.enabled) throw new Error('Push notifications are not configured on this server.')
  const permission = await Notification.requestPermission()
  if (permission !== 'granted') throw new Error('Notifications are blocked for this site. Allow them in your browser settings to continue.')

  const registration = await navigator.serviceWorker.register('/sw.js', { scope: '/' })
  await navigator.serviceWorker.ready
  let subscription = await registration.pushManager.getSubscription()
  // A subscription made with an older server key cannot receive messages; replace it.
  if (subscription && !sameKey(subscription.options?.applicationServerKey, config.publicKey)) {
    await subscription.unsubscribe()
    subscription = null
  }
  subscription ??= await registration.pushManager.subscribe({
    userVisibleOnly: true,
    applicationServerKey: base64UrlToBytes(config.publicKey),
  })
  return register(subscription)
}

export async function disablePush() {
  const subscription = pushSupport() === 'supported' ? await currentSubscription() : null
  if (!subscription) return
  const endpoint = subscription.endpoint
  await subscription.unsubscribe()
  await authenticatedFetch('/api/push/subscriptions', {
    method: 'DELETE',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ endpoint }),
  }).catch(() => undefined)
}

export async function sendTestPush() {
  return json(await authenticatedFetch('/api/push/test', { method: 'POST' }))
}

/** Called before sign-out so a shared device stops receiving the previous person's notices. */
export async function disablePushOnSignOut() {
  try {
    await disablePush()
  } catch {
    // Signing out must never be blocked by push clean-up.
  }
}
