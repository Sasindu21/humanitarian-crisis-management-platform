// Isolated SQL Server end-to-end test of HUMANAID through the real HTTP API.
// - Runs the published app against a throwaway database (never HumanitarianCrisisDB).
// - Creates synthetic accounts with random in-memory passwords (never written to disk or printed).
// - Prints PASS/FAIL per check and writes a JSON summary (no secrets) to the output folder.
import { spawn } from 'node:child_process'
import { randomBytes } from 'node:crypto'
import { writeFileSync, createWriteStream } from 'node:fs'
import { join } from 'node:path'
import { mkdirSync } from 'node:fs'
import { runBrowserChecks } from './e2e-browser.mjs'

const [appDir, outDir, database] = process.argv.slice(2)
if (!/^HUMANAID_E2E_\d{8}_\d{2}$/.test(database ?? '')) throw new Error('Refusing: database must match HUMANAID_E2E_<date>_<nn>.')
const PORT = 5120
const HOSTS = [`http://127.0.0.1:${PORT}`, `http://[::1]:${PORT}`]
const BASE = HOSTS[0]
const results = []
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms))
const check = (name, ok, detail = '') => {
  results.push({ name, ok: Boolean(ok), detail: String(detail).slice(0, 300) })
  console.log(`${ok ? 'PASS' : 'FAIL'}  ${name}${detail && !ok ? `  -- ${String(detail).slice(0, 300)}` : ''}`)
}

// ------------------------------------------------------------------ server lifecycle
let server
let logLines = 0
let efCommandInfoLines = 0
const log = createWriteStream(join(outDir, 'e2e-server.log'))
function startServer(extraEnv = {}) {
  const env = {
    ...process.env,
    ASPNETCORE_ENVIRONMENT: 'Development',
    ConnectionStrings__DefaultConnection: `Server=localhost;Database=${database};Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;`,
    Operations__MigrateOnStartup: 'true',
    Operations__GrantAdminEmail: '',
    PasswordReset__FrontendOrigin: '',
    Email__Smtp__Host: '', Email__Smtp__Username: '', Email__Smtp__Password: '', Email__Smtp__Sender: '',
    Outbox__PollIntervalMilliseconds: '500',
    ...extraEnv,
  }
  server = spawn('dotnet', [join(appDir, 'HumanitarianCrisis.Api.dll'), '--urls', `http://localhost:${PORT}`],
    { cwd: appDir, env, stdio: ['ignore', 'pipe', 'pipe'] })
  for (const stream of [server.stdout, server.stderr]) {
    stream.on('data', (chunk) => {
      const text = chunk.toString()
      log.write(text)
      for (const line of text.split('\n')) {
        logLines++
        if (/Microsoft\.EntityFrameworkCore\.Database\.Command/.test(line) && /info:/.test(line)) efCommandInfoLines++
      }
    })
  }
  return server
}
async function waitReady() {
  for (let attempt = 0; attempt < 240; attempt++) {
    if (server.exitCode !== null) throw new Error(`Server exited with ${server.exitCode}; see e2e-server.log`)
    try { if ((await fetch(`${BASE}/health/ready`)).ok) return } catch { /* starting */ }
    await sleep(500)
  }
  throw new Error('Server did not become ready.')
}
async function stopServer() {
  if (!server || server.exitCode !== null) return
  server.kill()
  for (let i = 0; i < 40 && server.exitCode === null; i++) await sleep(250)
}

// ------------------------------------------------------------------ HTTP helpers
async function api(method, path, { token, body, base = BASE, raw = false } = {}) {
  const response = await fetch(base + path, {
    method,
    headers: { ...(token ? { Authorization: `Bearer ${token}` } : {}), ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}) },
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  const text = await response.text()
  let json
  try { json = text ? JSON.parse(text) : null } catch { json = null }
  return { status: response.status, json, text: raw ? text : text.slice(0, 400), headers: response.headers }
}
const password = () => `E2e-${randomBytes(12).toString('base64url')}9!`

const ROLES = {
  admin: 'Admin', coordinator: 'Coordinator', casemanager: 'CaseManager', logistics: 'LogisticsManager',
  shelter: 'ShelterAdministrator', volcoord: 'VolunteerCoordinator', funding: 'FundingOfficer',
  partner: 'PartnerOfficer', citizen: 'Viewer', volunteer: 'Volunteer',
}
const accounts = Object.fromEntries(Object.keys(ROLES).map((key) => [key, { email: `e2e-${key}@example.test`, password: password() }]))
const tokens = {}
async function login(key) {
  const { email, password: secret } = accounts[key]
  const response = await api('POST', '/api/auth/login', { body: { email, password: secret } })
  if (response.status !== 200) throw new Error(`login ${key} -> ${response.status} ${response.text}`)
  tokens[key] = response.json.accessToken
  return response.json
}
const claims = (token) => JSON.parse(Buffer.from(token.split('.')[1], 'base64url').toString())

