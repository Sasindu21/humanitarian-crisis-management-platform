import assert from 'node:assert/strict'
import { test } from 'node:test'
import {
  MAX_AGE_MS, MAX_QUEUED, clearDraft, clearOfflineData, dequeue, enqueue, isNetworkFailure, loadDraft, loadQueue,
  newClientRequestId, saveDraft,
} from '../src/offlineRequests.js'

function memoryStorage() {
  const map = new Map()
  return {
    get length() { return map.size },
    key: (index) => [...map.keys()][index] ?? null,
    getItem: (key) => (map.has(key) ? map.get(key) : null),
    setItem: (key, value) => map.set(key, String(value)),
    removeItem: (key) => map.delete(key),
    map,
  }
}

const payload = (id) => ({ crisisReportId: 1, requestType: 'Food', description: 'Need food', clientRequestId: id })

test('drafts are scoped to the signed-in account and expire after seven days', () => {
  const storage = memoryStorage()
  const now = 1_000_000
  saveDraft(storage, 'user-a', { description: 'Rice for 4' }, now)
  assert.deepEqual(loadDraft(storage, 'user-a', now + 1000), { description: 'Rice for 4' })
  assert.equal(loadDraft(storage, 'user-b', now), null)
  assert.equal(loadDraft(storage, 'user-a', now + MAX_AGE_MS + 1), null)
  assert.equal(storage.map.size, 0, 'an expired draft is removed')
  saveDraft(storage, 'user-a', { description: 'x' }, now)
  clearDraft(storage, 'user-a')
  assert.equal(loadDraft(storage, 'user-a', now), null)
})

test('the queue ignores repeats of the same device identifier and is bounded', () => {
  const storage = memoryStorage()
  assert.equal(enqueue(storage, 'u', payload('a')), true)
  assert.equal(enqueue(storage, 'u', payload('a')), true)
  assert.equal(loadQueue(storage, 'u').length, 1)
  for (let index = 1; index < MAX_QUEUED; index += 1) enqueue(storage, 'u', payload(`id-${index}`))
  assert.equal(loadQueue(storage, 'u').length, MAX_QUEUED)
  assert.equal(enqueue(storage, 'u', payload('overflow')), false)
  assert.equal(enqueue(storage, 'u', { description: 'no id' }), false, 'a payload must carry its identifier')
  dequeue(storage, 'u', 'a')
  assert.ok(!loadQueue(storage, 'u').some((entry) => entry.payload.clientRequestId === 'a'))
})

test('queued requests expire and sign-out removes every offline record', () => {
  const storage = memoryStorage()
  enqueue(storage, 'u', payload('old'), 0)
  assert.deepEqual(loadQueue(storage, 'u', MAX_AGE_MS + 1), [])
  enqueue(storage, 'u', payload('new'))
  saveDraft(storage, 'u', { description: 'draft' })
  storage.setItem('humanaid.language', 'si')
  clearOfflineData(storage)
  assert.deepEqual([...storage.map.keys()], ['humanaid.language'], 'unrelated settings are kept')
})

test('storage failures never break the form', () => {
  const broken = {
    length: 0, key: () => null,
    getItem() { throw new Error('blocked') }, setItem() { throw new Error('full') }, removeItem() { throw new Error('blocked') },
  }
  assert.equal(saveDraft(broken, 'u', { a: 1 }), false)
  assert.equal(loadDraft(broken, 'u'), null)
  assert.equal(enqueue(broken, 'u', payload('a')), false)
  assert.doesNotThrow(() => clearOfflineData(broken))
  assert.equal(loadDraft(memoryStorage(), undefined), null, 'no account means no draft')
})

test('device identifiers are random version 4 UUIDs, with or without randomUUID', () => {
  const pattern = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/
  assert.match(newClientRequestId(), pattern)
  const fallback = newClientRequestId({ getRandomValues: (bytes) => bytes.fill(0xff) })
  assert.match(fallback, pattern)
  assert.notEqual(newClientRequestId(), newClientRequestId())
})

test('only network failures are queued; HTTP errors are shown to the person', () => {
  assert.equal(isNetworkFailure(new TypeError('Failed to fetch'), true), true)
  assert.equal(isNetworkFailure(new Error('Validation failed'), true), false)
  assert.equal(isNetworkFailure(new Error('anything'), false), true)
})
