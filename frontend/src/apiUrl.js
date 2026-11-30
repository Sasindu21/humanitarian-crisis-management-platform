/**
 * Resolves the full URL for an API endpoint.
 * If VITE_API_BASE_URL is set (e.g. https://my-backend.up.railway.app),
 * relative /api/... paths are prefixed with it.
 * Otherwise, the relative path is preserved for local dev / reverse proxy.
 */
const envBase = (typeof import.meta !== 'undefined' && import.meta?.env?.VITE_API_BASE_URL)
  ? import.meta.env.VITE_API_BASE_URL
  : (typeof globalThis.process !== 'undefined' && globalThis.process?.env?.VITE_API_BASE_URL)
    ? globalThis.process.env.VITE_API_BASE_URL
    : ''

const API_BASE = (envBase || '').replace(/\/+$/, '')

export function apiUrl(path) {
  if (!path || typeof path !== 'string') return path
  if (/^https?:\/\//i.test(path)) return path
  const normalizedPath = path.startsWith('/') ? path : `/${path}`
  return API_BASE ? `${API_BASE}${normalizedPath}` : normalizedPath
}
