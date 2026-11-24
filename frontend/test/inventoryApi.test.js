import assert from 'node:assert/strict'
import test from 'node:test'
import { buildInventoryPayload, deleteInventory, listInventories, listResourceTypes, saveInventory } from '../src/inventoryApi.js'

const form = {
  resourceTypeId: '17',
  quantityAvailable: '12.25',
  storageLocation: '  District store  ',
  gnDivisionId: '',
}

test('inventory payload preserves decimal precision and accepts a blank GN division', () => {
  assert.deepEqual(buildInventoryPayload(form), {
    resourceTypeId: 17,
    quantityAvailable: '12.25',
    storageLocation: 'District store',
    gnDivisionId: null,
    latitude: null,
    longitude: null,
    isPublicLocation: false,
  })

  const exactStock = buildInventoryPayload({ ...form, quantityAvailable: '9999999999999999.99', gnDivisionId: '62' })
  assert.equal(exactStock.quantityAvailable, '9999999999999999.99')
  assert.equal(exactStock.gnDivisionId, 62)
  assert.equal(buildInventoryPayload({ ...form, quantityAvailable: '0' }).quantityAvailable, '0')
  assert.deepEqual(buildInventoryPayload({ ...form, latitude: '7.2', longitude: '80.1', isPublicLocation: true }), {
    resourceTypeId: 17,
    quantityAvailable: '12.25',
    storageLocation: 'District store',
    gnDivisionId: null,
    latitude: 7.2,
    longitude: 80.1,
    isPublicLocation: true,
  })
})

test('inventory payload rejects values outside the API contract', () => {
  for (const quantityAvailable of ['', '-0.01', '1.234', '10000000000000000', 'Infinity']) {
    assert.throws(() => buildInventoryPayload({ ...form, quantityAvailable }), /enter a quantity/i)
  }
  assert.throws(() => buildInventoryPayload({ ...form, resourceTypeId: '' }), /resource type/i)
  assert.throws(() => buildInventoryPayload({ ...form, gnDivisionId: '2147483648' }), /GN division/i)
  assert.throws(() => buildInventoryPayload({ ...form, storageLocation: '   ' }), /storage location/i)
  assert.throws(() => buildInventoryPayload({ ...form, latitude: '7.2' }), /both valid sri lanka coordinates/i)
  assert.throws(() => buildInventoryPayload({ ...form, isPublicLocation: true }), /public map coordinates/i)
})

function stubSession(t) {
  const original = Object.getOwnPropertyDescriptor(globalThis, 'sessionStorage')
  const claims = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 120 }))
  const accessToken = `header.${claims}.signature`
  const session = JSON.stringify({ accessToken, user: { roles: ['Coordinator'] } })

  Object.defineProperty(globalThis, 'sessionStorage', { configurable: true, value: { getItem: () => session } })
  t.after(() => {
    if (original) Object.defineProperty(globalThis, 'sessionStorage', original)
    else delete globalThis.sessionStorage
  })

  return accessToken
}

test('inventory uses the verified read and mutation paths with the existing bearer session', async (t) => {
  const token = stubSession(t)
  const fetch = t.mock.method(globalThis, 'fetch', async (path, options) => {
    if (options.method === 'POST') return Response.json({ id: 1 }, { status: 201 })
    if (options.method === 'PUT') return Response.json({ id: 1 })
    if (path === '/api/resource-inventories') {
      return new Response('[{"id":1,"quantityAvailable":9999999999999999.99}]')
    }
    if (path === '/api/resource-types') return Response.json([{ id: 17, nameEnglish: 'Water' }])
    return new Response(null, { status: 204 })
  })

  assert.deepEqual(await listInventories(), [{ id: 1, quantityAvailable: '9999999999999999.99' }])
  assert.deepEqual(await listResourceTypes(), [{ id: 17, nameEnglish: 'Water' }])
  await saveInventory(form)
  await saveInventory(form, 1)
  await deleteInventory(1)

  assert.deepEqual(fetch.mock.calls.map(({ arguments: [path, options] }) => [path, options.method]), [
    ['/api/resource-inventories', undefined],
    ['/api/resource-types', undefined],
    ['/api/resource-inventories', 'POST'],
    ['/api/resource-inventories/1', 'PUT'],
    ['/api/resource-inventories/1', 'DELETE'],
  ])
  assert.equal(fetch.mock.calls[2].arguments[1].headers.get('Authorization'), `Bearer ${token}`)
  assert.deepEqual(JSON.parse(fetch.mock.calls[2].arguments[1].body), buildInventoryPayload(form))
})

test('inventory distinguishes an unavailable endpoint from an empty list and shows server conflicts', async (t) => {
  stubSession(t)
  const fetch = t.mock.method(globalThis, 'fetch', async () => new Response(null, { status: 404 }))
  await assert.rejects(listInventories(), /endpoint is unavailable/i)

  fetch.mock.mockImplementation(async () => Response.json({ message: 'Inventory has linked resource allocations.' }, { status: 409 }))
  await assert.rejects(deleteInventory(1), /linked resource allocations/i)

  fetch.mock.mockImplementation(async () => new Response('<html>Frontend fallback</html>'))
  await assert.rejects(listInventories(), /unexpected response/i)
  await assert.rejects(saveInventory(form, 1), /unexpected save response/i)
  await assert.rejects(deleteInventory(1), /unexpected delete response/i)
})
