import test from 'node:test'
import assert from 'node:assert/strict'
import boundaries from '../src/assets/sri-lanka-districts.json' with { type: 'json' }
import { buildDistrictShapes, districts, estimateDistanceKm, filterDistricts, provinces } from '../src/locationDirectory.js'

test('every district in the nine-province directory has one map boundary', () => {
  assert.equal(provinces.length, 9)
  assert.equal(districts.length, 25)
  assert.equal(boundaries.features.length, 25)

  const shapes = buildDistrictShapes(boundaries.features)
  assert.deepEqual([...shapes.keys()].sort(), districts.map(({ code }) => code).sort())
  for (const { path, streetMapUrl, zoomViewBox, centroid } of shapes.values()) {
    assert.match(path, /^M\d/)
    assert.doesNotMatch(path, /NaN/)
    const url = new URL(streetMapUrl)
    assert.equal(url.origin, 'https://www.openstreetmap.org')
    const [zoom, latitude, longitude] = url.hash.slice('#map='.length).split('/').map(Number)
    assert.equal(zoom, 9)
    assert.ok(latitude > 5.9 && latitude < 9.9)
    assert.ok(longitude > 79.4 && longitude < 82)
    assert.ok(centroid[0] > 79.4 && centroid[0] < 82)
    assert.ok(centroid[1] > 5.8 && centroid[1] < 10.1)
    const [left, top, width, height] = zoomViewBox.split(' ').map(Number)
    assert.ok(left >= 0 && top >= 0 && width > 0 && height > 0)
  }
})

test('distance estimates are symmetric, zero for the same point, and report kilometres', () => {
  const colombo = [79.8612, 6.9271]
  const kandy = [80.6337, 7.2906]
  const distance = estimateDistanceKm(colombo, kandy)
  assert.ok(distance > 90 && distance < 100)
  assert.equal(estimateDistanceKm(colombo, colombo), 0)
  assert.equal(estimateDistanceKm(colombo, kandy), estimateDistanceKm(kandy, colombo))
})

test('search accepts district names, province names, alternate spelling, and codes', () => {
  assert.deepEqual(filterDistricts('  mOnArAgAlA  ', '').map(({ code }) => code), ['LK-82'])
  assert.deepEqual(filterDistricts('North-Western', '').map(({ code }) => code), ['LK-61', 'LK-62'])
  assert.deepEqual(filterDistricts('lk-11', '').map(({ code }) => code), ['LK-11'])
  assert.deepEqual(filterDistricts('Colombo', 'Northern'), [])
  assert.equal(filterDistricts('', 'Northern').length, 5)
})
