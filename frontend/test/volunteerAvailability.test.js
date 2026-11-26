import assert from 'node:assert/strict'
import { test } from 'node:test'
import { availabilityLabel, availabilityState } from '../src/volunteerAvailability.js'

const now = new Date('2026-11-26T12:00:00Z')

test('an ended availability window is reported as expired, not available', () => {
  const profile = { available: true, availableFrom: '2026-11-20T08:00:00Z', availableUntil: '2026-11-25T18:00:00Z' }
  assert.equal(availabilityState(profile, now), 'expired')
  assert.equal(availabilityLabel[availabilityState(profile, now)], 'Availability expired')
})

test('a window ending exactly now is expired', () => {
  assert.equal(availabilityState({ available: true, availableFrom: '2026-11-26T08:00:00Z', availableUntil: now.toISOString() }, now), 'expired')
})

test('current, future, open-ended and switched-off availability', () => {
  assert.equal(availabilityState({ available: true, availableFrom: '2026-11-26T08:00:00Z', availableUntil: '2026-11-26T18:00:00Z' }, now), 'available')
  assert.equal(availabilityState({ available: true, availableFrom: '2026-11-27T08:00:00Z', availableUntil: '2026-11-28T18:00:00Z' }, now), 'upcoming')
  assert.equal(availabilityState({ available: true, availableFrom: null, availableUntil: null }, now), 'available')
  assert.equal(availabilityState({ available: false, availableFrom: null, availableUntil: '2027-01-01T00:00:00Z' }, now), 'unavailable')
  assert.equal(availabilityState({ available: false, availableUntil: '2026-01-01T00:00:00Z' }, now), 'unavailable')
  assert.equal(availabilityState(undefined, now), 'unavailable')
})

test('every availability label has Sinhala and Tamil translations', async () => {
  const { default: si } = await import('../src/locales/si.js')
  const { default: ta } = await import('../src/locales/ta.js')
  for (const label of Object.values(availabilityLabel)) {
    assert.ok(Object.hasOwn(si, label), `missing Sinhala: ${label}`)
    assert.ok(Object.hasOwn(ta, label), `missing Tamil: ${label}`)
  }
})
