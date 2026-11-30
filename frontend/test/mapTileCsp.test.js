import test from 'node:test'
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'

// The hosted backend sends a Content-Security-Policy whose img-src lists the allowed map tile hosts.
// If the map component switches tile provider without updating the policy, every tile is blocked in
// production while local Development runs (which send no CSP) still look correct.
const mapSource = readFileSync(new URL('../src/OpenStreetMapMap.jsx', import.meta.url), 'utf8')
const programSource = readFileSync(new URL('../../backend/Program.cs', import.meta.url), 'utf8')

function hostAllowed(host, sources) {
  return sources.some((source) => {
    const allowed = source.replace(/^https:\/\//, '')
    return allowed.startsWith('*.') ? host.endsWith(allowed.slice(1)) : host === allowed
  })
}

test('map tile host is allowed by the production img-src policy', () => {
  const template = mapSource.match(/L\.tileLayer\('([^']+)'/)?.[1]
  assert.ok(template, 'tile URL template not found')
  const subdomains = (mapSource.match(/subdomains:\s*'([^']+)'/)?.[1] ?? 'abc').split('')
  const policy = programSource.match(/img-src([^;]+);/)?.[1]
  assert.ok(policy, 'img-src directive not found in backend/Program.cs')
  const sources = policy.replaceAll('"', ' ').replaceAll('+', ' ').split(/\s+/).filter((part) => part.startsWith('https://'))

  const hosts = template.includes('{s}')
    ? subdomains.map((letter) => new URL(template.replace('{s}', letter)).hostname)
    : [new URL(template).hostname]
  for (const host of hosts) assert.ok(hostAllowed(host, sources), `${host} is not allowed by img-src`)
})
