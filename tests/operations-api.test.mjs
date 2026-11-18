import assert from 'node:assert/strict'
import { randomBytes, randomUUID } from 'node:crypto'
import { test } from 'node:test'

const base = process.env.OPERATIONS_TEST_URL
const adminEmail = process.env.OPERATIONS_TEST_ADMIN_EMAIL
const adminPassword = process.env.OPERATIONS_TEST_ADMIN_PASSWORD
const fixture = randomUUID().slice(0, 8)
const password = `Aa7!${randomBytes(16).toString('hex')}`

function testServer() {
  assert.ok(base && adminEmail && adminPassword, 'Set the test URL and administrator credentials for an isolated database.')
  assert.ok(['127.0.0.1', 'localhost', '[::1]'].includes(new URL(base).hostname), 'The integration test writes synthetic data to a loopback API.')
}

async function raw(path, { method = 'GET', token, body } = {}) {
  return fetch(new URL('/api' + path, base), {
    method,
    headers: {
      ...(token ? { Authorization: 'Bearer ' + token } : {}),
      ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}),
    },
    body: body === undefined ? undefined : JSON.stringify(body),
    signal: AbortSignal.timeout(15_000),
  })
}

async function api(path, status, options) {
  const response = await raw(path, options)
  const text = await response.text()
  assert.equal(response.status, status, `${options?.method ?? 'GET'} ${path} returned ${response.status}: ${text.slice(0, 250)}`)
  return text ? JSON.parse(text) : null
}

async function signIn(email, credentials = password) {
  return api('/auth/login', 200, { method: 'POST', body: { email, password: credentials } })
}

async function createAccount(label) {
  const email = `${label}-${fixture}@example.invalid`
  await api('/auth/register', 201, { method: 'POST', body: { fullName: `QA ${label}`, email, password } })
  return email
}

function as(token, method = 'GET', body) {
  return { token, method, body }
}

