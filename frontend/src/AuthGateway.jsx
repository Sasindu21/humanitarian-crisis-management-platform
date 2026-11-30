import { useEffect, useId, useRef, useState } from 'react'
import App from './App.jsx'
import LandingPage from './LandingPage.jsx'
import LiveNetworkBackground from './LiveNetworkBackground.jsx'
import { BRAND } from './brand.js'
import BrandMark from './BrandMark.jsx'
import './AuthGateway.css'

import { clearSession, getStoredSession, saveSession } from './authApi.js'
import { apiUrl } from './apiUrl.js'
import { browserStorage, clearOfflineData } from './offlineRequests.js'
import { disablePushOnSignOut } from './pushClient.js'
import { AUTH_LANGUAGES, getAuthText } from './authTranslations.js'
import { t, useI18n } from './i18n.js'
import { requestPasswordReset, resetPassword } from './passwordRecoveryApi.js'

function PasswordField({ label, visible, onToggle, text, ...inputProps }) {
  const inputId = useId()
  return (
    <div className="auth-field">
      <label htmlFor={inputId}>{label}</label>
      <div className="auth-password">
        <input id={inputId} type={visible ? 'text' : 'password'} autoCapitalize="off" spellCheck={false} {...inputProps} />
        <button type="button" className="auth-reveal" disabled={inputProps.disabled} onClick={onToggle}
          aria-controls={inputId} aria-pressed={visible} aria-label={visible ? text.hidePassword : text.showPassword}>
          {visible ? text.hide : text.show}
        </button>
      </div>
    </div>
  )
}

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
  const [passwordVisible, setPasswordVisible] = useState(false)
  // Visitors see the public landing page first; signing out returns to the sign-in form.
  const [showLanding, setShowLanding] = useState(true)
  // Shared with the workspace so the choice made at sign-in carries over.
  const { language, setLanguage } = useI18n()
  const text = getAuthText(language)

  useEffect(() => {
    document.documentElement.lang = language
  }, [language])

  function changeLanguage(nextLanguage) {
    setLanguage(nextLanguage)
  }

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
    setPasswordVisible(false)
    setForm((previous) => ({ ...previous, password: '', confirmation: '' }))
    setError('')
    setInfo('')
    setSessionExpired(false)
  }

  async function logout() {
    // Stop this device receiving the previous person's notices before the session ends.
    await disablePushOnSignOut()
    // Offline drafts may hold personal details; never leave them for the next person on this device.
    clearOfflineData(browserStorage())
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
    setPasswordVisible(false)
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
      const endpoint = apiUrl(mode === 'login' ? '/api/auth/login' : '/api/auth/register')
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
        setInfo(text.registered)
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

  if (showLanding && mode === 'login' && !recovery && !sessionExpired && !info) {
    return <LandingPage onSignIn={() => setShowLanding(false)}
      onRegister={() => { setShowLanding(false); changeMode('register') }} />
  }

  const invalidRecovery = mode === 'reset' && (!recovery || recovery.invalid)

  return (
    <div className="auth-scene">
      <div className="auth-landscape" aria-hidden="true" />
      <LiveNetworkBackground />
      <main className="auth-card" lang={language}>
        <div className="auth-topline">
          <div className="auth-brand"><BrandMark size={44} className="auth-mark" /><div><strong>{BRAND.name}</strong><small>{text.brandSubtitle}</small></div></div>
          <div className="auth-language" role="group" aria-label={text.language}>
            {Object.entries(AUTH_LANGUAGES).map(([code, name]) => (
              <button key={code} type="button" lang={code} aria-pressed={language === code}
                onClick={() => changeLanguage(code)}>{name}</button>
            ))}
          </div>
        </div>
        <p className="auth-eyebrow">{text.eyebrow}</p>
        <h1>{text.title[mode]}</h1>
        <p className="auth-subtitle">{text.subtitle[mode]}</p>
        {error && <p className="auth-feedback auth-error" role="alert">{error}</p>}
        {info && <p className="auth-feedback" role="status">{info}</p>}
        {sessionExpired && <p className="auth-feedback" role="status">{text.sessionExpired}</p>}
        {invalidRecovery ? (
          <div className="auth-form">
            <p className="auth-feedback auth-error" role="alert">{text.invalidLink}</p>
            <button className="auth-submit" type="button" onClick={() => changeMode('forgot')}>{text.requestNewLink}</button>
          </div>
        ) : (
          <form onSubmit={submit} className="auth-form" aria-busy={busy}>
            {mode === 'register' && <label>{text.fullName}<input required disabled={busy} minLength={2} maxLength={150} autoComplete="name" value={form.fullName} onChange={(event) => setForm((f) => ({ ...f, fullName: event.target.value }))} placeholder={text.fullNamePlaceholder} /></label>}
            <label>{text.email}<input required disabled={busy || mode === 'reset'} type="email" maxLength={256} autoComplete="email" value={form.email} onChange={(event) => setForm((f) => ({ ...f, email: event.target.value }))} placeholder="you@example.com" /></label>
            {mode !== 'forgot' && <PasswordField label={mode === 'reset' ? text.newPassword : text.password} text={text}
              visible={passwordVisible} onToggle={() => setPasswordVisible((visible) => !visible)}
              required disabled={busy} minLength={mode === 'reset' || mode === 'register' ? 8 : undefined} maxLength={mode === 'login' ? 4096 : 128} autoComplete={mode === 'login' ? 'current-password' : 'new-password'} aria-describedby={mode === 'reset' ? 'reset-password-policy' : undefined} value={form.password} onChange={(event) => setForm((f) => ({ ...f, password: event.target.value }))} placeholder={mode === 'reset' ? text.newPasswordPlaceholder : text.passwordPlaceholder} />}
            {mode === 'reset' && <>
              <p className="auth-password-hint" id="reset-password-policy">{text.passwordPolicy}</p>
              <PasswordField label={text.confirmPassword} text={text}
                visible={passwordVisible} onToggle={() => setPasswordVisible((visible) => !visible)}
                required disabled={busy} minLength={8} maxLength={128} autoComplete="new-password" value={form.confirmation} onChange={(event) => setForm((f) => ({ ...f, confirmation: event.target.value }))} placeholder={text.confirmPlaceholder} />
            </>}
            <button className="auth-submit" disabled={busy} type="submit">{busy ? text.wait : text.button[mode]}</button>
          </form>
        )}
        {mode === 'login' && <>
          <p className="auth-toggle"><button disabled={busy} type="button" onClick={() => changeMode('forgot')}>{text.forgotLink}</button></p>
          <p className="auth-toggle">{text.newHere} <button disabled={busy} type="button" onClick={() => changeMode('register')}>{text.createAccount}</button></p>
        </>}
        {mode !== 'login' && <p className="auth-toggle"><button disabled={busy} type="button" onClick={() => changeMode('login')}>{text.backToSignIn}</button></p>}
        {mode === 'reset' && !invalidRecovery && <p className="auth-toggle"><button disabled={busy} type="button" onClick={() => changeMode('forgot')}>{text.requestNewLink}</button></p>}
        {mode !== 'reset' && <p className="auth-toggle"><button disabled={busy} type="button"
          onClick={() => { changeMode('login'); setShowLanding(true) }}>{t('← Back to home page')}</button></p>}
        <footer className="auth-footer">{text.footer}</footer>
      </main>
    </div>
  )
}
