import { useEffect, useState } from 'react'
import App from './App.jsx'
import './AuthGateway.css'

import { clearSession, getStoredSession, saveSession } from './authApi.js'

async function getErrorMessage(response) {
  const payload = await response.json().catch(() => null)
  if (payload?.errors) {
    const details = Object.values(payload.errors).flat().join(' ')
    if (details) return details
  }
  return payload?.message || payload?.title || `Request failed (HTTP ${response.status}).`
}

export default function AuthGateway() {
  const [session, setSession] = useState(getStoredSession)
  const [mode, setMode] = useState('login')
  const [form, setForm] = useState({ fullName: '', email: '', password: '' })
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [info, setInfo] = useState('')

  const [sessionExpired, setSessionExpired] = useState(false)

  useEffect(() => {
    function handleExpiration() {
      setSession(null)
      setSessionExpired(true)
    }
    window.addEventListener('humanaid:session-expired', handleExpiration)
    return () => window.removeEventListener('humanaid:session-expired', handleExpiration)
  }, [])

  function logout() {
    clearSession()
    setSession(null)
    setSessionExpired(false)
    setForm({ fullName: '', email: '', password: '' })
    setError('')
    setInfo('')
  }

  async function submit(event) {
    event.preventDefault()
    if (busy) return
    setBusy(true)
    setError('')
    setInfo('')
    try {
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
        setForm((previous) => ({ ...previous, password: '' }))
        setInfo('Registration successful. Please sign in.')
        return
      }
      if (!body?.accessToken || !body?.user) throw new Error('Login response was missing the access token or user.')
      const nextSession = { accessToken: body.accessToken, user: body.user }
      saveSession(nextSession)
      setSession(nextSession)
      setSessionExpired(false)
      setForm((previous) => ({ ...previous, password: '' }))
    } catch (cause) {
      setError(cause?.message || 'Could not connect to the authentication server.')
    } finally {
      setBusy(false)
    }
  }

  if (session) return <App key={session.user.id || session.user.email} user={session.user} onLogout={logout} />

  return (
    <div className="auth-scene">
      <div className="auth-landscape" aria-hidden="true" />
      <main className="auth-card">
        <div className="auth-brand"><span className="auth-mark">H</span><div><strong>HUMANAID</strong><small>Humanitarian Crisis Management · Sri Lanka</small></div></div>
        <p className="auth-eyebrow">SECURE OPERATIONS ACCESS</p>
        <h1>{mode === 'login' ? 'Welcome back.' : 'Create your account.'}</h1>
        <p className="auth-subtitle">{mode === 'login' ? 'Sign in to access your humanitarian operations workspace.' : 'Public registrations receive Viewer access. Additional roles are assigned by administrators.'}</p>
        {error && <p className="auth-feedback auth-error" role="alert">{error}</p>}
        {info && <p className="auth-feedback" role="status">{info}</p>}
        {sessionExpired && <p className="auth-feedback" role="status">Your session has expired. Please sign in again.</p>}
        <form onSubmit={submit} className="auth-form">
          {mode === 'register' && <label>Full name<input required minLength={2} maxLength={150} autoComplete="name" value={form.fullName} onChange={(event) => setForm((f) => ({ ...f, fullName: event.target.value }))} placeholder="Your full name" /></label>}
          <label>Email address<input required type="email" autoComplete="email" value={form.email} onChange={(event) => setForm((f) => ({ ...f, email: event.target.value }))} placeholder="you@example.com" /></label>
          <label>Password<input required type="password" autoComplete={mode === 'login' ? 'current-password' : 'new-password'} value={form.password} onChange={(event) => setForm((f) => ({ ...f, password: event.target.value }))} placeholder="Enter your password" /></label>
          <button className="auth-submit" disabled={busy} type="submit">{busy ? 'Please wait…' : mode === 'login' ? 'Sign in securely' : 'Create Viewer account'}</button>
        </form>
        <p className="auth-toggle">{mode === 'login' ? 'New to HUMANAID?' : 'Already registered?'} <button type="button" onClick={() => { setMode(mode === 'login' ? 'register' : 'login'); setError(''); setInfo('') }}>{mode === 'login' ? 'Create an account' : 'Sign in'}</button></p>
        <footer className="auth-footer">Protected access · HUMANAID Development Platform</footer>
      </main>
    </div>
  )
}
