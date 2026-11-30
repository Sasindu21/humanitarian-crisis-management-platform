import { useEffect, useRef } from 'react'
import L from 'leaflet'
import 'leaflet/dist/leaflet.css'
import boundaries from './assets/sri-lanka-districts.json'
import { buildDistrictShapes } from './locationDirectory.js'
import { placeLabel, t, useI18n } from './i18n.js'

const districtShapes = buildDistrictShapes(boundaries.features)
const severityColors = { Low: '#39c58f', Medium: '#f0c84b', High: '#ff8b45', Critical: '#ff4f5e' }

function popupContent(lines) {
  const content = document.createElement('div')
  for (const line of lines.filter(Boolean)) {
    const paragraph = document.createElement('p')
    paragraph.textContent = line
    content.append(paragraph)
  }
  return content
}

export default function OpenStreetMapMap({
  districtMatches,
  selectedDistrictCode,
  incidents,
  shelters,
  resources,
  currentLocation,
  onSelectDistrict,
}) {
  // Popups are built imperatively, so the language is an effect dependency.
  const { language } = useI18n()
  const element = useRef(null)
  const mapRef = useRef(null)
  const layersRef = useRef(null)

  useEffect(() => {
    if (!element.current) return undefined
    const map = L.map(element.current, { scrollWheelZoom: false }).setView([7.8731, 80.7718], 7)
    L.tileLayer('https://{s}.tile.openstreetmap.fr/hot/{z}/{x}/{y}.png', {
      maxZoom: 19,
      subdomains: 'abc',
      attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors, Tiles style by <a href="https://www.hotosm.org/" target="_blank" rel="noreferrer">Humanitarian OpenStreetMap Team</a> hosted by <a href="https://openstreetmap.fr/" target="_blank" rel="noreferrer">OpenStreetMap France</a>',
    }).addTo(map)
    const layers = L.layerGroup().addTo(map)
    mapRef.current = map
    layersRef.current = layers
    window.setTimeout(() => map.invalidateSize(), 0)
    return () => {
      map.remove()
      mapRef.current = null
      layersRef.current = null
    }
  }, [])

  useEffect(() => {
    const map = mapRef.current
    const layers = layersRef.current
    if (!map || !layers) return
    layers.clearLayers()

    const matches = new Set(districtMatches.map((row) => row.code))
    const polygons = L.geoJSON(boundaries, {
      style: (feature) => {
        const code = feature.properties.shapeISO
        const matching = matches.has(code)
        const selected = code === selectedDistrictCode
        return {
          color: selected ? '#f5ffff' : '#9ad9d0',
          weight: selected ? 2 : 1,
          fillColor: selected ? '#61d8bc' : matching ? '#26736e' : '#52636a',
          fillOpacity: matching ? 0.26 : 0.08,
        }
      },
      onEachFeature: (feature, layer) => {
        const code = feature.properties.shapeISO
        const name = feature.properties.shapeName
        layer.bindTooltip(popupContent([name]))
        if (matches.has(code)) {
          layer.on('click', () => {
            onSelectDistrict(code)
            map.fitBounds(layer.getBounds(), { maxZoom: 10 })
          })
        }
      },
    }).addTo(layers)
    if (selectedDistrictCode) {
      const selectedLayer = polygons.getLayers().find((layer) =>
        layer.feature?.properties.shapeISO === selectedDistrictCode)
      if (selectedLayer) map.fitBounds(selectedLayer.getBounds(), { maxZoom: 10 })
    }

    for (const incident of incidents) {
      const center = districtShapes.get(incident.districtCode)?.centroid
      if (!center) continue
      L.circleMarker([center[1], center[0]], {
        radius: Math.min(7 + incident.incidentCount, 14),
        color: '#fff',
        weight: 1.5,
        fillColor: severityColors[incident.severity] ?? '#aaa',
        fillOpacity: 0.9,
      }).bindPopup(popupContent([
        t('{district} District', { district: placeLabel(incident.districtName) }),
        `${t(incident.incidentCount === 1 ? '{count} active incident' : '{count} active incidents', { count: incident.incidentCount })} · ${t(incident.severity)}`,
        incident.crisisTypes.map((type) => t(type)).join(', '),
        t('Marker is an approximate district-level location, not a citizen address.'),
      ])).addTo(layers)
    }

    for (const shelter of shelters) {
      L.circleMarker([shelter.latitude, shelter.longitude], {
        radius: 7,
        color: '#fff',
        weight: 1.5,
        fillColor: '#42b8e4',
        fillOpacity: 0.95,
      }).bindPopup(popupContent([
        shelter.name,
        `${placeLabel(shelter.district)} · ${t('{count} places recorded available', { count: shelter.availableCapacity })}`,
        shelter.suitability,
      ])).addTo(layers)
    }

    for (const resource of resources) {
      L.circleMarker([resource.latitude, resource.longitude], {
        radius: 6,
        color: '#fff',
        weight: 1.5,
        fillColor: '#ab8aff',
        fillOpacity: 0.95,
      }).bindPopup(popupContent([
        t(resource.name),
        placeLabel(resource.district),
        resource.resourceName && resource.quantityAvailable !== null
          ? `${resource.resourceName}: ${resource.quantityAvailable} ${t(resource.unitOfMeasure)}`
          : t('Resource quantities are available to coordinators only.'),
      ])).addTo(layers)
    }

    if (currentLocation) {
      L.circleMarker([currentLocation.latitude, currentLocation.longitude], {
        radius: 8,
        color: '#fff',
        weight: 2,
        fillColor: '#ffd166',
        fillOpacity: 1,
      }).bindPopup(popupContent([t('Your device location (shown only in this browser session).')]))
        .addTo(layers)
    }
  }, [districtMatches, selectedDistrictCode, incidents, shelters, resources, currentLocation, onSelectDistrict, language])

  return <div className="osm-map" ref={element} role="application" aria-label={t('Interactive OpenStreetMap of Sri Lanka')} />
}
