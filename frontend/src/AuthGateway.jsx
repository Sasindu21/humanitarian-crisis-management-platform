import { useEffect, useRef, useState } from 'react'
import App from './App.jsx'
import './AuthGateway.css'

import { clearSession, getStoredSession, saveSession } from './authApi.js'
import { requestPasswordReset, resetPassword } from './passwordRecoveryApi.js'

async function getErrorMessage(response) {
  const payload = await response.json().catch(() => null)
  if (payload?.errors) {
    const details = Object.values(payload.errors).flat().join(' ')
    if (details) return details
  }
  return payload?.message || payload?.title || `Request failed (HTTP ${response.status}).`
}

export default function AuthGateway({ recoveryEntry }) {
  const [recovery, setRecovery] = useState(() => recoveryEntry.read())
  const [session, setSession] = useState(() => recovery ? null : getStoredSession())
  const [mode, setMode] = useState(() => recovery ? 'reset' : 'login')
  const [form, setForm] = useState(() => ({ fullName: '', email: recovery?.email || '', password: '', confirmation: '' }))
  const [busy, setBusy] = useState(false)
  const inFlight = useRef(false)
  const [error, setError] = useState('')
  const [info, setInfo] = useState('')
  const [sessionExpired, setSessionExpired] = useState(false)

  useEffect(() => {
    // Only the active form keeps the link after mounting.
    recoveryEntry.clear()
  }, [recoveryEntry])

  useEffect(() => {
    function handleExpiration() {
      setSession(null)
      setSessionExpired(true)
    }
    window.addEventListener('humanaid:session-expired', handleExpiration)
    return () => window.removeEventListener('humanaid:session-expired', handleExpiration)
  }, [])

  function changeMode(nextMode) {
    if (inFlight.current) return
    if (mode === 'reset') window.history.replaceState(null, '', '/')
    setMode(nextMode)
    setRecovery(null)
    setForm((previous) => ({ ...previous, password: '', confirmation: '' }))
    setError('')
    setInfo('')
    setSessionExpired(false)
  }

  function logout() {
    clearSession()
    setSession(null)
    setSessionExpired(false)
    setForm({ fullName: '', email: '', password: '', confirmation: '' })
    setError('')
    setInfo('')
  }

  async function submit(event) {
    event.preventDefault()
    if (inFlight.current) return
    inFlight.current = true
    setBusy(true)
    setError('')
    setInfo('')
    try {
      if (mode === 'forgot') {
        setInfo(await requestPasswordReset(form.email))
        setForm((previous) => ({ ...previous, password: '', confirmation: '' }))
        return
      }
      if (mode === 'reset') {
        if (!recovery || recovery.invalid) throw new Error('Request a new password reset link to continue.')
        const message = await resetPassword(recovery, form.password, form.confirmation)
        clearSession()
        setSession(null)
        setRecovery(null)
        setForm({ fullName: '', email: '', password: '', confirmation: '' })
        setSessionExpired(false)
        setMode('login')
        window.history.replaceState(null, '', '/')
        setInfo(message)
        return
      }
      const endpoint = mode === 'login' ? '/api/auth/login' : '/api/auth/register'
      const payload = mode === 'login'
        ? { email: form.email.trim(), password: form.password }
        : { fullName: form.fullName.trim(), email: form.email.trim(), password: form.password }
      const response = await fetch(endpoint, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload),
      })
      if (!response.ok) throw new Error(await getErrorMessage(response))
      const body = await response.json()
      if (mode === 'register') {
        setMode('login')
        setForm((previous) => ({ ...previous, password: '', confirmation: '' }))
        setInfo('Registration successful. Please sign in.')
        return
      }
      if (!body?.accessToken || !body?.user) throw new Error('Login response was missing the access token or user.')
      const nextSession = { accessToken: body.accessToken, user: body.user }
      saveSession(nextSession)
      setSession(nextSession)
      setSessionExpired(false)
      setForm((previous) => ({ ...previous, password: '', confirmation: '' }))
    } catch (cause) {
      setError(cause?.message || 'Could not connect to the authentication server.')
    } finally {
      setBusy(false)
      inFlight.current = false
    }
  }

  if (session && mode !== 'reset') return <App key={session.user.id || session.user.email} user={session.user} onLogout={logout} />

  const title = {
    login: 'Welcome back.', register: 'Create your account.',
    forgot: 'Forgot your password?', reset: 'Choose a new password.',
  }[mode]
  const subtitle = {
    login: 'Sign in to access your humanitarian operations workspace.',
    register: 'Public registrations receive Viewer access. Additional roles are assigned by administrators.',
    forgot: 'Enter your account email. If it matches an account, we will send a reset link. Check your inbox and spam folder.',
    reset: 'Use your reset link to choose a new password, then sign in again.',
  }[mode]
  const buttonLabel = {
    login: 'Sign in securely', register: 'Create Viewer account',
    forgot: 'Send reset link', reset: 'Reset password',
  }[mode]
  const invalidRecovery = mode === 'reset' && (!recovery || recovery.invalid)

  return (
    <div className="auth-scene">
      <div className="auth-landscape" aria-hidden="true" />
      <main className="auth-card">
        <div className="auth-brand"><span className="auth-mark">H</span><div><strong>HUMANAID</strong><small>Humanitarian Crisis Management · Sri Lanka</small></div></div>
        <p className="auth-eyebrow">SECURE OPERATIONS ACCESS</p>
        <h1>{title}</h1>
        <p className="auth-subtitle">{subtitle}</p>
        {error && <p className="auth-feedback auth-error" role="alert">{error}</p>}
        {info && <p className="auth-feedback" role="status">{info}</p>}
        {sessionExpired && <p className="auth-feedback" role="status">Your session has expired. Please sign in again.</p>}
        {invalidRecovery ? (
          <div className="auth-form">
            <p className="auth-feedback auth-error" role="alert">This reset link is missing or invalid. Request a new link to continue.</p>
            <button className="auth-submit" type="button" onClick={() => changeMode('forgot')}>Request a new reset link</button>
          </div>
        ) : (
          <form onSubmit={submit} className="auth-form" aria-busy={busy}>
            {mode === 'register' && <label>Full name<input required disabled={busy} minLength={2} maxLength={150} autoComplete="name" value={form.fullName} onChange={(event) => setForm((f) => ({ ...f, fullName: event.target.value }))} placeholder="Your full name" /></label>}
            <label>Email address<input required disabled={busy || mode === 'reset'} type="email" maxLength={256} autoComplete="email" value={form.email} onChange={(event) => setForm((f) => ({ ...f, email: event.target.value }))} placeholder="you@example.com" /></label>
            {mode !== 'forgot' && <label>{mode === 'reset' ? 'New password' : 'Password'}<input required disabled={busy} type="password" minLength={mode === 'reset' || mode === 'register' ? 8 : undefined} maxLength={mode === 'login' ? 4096 : 128} autoComplete={mode === 'login' ? 'current-password' : 'new-password'} aria-describedby={mode === 'reset' ? 'reset-password-policy' : undefined} value={form.password} onChange={(event) => setForm((f) => ({ ...f, password: event.target.value }))} placeholder={mode === 'reset' ? 'Choose a new password' : 'Enter your password'} /></label>}
            {mode === 'reset' && <>
              <p className="auth-password-hint" id="reset-password-policy">Use 8–128 characters with uppercase and lowercase letters, a number and a symbol.</p>
              <label>Confirm new password<input required disabled={busy} type="password" minLength={8} maxLength={128} autoComplete="new-password" value={form.confirmation} onChange={(event) => setForm((f) => ({ ...f, confirmation: event.target.value }))} placeholder="Repeat your new password" /></label>
            </>}
            <button className="auth-submit" disabled={busy} type="submit">{busy ? 'Please wait…' : buttonLabel}</button>
          </form>
        )}
        {mode === 'login' && <>
          <p className="auth-toggle"><button disabled={busy} type="button" onClick={() => changeMode('forgot')}>Forgot your password?</button></p>
          <p className="auth-toggle">New to HUMANAID? <button disabled={busy} type="button" onClick={() => changeMode('register')}>Create an account</button></p>
        </>}
        {mode !== 'login' && <p className="auth-toggle"><button disabled={busy} type="button" onClick={() => changeMode('login')}>Back to sign in</button></p>}
        {mode === 'reset' && !invalidRecovery && <p className="auth-toggle"><button disabled={busy} type="button" onClick={() => changeMode('forgot')}>Request a new reset link</button></p>}
        <footer className="auth-footer">Protected access · HUMANAID Development Platform</footer>
      </main>
    </div>
  )
}
