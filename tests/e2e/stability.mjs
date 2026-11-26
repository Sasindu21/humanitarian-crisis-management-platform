// Sustained-load stability run against the isolated database. Samples the API process's private
// memory, working set, handles and threads, plus system free virtual memory, and records latency/errors.
import { spawn, execFile } from 'node:child_process'
import { promisify } from 'node:util'
const execFileAsync = promisify(execFile)
import { randomBytes } from 'node:crypto'
import { writeFileSync, createWriteStream } from 'node:fs'
import { join } from 'node:path'

const [appDir, outDir, database, minutesArg] = process.argv.slice(2)
if (!/^HUMANAID_E2E_\d{8}_\d{2}$/.test(database ?? '')) throw new Error('Refusing: isolated E2E database required.')
const MINUTES = Number(minutesArg ?? 10)
const PORT = 5121
const BASE = `http://127.0.0.1:${PORT}`
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms))
const log = createWriteStream(join(outDir, 'stability-server.log'))
let server
let serverErrors = 0
const slow = []
let efInfo = 0

function start(extra = {}) {
  server = spawn('dotnet', [join(appDir, 'HumanitarianCrisis.Api.dll'), '--urls', `http://127.0.0.1:${PORT}`], {
    cwd: appDir, stdio: ['ignore', 'pipe', 'pipe'],
    env: { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development',
      ConnectionStrings__DefaultConnection: `Server=localhost;Database=${database};Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;`,
      Operations__MigrateOnStartup: 'true', Operations__GrantAdminEmail: '', PasswordReset__FrontendOrigin: '',
      Email__Smtp__Host: '', ...extra },
  })
  for (const stream of [server.stdout, server.stderr]) stream.on('data', (chunk) => {
    const text = chunk.toString()
    log.write(text)
    serverErrors += (text.match(/^(fail|crit):/gm) ?? []).length
    efInfo += (text.match(/info: Microsoft\.EntityFrameworkCore\.Database\.Command/g) ?? []).length
  })
}
async function ready() {
  for (let i = 0; i < 240; i++) {
    if (server.exitCode !== null) throw new Error(`server exited ${server.exitCode}`)
    try { if ((await fetch(`${BASE}/health/ready`)).ok) return } catch { /* starting */ }
    await sleep(500)
  }
  throw new Error('not ready')
}
async function stop() { server.kill(); for (let i = 0; i < 40 && server.exitCode === null; i++) await sleep(250) }
async function call(method, path, token, body) {
  const started = performance.now()
  const response = await fetch(BASE + path, { method, headers: { ...(token ? { Authorization: `Bearer ${token}` } : {}), ...(body ? { 'Content-Type': 'application/json' } : {}) }, body: body ? JSON.stringify(body) : undefined })
  const text = await response.text()
  return { status: response.status, path: method + ' ' + path, ms: performance.now() - started, json: (() => { try { return JSON.parse(text) } catch { return null } })() }
}
let sampleCount = 0
async function sample() {
  // WMI (CIM) queries briefly stall this machine, so system memory is read only every sixth sample.
  const withSystem = sampleCount++ % 6 === 0
  // Asynchronous so sampling never pauses the load generator (which would distort latency).
  const { stdout } = await execFileAsync('powershell', ['-NoProfile', '-Command',
    `$p = Get-Process -Id ${server.pid}; $os = if (${withSystem ? 1 : 0}) { Get-CimInstance Win32_OperatingSystem } else { [pscustomobject]@{ FreeVirtualMemory = 0; FreePhysicalMemory = 0 } }; "$($p.PrivateMemorySize64)|$($p.WorkingSet64)|$($p.HandleCount)|$($p.Threads.Count)|$($os.FreeVirtualMemory)|$($os.FreePhysicalMemory)"`])
  const output = stdout.trim()
  const [privateBytes, workingSet, handles, threads, freeVirtualKb, freePhysicalKb] = output.split('|').map(Number)
  return { at: new Date().toISOString(), privateMb: Math.round(privateBytes / 1048576), workingSetMb: Math.round(workingSet / 1048576), handles, threads,
    freeVirtualMb: Math.round(freeVirtualKb / 1024), freePhysicalMb: Math.round(freePhysicalKb / 1024) }
}

