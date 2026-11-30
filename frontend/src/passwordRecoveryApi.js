import { apiUrl } from './apiUrl.js'

export const FORGOT_PASSWORD_MESSAGE = 'If an account matches that email, a password reset link will be sent.'
export const RESET_PASSWORD_MESSAGE = 'Password reset successfully. Please sign in.'
const INVALID_LINK_MESSAGE = 'This reset link is invalid or has expired. Request a new link.'
const PASSWORD_POLICY_MESSAGE = 'Use 8–128 characters with an uppercase letter, a lowercase letter, a number and a symbol.'

// Read once before React mounts: StrictMode can call state initializers twice.
// The fragment never reaches the web server and is removed from browser history.
export function consumePasswordResetLink(location, history) {
  if (!/^\/reset-password\/?$/.test(location.pathname)) return null

  const fragment = location.hash.slice(1)
  const search = location.search
  history.replaceState(null, '', location.pathname)
  const invalid = { invalid: true, email: '', token: '' }
  if (fragment.length > 5000 || search) return invalid

  const parameters = new URLSearchParams(fragment)
  const email = parameters.get('email') || ''
  const token = parameters.get('token') || ''
  if (parameters.getAll('email').length !== 1 || parameters.getAll('token').length !== 1
    || email.length > 256 || !/^[^\s@]+@[^\s@]+$/.test(email)
    || !/^[A-Za-z0-9_-]{20,4096}$/.test(token)) return invalid

  return { invalid: false, email, token }
}

export function createPasswordRecoveryEntry(location, history) {
  let link = consumePasswordResetLink(location, history)
  return {
    read: () => link ? { ...link } : null,
    clear: () => { link = null },
  }
}

export function validateResetPassword(password, confirmation) {
  if (typeof password !== 'string' || password.length < 8 || password.length > 128
    || !/[A-Z]/.test(password) || !/[a-z]/.test(password)
    || !/[0-9]/.test(password) || !/[^a-zA-Z0-9]/.test(password)) {
    return PASSWORD_POLICY_MESSAGE
  }
  if (password !== confirmation) return 'Passwords do not match.'
  return ''
}

async function recoveryRequest(path, payload) {
  let response
  try {
    response = await fetch(apiUrl(path), {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload),
      cache: 'no-store',
      credentials: 'omit',
      referrerPolicy: 'no-referrer',
      signal: AbortSignal.timeout(15_000),
    })
  } catch {
    throw new Error('Could not connect. Please try again.')
  }

  if (response.status === 429) {
    throw new Error('Too many requests. Please wait a few minutes before trying again.')
  }
  if (!response.ok) {
    // Keep provider failures, account existence and raw server diagnostics private.
    if (response.status === 400 && path.endsWith('/reset-password')) throw new Error(INVALID_LINK_MESSAGE)
    if (response.status === 400) throw new Error('Enter a valid email address.')
    throw new Error('Password recovery is temporarily unavailable. Please try again later.')
  }
  if (!response.headers.get('content-type')?.includes('application/json')) {
    throw new Error('Password recovery is temporarily unavailable. Please try again later.')
  }
  const body = await response.json().catch(() => null)
  if (!body || typeof body.message !== 'string') {
    throw new Error('Password recovery is temporarily unavailable. Please try again later.')
  }
}

export async function requestPasswordReset(email) {
  await recoveryRequest('/api/auth/forgot-password', { email: email.trim() })
  return FORGOT_PASSWORD_MESSAGE
}

export async function resetPassword({ email, token }, password, confirmation) {
  const validation = validateResetPassword(password, confirmation)
  if (validation) throw new Error(validation)
  if (!email || !token) throw new Error(INVALID_LINK_MESSAGE)
  await recoveryRequest('/api/auth/reset-password', { email, token, newPassword: password })
  return RESET_PASSWORD_MESSAGE
}
