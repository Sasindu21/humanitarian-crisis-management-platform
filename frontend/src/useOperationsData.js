import { useEffect, useRef, useState } from 'react'
import { authenticatedFetch } from './authApi.js'
import { t } from './i18n.js'

export async function operationRequest(path, { method = 'GET', body, signal } = {}) {
  const response = await authenticatedFetch(path, {
    method,
    signal,
    ...(body === undefined ? {} : {
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),
  })
  if (response.status === 204 && method !== 'GET') return null
  const payload = await response.json().catch(() => undefined)
  if (!response.ok) {
    const validation = Object.values(payload?.errors || {}).flat().join(' ')
    throw new Error(validation || payload?.message || payload?.title ||
      (response.status === 404 ? 'This service or record is unavailable.' : t('Request failed (HTTP {status}).', { status: response.status })))
  }
  if (payload === undefined || payload === null) throw new Error('The service did not return a confirmed result.')
  return payload
}

export function useOperationsData(path) {
  const [revision, setRevision] = useState(0)
  const [result, setResult] = useState(null)

  useEffect(() => {
    if (!path) return
    const controller = new AbortController()
    operationRequest(path, { signal: controller.signal }).then(
      (data) => {
        if (!controller.signal.aborted) setResult({ path, revision, data, error: '' })
      },
      (error) => {
        if (!controller.signal.aborted) setResult({ path, revision, data: null, error: error.message })
      },
    )
    return () => controller.abort()
  }, [path, revision])

  const current = result?.path === path && result.revision === revision ? result : null
  return {
    data: current?.data ?? null,
    error: current?.error ?? '',
    loading: Boolean(path && !current),
    reload: () => setRevision((value) => value + 1),
  }
}

export function useOperationsMutation(onSaved) {
  const [status, setStatus] = useState({ busy: false, error: '', notice: '' })
  const pending = useRef(false)

  async function save(path, method, body, message) {
    if (pending.current) return false
    pending.current = true
    setStatus({ busy: true, error: '', notice: '' })
    try {
      await operationRequest(path, { method, body })
      onSaved()
      setStatus({ busy: false, error: '', notice: message })
      return true
    } catch (error) {
      setStatus({ busy: false, error: error.message, notice: '' })
      return false
    } finally {
      pending.current = false
    }
  }

  return { ...status, save }
}
