import assert from 'node:assert/strict'
import test from 'node:test'
import {
  consumePasswordResetLink, createPasswordRecoveryEntry,
  FORGOT_PASSWORD_MESSAGE, requestPasswordReset, RESET_PASSWORD_MESSAGE,
  resetPassword, validateResetPassword,
} from '../src/passwordRecoveryApi.js'

const token = 'CfDJ8_Abcdefghijklmnopqrstuvwxyz0123456789-_-'
const email = 'first+help@example.com'
const validFragment = `#email=${encodeURIComponent(email)}&token=${token}`
const strongPassword = 'NewPassword9!'

function consume({ pathname = '/reset-password', hash = validFragment, search = '' } = {}) {
  const historyCalls = []
  const history = { replaceState: (...arguments_) => historyCalls.push(arguments_) }
  return { link: consumePasswordResetLink({ pathname, hash, search }, history), historyCalls }
}

test('reset link keeps exact URL-safe token and plus-address email only in memory and scrubs history', () => {
  const { link, historyCalls } = consume()
  assert.deepEqual(link, { invalid: false, email, token })
  assert.deepEqual(historyCalls, [[null, '', '/reset-password']])
  assert.equal(consume({ pathname: '/' }).link, null)
  assert.deepEqual(consume({ pathname: '/' }).historyCalls, [])
})

test('missing, malformed, duplicate and query-based reset links are scrubbed and rejected', () => {
  for (const values of [
    { hash: '' }, { hash: '#email=only@example.com' },
    { hash: `#email=bad&token=${token}` },
    { hash: `#email=${email}&token=unsafe+token/value` },
    { hash: `${validFragment}&token=${token}` },
    { hash: `${validFragment}&email=other@example.com` },
    { hash: `#email=${'a'.repeat(257)}&token=${token}` },
    { hash: `#email=help@example.com&token=${'a'.repeat(4097)}` },
    { hash: '', search: `?email=help@example.com&token=${token}` },
    { search: '?source=old-link' },
  ]) {
    const { link, historyCalls } = consume(values)
    assert.deepEqual(link, { invalid: true, email: '', token: '' })
    assert.deepEqual(historyCalls, [[null, '', '/reset-password']])
  }
})

test('entry allows repeated StrictMode reads then discards the bootstrap token', () => {
  const entry = createPasswordRecoveryEntry(
    { pathname: '/reset-password', hash: validFragment, search: '' },
    { replaceState: () => {} },
  )
  const first = entry.read()
  const repeated = entry.read()
  assert.deepEqual(first, repeated)
  assert.notEqual(first, repeated)
  entry.clear()
  assert.equal(entry.read(), null)
  assert.equal(first.token, token)
})

test('reset password enforces Identity policy and confirmation before submitting', async (t) => {
  const fetch = t.mock.method(globalThis, 'fetch', async () => Response.json({}))
  for (const password of ['short', 'alllower9!', 'ALLUPPER9!', 'NoNumber!', 'NoSymbol99', 'Ab9!' + 'x'.repeat(125)]) {
    assert.match(validateResetPassword(password, password), /8–128 characters/)
    await assert.rejects(resetPassword({ email, token }, password, password), /8–128 characters/)
  }
  assert.equal(validateResetPassword(strongPassword, strongPassword), '')
  await assert.rejects(resetPassword({ email, token }, strongPassword, 'different'), /do not match/)
  await assert.rejects(resetPassword({ email, token: '' }, strongPassword, strongPassword), /invalid or has expired/)
  assert.equal(fetch.mock.calls.length, 0)
})

test('recovery submits exact anonymous bodies without URL tokens, session credentials or caching', async (t) => {
  const fetch = t.mock.method(globalThis, 'fetch', async () => Response.json({ message: 'ignored server details' }))
  assert.equal(await requestPasswordReset(`  ${email}  `), FORGOT_PASSWORD_MESSAGE)
  assert.equal(await resetPassword({ email, token }, strongPassword, strongPassword), RESET_PASSWORD_MESSAGE)

  const [forgot, reset] = fetch.mock.calls.map(({ arguments: [path, options] }) => ({ path, ...options }))
  assert.equal(forgot.path, '/api/auth/forgot-password')
  assert.deepEqual(JSON.parse(forgot.body), { email })
  assert.equal(reset.path, '/api/auth/reset-password')
  assert.deepEqual(JSON.parse(reset.body), { email, token, newPassword: strongPassword })
  for (const request of [forgot, reset]) {
    assert.equal(request.method, 'POST')
    assert.equal(request.credentials, 'omit')
    assert.equal(request.referrerPolicy, 'no-referrer')
    assert.equal(request.cache, 'no-store')
    assert.equal(request.headers.Authorization, undefined)
    assert.ok(request.signal instanceof AbortSignal)
  }
})

test('recovery failures show safe generic messages and never expose server diagnostics', async (t) => {
  const fetch = t.mock.method(globalThis, 'fetch', async () => Response.json({ message: 'private account diagnostic' }, { status: 429 }))
  await assert.rejects(requestPasswordReset(email), /Too many requests/)
  await assert.rejects(resetPassword({ email, token }, strongPassword, strongPassword), /Too many requests/)
  fetch.mock.mockImplementation(async () => Response.json({ message: 'unknown account' }, { status: 400 }))
  await assert.rejects(resetPassword({ email, token }, strongPassword, strongPassword), /invalid or has expired/)
  await assert.rejects(requestPasswordReset(email), /valid email address/)
  fetch.mock.mockImplementation(async () => Response.json({ message: 'SMTP password is private' }, { status: 500 }))
  await assert.rejects(requestPasswordReset(email), /temporarily unavailable/)
  fetch.mock.mockImplementation(async () => new Response('<html>Frontend fallback</html>'))
  await assert.rejects(resetPassword({ email, token }, strongPassword, strongPassword), /temporarily unavailable/)
  fetch.mock.mockImplementation(async () => new Response('invalid JSON', { headers: { 'Content-Type': 'application/json' } }))
  await assert.rejects(requestPasswordReset(email), /temporarily unavailable/)
  fetch.mock.mockImplementation(async () => Response.json({ unexpected: 'fallback' }))
  await assert.rejects(requestPasswordReset(email), /temporarily unavailable/)
  fetch.mock.mockImplementation(async () => { throw new Error('private transport diagnostic') })
  await assert.rejects(requestPasswordReset(email), /Could not connect/)
})
