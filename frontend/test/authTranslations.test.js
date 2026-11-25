import assert from 'node:assert/strict'
import { test } from 'node:test'
import {
  AUTH_LANGUAGES, LANGUAGE_STORAGE_KEY, getAuthText, normalizeLanguage, readStoredLanguage, storeLanguage,
} from '../src/authTranslations.js'

function shape(value) {
  return typeof value === 'object'
    ? Object.fromEntries(Object.entries(value).map(([key, child]) => [key, shape(child)]))
    : typeof value
}

test('offers English, Sinhala and Tamil with identical, non-empty text keys', () => {
  assert.deepEqual(Object.keys(AUTH_LANGUAGES), ['en', 'si', 'ta'])
  const english = shape(getAuthText('en'))
  for (const code of Object.keys(AUTH_LANGUAGES)) {
    const text = getAuthText(code)
    assert.deepEqual(shape(text), english, `${code} keys match English`)
    const strings = JSON.stringify(text).match(/"[^"]*"/g)
    assert.ok(strings.every((value) => value !== '""'), `${code} has no empty strings`)
  }
  assert.match(getAuthText('si').title.login, /[඀-෿]/)
  assert.match(getAuthText('ta').title.login, /[஀-௿]/)
})

test('unknown or unsafe language codes fall back to English', () => {
  for (const value of [undefined, null, '', 'fr', 'EN', '__proto__', 'constructor', 'toString']) {
    assert.equal(normalizeLanguage(value), 'en')
  }
  assert.equal(getAuthText('__proto__').title.login, 'Welcome back.')
})

test('the language preference survives missing or failing storage', () => {
  const entries = new Map()
  const storage = { getItem: (key) => entries.get(key) ?? null, setItem: (key, value) => entries.set(key, value) }
  storeLanguage(storage, 'ta')
  assert.equal(entries.get(LANGUAGE_STORAGE_KEY), 'ta')
  assert.equal(readStoredLanguage(storage), 'ta')
  storeLanguage(storage, 'xx')
  assert.equal(readStoredLanguage(storage), 'en')

  const failing = { getItem() { throw new Error('blocked') }, setItem() { throw new Error('blocked') } }
  assert.equal(readStoredLanguage(failing), 'en')
  assert.doesNotThrow(() => storeLanguage(failing, 'si'))
  assert.equal(readStoredLanguage(null), 'en')
})
