const demoRoute = '/triage-demo-api/requests'
const caseId = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i

export const demoScenarios = Object.freeze([
  Object.freeze({
    id: 'rescue',
    title: 'People trapped by floodwater',
    category: 'Rescue',
    location: 'Simulation · Riverside',
    description: 'Rising water has trapped people in a building in this training scenario.',
    people: 24,
  }),
  Object.freeze({
    id: 'water',
    title: 'Shortage of drinking water',
    category: 'Water',
    location: 'Simulation · Dry Zone',
    description: 'A training scenario reports no drinking water at a simulated community centre.',
    people: 60,
  }),
  Object.freeze({
    id: 'shelter',
    title: 'Advance shelter planning',
    category: 'Shelter',
    location: 'Simulation · Hill Country',
    description: 'In this exercise, a small group is planning where to stay ahead of heavy rain.',
    people: 8,
  }),
])

export const reviewActions = Object.freeze(['Approve', 'Override', 'Reject', 'Defer'])
export const priorities = Object.freeze(['Low', 'Medium', 'High', 'Critical'])
export const reviewReasons = Object.freeze({
  Approve: Object.freeze(['The recommended priority fits the training scenario.']),
  Override: Object.freeze([
    'An exercise update changed the urgency.',
    'The simulated impact calls for a different priority.',
  ]),
  Reject: Object.freeze([
    'The scenario does not support the proposed priority.',
    'The exercise submission duplicates another simulated report.',
  ]),
  Defer: Object.freeze(['More simulated information is needed before a final decision.']),
})

function isDemoCase(record) {
  return typeof record?.id === 'string' && caseId.test(record.id) &&
    demoScenarios.some(({ category, location, description, people }) =>
      record.category === category && record.location === location &&
      record.description === description && record.people === people) &&
    priorities.includes(record.recommendation?.priority) &&
    Number.isFinite(record.recommendation.score) &&
    typeof record.recommendation.confidence === 'string' &&
    Array.isArray(record.recommendation.reasons) &&
    Array.isArray(record.reviews)
}

export function isFinalReview(action) {
  return action === 'Approve' || action === 'Override' || action === 'Reject'
}

async function demoRequest(path, { payload, signal } = {}) {
  let response
  try {
    response = await fetch(demoRoute + path, {
      method: payload ? 'POST' : 'GET',
      credentials: 'omit',
      cache: 'no-store',
      redirect: 'error',
      signal,
      ...(payload && {
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload),
      }),
    })
  } catch (error) {
    if (error.name === 'AbortError') throw error
    throw new Error('Could not connect to the local triage demo.', { cause: error })
  }
  if (response.status === 409) throw new Error('A final decision already exists. Refresh the cases to see it.')
  if (response.status === 404) throw new Error('Demo endpoint or case unavailable. Check that the local demo is running, then refresh.')
  if (!response.ok) throw new Error('The demo service returned HTTP ' + response.status + '.')

  try {
    return await response.json()
  } catch {
    throw new Error('The local triage demo returned an unexpected response.')
  }
}

function checkedCase(record) {
  if (!isDemoCase(record)) throw new Error('The demo service returned an unexpected case. Refresh to check if it was saved.')
  return record
}

export async function listDemoCases(signal) {
  const records = await demoRequest('', { signal })
  if (!Array.isArray(records)) throw new Error('The demo service returned an unexpected case list.')
  return records.filter(isDemoCase)
}

export async function createDemoCase(id) {
  const scenario = demoScenarios.find((candidate) => candidate.id === id)
  if (!scenario) throw new Error('Choose one of the built-in training scenarios.')
  const { category, location, description, people } = scenario
  return checkedCase(await demoRequest('', { payload: { category, location, description, people } }))
}

export async function reviewDemoCase(id, { action, priority, note }) {
  if (typeof id !== 'string' || !caseId.test(id) || !reviewActions.includes(action)) {
    throw new Error('Choose a valid demo case and review action.')
  }
  if (action === 'Override' && !priorities.includes(priority)) {
    throw new Error('Choose a replacement priority.')
  }
  if ((note && !reviewReasons[action].includes(note)) ||
    (!note && (action === 'Override' || action === 'Reject'))) {
    throw new Error('Choose one of the provided reasons.')
  }
  return checkedCase(await demoRequest('/' + id + '/review', {
    payload: { action, priority: action === 'Override' ? priority : null, note },
  }))
}
