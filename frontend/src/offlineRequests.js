// Offline-first assistance request capture.
//
// - The unfinished form is kept on this device so a dropped connection or reload does not lose it.
// - A submission made while offline is queued with a random device identifier. When the
//   connection returns it is resent; the server returns the original request for a repeated
//   identifier, so a retry can never create a duplicate.
// - Data is scoped to the signed-in account, expires after seven days and is removed on sign-out,
//   so a shared device does not keep another person's request.

const PREFIX = 'humanaid.offline.v1:'
export const MAX_AGE_MS = 7 * 24 * 60 * 60 * 1000
export const MAX_QUEUED = 5

const draftKey = (userId) => `${PREFIX}draft:${userId}`
const queueKey = (userId) => `${PREFIX}queue:${userId}`

function read(storage, key) {
  try {
    const raw = storage?.getItem(key)
    return raw ? JSON.parse(raw) : null
  } catch {
    return null
  }
}

function write(storage, key, value) {
  try {
    if (value === null) storage?.removeItem(key)
    else storage?.setItem(key, JSON.stringify(value))
    return true
  } catch {
    // Storage can be full, blocked or unavailable (private mode); the form still works online.
    return false
  }
}

const fresh = (entry, now) => entry && typeof entry.savedAt === 'number' && now - entry.savedAt <= MAX_AGE_MS

export function loadDraft(storage, userId, now = Date.now()) {
  if (!userId) return null
  const entry = read(storage, draftKey(userId))
  if (!fresh(entry, now)) {
    if (entry) write(storage, draftKey(userId), null)
    return null
  }
  return entry.fields
}

export function saveDraft(storage, userId, fields, now = Date.now()) {
  if (!userId) return false
  return write(storage, draftKey(userId), { savedAt: now, fields })
}

export function clearDraft(storage, userId) {
  if (userId) write(storage, draftKey(userId), null)
}

export function loadQueue(storage, userId, now = Date.now()) {
  if (!userId) return []
  const entries = read(storage, queueKey(userId))
  if (!Array.isArray(entries)) return []
  const kept = entries.filter((entry) => fresh(entry, now) && entry?.payload?.clientRequestId)
  if (kept.length !== entries.length) write(storage, queueKey(userId), kept.length ? kept : null)
  return kept
}

/** Queues a payload that already carries its clientRequestId. Returns false when the queue is full. */
export function enqueue(storage, userId, payload, now = Date.now()) {
  if (!userId || !payload?.clientRequestId) return false
  const queue = loadQueue(storage, userId, now)
  if (queue.some((entry) => entry.payload.clientRequestId === payload.clientRequestId)) return true
  if (queue.length >= MAX_QUEUED) return false
  return write(storage, queueKey(userId), [...queue, { savedAt: now, payload }])
}

export function dequeue(storage, userId, clientRequestId, now = Date.now()) {
  const queue = loadQueue(storage, userId, now).filter((entry) => entry.payload.clientRequestId !== clientRequestId)
  write(storage, queueKey(userId), queue.length ? queue : null)
}

/** Removes every offline draft and queued request on this device (called on sign-out). */
export function clearOfflineData(storage) {
  try {
    const keys = []
    for (let index = 0; index < (storage?.length ?? 0); index += 1) {
      const key = storage.key(index)
      if (key?.startsWith(PREFIX)) keys.push(key)
    }
    keys.forEach((key) => storage.removeItem(key))
  } catch {
    // Nothing stored or storage unavailable.
  }
}

export function newClientRequestId(cryptoApi = globalThis.crypto) {
  if (cryptoApi?.randomUUID) return cryptoApi.randomUUID()
  const bytes = cryptoApi.getRandomValues(new Uint8Array(16))
  bytes[6] = (bytes[6] & 0x0f) | 0x40
  bytes[8] = (bytes[8] & 0x3f) | 0x80
  const hex = [...bytes].map((value) => value.toString(16).padStart(2, '0')).join('')
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`
}

/** fetch() rejects with a TypeError when the network is unreachable; HTTP errors resolve normally. */
export function isNetworkFailure(error, online = globalThis.navigator?.onLine) {
  return online === false || error instanceof TypeError
}

export function browserStorage() {
  try {
    return globalThis.localStorage ?? null
  } catch {
    return null
  }
}
