import assert from 'node:assert/strict'
import { readdirSync, readFileSync } from 'node:fs'
import { join } from 'node:path'
import { test } from 'node:test'
import { translate } from '../src/i18n.js'
import { translateNotice } from '../src/noticeText.js'
import si from '../src/locales/si.js'
import ta from '../src/locales/ta.js'

const SRC = join(import.meta.dirname, '..', 'src')
// Technical tokens that are intentionally shown unchanged in every language.
const UNTRANSLATED = new Set(['HUMANAID', 'is-open', 'PUT', 'POST', 'GET'])
const placeholders = (text) => (text.match(/\{\w+\}/g) ?? []).sort().join()

function literalKeys() {
  const keys = new Set()
  for (const name of readdirSync(SRC).filter((file) => /\.(jsx|js)$/.test(file))) {
    const source = readFileSync(join(SRC, name), 'utf8')
    for (const match of source.matchAll(/\bt\(\s*(['"])((?:\\.|(?!\1).)*)\1/g)) {
      keys.add(match[2].replace(/\\'/g, "'"))
    }
  }
  return [...keys].filter((key) => /[A-Za-z]{2}/.test(key) && !UNTRANSLATED.has(key))
}

test('every literal t() key in the source has Sinhala and Tamil translations', () => {
  const keys = literalKeys()
  assert.ok(keys.length > 400, `expected the website to be wrapped for translation, found ${keys.length} keys`)
  assert.deepEqual(keys.filter((key) => !Object.hasOwn(si, key)), [], 'missing Sinhala')
  assert.deepEqual(keys.filter((key) => !Object.hasOwn(ta, key)), [], 'missing Tamil')
})

test('Sinhala and Tamil dictionaries have the same keys, non-empty values and intact placeholders', () => {
  assert.deepEqual(Object.keys(si).sort(), Object.keys(ta).sort())
  for (const [name, dictionary, script] of [['si', si, /[඀-෿]/], ['ta', ta, /[஀-௿]/]]) {
    for (const [key, value] of Object.entries(dictionary)) {
      assert.ok(typeof value === 'string' && value.trim(), `${name} empty: ${key}`)
      assert.equal(placeholders(value), placeholders(key), `${name} placeholders: ${key}`)
      if (!/^(SMS|kg)$/.test(key)) assert.match(value, script, `${name} not in its script: ${key}`)
    }
  }
})

test('translate interpolates values and falls back to English for unknown text', () => {
  assert.equal(translate('Request #{id}', { id: 7 }, 'si'), 'ඉල්ලීම #7')
  assert.equal(translate('Request #{id}', { id: 7 }, 'ta'), 'கோரிக்கை #7')
  assert.equal(translate('Request #{id}', { id: 7 }, 'en'), 'Request #7')
  assert.equal(translate('Text that has no translation', undefined, 'ta'), 'Text that has no translation')
  assert.equal(translate('Missing {value}', {}, 'si'), 'Missing {value}')
  assert.equal(translate('Pending', undefined, 'xx'), 'Pending')
  assert.equal(translate(undefined, undefined, 'si'), undefined)
})

test('server case notices are recognised, including templated ones', () => {
  assert.equal(translateNotice('A coordinator approved your assistance request.'), 'A coordinator approved your assistance request.')
  assert.equal(translateNotice('A coordinator recorded a shelter placement for 3 people on your request.'),
    'A coordinator recorded a shelter placement for 3 people on your request.')
  assert.equal(translateNotice('Unknown server text.'), 'Unknown server text.')
})
