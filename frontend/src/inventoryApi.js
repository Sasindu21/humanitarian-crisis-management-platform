import { authenticatedFetch } from './authApi.js'

const INVENTORIES = '/api/resource-inventories'
const RESOURCE_TYPES = '/api/resource-types'
const MAX_ID = 2_147_483_647

async function inventoryRequest(url, options, label) {
  const response = await authenticatedFetch(url, options).catch((error) => {
    if (error.name === 'AbortError') throw error
    throw new Error(`Could not reach the ${label} API.`)
  })

  if (!response.ok) {
    const body = await response.json().catch(() => null)
    const validation = body?.errors && Object.values(body.errors).flat().join(' ')
    const fallback = response.status === 404 && !options?.method
      ? `The ${label} endpoint is unavailable on the connected backend.`
      : `The ${label} request failed (HTTP ${response.status}).`
    throw new Error(validation || body?.message || (response.status === 404 ? fallback : body?.title) || fallback)
  }

  return response
}

async function readList(url, label, signal) {
  const response = await inventoryRequest(url, { signal }, label)
  const list = await response.text().then((body) => JSON.parse(body, (key, value, context) => {
    // Keep database decimal digits intact when loading an inventory for editing.
    return key === 'quantityAvailable' && typeof value === 'number' && context?.source ? context.source : value
  })).catch(() => null)
  if (!Array.isArray(list)) throw new Error(`The ${label} API returned an unexpected response.`)
  return list
}

export function listInventories(signal) {
  return readList(INVENTORIES, 'resource inventory', signal)
}

export function listResourceTypes(signal) {
  return readList(RESOURCE_TYPES, 'resource types', signal)
}

export function buildInventoryPayload(fields) {
  const resourceTypeId = Number(fields.resourceTypeId)
  const quantityAvailable = String(fields.quantityAvailable).trim()
    .replace(/^\./, '0.').replace(/^0+(?=\d)/, '')
  const storageLocation = fields.storageLocation.trim()
  const gnDivisionId = fields.gnDivisionId === '' ? null : Number(fields.gnDivisionId)
  const latitude = fields.latitude === '' || fields.latitude == null ? null : Number(fields.latitude)
  const longitude = fields.longitude === '' || fields.longitude == null ? null : Number(fields.longitude)
  const isPublicLocation = fields.isPublicLocation === true || fields.isPublicLocation === 'true'

  if (!Number.isInteger(resourceTypeId) || resourceTypeId < 1 || resourceTypeId > MAX_ID) {
    throw new Error('Choose an active resource type.')
  }
  if (!/^(?:0|[1-9]\d{0,15})(?:\.\d{1,2})?$/.test(quantityAvailable)) {
    throw new Error('Enter a quantity of zero or more, with up to 16 whole digits and two decimal places.')
  }
  if (!storageLocation || storageLocation.length > 200) {
    throw new Error('Enter a storage location of up to 200 characters.')
  }
  if (gnDivisionId !== null && (!Number.isInteger(gnDivisionId) || gnDivisionId < 1 || gnDivisionId > MAX_ID)) {
    throw new Error('Enter a valid GN division ID or leave that field blank.')
  }
  if ((latitude === null) !== (longitude === null)
    || (latitude !== null && (!Number.isFinite(latitude) || latitude < 5.8 || latitude > 10.1))
    || (longitude !== null && (!Number.isFinite(longitude) || longitude < 79.4 || longitude > 82))) {
    throw new Error('Enter both valid Sri Lanka coordinates or leave both blank.')
  }
  if (isPublicLocation && latitude === null) {
    throw new Error('Enter public map coordinates before marking this collection point as public.')
  }

  // ASP.NET Core's web JSON settings accept quoted decimals without rounding their digits.
  return { resourceTypeId, quantityAvailable, storageLocation, gnDivisionId, latitude, longitude, isPublicLocation }
}

export async function saveInventory(fields, id = null) {
  const isUpdate = id !== null
  const payload = buildInventoryPayload(fields)
  if (isUpdate && fields.lastUpdatedAt) payload.expectedLastUpdatedAt = fields.lastUpdatedAt
  const response = await inventoryRequest(isUpdate ? `${INVENTORIES}/${id}` : INVENTORIES, {
    method: isUpdate ? 'PUT' : 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload),
  }, 'resource inventory')
  if (response.status !== (isUpdate ? 200 : 201) || !response.headers.get('Content-Type')?.includes('application/json')) {
    throw new Error('The inventory API returned an unexpected save response. Refresh to check the record.')
  }
}

export async function deleteInventory(id) {
  const response = await inventoryRequest(`${INVENTORIES}/${id}`, { method: 'DELETE' }, 'resource inventory')
  if (response.status !== 204) {
    throw new Error('The inventory API returned an unexpected delete response. Refresh to check the record.')
  }
}
