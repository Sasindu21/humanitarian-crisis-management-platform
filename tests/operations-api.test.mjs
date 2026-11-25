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

// Notifications are delivered asynchronously by the outbox dispatcher. New events wake it
// immediately, so a short pause lets pending notices settle before they are compared.
const settleNotifications = () => new Promise((resolve) => setTimeout(resolve, 750))

async function waitForNotices(token, predicate) {
  for (let attempt = 0; attempt < 20; attempt++) {
    const notices = await api('/notifications', 200, { token })
    if (predicate(notices)) return notices
    await settleNotifications()
  }
  return api('/notifications', 200, { token })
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
  const similar = await createRequest('Water', 'Rising water and no drinking water reported!', '5.00', 'litres')
  const distinct = await createRequest('Water', 'School kitchen needs water for cooking.', '5.00', 'litres')
  const duplicatePath = (id) => `/triage/${id}/possible-duplicates`
  await api(duplicatePath(similar.id), 403, as(requester))
  assert.deepEqual((await api(duplicatePath(similar.id), 200, as(coordinator))).map((row) => row.id), [water.id])
  assert.deepEqual(await api(duplicatePath(distinct.id), 200, as(coordinator)), [])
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
  assert.equal(assessment.method, 'rules-v3-i18n')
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

  const approveShelterRequest = async (quantity) => {
    const request = await createRequest('Shelter', 'Shelter quantity validation exercise.', quantity, 'people')
    const assessment = await api(`/triage/${request.id}`, 201, as(coordinator, 'POST'))
    await api(`/triage/${assessment.id}/reviews`, 200, as(coordinator, 'POST', { action: 'Approve' }))
    return request
  }
  const roomyShelters = await Promise.all(['A', 'B'].map((label) =>
    api('/shelters', 201, as(coordinator, 'POST', {
      ...shelterInput, name: `Quantity shelter ${label} ${fixture}`, capacity: 10,
    }))))
  const roomyPaths = roomyShelters.map((row) => `/shelters/${row.id}/placements`)
  const shelterState = async () => {
    await settleNotifications()
    const [directory, first, second, notices] = await Promise.all([
      api('/shelters', 200, as(requester)),
      ...roomyPaths.map((path) => api(path, 200, as(coordinator))),
      api('/notifications', 200, as(requester)),
    ])
    return {
      occupancy: roomyShelters.map((shelter) => directory.find((row) => row.id === shelter.id).occupied),
      placements: [first, second], notices,
    }
  }
  const place = (index, people, request = shelterCase) => api(roomyPaths[index], 201,
    as(coordinator, 'POST', { emergencyRequestId: request.id, people }))
  const rejectQuantity = async (index, people, request = shelterCase) => {
    const before = await shelterState()
    const conflict = await api(roomyPaths[index], 409,
      as(coordinator, 'POST', { emergencyRequestId: request.id, people }))
    assert.match(conflict.message, /quantity.*(request|required)|request.*quantity/i)
    assert.deepEqual(await shelterState(), before, 'A rejected placement must not change occupancy, placements, or notices.')
  }
  const release = (index, placement) => api(`${roomyPaths[index]}/${placement.id}/release`, 204,
    as(coordinator, 'PUT'))

  await rejectQuantity(0, 5) // Ample shelter capacity, but the individual placement exceeds the request.
  const first = await place(0, 2)
  await rejectQuantity(0, 3) // Repeated placements in the same shelter share the request limit.
  await rejectQuantity(1, 3) // Placements in other shelters also count toward that limit.
  const second = await place(1, 2) // Exactly the requested total is allowed.
  await rejectQuantity(0, 1)
  const independentCase = await approveShelterRequest(2)
  await place(0, 2, independentCase) // A different request has its own limit.
  await release(0, first)
  const afterRelease = await shelterState()
  await release(0, first)
  assert.deepEqual(await shelterState(), afterRelease, 'Repeated release must remain idempotent.')
  const replacement = await place(0, 2) // Released people no longer count toward the request total.
  await release(0, replacement)
  await release(1, second)

  const beforeConcurrent = await shelterState()
  const acrossShelters = await Promise.all(roomyPaths.map((path) =>
    raw(path, as(coordinator, 'POST', { emergencyRequestId: shelterCase.id, people: 3 }))))
  assert.deepEqual(acrossShelters.map((response) => response.status).sort(), [201, 409])
  assert.match((await acrossShelters.find((response) => !response.ok).json()).message,
    /quantity.*(request|required)|request.*quantity/i)
  const afterConcurrent = await shelterState()
  const expectedNoticeCount = beforeConcurrent.notices.length + 1
  afterConcurrent.notices = await waitForNotices(requester, (notices) =>
    notices.length >= expectedNoticeCount && notices.some((notice) =>
      notice.emergencyRequestId === shelterCase.id &&
      notice.message.includes('shelter placement for 3 people')))
  assert.equal(afterConcurrent.placements.flat()
    .filter((row) => row.emergencyRequestId === shelterCase.id && row.releasedAt === null)
    .reduce((total, row) => total + row.people, 0), 3)
  assert.equal(afterConcurrent.occupancy.reduce((total, people) => total + people, 0),
    beforeConcurrent.occupancy.reduce((total, people) => total + people, 0) + 3)
  assert.equal(afterConcurrent.notices.length, expectedNoticeCount)

  const fractionalCase = await approveShelterRequest('2.50')
  await rejectQuantity(0, 3, fractionalCase)
  await place(0, 2, fractionalCase)
  await rejectQuantity(1, 1, fractionalCase)
  const capacityCase = await approveShelterRequest(20)
  const beforeCapacity = await shelterState()
  const capacityConflict = await api(roomyPaths[0], 409,
    as(coordinator, 'POST', { emergencyRequestId: capacityCase.id, people: 11 }))
  assert.match(capacityConflict.message, /space|capacity/i)
  assert.deepEqual(await shelterState(), beforeCapacity)

  await api('/volunteers/me', 204, as(other, 'PUT', { district: 'Colombo', skills: 'First aid', available: true }))
  const volunteer = (await api('/volunteers/me', 200, as(other))).profile
  const assignments = `/volunteers/${volunteer.id}/assignments`
  const assignmentInput = { emergencyRequestId: shelterCase.id, task: 'Confirm supplies at the exercise shelter', scheduledStart: new Date(Date.now() + 60 * 60 * 1000).toISOString(), scheduledEnd: new Date(Date.now() + 2 * 60 * 60 * 1000).toISOString() }
  await api(assignments, 409, as(coordinator, 'POST', assignmentInput))
  await api(`/volunteers/${volunteer.id}/verification`, 204, as(coordinator, 'PUT'))
  const assignment = await api(assignments, 201, as(coordinator, 'POST', assignmentInput))
  await api(`/volunteers/assignments/${assignment.id}/complete`, 404, as(requester, 'PUT'))
  await api(`/volunteers/assignments/${assignment.id}/complete`, 409, as(other, 'PUT'))

  const accepted = await api(`/volunteers/assignments/${assignment.id}/status`, 200, as(other, 'PUT', { action: 'Accept' }))
  assert.equal(accepted.status, 'Accepted')

  const started = await api(`/volunteers/assignments/${assignment.id}/status`, 200, as(other, 'PUT', { action: 'Start' }))
  assert.equal(started.status, 'InProgress')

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

  const notices = await waitForNotices(requester, (rows) =>
    rows.some((row) => row.message.includes('delivered')) && rows.some((row) => row.message.includes('shelter placement')))
  assert.ok(notices.some((row) => row.message.includes('delivered')))
  assert.ok(notices.some((row) => row.message.includes('shelter placement')))
  await api(`/notifications/${notices[0].id}/read`, 404, as(other, 'PUT'))
  await api(`/notifications/${notices[0].id}/read`, 204, as(requester, 'PUT'))
  assert.ok((await api('/notifications', 200, as(requester))).find((row) => row.id === notices[0].id).readAt)
})
