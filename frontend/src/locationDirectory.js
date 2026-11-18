export const provinces = [
  {
    name: 'Western',
    districts: [['LK-11', 'Colombo'], ['LK-12', 'Gampaha'], ['LK-13', 'Kalutara']],
  },
  {
    name: 'Central',
    districts: [['LK-21', 'Kandy'], ['LK-22', 'Matale'], ['LK-23', 'Nuwara Eliya']],
  },
  {
    name: 'Southern',
    districts: [['LK-31', 'Galle'], ['LK-32', 'Matara'], ['LK-33', 'Hambantota']],
  },
  {
    name: 'Northern',
    districts: [
      ['LK-41', 'Jaffna'], ['LK-42', 'Kilinochchi'], ['LK-43', 'Mannar'],
      ['LK-44', 'Vavuniya'], ['LK-45', 'Mullaitivu'],
    ],
  },
  {
    name: 'Eastern',
    districts: [['LK-51', 'Batticaloa'], ['LK-52', 'Ampara'], ['LK-53', 'Trincomalee']],
  },
  {
    name: 'North Western',
    districts: [['LK-61', 'Kurunegala'], ['LK-62', 'Puttalam']],
  },
  {
    name: 'North Central',
    districts: [['LK-71', 'Anuradhapura'], ['LK-72', 'Polonnaruwa']],
  },
  {
    name: 'Uva',
    districts: [['LK-81', 'Badulla'], ['LK-82', 'Moneragala', 'Monaragala']],
  },
  {
    name: 'Sabaragamuwa',
    districts: [['LK-91', 'Ratnapura'], ['LK-92', 'Kegalle']],
  },
]

export const districts = provinces.flatMap(({ name: province, districts }) =>
  districts.map(([code, name, alternateName]) => ({ code, name, province, alternateName })),
)

function normalizeSearch(term) {
  return term.toLowerCase().replace(/[^a-z0-9]+/g, ' ').trim()
}

export function filterDistricts(search, province) {
  const term = normalizeSearch(search)
  return districts.filter((district) => {
    if (province && district.province !== province) return false

    const label = [district.name, 'District', district.province, 'Province', district.code, district.alternateName]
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
    const longitude = (west + east) / 2
    const latitude = (north + south) / 2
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
      zoomViewBox,
      streetMapUrl: `https://www.openstreetmap.org/#map=9/${latitude.toFixed(3)}/${longitude.toFixed(3)}`,
    }]
  }))
}
