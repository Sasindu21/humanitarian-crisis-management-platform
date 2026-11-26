import assert from 'node:assert/strict'
import { test } from 'node:test'
import { travelText } from '../src/recommendationText.js'

test('road routes, estimates and missing coordinates are labelled differently', () => {
  assert.equal(travelText({ distanceKm: 12.3, travelMinutes: 25, distanceSource: 'OSRM' }), '12.3 km by road · about 25 min')
  assert.equal(travelText({ distanceKm: 94, travelMinutes: 226, distanceSource: 'StraightLine', travelTimeEstimated: true }),
    '94 km straight line · about 226 min (estimate)')
  assert.equal(travelText({ distanceKm: 40, travelMinutes: 96, distanceSource: 'NoRoadRoute' }), '40 km straight line · about 96 min (estimate)')
  assert.equal(travelText({ distanceKm: null, distanceSource: 'NotCalculated' }), 'Distance not calculated')
  assert.equal(travelText(undefined), 'Distance not calculated')
})
