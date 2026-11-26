import test from 'node:test'
import assert from 'node:assert/strict'
import { contrastRatio } from '../src/colorContrast.js'

test('workspace primary button keeps WCAG AA text contrast', () => {
  assert.ok(contrastRatio('#ffffff', '#963127') >= 4.5)
})