test('SQL-backed coordination, review, allocation, shelters, volunteering, donations, and account boundaries', async () => {
  testServer()
  const admin = await signIn(adminEmail, adminPassword)
  assert.ok(admin.user.roles.includes('Admin'))
  const requesterEmail = await createAccount('requester')
  const otherEmail = await createAccount('other')
  const coordinatorEmail = await createAccount('coordinator')
  const requester = (await signIn(requesterEmail)).accessToken
  const other = (await signIn(otherEmail)).accessToken

  await api('/staff-roles', 403, as(requester, 'POST', { email: coordinatorEmail, role: 'Coordinator' }))
  await api('/staff-roles', 204, as(admin.accessToken, 'POST', { email: coordinatorEmail, role: 'Coordinator' }))
  const coordinator = (await signIn(coordinatorEmail)).accessToken
  await api('/resource-inventories', 401)
  await api('/resource-inventories', 403, as(requester))

  const incident = await api('/crisis-reports', 201, as(requester, 'POST', {
    title: `Synthetic flood ${fixture}`, description: 'Exercise data for the SQL-backed workflow.',
    location: 'Colombo', crisisType: 'Flood', severity: 'High', affectedPeople: 24,
  }))
  await api(`/crisis-reports/${incident.id}`, 403, as(requester, 'DELETE'))
  const createRequest = (requestType, description, quantityRequested, unitOfMeasure) =>
    api('/emergency-requests', 201, as(requester, 'POST', {
      crisisReportId: incident.id, requestType, description, quantityRequested, unitOfMeasure, priority: 'Medium',
    }))

  const water = await createRequest('Water', 'Rising water and no drinking water reported.', '5.00', 'litres')
  const own = await api('/emergency-requests/mine', 200, as(requester))
  assert.equal(own[0].id, water.id)
  assert.deepEqual(await api('/emergency-requests', 200, as(other)), [])
  await api(`/emergency-requests/${water.id}`, 404, as(other))
  await api(`/triage/${water.id}`, 403, as(requester, 'POST'))
  await api('/resource-allocations', 409, as(coordinator, 'POST', {
    emergencyRequestId: water.id, resourceInventoryId: 1, quantity: 1,
  }))

  const assessment = await api(`/triage/${water.id}`, 201, as(coordinator, 'POST'))
  assert.equal(assessment.state, 'Pending')
  assert.equal(assessment.method, 'rules-v2')
  assert.ok(assessment.reasons.length > 1)
  assert.equal((await api(`/emergency-requests/${water.id}`, 200, as(requester))).status, 'Pending')
  await api(`/triage/${water.id}`, 409, as(coordinator, 'POST'))

  const reviews = `/triage/${assessment.id}/reviews`
  await api(reviews, 400, as(coordinator, 'POST', { action: 'Override' }))
  await api(reviews, 200, as(coordinator, 'POST', { action: 'Defer', note: 'Confirm stock.' }))
  const decisions = await Promise.all([
    raw(reviews, as(coordinator, 'POST', { action: 'Override', priority: 'High', note: 'Verified impact.' })),
    raw(reviews, as(coordinator, 'POST', { action: 'Override', priority: 'High', note: 'Verified impact.' })),
  ])
  assert.deepEqual(decisions.map((response) => response.status).sort(), [200, 409])
  const audit = await decisions.find((response) => response.ok).json()
  assert.equal(audit.priority, assessment.priority)
  assert.equal(audit.confidence, assessment.confidence)
  assert.deepEqual(audit.reviews.map((review) => review.action), ['Defer', 'Override'])
  assert.ok(audit.reviews[1].actorId && audit.reviews[1].reviewedAt)
  assert.equal((await api(`/emergency-requests/${water.id}`, 200, as(requester))).status, 'Approved')

  const resourceType = await api('/resource-types', 201, as(coordinator, 'POST', {
    code: `QA-${fixture}`, nameEnglish: 'Test water', nameSinhala: 'Test water',
    nameTamil: 'Test water', unitOfMeasure: 'litres', isActive: true,
  }))
  const inventory = await api('/resource-inventories', 201, as(coordinator, 'POST', {
    resourceTypeId: resourceType.id, storageLocation: 'Synthetic depot', quantityAvailable: '12.25',
  }))
  const allocate = (quantity, status) => api('/resource-allocations', status, as(coordinator, 'POST', {
    emergencyRequestId: water.id, resourceInventoryId: inventory.id, quantity,
  }))
  await allocate('6.00', 409)
  const allocation = await allocate('5.00', 201)
  await api(`/resource-inventories/${inventory.id}`, 409, as(coordinator, 'PUT', {
    resourceTypeId: resourceType.id, storageLocation: 'Synthetic depot', quantityAvailable: '12.25',
    expectedLastUpdatedAt: inventory.lastUpdatedAt,
  }))
  assert.equal((await api(`/resource-inventories/${inventory.id}`, 200, as(coordinator))).quantityAvailable, 7.25)
  await api(`/resource-allocations/${allocation.id}/status`, 409, as(coordinator, 'PUT', { status: 'Delivered' }))
  await api(`/resource-allocations/${allocation.id}/status`, 204, as(coordinator, 'PUT', { status: 'Dispatched' }))
  await api(`/resource-allocations/${allocation.id}/status`, 204, as(coordinator, 'PUT', { status: 'Delivered' }))
  assert.equal((await api(`/emergency-requests/${water.id}`, 200, as(requester))).status, 'Fulfilled')

  const shelterCase = await createRequest('Shelter', 'A group is without shelter.', 4, 'people')
  const shelterAssessment = await api(`/triage/${shelterCase.id}`, 201, as(coordinator, 'POST'))
  await api(`/triage/${shelterAssessment.id}/reviews`, 200, as(coordinator, 'POST', { action: 'Approve' }))
  const shelterInput = {
    name: `Synthetic shelter ${fixture}`, district: 'Colombo', address: 'Exercise location',
    accessibility: 'Step-free entry', capacity: 4, latitude: 6.91, longitude: 79.86,
  }
  await api('/shelters', 403, as(requester, 'POST', shelterInput))
  await api('/shelters', 400, as(coordinator, 'POST', { ...shelterInput, longitude: null }))
  const shelter = await api('/shelters', 201, as(coordinator, 'POST', shelterInput))
  const placements = `/shelters/${shelter.id}/placements`
  const placementResults = await Promise.all([
    raw(placements, as(coordinator, 'POST', { emergencyRequestId: shelterCase.id, people: 3 })),
    raw(placements, as(coordinator, 'POST', { emergencyRequestId: shelterCase.id, people: 3 })),
  ])
  assert.deepEqual(placementResults.map((response) => response.status).sort(), [201, 409])
  const placement = await placementResults.find((response) => response.ok).json()
  await api(`/shelters/${shelter.id}`, 409, as(coordinator, 'PUT', { ...shelterInput, capacity: 2 }))
  await api(`${placements}/${placement.id}/release`, 204, as(coordinator, 'PUT'))
  await api(`${placements}/${placement.id}/release`, 204, as(coordinator, 'PUT'))
  assert.equal((await api('/shelters', 200, as(requester))).find((row) => row.id === shelter.id).occupied, 0)

  await api('/volunteers/me', 204, as(other, 'PUT', { district: 'Colombo', skills: 'First aid', available: true }))
  const volunteer = (await api('/volunteers/me', 200, as(other))).profile
  const assignments = `/volunteers/${volunteer.id}/assignments`
  const assignmentInput = { emergencyRequestId: shelterCase.id, task: 'Confirm supplies at the exercise shelter' }
  await api(assignments, 409, as(coordinator, 'POST', assignmentInput))
  await api(`/volunteers/${volunteer.id}/verification`, 204, as(coordinator, 'PUT'))
  const assignment = await api(assignments, 201, as(coordinator, 'POST', assignmentInput))
  await api(`/volunteers/assignments/${assignment.id}/complete`, 404, as(requester, 'PUT'))
  await api(`/volunteers/assignments/${assignment.id}/complete`, 204, as(other, 'PUT'))
  assert.ok((await api('/volunteers/me', 200, as(other))).assignments[0].completedAt)

  const organization = await api('/organizations', 201, as(coordinator, 'POST', {
    name: `Synthetic relief organization ${fixture}`, district: 'Colombo', publicWebsite: 'https://example.org/',
  }))
  const donations = `/organizations/${organization.id}/donations`
  await api(donations, 201, as(coordinator, 'POST', {
    donorName: 'Synthetic donor', campaign: 'Flood exercise', kind: 'Monetary', description: 'Received cash',
    quantity: '1000.25', unit: 'LKR', emergencyRequestId: water.id,
  }))
  await api(donations, 403, as(requester))
  const summary = await api(`${donations}/summary`, 200, as(requester))
  assert.equal(summary[0].entries, 1)
  assert.ok(!Object.hasOwn(summary[0], 'donorName'))

  const notices = await api('/notifications', 200, as(requester))
  assert.ok(notices.some((row) => row.message.includes('delivered')))
  assert.ok(notices.some((row) => row.message.includes('shelter placement')))
  await api(`/notifications/${notices[0].id}/read`, 404, as(other, 'PUT'))
  await api(`/notifications/${notices[0].id}/read`, 204, as(requester, 'PUT'))
  assert.ok((await api('/notifications', 200, as(requester))).find((row) => row.id === notices[0].id).readAt)
})
