import assert from 'node:assert/strict'
import test from 'node:test'
import { needsVerification, selectTriageQueue } from '../src/triageQueue.js'

const filters = { search: '', state: 'open', priority: 'all', verifyOnly: false, sort: 'priority' }
const requests = [{ id: 1, requestType: 'Water', crisisReportTitle: 'ගංවතුර', description: 'Clean water needed in Galle' }]
const records = [
  { id: 11, emergencyRequestId: 1, state: 'Pending', priority: 'High', createdAt: '2026-11-25T10:00:00Z', confidence: 'Needs verification' },
  { id: 12, emergencyRequestId: 2, state: 'Approved', priority: 'Critical', createdAt: '2026-11-25T09:00:00Z' },
  { id: 13, emergencyRequestId: 3, state: 'Deferred', priority: 'Critical', createdAt: '2026-11-25T08:00:00Z' },
  { id: 14, emergencyRequestId: 4, state: 'Pending', priority: 'Critical', createdAt: '2026-11-25T11:00:00Z', needsVerification: true },
]
const ids = (options) => selectTriageQueue(records, requests, { ...filters, ...options }).map((row) => row.id)

test('open queue orders critical first and older equal-priority cases first', () => {
  assert.deepEqual(ids({}), [13, 14, 11])
  assert.deepEqual(ids({ state: 'all' }), [13, 14, 11, 12])
  assert.deepEqual(records.map((row) => row.id), [11, 12, 13, 14])
})
test('filters combine review state, verification and priority', () => {
  assert.deepEqual(ids({ verifyOnly: true, priority: 'Critical' }), [14])
  assert.deepEqual(ids({ state: 'Approved' }), [12])
  assert.deepEqual(ids({ priority: 'Low' }), [])
})
test('search matches request content, Sinhala and request IDs without requiring a loaded request', () => {
  assert.deepEqual(ids({ search: ' GALLE ' }), [11])
  assert.deepEqual(ids({ search: 'ගංවතුර' }), [11])
  assert.deepEqual(ids({ search: '3' }), [13])
})
test('supports newest sorting and previously stored confidence labels', () => {
  assert.deepEqual(ids({ sort: 'newest' }), [14, 11, 13])
  assert.equal(needsVerification(records[0]), true)
  assert.equal(needsVerification(records[1]), false)
  assert.deepEqual(selectTriageQueue([], [], filters), [])
})
