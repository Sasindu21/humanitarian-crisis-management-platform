import test from 'node:test'
import assert from 'node:assert/strict'
import { getCrisisReportSelectionState } from '../src/crisisReportSelection.js'

test('crisis report selection prioritises loading, API errors, empty data and ready data', () => {
  assert.equal(getCrisisReportSelectionState({ loading: true, error: 'failed', reportCount: 0 }), 'loading')
  assert.equal(getCrisisReportSelectionState({ error: 'failed', reportCount: 0 }), 'error')
  assert.equal(getCrisisReportSelectionState({ reportCount: 0 }), 'empty')
  assert.equal(getCrisisReportSelectionState({ reportCount: 1 }), 'ready')
})