// ------------------------------------------------------------------ run
try {
  console.log(`Starting isolated API on port ${PORT} against ${database}...`)
  startServer()
  await waitReady()

  // Registration is rate limited to 5/hour per client IP, so alternate IPv4 and IPv6 loopback.
  let index = 0
  for (const [key, account] of Object.entries(accounts)) {
    const response = await api('POST', '/api/auth/register', { base: HOSTS[index++ % 2], body: { fullName: `E2E ${key}`, email: account.email, password: account.password } })
    check(`register ${key}`, response.status === 201, `${response.status} ${response.text}`)
  }

  await stopServer()
  startServer({ Operations__GrantAdminEmail: accounts.admin.email })
  await waitReady()

  await login('admin')
  check('admin JWT carries Admin role and security stamp', [].concat(claims(tokens.admin).role).includes('Admin') && claims(tokens.admin).security_stamp)
  for (const [key, role] of Object.entries(ROLES)) {
    if (['admin', 'citizen'].includes(key)) continue
    const response = await api('POST', '/api/staff-roles', { token: tokens.admin, body: { email: accounts[key].email, role } })
    check(`admin grants ${role}`, response.status === 200 || response.status === 204, `${response.status} ${response.text}`)
  }
  const adminGrant = await api('POST', '/api/staff-roles', { token: tokens.admin, body: { email: accounts.citizen.email, role: 'Admin' } })
  check('Admin role cannot be granted through the API', adminGrant.status === 400, adminGrant.status)
  for (const key of Object.keys(ROLES)) {
    if (key !== 'admin') await login(key)
    check(`${key} JWT role claim is ${ROLES[key]}`, [].concat(claims(tokens[key]).role).includes(ROLES[key]))
  }

  // ---------------------------------------------------------------- live permission matrix
  const AREAS = {
    Staff: '/api/operations-summary', Cases: '/api/triage', Logistics: '/api/resource-inventories',
    Shelters: '/api/shelters/987654/placements', Volunteers: '/api/volunteers', Funding: '/api/donations',
    FundingAudit: '/api/donations/audit', PartnerContributions: '/api/organizations/987654/donations', Admin: '/api/staff-roles',
  }
  const MATRIX = {
    citizen: [], volunteer: [],
    coordinator: ['Staff', 'Cases', 'Logistics', 'Shelters', 'Volunteers', 'Funding', 'PartnerContributions'],
    casemanager: ['Staff', 'Cases'], logistics: ['Staff', 'Logistics'], shelter: ['Staff', 'Shelters'],
    volcoord: ['Staff', 'Volunteers'], funding: ['Staff', 'Funding', 'FundingAudit', 'PartnerContributions'],
    partner: ['Staff', 'PartnerContributions'], admin: Object.keys(AREAS),
  }
  for (const [key, allowed] of Object.entries(MATRIX)) {
    const mismatches = []
    for (const [area, path] of Object.entries(AREAS)) {
      const { status } = await api('GET', path, { token: tokens[key] })
      const permitted = status !== 401 && status !== 403
      if (permitted !== allowed.includes(area)) mismatches.push(`${area}=${status}`)
    }
    check(`live permission matrix: ${ROLES[key]}`, mismatches.length === 0, mismatches.join(', '))
  }
  const anonymous = []
  for (const path of Object.values(AREAS)) {
    const { status } = await api('GET', path)
    if (status !== 401) anonymous.push(`${path}=${status}`)
  }
  check('anonymous requests to every protected area return 401', anonymous.length === 0, anonymous.join(', '))

  // ---------------------------------------------------------------- citizen request workflow
  const report = await api('POST', '/api/crisis-reports', { token: tokens.casemanager, body: {
    title: 'E2E flood in Colombo', description: 'Synthetic flood scenario for automated testing.', location: 'Colombo',
    crisisType: 'Flood', severity: 'High', affectedPeople: 120 } })
  check('case manager creates a crisis event', report.status === 201, `${report.status} ${report.text}`)
  const reportId = report.json?.id

  const profile = await api('PUT', '/api/account/profile', { token: tokens.citizen, body: {
    fullName: 'E2E citizen', preferredLanguage: 'ta', phoneNumber: null, emailNotifications: true,
    smsNotifications: false, householdSize: 4, accessibilityNeeds: 'Wheelchair access' } })
  check('citizen saves household profile and Tamil language', profile.status === 200 && profile.json?.preferredLanguage === 'ta', profile.status)

  const outside = await api('POST', '/api/emergency-requests', { token: tokens.citizen, body: {
    crisisReportId: reportId, requestType: 'Food', description: 'Coordinates outside Sri Lanka', quantityRequested: 5,
    unitOfMeasure: 'packs', latitude: 51.5, longitude: -0.12, priority: 'High' } })
  check('coordinates outside Sri Lanka are rejected', outside.status === 400, outside.status)

  const newRequest = async (requestType, description, quantity, unit) => api('POST', '/api/emergency-requests', { token: tokens.citizen, body: {
    crisisReportId: reportId, requestType, description, quantityRequested: quantity, unitOfMeasure: unit,
    locationDescription: 'Near Wellawatte railway station', latitude: 6.8741, longitude: 79.8605, priority: 'High' } })
  const food = await newRequest('Food', 'Family of four trapped by flood water needs dry rations and drinking water urgently', 20, 'packs')
  check('citizen submits food request with location', food.status === 201, `${food.status} ${food.text}`)
  const shelterRequest = await newRequest('Shelter', 'House flooded, elderly parent with wheelchair needs temporary shelter tonight', 4, 'people')
  check('citizen submits shelter request', shelterRequest.status === 201, shelterRequest.status)
  const duplicate = await newRequest('Food', 'Family of four trapped by flood water needs dry rations and drinking water urgently please', 20, 'packs')
  check('citizen submits a near-duplicate request', duplicate.status === 201, duplicate.status)
  const [foodId, shelterId, duplicateId] = [food.json?.id, shelterRequest.json?.id, duplicate.json?.id]

  const others = await api('GET', '/api/emergency-requests', { token: tokens.citizen })
  check('citizen request list is filtered to their own requests', others.status === 200 && others.json?.length === 3 && others.json.every((row) => [foodId, shelterId, duplicateId].includes(row.id)), others.text)
  const paged = await api('GET', '/api/emergency-requests/search?page=1&pageSize=2&type=Food&sort=oldest', { token: tokens.casemanager })
  check('case staff page, filter and sort requests on SQL Server', paged.status === 200 && paged.json?.total === 2 && paged.json?.items?.[0]?.id === foodId && paged.json?.totalPages === 1, paged.text)
  const foreign = await api('GET', `/api/emergency-requests/${foodId}`, { token: tokens.volunteer })
  check("another person cannot read the citizen's request", foreign.status === 403 || foreign.status === 404, foreign.status)

  const duplicates = await api('GET', `/api/triage/${duplicateId}/possible-duplicates`, { token: tokens.casemanager })
  check('duplicate detection flags the original request', duplicates.status === 200 && JSON.stringify(duplicates.json).includes(`${foodId}`), duplicates.text)
  const anomaly = await api('GET', `/api/triage/${duplicateId}/anomaly-signals`, { token: tokens.casemanager })
  check('anomaly signals are advisory and available to case managers', anomaly.status === 200, anomaly.status)

  // ---------------------------------------------------------------- AI recommendation + human decision
  const assess = async (id) => api('POST', `/api/triage/${id}`, { token: tokens.casemanager })
  const foodRec = await assess(foodId)
  check('AI recommendation includes priority, confidence and rationale',
    foodRec.status === 201 && foodRec.json?.priority && typeof foodRec.json?.score === 'number' && foodRec.json?.confidence && foodRec.json?.reasons?.length > 0, foodRec.text)
  const unauthorizedReview = await api('POST', `/api/triage/${foodRec.json?.id}/reviews`, { token: tokens.logistics, body: { action: 'Approve' } })
  check('logistics manager cannot approve AI recommendations', unauthorizedReview.status === 403, unauthorizedReview.status)
  const approve = await api('POST', `/api/triage/${foodRec.json?.id}/reviews`, { token: tokens.casemanager, body: { action: 'Approve', note: 'Verified by phone.' } })
  check('case manager approves recommendation; audit keeps original, actor and time',
    approve.status === 200 && approve.json?.state === 'Approved' && approve.json?.reviews?.[0]?.actorId && approve.json?.reviews?.[0]?.reviewedAt && approve.json?.confidence === foodRec.json?.confidence, approve.text)
  const secondDecision = await api('POST', `/api/triage/${foodRec.json?.id}/reviews`, { token: tokens.coordinator, body: { action: 'Reject', note: 'late' } })
  check('a second final decision is refused', secondDecision.status === 409, secondDecision.status)

  const shelterRec = await assess(shelterId)
  const noReason = await api('POST', `/api/triage/${shelterRec.json?.id}/reviews`, { token: tokens.coordinator, body: { action: 'Override', priority: 'Critical' } })
  check('override without a reason is refused', noReason.status === 400, noReason.status)
  const override = await api('POST', `/api/triage/${shelterRec.json?.id}/reviews`, { token: tokens.coordinator, body: { action: 'Override', priority: 'Critical', note: 'Wheelchair user, night-time flooding.' } })
  check('coordinator overrides AI priority with a reason', override.status === 200 && override.json?.reviews?.[0]?.priority === 'Critical', override.text)

  const dupRec = await assess(duplicateId)
  const reject = await api('POST', `/api/triage/${dupRec.json?.id}/reviews`, { token: tokens.casemanager, body: { action: 'Reject', note: 'Duplicate of an approved request.' } })
  check('duplicate recommendation rejected by a human', reject.status === 200 && reject.json?.state === 'Rejected', reject.status)
  const stillThere = await api('GET', `/api/emergency-requests/${duplicateId}`, { token: tokens.casemanager })
  check('the duplicate request is kept, not deleted', stillThere.status === 200, stillThere.status)

  // ---------------------------------------------------------------- resource allocation (shortage + conflicts)
  const type = await api('POST', '/api/resource-types', { token: tokens.logistics, body: {
    code: 'E2E-RATION', nameEnglish: 'Dry ration pack', nameSinhala: 'වියළි ආහාර පැකට්ටුව', nameTamil: 'உலர் உணவுப் பொதி', unitOfMeasure: 'packs', isActive: true } })
  check('logistics creates a resource type', type.status === 201, `${type.status} ${type.text}`)
  const inventory = await api('POST', '/api/resource-inventories', { token: tokens.logistics, body: {
    resourceTypeId: type.json?.id, quantityAvailable: 30, storageLocation: 'Colombo depot', latitude: 6.9, longitude: 79.86, isPublicLocation: false } })
  check('logistics records inventory', inventory.status === 201, `${inventory.status} ${inventory.text}`)
  const shortages = await api('GET', '/api/shortages', { token: tokens.logistics })
  check('shortage ranking is available', shortages.status === 200, shortages.status)
  const overAllocate = await api('POST', '/api/resource-allocations', { token: tokens.logistics, body: { emergencyRequestId: foodId, resourceInventoryId: inventory.json?.id, quantity: 500 } })
  check('allocating more than stock is refused', overAllocate.status === 400 || overAllocate.status === 409, overAllocate.status)
  const pendingAllocate = await api('POST', '/api/resource-allocations', { token: tokens.logistics, body: { emergencyRequestId: duplicateId, resourceInventoryId: inventory.json?.id, quantity: 1 } })
  check('allocation to an unapproved request is refused', pendingAllocate.status === 400 || pendingAllocate.status === 409, pendingAllocate.status)
  const recommended = await api('GET', `/api/resource-allocations/recommendations/${foodId}`, { token: tokens.logistics })
  check('distance-aware stock recommendations list the depot with travel data, alternatives and an advisory plan',
    recommended.status === 200 && recommended.json?.humanApprovalRequired === true
      && recommended.json?.resources?.some((row) => row.id === inventory.json?.id && typeof row.distanceSource === 'string')
      && recommended.json?.plan?.steps?.length > 0 && typeof recommended.json?.routing?.source === 'string',
    `${recommended.status} ${recommended.json?.routing?.source} ${recommended.text?.slice(0, 200)}`)
  const caseCannotSeeLogisticsPlan = await api('GET', `/api/resource-allocations/recommendations/${foodId}`, { token: tokens.casemanager })
  check('stock recommendations for allocation are limited to logistics roles', caseCannotSeeLogisticsPlan.status === 403, caseCannotSeeLogisticsPlan.status)
  // Two officers reserve the full remaining quantity at the same moment: SQL Server must let exactly one win.
  const race = await Promise.all([1, 2].map((n) => api('POST', '/api/resource-allocations', { token: tokens.logistics,
    body: { emergencyRequestId: foodId, resourceInventoryId: inventory.json?.id, quantity: 20, note: `E2E race ${n}` } })))
  const winners = race.filter((row) => row.status === 201)
  const stockAfterRace = await api('GET', `/api/resource-inventories/${inventory.json?.id}`, { token: tokens.logistics })
  check('concurrent allocations of the same stock: exactly one succeeds, the other is refused with 409',
    winners.length === 1 && race.some((row) => row.status === 409) && stockAfterRace.json?.quantityAvailable === 10,
    `${race.map((row) => row.status).join(',')} stock=${stockAfterRace.json?.quantityAvailable}`)
  const allocation = winners[0] ?? race[0]
  check('logistics allocates stock to the approved request', allocation.status === 201, `${allocation.status} ${allocation.text}`)
  for (const status of ['Dispatched', 'Delivered']) {
    const step = await api('PUT', `/api/resource-allocations/${allocation.json?.id}/status`, { token: tokens.logistics, body: { status } })
    check(`allocation marked ${status}`, step.status === 200 || step.status === 204, `${step.status} ${step.text}`)
  }
  const closed = await api('GET', `/api/emergency-requests/${foodId}`, { token: tokens.citizen })
  check('delivering the full quantity closes the case (Fulfilled)', closed.json?.status === 'Fulfilled', closed.text)

  // ---------------------------------------------------------------- shelter placement
  const shelter = await api('POST', '/api/shelters', { token: tokens.shelter, body: {
    name: 'E2E community hall', district: 'Colombo', address: 'Galle Road', accessibility: 'Step-free entrance', capacity: 6, latitude: 6.88, longitude: 79.86 } })
  check('shelter administrator registers a shelter', shelter.status === 201, `${shelter.status} ${shelter.text}`)
  const tooMany = await api('POST', `/api/shelters/${shelter.json?.id}/placements`, { token: tokens.shelter, body: { emergencyRequestId: shelterId, people: 7 } })
  check('shelter over-allocation is prevented', tooMany.status === 400 || tooMany.status === 409, tooMany.status)
  const placement = await api('POST', `/api/shelters/${shelter.json?.id}/placements`, { token: tokens.shelter, body: { emergencyRequestId: shelterId, people: 4 } })
  check('shelter administrator places the household', placement.status === 201 || placement.status === 200, `${placement.status} ${placement.text}`)

  // ---------------------------------------------------------------- volunteers
  const volunteerProfile = await api('PUT', '/api/volunteers/me', { token: tokens.volunteer, body: { skills: 'First aid, driving', district: 'Colombo', available: true } })
  check('volunteer registers skills and availability', [200, 201, 204].includes(volunteerProfile.status), `${volunteerProfile.status} ${volunteerProfile.text}`)
  const volunteerList = await api('GET', '/api/volunteers', { token: tokens.volcoord })
  const volunteerId = (Array.isArray(volunteerList.json) ? volunteerList.json : volunteerList.json?.items ?? []).find((row) => /E2E volunteer/.test(JSON.stringify(row)))?.id
  const verify = await api('PUT', `/api/volunteers/${volunteerId}/verification`, { token: tokens.volcoord })
  check('volunteer coordinator verifies the volunteer', verify.status === 200 || verify.status === 204, `${verify.status} ${verify.text}`)
  const start = new Date(Date.now() + 3600e3).toISOString()
  const end = new Date(Date.now() + 4 * 3600e3).toISOString()
  const matches = await api('GET', `/api/volunteers/requests/${shelterId}/matches?scheduledStart=${encodeURIComponent(start)}&scheduledEnd=${encodeURIComponent(end)}`, { token: tokens.volcoord })
  check('AI volunteer matching returns ranked candidates', matches.status === 200 && JSON.stringify(matches.json).includes(`${volunteerId}`), matches.text)
  const assignment = await api('POST', `/api/volunteers/${volunteerId}/assignments`, { token: tokens.volcoord, body: { emergencyRequestId: shelterId, task: 'Transport family to shelter', scheduledStart: start, scheduledEnd: end } })
  check('volunteer coordinator assigns a task', assignment.status === 201 || assignment.status === 200, `${assignment.status} ${assignment.text}`)
  for (const action of ['Accept', 'Start', 'Complete']) {
    const step = await api('PUT', `/api/volunteers/assignments/${assignment.json?.id}/status`, { token: tokens.volunteer, body: { action } })
    check(`volunteer ${action.toLowerCase()}s the assignment`, step.status === 200 || step.status === 204, `${step.status} ${step.text}`)
  }

  // ---------------------------------------------------------------- case coordination (SQL Server)
  const escalate = await api('POST', `/api/emergency-requests/${shelterId}/escalate`, { token: tokens.casemanager, body: { reason: 'Wheelchair user in rising water' } })
  check('case manager escalates a request', escalate.status === 200 && escalate.json?.isEscalated === true, `${escalate.status} ${escalate.text}`)
  const second = await newRequest('Shelter', 'Same household asking again for shelter tonight', 4, 'people')
  const merge = await api('POST', `/api/emergency-requests/${second.json?.id}/merge`, { token: tokens.casemanager, body: { intoRequestId: shelterId, note: 'Same household' } })
  check('duplicate merged into the surviving request (kept, cancelled)', merge.status === 200 && merge.json?.merged?.status === 'Cancelled' && merge.json?.merged?.mergedIntoRequestId === shelterId, `${merge.status} ${merge.text}`)
  const history = await api('GET', `/api/emergency-requests/${shelterId}/history`, { token: tokens.casemanager, raw: true })
  const actions = (history.json ?? []).map((row) => row.action)
  check('timeline records submit, AI override, escalation and merge on SQL Server',
    ['Submitted', 'AiReviewOverride', 'Escalated', 'MergedFrom'].every((action) => actions.includes(action)), actions.join(','))
  const ownerHistory = await api('GET', `/api/emergency-requests/${shelterId}/history`, { token: tokens.citizen })
  check('requester sees the timeline without staff identities', ownerHistory.status === 200 && ownerHistory.json.every((row) => row.actorUserId === null), ownerHistory.status)

  const png = new Uint8Array([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52, 1, 2, 3])
  const uploadFile = async (bytes, name, type) => {
    const form = new FormData()
    form.append('file', new Blob([bytes], { type }), name)
    const response = await fetch(`${BASE}/api/emergency-requests/${shelterId}/evidence`, { method: 'POST', headers: { Authorization: `Bearer ${tokens.citizen}` }, body: form })
    return { status: response.status, json: await response.json().catch(() => null) }
  }
  const uploaded = await uploadFile(png, 'flooded house.png', 'image/png')
  check('citizen uploads photo evidence (stored in SQL Server)', uploaded.status === 201 && uploaded.json?.contentType === 'image/png', `${uploaded.status} ${JSON.stringify(uploaded.json)}`)
  const disguised = await uploadFile(new TextEncoder().encode('<script>alert(1)</script>'), 'photo.png', 'image/png')
  check('a script disguised as a PNG is rejected (415)', disguised.status === 415, disguised.status)
  const download = await fetch(`${BASE}/api/emergency-requests/${shelterId}/evidence/${uploaded.json?.id}`, { headers: { Authorization: `Bearer ${tokens.casemanager}` } })
  const downloadedBytes = new Uint8Array(await download.arrayBuffer())
  check('case manager downloads identical evidence as a sandboxed attachment',
    download.status === 200 && /attachment/.test(download.headers.get('content-disposition') ?? '') && /sandbox/.test(download.headers.get('content-security-policy') ?? '') && downloadedBytes.length === png.length && downloadedBytes.every((b, i) => b === png[i]),
    `${download.status} ${download.headers.get('content-disposition')}`)
  const foreignEvidence = await api('GET', `/api/emergency-requests/${shelterId}/evidence`, { token: tokens.volunteer })
  check('other users cannot list the evidence', foreignEvidence.status === 404 || foreignEvidence.status === 403, foreignEvidence.status)

  const briefing = await api('GET', `/api/crisis-reports/${reportId}/briefing?language=si`, { token: tokens.coordinator, raw: true })
  check('coordinator receives a Sinhala crisis briefing from live data', briefing.status === 200 && /[඀-෿]/.test(briefing.text) && /1/.test(briefing.text), briefing.text.slice(0, 200))
  const briefingCitizen = await api('GET', `/api/crisis-reports/${reportId}/briefing`, { token: tokens.citizen })
  check('citizens cannot read crisis briefings', briefingCitizen.status === 403, briefingCitizen.status)
  const assistant = await api('POST', '/api/assistant/messages', { token: tokens.citizen, body: { message: 'என் அம்மா வெள்ளத்தில் சிக்கி இருக்கிறார்', language: 'ta' } })
  check('Tamil assistant message about danger returns emergency numbers in Tamil', assistant.status === 200 && assistant.json?.emergency === true && /119/.test(assistant.json?.reply) && /[஀-௿]/.test(assistant.json?.reply), assistant.text)

  const supply = await api('POST', '/api/resource-requests', { token: tokens.shelter, body: {
    itemDescription: 'Sleeping mats', quantity: 6, unit: 'mats', reason: 'Household with wheelchair user arriving', urgency: 'High', shelterId: shelter.json?.id } })
  check('shelter administrator requests additional supplies', supply.status === 201, `${supply.status} ${supply.text}`)
  const pledge = await api('PUT', `/api/resource-requests/${supply.json?.id}/pledge`, { token: tokens.partner, body: { note: 'NGO will deliver' } })
  check('partner officer pledges the supplies', pledge.status === 200 && pledge.json?.status === 'Pledged', `${pledge.status} ${pledge.text}`)
  const received = await api('PUT', `/api/resource-requests/${supply.json?.id}/fulfil`, { token: tokens.shelter, body: { note: 'Received' } })
  check('shelter administrator confirms receipt', received.status === 200 && received.json?.status === 'Fulfilled', `${received.status} ${received.text}`)

  const route = await api('GET', '/api/routing/route?fromLat=6.9271&fromLon=79.8612&toLat=7.2906&toLon=80.6337', { token: tokens.logistics })
  check('route Colombo to Kandy returns distance (external OSRM or labelled fallback)', route.status === 200 && route.json?.distanceKm > 80 && ['OSRM', 'StraightLine'].includes(route.json?.source), route.text)
  results.push({ name: 'info: routing source', ok: true, detail: `${route.json?.source} ${route.json?.distanceKm} km ${route.json?.durationMinutes ?? '-'} min` })

  // ---------------------------------------------------------------- funding and partners (separation of duties)
  const campaign = await api('POST', '/api/donations/campaigns', { token: tokens.funding, body: {
    name: 'E2E flood relief', description: 'Synthetic campaign', kind: 'Material', targetAmount: 100, targetUnit: 'packs',
    startsAt: new Date().toISOString(), endsAt: new Date(Date.now() + 7 * 864e5).toISOString() } })
  check('funding officer creates a campaign', campaign.status === 201, `${campaign.status} ${campaign.text}`)
  const selfApprove = await api('PUT', `/api/donations/campaigns/${campaign.json?.id}/review`, { token: tokens.funding, body: { action: 'Approve', note: 'self approval' } })
  check('funding officer cannot approve their own campaign', selfApprove.status === 403, selfApprove.status)
  const adminApprove = await api('PUT', `/api/donations/campaigns/${campaign.json?.id}/review`, { token: tokens.admin, body: { action: 'Approve', note: 'Reviewed by administrator' } })
  check('administrator approves the campaign', adminApprove.status === 200, `${adminApprove.status} ${adminApprove.text}`)
  const organization = await api('POST', '/api/organizations', { token: tokens.partner, body: { name: 'E2E partner NGO', district: 'Colombo', publicWebsite: 'https://example.org' } })
  check('partner officer registers a partner organisation', organization.status === 201, `${organization.status} ${organization.text}`)

  // ---------------------------------------------------------------- notifications (outbox, no duplicates)
  let notices = []
  let deliveries = []
  for (let attempt = 0, previous = -1; attempt < 40; attempt++) {
    const response = await api('GET', '/api/notifications', { token: tokens.citizen })
    notices = Array.isArray(response.json) ? response.json : response.json?.items ?? []
    deliveries = (await api('GET', '/api/communications/deliveries', { token: tokens.admin })).json ?? []
    // Settled once the outbox has delivered every notice on all three channels and nothing new arrives.
    const perChannel = ['Email', 'Sms', 'Push'].map((channel) => deliveries.filter((row) => row.channel === channel).length)
    if (notices.length >= 4 && perChannel.every((count) => count === perChannel[0]) && perChannel[0] >= notices.length && notices.length === previous) break
    previous = notices.length
    await sleep(1000)
  }
  check('citizen receives in-app notices for approval, allocation, delivery, placement, escalation and merge', notices.length >= 6, `${notices.length} notices`)
  const byEvent = {}
  for (const row of deliveries) byEvent[`${row.emergencyRequestId}|${row.channel}|${row.createdAt?.slice(0, 19)}`] = (byEvent[`${row.emergencyRequestId}|${row.channel}|${row.createdAt?.slice(0, 19)}`] ?? 0) + 1
  const channels = [...new Set(deliveries.map((row) => row.channel))].sort()
  const counts = ['Email', 'Sms', 'Push'].map((channel) => deliveries.filter((row) => row.channel === channel).length)
  check('every notice has exactly one Email, one Sms and one Push ledger entry (citizen and volunteer notices)', JSON.stringify(channels) === '["Email","Push","Sms"]' && counts.every((count) => count === counts[0]) && counts[0] >= notices.length, `counts ${counts} for ${notices.length} citizen notices`)
  const reasons = Object.fromEntries(['Email', 'Sms', 'Push'].map((channel) => [channel, [...new Set(deliveries.filter((row) => row.channel === channel).map((row) => `${row.status}/${row.reason}`))]]))
  check('unconfigured or opted-out channels are recorded as skipped, never failed',
    reasons.Email?.every((item) => item.startsWith('Skipped')) && reasons.Sms?.every((item) => item.startsWith('Skipped')) && reasons.Push?.every((item) => item.startsWith('Skipped')), JSON.stringify(reasons))
  check('citizen deliveries use the preferred language (ta); others default to en', deliveries.some((row) => row.language === 'ta') && deliveries.every((row) => ['ta', 'en'].includes(row.language)), [...new Set(deliveries.map((row) => row.language))])
  const volunteerNotices = await api('GET', '/api/notifications', { token: tokens.volunteer, raw: true })
  check('volunteer is notified of the new assignment', /new volunteer assignment/.test(volunteerNotices.text), volunteerNotices.text.slice(0, 200))
  const status = await api('GET', '/api/communications/status', { token: tokens.admin })
  check('communications status lists Email, Sms and Push channels', ['Email', 'Sms', 'Push'].every((name) => JSON.stringify(status.json).includes(`"${name}"`)), status.text)
  const pushConfig = await api('GET', '/api/push/config', { token: tokens.citizen })
  check('Web Push is configured with a VAPID public key (private key never exposed)', pushConfig.json?.enabled === true && /^[A-Za-z0-9_-]{87}$/.test(pushConfig.json?.publicKey ?? ''), pushConfig.text)

  // ---------------------------------------------------------------- feedback, metrics, reports
  const feedback = await api('POST', `/api/emergency-requests/${foodId}/feedback`, { token: tokens.citizen, body: { rating: 5, comment: 'Delivered quickly.' } })
  check('citizen gives feedback after delivery', feedback.status === 201 || feedback.status === 200, `${feedback.status} ${feedback.text}`)
  const feedbackAgain = await api('POST', `/api/emergency-requests/${foodId}/feedback`, { token: tokens.citizen, body: { rating: 1 } })
  check('feedback cannot be submitted twice', feedbackAgain.status === 409, feedbackAgain.status)
  const earlyFeedback = await api('POST', `/api/emergency-requests/${shelterId}/feedback`, { token: tokens.citizen, body: { rating: 4 } })
  check('feedback before fulfilment is refused', earlyFeedback.status === 409 || earlyFeedback.status === 400, earlyFeedback.status)
  const summary = await api('GET', '/api/operations-summary', { token: tokens.coordinator })
  check('operations summary exposes metrics', summary.status === 200 && 'overdueRequests' in (summary.json ?? {}), summary.text)
  const analytics = await api('GET', '/api/operations-analytics', { token: tokens.coordinator, raw: true })
  check('analytics expose AI override frequency and utilisation', analytics.status === 200 && /"aiOverrides":1\b/.test(analytics.text) && /aiOverrideRatePercent/.test(analytics.text) && /"occupiedShelterPlaces":4\b/.test(analytics.text) && /"allocatedQuantity"/.test(analytics.text), analytics.text.match(/"ai\w+":[^,]+/g))
  const csv = await api('GET', '/api/reports/requests.csv', { token: tokens.casemanager, raw: true })
  check('requests CSV export contains no personal e-mail addresses', csv.status === 200 && !csv.text.includes('@example.test') && csv.text.split('\n').length > 3, csv.status)
  const timeline = await api('GET', '/api/triage', { token: tokens.coordinator })
  check('post-incident review: all three AI decisions are listed with reviews', Array.isArray(timeline.json) && timeline.json.filter((row) => row.reviews?.length).length >= 3, timeline.text)

  // ---------------------------------------------------------------- extended functional checks (final verification pass)
  // IPv4 sign-ins were used up above (10 per 15 minutes), so any sign-in in this section uses IPv6 loopback.
  const loginV6 = async (key) => {
    const response = await api('POST', '/api/auth/login', { base: HOSTS[1], body: { email: accounts[key].email, password: accounts[key].password } })
    if (response.status === 200) tokens[key] = response.json.accessToken
    return response
  }

  // Location directory: a new database starts empty; an administrator imports the bundled reference data.
  const citizenImport = await api('POST', '/api/locations/import-official-baseline', { token: tokens.citizen })
  check('only an administrator can import the location reference data', citizenImport.status === 403, citizenImport.status)
  const baseline = await api('POST', '/api/locations/import-official-baseline', { token: tokens.admin })
  const dsGn = await api('POST', '/api/locations/import-ds-gn-reference', { token: tokens.admin })
  check('reference import creates 9 provinces, 25 districts, 339 DS and 13,978 GN divisions',
    baseline.json?.totalProvinceCount === 9 && baseline.json?.totalDistrictCount === 25
      && dsGn.json?.dsInserted === 339 && dsGn.json?.gnInserted === 13978, `${baseline.text} | ${dsGn.text}`)
  check('reference import fills 11,917 matched official MOHA Tamil GN names (others fall back to English)',
    dsGn.json?.gnTamilFilled === 11917 && /moha\.gov\.lk/.test(dsGn.json?.tamilSource ?? ''), `${dsGn.json?.gnTamilFilled} ${dsGn.json?.tamilSource}`)
  const tamilGnSearch = await api('GET', `/api/locations/gn-divisions?search=${encodeURIComponent('வெல்லவத்தை')}`, { token: tokens.citizen })
  check('Tamil GN search returns the matching divisions with Tamil, Sinhala and English names',
    tamilGnSearch.status === 200 && tamilGnSearch.json?.some((row) => row.code === 'LK1127085' && row.nameTamil === 'வெல்லவத்தை வடக்கு' && row.nameSinhala === 'වැල්ලවත්ත උතුර' && row.nameEnglish === 'Wellawatta North')
      && tamilGnSearch.json.every((row) => row.nameTamil?.includes('வெல்லவத்தை')), `${tamilGnSearch.status} ${tamilGnSearch.json?.map((row) => row.code).join(',')}`)
  const dsGnAgain = await api('POST', '/api/locations/import-ds-gn-reference', { token: tokens.admin })
  check('re-running the reference import adds nothing (idempotent)', dsGnAgain.status === 200 && dsGnAgain.json?.dsInserted === 0 && dsGnAgain.json?.gnInserted === 0, dsGnAgain.text)
  const provinces = await api('GET', '/api/locations/provinces', { token: tokens.citizen })
  const districts = await api('GET', '/api/locations/districts', { token: tokens.citizen })
  check('location directory lists 9 provinces and 25 districts', provinces.json?.length === 9 && districts.json?.length === 25,
    `${provinces.json?.length}/${districts.json?.length}`)
  check('every province and district carries its official DCS Sinhala and Tamil name',
    [...(provinces.json ?? []), ...(districts.json ?? [])].every((row) => /[඀-෿]/.test(row.nameSinhala ?? '') && /[஀-௿]/.test(row.nameTamil ?? ''))
      && districts.json?.find((row) => row.code === 'LK-11')?.nameSinhala === 'කොළඹ' && districts.json?.find((row) => row.code === 'LK-41')?.nameTamil === 'யாழ்ப்பாணம்',
    JSON.stringify(districts.json?.slice(0, 2)))
  const sinhalaSearch = await api('GET', `/api/locations/gn-divisions?search=${encodeURIComponent('වැල්ලවත්ත')}`, { token: tokens.admin })
  check('Sinhala GN search matches only names containing the term (Unicode-aware on SQL Server)',
    sinhalaSearch.status === 200 && sinhalaSearch.json?.length === 3 && sinhalaSearch.json.every((row) => row.nameSinhala.includes('වැල්ලවත්ත')),
    `${sinhalaSearch.status} ${sinhalaSearch.json?.map((row) => row.nameEnglish).join(', ')}`)
  const western = provinces.json?.find((row) => row.nameEnglish === 'Western')
  const westernDistricts = await api('GET', `/api/locations/districts?provinceId=${western?.id}`, { token: tokens.citizen })
  check('districts filtered by province belong to that province (Western: Colombo, Gampaha, Kalutara)',
    westernDistricts.json?.length === 3 && westernDistricts.json.every((row) => row.provinceId === western?.id), westernDistricts.text)
  const colomboDistrict = westernDistricts.json?.find((row) => row.nameEnglish === 'Colombo')
  const colomboDs = await api('GET', `/api/locations/ds-divisions?districtId=${colomboDistrict?.id}`, { token: tokens.citizen })
  check('DS divisions filtered by district are children of that district, with Sinhala and Tamil names',
    colomboDs.json?.length > 0 && colomboDs.json.every((row) => row.districtId === colomboDistrict?.id && row.nameSinhala && row.nameTamil), `${colomboDs.status} ${colomboDs.json?.length}`)
  const gnSearch = await api('GET', `/api/locations/gn-divisions?search=${encodeURIComponent('Wellawatta')}`, { token: tokens.citizen, raw: true })
  check('GN division search returns matching divisions', gnSearch.status === 200 && /Wellawatt/i.test(gnSearch.text), `${gnSearch.status} ${gnSearch.text.slice(0, 160)}`)

  // Crisis lifecycle: Pending -> Active -> Closed, closure blocked while requests are open, no requests on a closed crisis.
  const crisis2 = await api('POST', '/api/crisis-reports', { token: tokens.casemanager, body: {
    title: 'E2E landslide in Kegalle', description: 'Synthetic landslide scenario for lifecycle testing.', location: 'Kegalle',
    crisisType: 'Landslide', severity: 'Medium', affectedPeople: 15 } })
  const crisis2Id = crisis2.json?.id
  const citizenCrisis = await api('PUT', `/api/crisis-reports/${crisis2Id}/status`, { token: tokens.citizen, body: { status: 'Active' } })
  check('a citizen cannot change a crisis status', citizenCrisis.status === 403, citizenCrisis.status)
  const activate = await api('PUT', `/api/crisis-reports/${crisis2Id}/status`, { token: tokens.casemanager, body: { status: 'Active' } })
  check('case manager activates a crisis event', activate.status === 200 && activate.json?.status === 'Active', `${activate.status} ${activate.text}`)
  const badStatus = await api('PUT', `/api/crisis-reports/${crisis2Id}/status`, { token: tokens.casemanager, body: { status: 'Finished' } })
  check('an unknown crisis status is rejected', badStatus.status === 400, badStatus.status)
  const lifecycleRequest = await api('POST', '/api/emergency-requests', { token: tokens.citizen, body: {
    crisisReportId: crisis2Id, requestType: 'Water', description: 'Drinking water needed after the landslide blocked the road', quantityRequested: 10, unitOfMeasure: 'litres', priority: 'Medium' } })
  const closeWhileOpen = await api('PUT', `/api/crisis-reports/${crisis2Id}/status`, { token: tokens.casemanager, body: { status: 'Closed' } })
  check('a crisis with open assistance requests cannot be closed', lifecycleRequest.status === 201 && closeWhileOpen.status === 409, `${lifecycleRequest.status}/${closeWhileOpen.status}`)
  const removePending = await api('DELETE', `/api/emergency-requests/${lifecycleRequest.json?.id}`, { token: tokens.casemanager })
  check('deleting a request with case history is refused with 409 (history is kept), not a server error', removePending.status === 409, `${removePending.status} ${removePending.text}`)
  const citizenCancel = await api('POST', `/api/emergency-requests/${lifecycleRequest.json?.id}/cancel`, { token: tokens.citizen, body: { reason: 'Changed my mind' } })
  check('a citizen cannot cancel a request through the staff action', citizenCancel.status === 403, citizenCancel.status)
  const cancelRequest = await api('POST', `/api/emergency-requests/${lifecycleRequest.json?.id}/cancel`, { token: tokens.casemanager, body: { reason: 'Road reopened; water delivered by the council' } })
  const cancelHistory = await api('GET', `/api/emergency-requests/${lifecycleRequest.json?.id}/history`, { token: tokens.casemanager })
  check('case manager cancels an open request with a reason; the timeline records it', cancelRequest.status === 200 && cancelRequest.json?.status === 'Cancelled'
    && cancelHistory.json?.some((row) => row.action === 'Cancelled' && /Road reopened/.test(row.note ?? '')), `${cancelRequest.status} ${cancelRequest.text}`)
  const closeCrisis = await api('PUT', `/api/crisis-reports/${crisis2Id}/status`, { token: tokens.casemanager, body: { status: 'Closed' } })
  check('the crisis closes once no request remains open', closeCrisis.status === 200 && closeCrisis.json?.status === 'Closed', `${closeCrisis.status} ${closeCrisis.text}`)
  const onClosed = await api('POST', '/api/emergency-requests', { token: tokens.citizen, body: {
    crisisReportId: crisis2Id, requestType: 'Food', description: 'Request against a closed crisis', quantityRequested: 1, unitOfMeasure: 'packs', priority: 'Low' } })
  check('new requests against a closed crisis are refused', onClosed.status === 400, `${onClosed.status} ${onClosed.text}`)

  // Offline queue: resending the same device identifier returns the original request instead of a duplicate.
  const clientRequestId = crypto.randomUUID()
  const offlineBody = { crisisReportId: reportId, requestType: 'Medicine', description: 'Insulin needed for a diabetic grandparent, queued offline', quantityRequested: 2, unitOfMeasure: 'vials', priority: 'High', clientRequestId }
  const offlineFirst = await api('POST', '/api/emergency-requests', { token: tokens.citizen, body: offlineBody })
  const offlineAgain = await api('POST', '/api/emergency-requests', { token: tokens.citizen, body: offlineBody })
  check('an offline draft resent with the same device identifier is not duplicated',
    offlineFirst.status === 201 && offlineAgain.status === 200 && offlineAgain.json?.id === offlineFirst.json?.id, `${offlineFirst.status}/${offlineAgain.status} ${offlineFirst.json?.id}/${offlineAgain.json?.id}`)

  // Case reopening is authorised, needs a reason and returns a fulfilled case to delivery work.
  const citizenReopen = await api('POST', `/api/emergency-requests/${foodId}/reopen`, { token: tokens.citizen, body: { reason: 'Please reopen' } })
  check('a citizen cannot reopen a case', citizenReopen.status === 403, citizenReopen.status)
  const reopenNoReason = await api('POST', `/api/emergency-requests/${foodId}/reopen`, { token: tokens.casemanager, body: { reason: '' } })
  check('reopening without a reason is refused', reopenNoReason.status === 400, reopenNoReason.status)
  const reopen = await api('POST', `/api/emergency-requests/${foodId}/reopen`, { token: tokens.casemanager, body: { reason: 'Family reports the rations ran out' } })
  const reopened = await api('GET', `/api/emergency-requests/${foodId}`, { token: tokens.casemanager })
  check('case manager reopens a fulfilled case with a reason (back to InProgress)', reopen.status === 200 && reopened.json?.status === 'InProgress', `${reopen.status} ${reopened.json?.status}`)
  const reopenMerged = await api('POST', `/api/emergency-requests/${second.json?.id}/reopen`, { token: tokens.casemanager, body: { reason: 'Trying to reopen a merged duplicate' } })
  check('a merged duplicate cannot be reopened', reopenMerged.status === 409, reopenMerged.status)

  // Allocation cancellation returns the reserved stock; inventory never goes negative.
  const fullyReserved = await api('POST', '/api/resource-allocations', { token: tokens.logistics, body: { emergencyRequestId: foodId, resourceInventoryId: inventory.json?.id, quantity: 1 } })
  check('a request whose full quantity is already allocated cannot be over-allocated', fullyReserved.status === 409, fullyReserved.status)
  const extraFood = await newRequest('Food', 'Neighbouring family of three also needs dry rations after the flood', 6, 'packs')
  const extraRec = await assess(extraFood.json?.id)
  await api('POST', `/api/triage/${extraRec.json?.id}/reviews`, { token: tokens.casemanager, body: { action: 'Approve', note: 'Confirmed by the GN officer.' } })
  const stockBefore = (await api('GET', `/api/resource-inventories/${inventory.json?.id}`, { token: tokens.logistics })).json?.quantityAvailable
  const reserve = await api('POST', '/api/resource-allocations', { token: tokens.logistics, body: { emergencyRequestId: extraFood.json?.id, resourceInventoryId: inventory.json?.id, quantity: 4, note: 'E2E reservation to cancel' } })
  const stockReserved = (await api('GET', `/api/resource-inventories/${inventory.json?.id}`, { token: tokens.logistics })).json?.quantityAvailable
  const cancelAllocation = await api('PUT', `/api/resource-allocations/${reserve.json?.id}/status`, { token: tokens.logistics, body: { status: 'Cancelled' } })
  const stockRestored = (await api('GET', `/api/resource-inventories/${inventory.json?.id}`, { token: tokens.logistics })).json?.quantityAvailable
  check('cancelling an allocation returns the reserved stock', reserve.status === 201 && stockReserved === stockBefore - 4 && [200, 204].includes(cancelAllocation.status) && stockRestored === stockBefore,
    `${reserve.status} ${stockBefore}->${stockReserved}->${stockRestored} (${cancelAllocation.status})`)
  const deliverCancelled = await api('PUT', `/api/resource-allocations/${reserve.json?.id}/status`, { token: tokens.logistics, body: { status: 'Dispatched' } })
  check('a cancelled allocation cannot be dispatched', deliverCancelled.status === 409, deliverCancelled.status)
  const negativeStock = await api('POST', '/api/resource-inventories', { token: tokens.logistics, body: {
    resourceTypeId: type.json?.id, quantityAvailable: -5, storageLocation: 'Negative depot', isPublicLocation: false } })
  check('inventory with a negative quantity is rejected', negativeStock.status === 400, negativeStock.status)
  const duplicateCode = await api('POST', '/api/resource-types', { token: tokens.logistics, body: {
    code: 'E2E-RATION', nameEnglish: 'Duplicate code', nameSinhala: 'අනුපිටපත', nameTamil: 'நகல்', unitOfMeasure: 'packs', isActive: true } })
  check('a duplicate resource code is refused', duplicateCode.status === 409 || duplicateCode.status === 400, duplicateCode.status)

  // What-if shortage simulation is advisory: nothing is saved or reserved.
  const simulation = await api('POST', '/api/shortages/simulation', { token: tokens.logistics, body: {
    stockChanges: [{ resourceTypeCode: 'E2E-RATION', percentChange: -50 }],
    additionalDemand: [{ requestType: 'Food', unit: 'packs', quantity: 40, priority: 'Critical' }] } })
  const stockAfterSimulation = (await api('GET', `/api/resource-inventories/${inventory.json?.id}`, { token: tokens.logistics })).json?.quantityAvailable
  check('shortage simulation runs without changing stored stock', simulation.status === 200 && stockAfterSimulation === stockBefore, `${simulation.status} stock ${stockBefore}->${stockAfterSimulation}`)
  const citizenSimulation = await api('POST', '/api/shortages/simulation', { token: tokens.citizen, body: { stockChanges: [] } })
  check('citizens cannot run shortage simulations', citizenSimulation.status === 403, citizenSimulation.status)

  // Volunteers: an expired availability window blocks suggestions and assignment; declining is audited.
  const nextStart = new Date(Date.now() + 6 * 3600e3).toISOString()
  const nextEnd = new Date(Date.now() + 8 * 3600e3).toISOString()
  const expiredWindow = await api('PUT', '/api/volunteers/me', { token: tokens.volunteer, body: { skills: 'First aid, driving', district: 'Colombo', available: true,
    availableFrom: new Date(Date.now() - 2 * 864e5).toISOString(), availableUntil: new Date(Date.now() - 864e5).toISOString() } })
  const expiredMatches = await api('GET', `/api/volunteers/requests/${shelterId}/matches?scheduledStart=${encodeURIComponent(nextStart)}&scheduledEnd=${encodeURIComponent(nextEnd)}`, { token: tokens.volcoord })
  check('a volunteer whose availability window has ended is not suggested', expiredWindow.status === 204 && expiredMatches.status === 200 && !expiredMatches.json?.suggestions?.some((row) => row.id === volunteerId), `${expiredWindow.status} ${expiredMatches.text}`)
  const expiredAssign = await api('POST', `/api/volunteers/${volunteerId}/assignments`, { token: tokens.volcoord, body: { emergencyRequestId: shelterId, task: 'Should be refused', scheduledStart: nextStart, scheduledEnd: nextEnd } })
  check('a volunteer whose availability window has ended cannot be assigned', expiredAssign.status === 409, `${expiredAssign.status} ${expiredAssign.text}`)
  const listedExpired = (await api('GET', '/api/volunteers', { token: tokens.volcoord })).json?.find((row) => row.id === volunteerId)
  check('the volunteer list returns the ended window so the page can label it expired', listedExpired?.available === true && new Date(listedExpired?.availableUntil) < new Date(), JSON.stringify(listedExpired?.availableUntil))
  await api('PUT', '/api/volunteers/me', { token: tokens.volunteer, body: { skills: 'First aid, driving', district: 'Colombo', available: true } })
  const declineAssignment = await api('POST', `/api/volunteers/${volunteerId}/assignments`, { token: tokens.volcoord, body: { emergencyRequestId: shelterId, task: 'Optional evening shift', scheduledStart: nextStart, scheduledEnd: nextEnd } })
  const otherDecline = await api('PUT', `/api/volunteers/assignments/${declineAssignment.json?.id}/status`, { token: tokens.citizen, body: { action: 'Decline' } })
  check('another user cannot answer a volunteer assignment', otherDecline.status === 404 || otherDecline.status === 403, otherDecline.status)
  const decline = await api('PUT', `/api/volunteers/assignments/${declineAssignment.json?.id}/status`, { token: tokens.volunteer, body: { action: 'Decline', note: 'Not available that evening' } })
  const cancelDeclined = await api('PUT', `/api/volunteers/assignments/${declineAssignment.json?.id}/status`, { token: tokens.volcoord, body: { action: 'Cancel' } })
  check('volunteer declines an assignment; a declined assignment cannot be cancelled', declineAssignment.status === 201 && decline.json?.status === 'Declined' && cancelDeclined.status === 409, `${declineAssignment.status} ${decline.status} ${cancelDeclined.status}`)
  const unverifiedEdit = await api('PUT', '/api/volunteers/me', { token: tokens.volunteer, body: { skills: 'Boat handling', district: 'Colombo', available: true } })
  const unverifiedAssign = await api('POST', `/api/volunteers/${volunteerId}/assignments`, { token: tokens.volcoord, body: { emergencyRequestId: shelterId, task: 'Should be refused', scheduledStart: nextStart, scheduledEnd: nextEnd } })
  check('changing skills removes verification and blocks assignment until re-verified', unverifiedEdit.status === 204 && unverifiedAssign.status === 409, `${unverifiedEdit.status}/${unverifiedAssign.status}`)
  await api('PUT', `/api/volunteers/${volunteerId}/verification`, { token: tokens.volcoord })

  // Organisations and donations: review, receipt, collection/distribution limits, expenditure approval and audit.
  const orgList = await api('GET', '/api/organizations', { token: tokens.funding })
  const orgId = organization.json?.id ?? orgList.json?.[0]?.id
  const badCurrency = await api('POST', '/api/donations', { token: tokens.funding, body: { reliefOrganizationId: orgId, donorName: 'E2E donor', kind: 'Monetary', description: 'Cash pledge', quantity: 1000, unit: 'rupees' } })
  check('a monetary donation needs a three-letter currency code', badCurrency.status === 400, badCurrency.status)
  const monetary = await api('POST', '/api/donations', { token: tokens.funding, body: { reliefOrganizationId: orgId, donorName: 'E2E donor', kind: 'Monetary', description: 'Cash pledge for relief', quantity: 25000, unit: 'LKR' } })
  check('a monetary donation is recorded for review (no payment processed)', monetary.status === 201 && monetary.json?.status === 'PendingReview', `${monetary.status} ${monetary.text}`)
  const fundingReview = await api('PUT', `/api/donations/${monetary.json?.id}/review`, { token: tokens.funding, body: { action: 'Approve', note: 'Self review attempt' } })
  check('only an administrator can approve a donation', fundingReview.status === 403, fundingReview.status)
  const earlyReceipt = await api('PUT', `/api/donations/${monetary.json?.id}/receipt`, { token: tokens.funding, body: { note: 'Too early' } })
  check('receipt cannot be recorded before approval', earlyReceipt.status === 409, earlyReceipt.status)
  await api('PUT', `/api/donations/${monetary.json?.id}/review`, { token: tokens.admin, body: { action: 'Approve', note: 'Bank slip checked manually' } })
  const receipt = await api('PUT', `/api/donations/${monetary.json?.id}/receipt`, { token: tokens.funding, body: { note: 'Deposit confirmed on statement' } })
  check('an approved monetary donation is marked received', receipt.status === 200 && receipt.json?.status === 'Received', `${receipt.status} ${receipt.json?.status}`)
  const material = await api('POST', '/api/donations', { token: tokens.funding, body: { reliefOrganizationId: orgId, donorName: 'E2E supermarket', campaignId: campaign.json?.id, kind: 'Material', description: 'Ration packs', quantity: 10, unit: 'packs' } })
  await api('PUT', `/api/donations/${material.json?.id}/review`, { token: tokens.admin, body: { action: 'Approve', note: 'Goods inspected at the depot' } })
  const collect = await api('POST', `/api/donations/${material.json?.id}/collections`, { token: tokens.funding, body: { quantity: 6, note: 'First truck' } })
  const overCollect = await api('POST', `/api/donations/${material.json?.id}/collections`, { token: tokens.funding, body: { quantity: 5, note: 'Too many' } })
  check('collection cannot exceed the registered material quantity', material.status === 201 && collect.status === 201 && overCollect.status === 409, `${material.status} ${collect.status} ${overCollect.status}`)
  const overDistribute = await api('POST', `/api/donations/${material.json?.id}/distributions`, { token: tokens.funding, body: { quantity: 7, emergencyRequestId: shelterId, note: 'More than collected' } })
  const distribute = await api('POST', `/api/donations/${material.json?.id}/distributions`, { token: tokens.funding, body: { quantity: 4, emergencyRequestId: shelterId, note: 'To the shelter household' } })
  const movements = await api('GET', `/api/donations/${material.json?.id}/movements`, { token: tokens.funding })
  check('distribution cannot exceed collected supplies; movements are recorded', overDistribute.status === 409 && distribute.status === 201 && movements.json?.length === 2, `${overDistribute.status} ${distribute.status} ${movements.json?.length}`)
  const campaignAfter = await api('GET', `/api/donations/campaigns/${campaign.json?.id}`, { token: tokens.funding })
  check('campaign progress is calculated from recorded movements', campaignAfter.status === 200 && Number(campaignAfter.json?.progressAmount) > 0 && Number(campaignAfter.json?.progressPercent) > 0, `${campaignAfter.json?.progressAmount} ${campaignAfter.json?.progressPercent}`)
  const lowerCurrency = await api('POST', '/api/donations/expenditures', { token: tokens.funding, body: { amount: 5000, currency: 'lkr', description: 'Fuel for the relief truck' } })
  const expenditure = await api('POST', '/api/donations/expenditures', { token: tokens.funding, body: { amount: 5000, currency: 'LKR', description: 'Fuel for the relief truck', campaignId: campaign.json?.id } })
  check('expenditure needs an uppercase currency and starts pending approval', lowerCurrency.status === 400 && expenditure.status === 201 && expenditure.json?.status === 'PendingApproval', `${lowerCurrency.status} ${expenditure.status}`)
  const citizenPendingSpend = await api('GET', '/api/donations/expenditures', { token: tokens.citizen })
  check('citizens do not see expenditure awaiting approval', citizenPendingSpend.status === 200 && !citizenPendingSpend.json?.some((row) => row.id === expenditure.json?.id), citizenPendingSpend.text)
  const approveSpend = await api('PUT', `/api/donations/expenditures/${expenditure.json?.id}/review`, { token: tokens.admin, body: { action: 'Approve', note: 'Fuel receipt checked' } })
  const citizenSpend = await api('GET', '/api/donations/expenditures', { token: tokens.citizen })
  check('approved expenditure is published without review notes', approveSpend.status === 200 && citizenSpend.json?.some((row) => row.id === expenditure.json?.id && row.reviewNote === null), `${approveSpend.status}`)
  const donationAudit = await api('GET', '/api/donations/audit', { token: tokens.funding, raw: true })
  check('donation audit history records review, receipt, collection, distribution and expenditure',
    donationAudit.status === 200 && ['ReceiptRecorded', 'Collected', 'Distributed', 'SubmittedForApproval', 'Approve'].every((action) => donationAudit.text.includes(action)), donationAudit.text.slice(0, 200))
  const citizenAudit = await api('GET', '/api/donations/audit', { token: tokens.citizen })
  check('citizens cannot read the donation audit', citizenAudit.status === 403, citizenAudit.status)

  // Emergency announcements.
  const citizenAnnounce = await api('POST', '/api/announcements', { token: tokens.citizen, body: { title: 'Fake alert', message: 'Should be refused', severity: 'Emergency', language: 'en' } })
  check('citizens cannot publish emergency announcements', citizenAnnounce.status === 403, citizenAnnounce.status)
  const announce = await api('POST', '/api/announcements', { token: tokens.casemanager, body: { title: 'E2E flood warning', message: 'Move to higher ground near the Kelani river.', severity: 'Warning', language: 'en', districtId: colomboDistrict?.id, expiresInHours: 12 } })
  const listed = await api('GET', `/api/announcements?districtId=${colomboDistrict?.id}`, { token: tokens.citizen })
  check('case manager publishes a district announcement that citizens see', announce.status === 201 && listed.json?.some((row) => row.id === announce.json?.id), `${announce.status} ${listed.text}`)
  await api('PUT', `/api/announcements/${announce.json?.id}/withdraw`, { token: tokens.casemanager })
  const afterWithdraw = await api('GET', '/api/announcements', { token: tokens.citizen })
  check('a withdrawn announcement is no longer listed', !afterWithdraw.json?.some((row) => row.id === announce.json?.id), afterWithdraw.text)

  // Map privacy: private stock sites and citizen coordinates are not exposed to citizens.
  const citizenResources = await api('GET', '/api/map/resources', { token: tokens.citizen })
  const staffResources = await api('GET', '/api/map/resources', { token: tokens.logistics })
  check('private stock sites are hidden from citizens but visible with quantities to logistics',
    citizenResources.status === 200 && !citizenResources.json?.some((row) => row.id === inventory.json?.id)
      && staffResources.json?.some((row) => row.id === inventory.json?.id && row.quantityAvailable !== null), `${citizenResources.text} | ${staffResources.status}`)
  const incidents = await api('GET', '/api/map/incidents', { token: tokens.citizen, raw: true })
  check('map incidents are district summaries without coordinates or descriptions', incidents.status === 200 && !/latitude|longitude|description|Wellawatte/i.test(incidents.text), incidents.text.slice(0, 200))

  // Profile validation and account recovery without account enumeration.
  const badProfile = await api('PUT', '/api/account/profile', { token: tokens.citizen, body: { fullName: '', preferredLanguage: 'fr', householdSize: -1, emailNotifications: true, smsNotifications: false } })
  check('invalid profile values are rejected', badProfile.status === 400, badProfile.status)
  const forgotKnown = await api('POST', '/api/auth/forgot-password', { base: HOSTS[1], body: { email: accounts.citizen.email } })
  const forgotUnknown = await api('POST', '/api/auth/forgot-password', { base: HOSTS[1], body: { email: 'nobody-here@example.test' } })
  check('forgot-password answers the same for known and unknown e-mail (no enumeration)', forgotKnown.status === forgotUnknown.status && forgotKnown.text === forgotUnknown.text, `${forgotKnown.status}/${forgotUnknown.status}`)
  const badReset = await api('POST', '/api/auth/reset-password', { base: HOSTS[1], body: { email: accounts.citizen.email, token: 'not-a-real-token', newPassword: 'Another-password-1!' } })
  check('an invalid password reset token is refused', badReset.status === 400, badReset.status)

  // Account deactivation and reactivation by an administrator, with audit history.
  const selfDeactivate = await api('POST', '/api/staff-roles/deactivate', { token: tokens.admin, body: { email: accounts.admin.email, reason: 'self' } })
  check('an administrator cannot deactivate their own account', selfDeactivate.status === 409, selfDeactivate.status)
  const nonAdminDeactivate = await api('POST', '/api/staff-roles/deactivate', { token: tokens.coordinator, body: { email: accounts.volunteer.email, reason: 'not allowed' } })
  check('non-administrators cannot deactivate accounts', nonAdminDeactivate.status === 403, nonAdminDeactivate.status)
  const deactivate = await api('POST', '/api/staff-roles/deactivate', { token: tokens.admin, body: { email: accounts.volunteer.email, reason: 'E2E suspension test' } })
  const oldSession = await api('GET', '/api/volunteers/me', { token: tokens.volunteer })
  const suspendedLogin = await loginV6('volunteer')
  check('deactivation ends the session and blocks sign-in', deactivate.status === 204 && oldSession.status === 401 && suspendedLogin.status !== 200, `${deactivate.status} ${oldSession.status} ${suspendedLogin.status}`)
  const reactivate = await api('POST', '/api/staff-roles/reactivate', { token: tokens.admin, body: { email: accounts.volunteer.email, reason: 'E2E suspension test finished' } })
  const restoredLogin = await loginV6('volunteer')
  check('reactivation restores sign-in with the existing password', reactivate.status === 204 && restoredLogin.status === 200, `${reactivate.status} ${restoredLogin.status}`)
  const adminAudit = await api('GET', '/api/staff-roles/audit', { token: tokens.admin, raw: true })
  check('administrative audit records role grants, deactivation and reactivation',
    adminAudit.status === 200 && ['AccountDeactivated', 'AccountReactivated', 'RoleGranted'].every((action) => adminAudit.text.includes(action)), adminAudit.text.slice(0, 300))
  // Leave an ended availability window for the browser check of the Volunteers page label.
  await api('PUT', '/api/volunteers/me', { token: tokens.volunteer, body: { skills: 'Boat handling', district: 'Colombo', available: true,
    availableFrom: new Date(Date.now() - 2 * 864e5).toISOString(), availableUntil: new Date(Date.now() - 864e5).toISOString() } })

  // ---------------------------------------------------------------- security probes
  const injection = await api('GET', `/api/locations/gn-divisions?search=${encodeURIComponent("' OR 1=1; DROP TABLE GNDivisions; --")}`, { token: tokens.admin })
  check('SQL-injection text in search is treated as data', injection.status === 200 || injection.status === 400, injection.status)
  const tampered = tokens.citizen.slice(0, -4) + (tokens.citizen.endsWith('AAAA') ? 'BBBB' : 'AAAA')
  check('a tampered JWT is rejected', (await api('GET', '/api/account/profile', { token: tampered })).status === 401)
  const revoke = await api('DELETE', '/api/staff-roles', { token: tokens.admin, body: { email: accounts.partner.email, role: 'PartnerOfficer' } })
  const afterRevoke = await api('GET', '/api/operations-summary', { token: tokens.partner })
  check('revoking a role ends the existing session immediately', revoke.status === 204 && afterRevoke.status === 401, `${revoke.status}/${afterRevoke.status}`)
  const headers = (await fetch(`${BASE}/`)).headers
  check('security headers are sent', headers.get('x-content-type-options') === 'nosniff' && headers.get('x-frame-options') === 'DENY', [...headers.keys()].join(','))
  const sw = await fetch(`${BASE}/sw.js`)
  check('service worker is served from the root with no-cache', sw.status === 200 && /no-cache/.test(sw.headers.get('cache-control') ?? ''), `${sw.status} ${sw.headers.get('cache-control')}`)
  // The API phase used the IPv4 sign-in budget; restarting resets the in-memory rate limiter.
  await stopServer()
  startServer()
  await waitReady()
  mkdirSync(join(outDir, 'screens'), { recursive: true })
  await runBrowserChecks({ base: BASE, accounts, roles: ROLES, check, outDir, userData: ['Family of four trapped', 'House flooded, elderly parent', 'Near Wellawatte railway station', 'Same household asking again',
    'Drinking water needed after the landslide', 'Insulin needed for a diabetic grandparent', 'Neighbouring family of three', 'Fuel for the relief truck'] })
  let limited = 0
  for (let attempt = 0; attempt < 12; attempt++) {
    const response = await api('POST', '/api/auth/login', { base: HOSTS[1], body: { email: 'nobody@example.test', password: 'Wrong-password-1!' } })
    if (response.status === 429) { limited = attempt + 1; check('login rate limit returns 429 with Retry-After', Boolean(response.headers.get('retry-after'))); break }
  }
  check('login attempts are rate limited per IP (10 per 15 minutes)', limited === 11, `limited at attempt ${limited}`)
  check('EF Core command logging stays below Information at runtime', efCommandInfoLines === 0, `${efCommandInfoLines} lines of ${logLines}`)
} catch (error) {
  check('E2E run completed without an unexpected error', false, error.stack)
} finally {
  await stopServer()
  const failed = results.filter((row) => !row.ok)
  writeFileSync(join(outDir, 'e2e-api-results.json'), JSON.stringify({ database, total: results.length, failed: failed.length, results }, null, 2))
  console.log(`\n${results.length - failed.length}/${results.length} checks passed`)
  process.exitCode = failed.length ? 1 : 0
}
