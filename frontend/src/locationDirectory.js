import { OFFICIAL_PLACE_NAMES_BY_CODE } from './officialPlaceNames.js'

export const provinces = [
  {
    code: 'LK-1',
    name: 'Western',
    districts: [['LK-11', 'Colombo'], ['LK-12', 'Gampaha'], ['LK-13', 'Kalutara']],
  },
  {
    code: 'LK-2',
    name: 'Central',
    districts: [['LK-21', 'Kandy'], ['LK-22', 'Matale'], ['LK-23', 'Nuwara Eliya']],
  },
  {
    code: 'LK-3',
    name: 'Southern',
    districts: [['LK-31', 'Galle'], ['LK-32', 'Matara'], ['LK-33', 'Hambantota']],
  },
  {
    code: 'LK-4',
    name: 'Northern',
    districts: [
      ['LK-41', 'Jaffna'], ['LK-42', 'Kilinochchi'], ['LK-43', 'Mannar'],
      ['LK-44', 'Vavuniya'], ['LK-45', 'Mullaitivu'],
    ],
  },
  {
    code: 'LK-5',
    name: 'Eastern',
    districts: [['LK-51', 'Batticaloa'], ['LK-52', 'Ampara'], ['LK-53', 'Trincomalee']],
  },
  {
    code: 'LK-6',
    name: 'North Western',
    districts: [['LK-61', 'Kurunegala'], ['LK-62', 'Puttalam']],
  },
  {
    code: 'LK-7',
    name: 'North Central',
    districts: [['LK-71', 'Anuradhapura'], ['LK-72', 'Polonnaruwa']],
  },
  {
    code: 'LK-8',
    name: 'Uva',
    districts: [['LK-81', 'Badulla'], ['LK-82', 'Moneragala', 'Monaragala']],
  },
  {
    code: 'LK-9',
    name: 'Sabaragamuwa',
    districts: [['LK-91', 'Ratnapura'], ['LK-92', 'Kegalle']],
  },
]

export const districts = provinces.flatMap(({ name: province, districts }) =>
  districts.map(([code, name, alternateName]) => ({
    code,
    name,
    province,
    provinceCode: provinces.find((row) => row.name === province).code,
    alternateName,
  })),
)

function normalizeSearch(term) {
  // Keep Sinhala/Tamil letters and vowel signs; drop the zero-width joiner so conjuncts match either way.
  return term.toLowerCase().replace(/‍/g, '').replace(/[^\p{L}\p{M}\p{N}]+/gu, ' ').trim()
}

export function filterDistricts(search, province) {
  const term = normalizeSearch(search)
  return districts.filter((district) => {
    if (province && district.province !== province) return false

    const official = OFFICIAL_PLACE_NAMES_BY_CODE[district.code]
    const provinceNames = OFFICIAL_PLACE_NAMES_BY_CODE[district.provinceCode]
    // Sinhala and Tamil official names are searchable too, so a search typed in any language finds the district.
    const label = [district.name, 'District', district.province, 'Province', district.code, district.alternateName,
      official?.si, official?.ta, provinceNames?.si, provinceNames?.ta]
      .filter(Boolean)
      .join(' ')

    return normalizeSearch(label).includes(term)
  })
}

export const districtMapViewBox = '-8 -24 406 655'

// A local equirectangular projection for the district overview, in degrees.
export function projectPoint([longitude, latitude]) {
  return [(longitude - 79.4) * 150, (9.95 - latitude) * 150]
}

function polygonCentroid(ring) {
  let area = 0
  let longitude = 0
  let latitude = 0
  for (let index = 0; index < ring.length - 1; index += 1) {
    const [x1, y1] = ring[index]
    const [x2, y2] = ring[index + 1]
    const cross = x1 * y2 - x2 * y1
    area += cross
    longitude += (x1 + x2) * cross
    latitude += (y1 + y2) * cross
  }
  if (Math.abs(area) < 1e-10) return null
  return [longitude / (3 * area), latitude / (3 * area)]
}

function largestPolygonCenter(geometry) {
  const polygons = geometry.type === 'Polygon' ? [geometry.coordinates] : geometry.coordinates
  const candidates = polygons
    .map((polygon) => ({ center: polygonCentroid(polygon[0]), ring: polygon[0] }))
    .filter(({ center }) => center)
  candidates.sort((left, right) => Math.abs(polygonCentroidArea(right.ring)) - Math.abs(polygonCentroidArea(left.ring)))
  return candidates[0]?.center ?? null
}

function polygonCentroidArea(ring) {
  let area = 0
  for (let index = 0; index < ring.length - 1; index += 1) {
    const [x1, y1] = ring[index]
    const [x2, y2] = ring[index + 1]
    area += x1 * y2 - x2 * y1
  }
  return area
}

export function buildDistrictShapes(features) {
  return new Map(features.map(({ geometry, properties }) => {
    const rings = geometry.type === 'Polygon' ? geometry.coordinates : geometry.coordinates.flat()
    const path = rings.map((ring) => {
      const points = ring.map((point) => projectPoint(point).map((value) => value.toFixed(2)).join(' '))
      return `M${points.join('L')}Z`
    }).join('')
    const points = rings.flat()
    const longitudes = points.map(([longitude]) => longitude)
    const latitudes = points.map(([, latitude]) => latitude)
    const west = Math.min(...longitudes)
    const east = Math.max(...longitudes)
    const north = Math.max(...latitudes)
    const south = Math.min(...latitudes)
    const centroid = largestPolygonCenter(geometry)
    const [left, top] = projectPoint([west, north])
    const [right, bottom] = projectPoint([east, south])
    const padding = 15
    const zoomViewBox = [
      left - padding,
      top - padding,
      right - left + padding * 2,
      bottom - top + padding * 2,
    ].map((value) => value.toFixed(2)).join(' ')

    return [properties.shapeISO, {
      path,
      centroid,
      zoomViewBox,
      streetMapUrl: centroid
        ? `https://www.openstreetmap.org/#map=9/${centroid[1].toFixed(3)}/${centroid[0].toFixed(3)}`
        : null,
    }]
  }))
}

export function estimateDistanceKm(from, to) {
  const radians = (degrees) => degrees * Math.PI / 180
  const [fromLongitude, fromLatitude] = from
  const [toLongitude, toLatitude] = to
  const latitudeDelta = radians(toLatitude - fromLatitude)
  const longitudeDelta = radians(toLongitude - fromLongitude)
  const haversine = Math.sin(latitudeDelta / 2) ** 2
    + Math.cos(radians(fromLatitude)) * Math.cos(radians(toLatitude))
    * Math.sin(longitudeDelta / 2) ** 2
  return 6371 * 2 * Math.atan2(Math.sqrt(haversine), Math.sqrt(1 - haversine))
}