const admin = { email: `stability-admin-${randomBytes(3).toString('hex')}@example.test`, password: `St-${randomBytes(12).toString('base64url')}9!` }
const citizen = { email: `stability-citizen-${randomBytes(3).toString('hex')}@example.test`, password: `St-${randomBytes(12).toString('base64url')}9!` }
const latencies = []
const statuses = {}
const samples = []
try {
  start()
  await ready()
  for (const account of [admin, citizen])
    await call('POST', '/api/auth/register', null, { fullName: 'Stability account', ...account })
  await stop()
  start({ Operations__GrantAdminEmail: admin.email })
  await ready()
  const adminToken = (await call('POST', '/api/auth/login', null, admin)).json.accessToken
  const citizenToken = (await call('POST', '/api/auth/login', null, citizen)).json.accessToken
  const report = (await call('POST', '/api/crisis-reports', adminToken, { title: 'Stability scenario', description: 'Synthetic load test.', location: 'Kandy', crisisType: 'Landslide', severity: 'Medium', affectedPeople: 40 })).json

  const reads = [
    ['GET', '/api/operations-summary', adminToken], ['GET', '/api/operations-analytics', adminToken], ['GET', '/api/emergency-requests', adminToken],
    ['GET', '/api/locations/gn-divisions?search=Kandy', adminToken], ['GET', '/api/notifications', citizenToken], ['GET', '/api/map/shelters', citizenToken],
    ['GET', '/api/triage', adminToken], ['GET', '/api/shortages', adminToken], ['GET', '/api/reports/requests.csv', adminToken], ['GET', '/', null],
  ]
  samples.push(await sample())
  const deadline = Date.now() + MINUTES * 60_000
  let writes = 0
  const worker = async (id) => {
    for (let i = 0; Date.now() < deadline; i++) {
      let result
      try {
        if (i % 25 === id) {
          result = await call('POST', '/api/emergency-requests', citizenToken, { crisisReportId: report.id, requestType: 'Water', description: `Load test water request ${id}-${i}`, quantityRequested: 2, unitOfMeasure: 'litres', priority: 'Medium' })
          if (result.status === 201) {
            writes++
            const rec = await call('POST', `/api/triage/${result.json.id}`, adminToken)
            if (rec.status === 201) await call('POST', `/api/triage/${rec.json.id}/reviews`, adminToken, { action: 'Approve', note: 'load' })
          }
        } else {
          const [method, path, token] = reads[(i + id) % reads.length]
          result = await call(method, path, token)
        }
        latencies.push(result.ms)
        if (result.ms > 5000) slow.push({ ms: Math.round(result.ms), status: result.status, path: result.path, at: new Date().toISOString() })
        statuses[result.status] = (statuses[result.status] ?? 0) + 1
      } catch (error) {
        statuses[error.code ?? 'network'] = (statuses[error.code ?? 'network'] ?? 0) + 1
        await sleep(200)
      }
    }
  }
  const sampler = (async () => { while (Date.now() < deadline) { await sleep(20_000); samples.push(await sample()) } })()
  await Promise.all([...Array.from({ length: 8 }, (_, id) => worker(id)), sampler])
  // Let the outbox drain, then a final sample after the load stops.
  await sleep(15_000)
  samples.push(await sample())
  const sorted = [...latencies].sort((a, b) => a - b)
  const pct = (p) => Math.round(sorted[Math.min(sorted.length - 1, Math.floor(sorted.length * p))])
  const third = Math.max(1, Math.floor(samples.length / 3))
  const avg = (rows, key) => Math.round(rows.reduce((sum, row) => sum + row[key], 0) / rows.length)
  const summary = {
    database, minutes: MINUTES, requests: latencies.length, writes, statuses,
    latencyMs: { p50: pct(0.5), p95: pct(0.95), p99: pct(0.99), max: Math.round(sorted.at(-1)) },
    serverErrorLogLines: serverErrors, efCommandInfoLines: efInfo, processAlive: server.exitCode === null,
    privateMb: { firstThird: avg(samples.slice(0, third), 'privateMb'), lastThird: avg(samples.slice(-third), 'privateMb'), peak: Math.max(...samples.map((s) => s.privateMb)) },
    handles: { first: samples[0].handles, last: samples.at(-1).handles, peak: Math.max(...samples.map((s) => s.handles)) },
    threads: { first: samples[0].threads, last: samples.at(-1).threads, peak: Math.max(...samples.map((s) => s.threads)) },
    slowRequests: [...slow].sort((a, b) => b.ms - a.ms).slice(0, 15),
    minFreeVirtualMb: Math.min(...samples.filter((s) => s.freeVirtualMb > 0).map((s) => s.freeVirtualMb)), samples,
  }
  writeFileSync(join(outDir, 'stability-results.json'), JSON.stringify(summary, null, 2))
  const { samples: _omit, ...printable } = summary
  console.log(JSON.stringify(printable, null, 2))
} finally {
  if (server && server.exitCode === null) await stop()
}
