import test from 'node:test'
import assert from 'node:assert/strict'
import { contrastRatio } from '../src/colorContrast.js'

test('workspace primary button keeps WCAG AA text contrast', () => {
  assert.ok(contrastRatio('#ffffff', '#963127') >= 4.5)
})

test('landing text combinations keep WCAG AA text contrast', () => {
  assert.ok(contrastRatio('#ffffff', '#08786c') >= 4.5)
  assert.ok(contrastRatio('#116b34', '#e7f6ec') >= 4.5)
  assert.ok(contrastRatio('#963127', '#faf7f5') >= 4.5)
  assert.ok(contrastRatio('#963127', '#fff0ed') >= 4.5)
})
