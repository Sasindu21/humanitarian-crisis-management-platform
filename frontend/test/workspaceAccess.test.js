import assert from 'node:assert/strict'
import { test } from 'node:test'
import { getWorkspaceAccess } from '../src/workspaceAccess.js'
import { authenticatedFetch, saveSession } from '../src/authApi.js'

test('maps the application roles with a low-privilege fallback', () => {
  assert.equal(getWorkspaceAccess(['Viewer', 'Admin', 'Coordinator']).role, 'Admin')
  assert.equal(getWorkspaceAccess(['Viewer', 'Coordinator']).canCoordinate, true)
  assert.equal(getWorkspaceAccess(['Volunteer', 'Viewer']).role, 'Volunteer')
  assert.equal(getWorkspaceAccess(['Volunteer', 'Viewer']).canCoordinate, false)
  assert.equal(getWorkspaceAccess(['administrator']).role, 'Viewer')
  assert.equal(getWorkspaceAccess(null).canCoordinate, false)
})

test('an expired browser session never sends a request to an operational API', async (t) => {
  const entries = new Map()
  const values = {
    sessionStorage: {
      getItem: (key) => entries.get(key),
      setItem: (key, value) => entries.set(key, value),
      removeItem: (key) => entries.delete(key),
    },
    window: new EventTarget(),
    fetch: t.mock.fn(),
  }
  for (const [key, value] of Object.entries(values)) {
    const previous = Object.getOwnPropertyDescriptor(globalThis, key)
    Object.defineProperty(globalThis, key, { configurable: true, writable: true, value })
    t.after(() => {
      if (previous) Object.defineProperty(globalThis, key, previous)
      else delete globalThis[key]
    })
  }
  const expired = btoa(JSON.stringify({ exp: 1 }))
  saveSession({ accessToken: `a.${expired}.c`, user: { id: 'old' } })
  const handleExpiry = t.mock.fn()
  values.window.addEventListener('humanaid:session-expired', handleExpiry)
  const response = await authenticatedFetch('/api/shelters')
  assert.equal(response.status, 401)
  assert.equal(values.fetch.mock.callCount(), 0)
  assert.equal(handleExpiry.mock.callCount(), 1)
  assert.equal(entries.size, 0)
})
