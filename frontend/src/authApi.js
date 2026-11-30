import { apiUrl } from './apiUrl.js'

const STORAGE_KEY = 'humanaid.session'

export function clearSession() {
  sessionStorage.removeItem(STORAGE_KEY)
}

export function saveSession(session) {
  sessionStorage.setItem(STORAGE_KEY, JSON.stringify(session))
}

export function getStoredSession() {
  try {
    const raw = sessionStorage.getItem(STORAGE_KEY)
    if (!raw) return null
    const session = JSON.parse(raw)
    if (!session?.accessToken || !session?.user) return null
    const segment = session.accessToken.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')
    const payload = JSON.parse(atob(segment))
    if (!payload.exp || payload.exp * 1000 <= Date.now()) {
      clearSession()
      return null
    }
    return session
  } catch {
    clearSession()
    return null
  }
}

export async function authenticatedFetch(url, options = {}) {
  const token = getStoredSession()?.accessToken
  if (!token) {
    window.dispatchEvent(new Event('humanaid:session-expired'))
    return Response.json({ message: 'Sign in again to continue.' }, { status: 401 })
  }
  const headers = new Headers(options.headers || {})
  headers.set('Authorization', `Bearer ${token}`)
  const resolvedUrl = apiUrl(url)
  const response = await fetch(resolvedUrl, { ...options, headers })
  if (response.status === 401) {
    const activeToken = getStoredSession()?.accessToken
    if (!activeToken || activeToken === token) {
      clearSession()
      window.dispatchEvent(new Event('humanaid:session-expired'))
    }
  }
  return response
}
