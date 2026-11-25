import assert from 'node:assert/strict'
import test from 'node:test'
import {
  createDemoCase, demoScenarios, isFinalReview, listDemoCases, reviewDemoCase, reviewReasons,
} from '../src/triageDemoApi.js'

const id = 'f54af802-02a4-4444-9a2c-084a88edcbc8'
const { category, location, description, people } = demoScenarios[0]
const submission = { category, location, description, people }
const trainingCase = {
  id,
  ...submission,
  recommendation: {
    priority: 'Critical',
    score: 100,
    confidence: 'Strong signals',
    reasons: ['Rule matched a simulated threat to life.'],
    method: 'rules-v1',
  },
  reviews: [],
}

test('lists only built-in training scenarios and omits application credentials', async ({ mock }) => {
  const fetchMock = mock.method(globalThis, 'fetch', async () => Response.json([
    trainingCase,
    { ...trainingCase, location: 'An unrelated report location' },
  ]))
  const signal = new AbortController().signal
  assert.deepEqual(await listDemoCases(signal), [trainingCase])

  const [[path, options]] = fetchMock.mock.calls.map((call) => call.arguments)
  assert.equal(path, '/triage-demo-api/requests')
  assert.equal(options.method, 'GET')
  assert.equal(options.credentials, 'omit')
  assert.equal(options.redirect, 'error')
  assert.equal(options.signal, signal)
  assert.equal(options.headers, undefined)
})

test('submits only the fields from a recognized built-in scenario', async ({ mock }) => {
  const fetchMock = mock.method(globalThis, 'fetch', async () => Response.json(trainingCase, { status: 201 }))
  await assert.rejects(() => createDemoCase('unsupported scenario'), /built-in training scenarios/)
  assert.equal(fetchMock.mock.callCount(), 0)

  assert.deepEqual(await createDemoCase('rescue'), trainingCase)
  const [[path, options]] = fetchMock.mock.calls.map((call) => call.arguments)
  assert.equal(path, '/triage-demo-api/requests')
  assert.equal(options.method, 'POST')
  assert.deepEqual(options.headers, { 'Content-Type': 'application/json' })
  assert.equal(options.credentials, 'omit')
  assert.deepEqual(JSON.parse(options.body), submission)
})

test('review requires a predefined reason for rejection and a priority plus reason for override', async ({ mock }) => {
  const fetchMock = mock.method(globalThis, 'fetch', async () => Response.json(trainingCase))
  await assert.rejects(() => reviewDemoCase(id, { action: 'Reject', note: '' }), /provided reasons/)
  await assert.rejects(() => reviewDemoCase(id, { action: 'Override', note: 'A free text reason' }), /replacement priority/)
  await assert.rejects(() => reviewDemoCase(id, {
    action: 'Override', priority: 'High', note: 'A free text reason',
  }), /provided reasons/)
  await assert.rejects(() => reviewDemoCase('../other', { action: 'Approve' }), /valid demo case/)
  assert.equal(fetchMock.mock.callCount(), 0)

  const decision = { action: 'Override', priority: 'High', note: reviewReasons.Override[0] }
  await reviewDemoCase(id, decision)
  const [[path, options]] = fetchMock.mock.calls.map((call) => call.arguments)
  assert.equal(path, '/triage-demo-api/requests/' + id + '/review')
  assert.equal(options.method, 'POST')
  assert.equal(options.credentials, 'omit')
  assert.deepEqual(JSON.parse(options.body), decision)
})

test('treats a concurrent final decision as a conflict, and deferral remains open', async ({ mock }) => {
  mock.method(globalThis, 'fetch', async () => Response.json({}, { status: 409 }))
  await assert.rejects(() => reviewDemoCase(id, { action: 'Approve', note: '' }), /final decision already exists/)
  assert.equal(isFinalReview('Defer'), false)
  assert.equal(isFinalReview('Approve'), true)
  assert.equal(isFinalReview('Override'), true)
  assert.equal(isFinalReview('Reject'), true)
})
