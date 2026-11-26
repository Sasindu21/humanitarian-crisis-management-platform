import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { test } from 'node:test'
import { placeLabel, placeLabelByCode, placeName } from '../src/i18n.js'
import { filterDistricts } from '../src/locationDirectory.js'
import { OFFICIAL_PLACE_NAMES } from '../src/officialPlaceNames.js'

const reference = JSON.parse(readFileSync(new URL('../../backend/Data/Reference/lka-province-district-names-dcs-2023.json', import.meta.url), 'utf8'))

test('frontend official names match the cited backend reference for 9 provinces and 25 districts', () => {
  const rows = [...reference.provinces, ...reference.districts]
  assert.equal(reference.provinces.length, 9)
  assert.equal(reference.districts.length, 25)
  assert.equal(Object.keys(OFFICIAL_PLACE_NAMES).length, 34)
  for (const row of rows) {
    assert.deepEqual(OFFICIAL_PLACE_NAMES[row.nameEnglish], { code: row.code, si: row.nameSinhala, ta: row.nameTamil }, row.code)
  }
})

test('location records show the stored name for the active language, with an English fallback', () => {
  const colombo = { nameEnglish: 'Colombo', nameSinhala: 'කොළඹ', nameTamil: 'கொழும்பு' }
  assert.equal(placeName(colombo, 'en'), 'Colombo')
  assert.equal(placeName(colombo, 'si'), 'කොළඹ')
  assert.equal(placeName(colombo, 'ta'), 'கொழும்பு')
  // A GN division without a Tamil name falls back to English rather than to generated text.
  assert.equal(placeName({ nameEnglish: 'Wellawatta North', nameSinhala: 'වැල්ලවත්ත උතුර', nameTamil: null }, 'ta'), 'Wellawatta North')
  assert.equal(placeName({ nameEnglish: 'Kandy', nameSinhala: null, nameTamil: '' }, 'si'), 'මහනුවර')
  assert.equal(placeName(undefined, 'si'), '')
})

test('plain-text district names translate only when they are official names', () => {
  assert.equal(placeLabel('Jaffna', 'ta'), 'யாழ்ப்பாணம்')
  assert.equal(placeLabel(' kegalle ', 'si'), 'කෑගල්ල')
  assert.equal(placeLabel('North Central', 'si'), 'උතුරු මැද')
  assert.equal(placeLabel('Near the temple', 'si'), 'Near the temple')
  assert.equal(placeLabel('Jaffna', 'en'), 'Jaffna')
  assert.equal(placeLabelByCode('LK-82', 'Moneragala', 'ta'), 'மொனறாகலை')
  assert.equal(placeLabelByCode('LK-82', 'Moneragala', 'en'), 'Moneragala')
})

test('district search finds districts typed in English, Sinhala or Tamil', () => {
  assert.deepEqual(filterDistricts('Colombo').map((row) => row.code), ['LK-11'])
  assert.deepEqual(filterDistricts('කොළඹ').map((row) => row.code), ['LK-11'])
  assert.deepEqual(filterDistricts('கொழும்பு').map((row) => row.code), ['LK-11'])
  assert.deepEqual(filterDistricts('මධ්‍යම').map((row) => row.code), ['LK-21', 'LK-22', 'LK-23'])
  assert.deepEqual(filterDistricts('Monaragala').map((row) => row.code), ['LK-82'])
  assert.equal(filterDistricts('').length, 25)
})
