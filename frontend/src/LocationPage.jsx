import { useCallback, useId, useMemo, useState } from 'react'
import AdministrativeDivisionDirectory from './AdministrativeDivisionDirectory.jsx'
import OpenStreetMapMap from './OpenStreetMapMap.jsx'
import boundaries from './assets/sri-lanka-districts.json'
import {
  districts,
  estimateDistanceKm,
  filterDistricts,
  provinces,
  buildDistrictShapes,
} from './locationDirectory.js'
import { useOperationsData } from './useOperationsData.js'
import './LocationPage.css'

const censusUrl = 'https://www.statistics.gov.lk/Resource/en/Population/CPH_2024/CPH2024_Final_Eng.pdf'
const boundarySourceUrl = 'https://github.com/wmgeolab/geoBoundaries/tree/9469f09/releaseData/gbOpen/LKA/ADM2'
const crisisTypes = ['Flood', 'Landslide', 'Earthquake', 'Fire', 'Cyclone', 'Drought', 'Other']

function LocationFilters({ search, province, onSearch, onProvince, resultCount }) {
  const baseId = useId()
  return (
    <>
      <div className="location-filters">
        <div className="location-field">
          <label htmlFor={`${baseId}-search`}>Search districts</label>
          <input
            id={`${baseId}-search`}
            type="search"
            value={search}
            onChange={(event) => onSearch(event.target.value)}
            placeholder="Name, province or code"
          />
        </div>
        <div className="location-field">
          <label htmlFor={`${baseId}-province`}>Province</label>
          <select id={`${baseId}-province`} value={province} onChange={(event) => onProvince(event.target.value)}>
            <option value="">All provinces</option>
            {provinces.map(({ name }) => <option key={name} value={name}>{name}</option>)}
          </select>
        </div>
      </div>
      <p className="location-result-count" role="status">{resultCount} of {districts.length} districts</p>
    </>
  )
}

function DistrictDirectory({ matches }) {
  if (matches.length === 0) return <p className="location-empty">No districts match these filters.</p>

  return (
    <div className="location-directory">
      {provinces.map(({ name }) => {
        const provinceDistricts = matches.filter((district) => district.province === name)
        if (provinceDistricts.length === 0) return null
        return (
          <section key={name} className="location-province">
            <h3>{name} Province</h3>
            <ul>
              {provinceDistricts.map((district) => (
                <li key={district.code}>
                  <span>{district.name}</span>
                  <span className="location-code">{district.code}</span>
                </li>
              ))}
            </ul>
          </section>
        )
      })}
    </div>
  )
}

function hasCoordinates(row) {
  return Number.isFinite(row.latitude) && Number.isFinite(row.longitude)
}

function directionsUrl(row, currentLocation) {
  const destination = `${row.latitude},${row.longitude}`
  if (!currentLocation) return `https://www.openstreetmap.org/directions?to=${encodeURIComponent(destination)}`
  const route = `${currentLocation.latitude},${currentLocation.longitude};${destination}`
  return `https://www.openstreetmap.org/directions?engine=fossgis_osrm_car&route=${encodeURIComponent(route)}`
}

function DistanceList({ title, rows, currentLocation, kind }) {
  return (
    <section className="location-recommendation">
      <h4>{title}</h4>
      {!currentLocation && <p>Select “Use my location” to see nearby recommendations.</p>}
      {currentLocation && rows.length === 0 && <p>No mapped {kind} match this filter.</p>}
      {currentLocation && rows.length > 0 && (
        <ol>
          {rows.map(({ row, distance }) => (
            <li key={row.id}>
              <strong>{row.name}</strong> · {distance.toFixed(1)} km straight-line estimate
              {kind === 'shelters' && (
                <span> · {row.availableCapacity} places recorded available · {row.suitability}</span>
              )}
              {kind === 'resources' && row.resourceName && (
                <span> · {row.resourceName}: {row.quantityAvailable} {row.unitOfMeasure}</span>
              )}
              <br />
              <a href={directionsUrl(row, currentLocation)} target="_blank" rel="noreferrer">
                Open directions in OpenStreetMap
              </a>
            </li>
          ))}
        </ol>
      )}
    </section>
  )
}

const districtShapes = buildDistrictShapes(boundaries.features)

export default function LocationPage({ mapOnly = false, role }) {
  const headingId = useId()
  const [search, setSearch] = useState('')
  const [province, setProvince] = useState('')
  const [selectedCode, setSelectedCode] = useState('')
  const [crisisType, setCrisisType] = useState('')
  const [currentLocation, setCurrentLocation] = useState(null)
  const [locationError, setLocationError] = useState('')
  const matches = useMemo(() => filterDistricts(search, province), [search, province])
  const selected = matches.find(({ code }) => code === selectedCode)
  const incidentPath = mapOnly
    ? `/api/map/incidents${crisisType ? `?crisisType=${encodeURIComponent(crisisType)}` : ''}`
    : null
  const incidents = useOperationsData(incidentPath)
  const shelters = useOperationsData(mapOnly ? '/api/map/shelters' : null)
  const resources = useOperationsData(mapOnly ? '/api/map/resources' : null)
  const mapFiltered = Boolean(selected || province || search.trim())
  const allowedCodes = useMemo(() => new Set((selected ? [selected] : matches).map(({ code }) => code)), [matches, selected])
  const districtNames = useMemo(() => new Set((selected ? [selected] : matches).flatMap((row) =>
    [row.name, row.alternateName].filter(Boolean).map((name) => name.toLowerCase()))), [matches, selected])
  const visibleIncidents = useMemo(() => Array.isArray(incidents.data)
    ? incidents.data.filter((row) => !mapFiltered || allowedCodes.has(row.districtCode))
    : [], [incidents.data, mapFiltered, allowedCodes])
  const visibleShelters = useMemo(() => Array.isArray(shelters.data)
    ? shelters.data.filter((row) => hasCoordinates(row)
      && (!mapFiltered || districtNames.has(row.district.trim().toLowerCase())))
    : [], [shelters.data, mapFiltered, districtNames])
  const visibleResources = useMemo(() => Array.isArray(resources.data)
    ? resources.data.filter((row) => hasCoordinates(row)
      && (!mapFiltered || (row.districtCode && allowedCodes.has(row.districtCode))))
    : [], [resources.data, mapFiltered, allowedCodes])

  const selectDistrict = useCallback((code) => setSelectedCode(code), [])

  function updateSearch(value) {
    setSearch(value)
    setSelectedCode('')
  }

  function updateProvince(value) {
    setProvince(value)
    setSelectedCode('')
  }

  function useDeviceLocation() {
    setLocationError('')
    if (!navigator.geolocation) {
      setLocationError('This browser does not provide location permission support.')
      return
    }
    navigator.geolocation.getCurrentPosition(
      ({ coords }) => setCurrentLocation({ latitude: coords.latitude, longitude: coords.longitude }),
      (error) => setLocationError(error.code === error.PERMISSION_DENIED
        ? 'Location permission was denied. You can still browse the map without it.'
        : 'Your location could not be determined. Try again or continue without it.'),
      { enableHighAccuracy: false, timeout: 10000, maximumAge: 60000 },
    )
  }

  const filters = (
    <LocationFilters
      search={search}
      province={province}
      onSearch={updateSearch}
      onProvince={updateProvince}
      resultCount={matches.length}
    />
  )

  const nearbyShelters = currentLocation
    ? visibleShelters.filter((row) => row.availableCapacity > 0)
      .map((row) => ({ row, distance: estimateDistanceKm(
        [currentLocation.longitude, currentLocation.latitude], [row.longitude, row.latitude],
      ) }))
      .sort((left, right) => left.distance - right.distance)
      .slice(0, 3)
    : []
  const nearbyResources = currentLocation
    ? visibleResources.filter((row) => row.quantityAvailable === null || row.quantityAvailable > 0)
      .map((row) => ({ row, distance: estimateDistanceKm(
        [currentLocation.longitude, currentLocation.latitude], [row.longitude, row.latitude],
      ) }))
      .sort((left, right) => left.distance - right.distance)
      .slice(0, 3)
    : []

  return (
    <section className="location-page" aria-labelledby={headingId}>
      <header className="location-intro">
        <h2 id={headingId}>{mapOnly ? 'Sri Lanka interactive map' : 'Sri Lanka location directory'}</h2>
        <p>
          {mapOnly
            ? 'Explore district-level active incident summaries, mapped shelters and public collection points.'
            : 'Search Sri Lanka’s nine provinces and 25 districts, then browse source-verified local divisions.'}
        </p>
      </header>

      {mapOnly ? (
        <>
          <div className="location-map-toolbar">
            {filters}
            <div className="location-field">
              <label htmlFor={`${headingId}-district`}>District filter</label>
              <select id={`${headingId}-district`} value={selectedCode}
                onChange={(event) => selectDistrict(event.target.value)} disabled={matches.length === 0}>
                <option value="">All matching districts</option>
                {matches.map(({ code, name }) => <option key={code} value={code}>{name}</option>)}
              </select>
            </div>
            <div className="location-field">
              <label htmlFor={`${headingId}-crisis-type`}>Crisis type</label>
              <select id={`${headingId}-crisis-type`} value={crisisType}
                onChange={(event) => setCrisisType(event.target.value)}>
                <option value="">All types</option>
                {crisisTypes.map((type) => <option key={type} value={type}>{type}</option>)}
              </select>
            </div>
            <button type="button" className="location-permission-button" onClick={useDeviceLocation}>
              {currentLocation ? 'Refresh my location' : 'Use my location'}
            </button>
            {locationError && <p role="alert" className="location-error">{locationError}</p>}
            {currentLocation && <p role="status" className="location-permission-note">
              Your device location stays in this page and is not sent to the server.
            </p>}
          </div>
          <OpenStreetMapMap
            districtMatches={matches}
            selectedDistrictCode={selectedCode}
            incidents={visibleIncidents}
            shelters={visibleShelters}
            resources={visibleResources}
            currentLocation={currentLocation}
            onSelectDistrict={selectDistrict}
          />
          {selected && districtShapes.get(selected.code)?.streetMapUrl && (
            <p className="location-map-link-row">
              <a className="location-map-link" href={districtShapes.get(selected.code).streetMapUrl}
                target="_blank" rel="noreferrer" aria-label={`Open ${selected.name} in OpenStreetMap (new tab)`}>
                Open {selected.name} in OpenStreetMap <span aria-hidden="true">↗</span>
              </a>
            </p>
          )}
          <ul className="location-map-legend" aria-label="Map legend">
            <li><span className="legend-dot incident-critical" />Critical incident</li>
            <li><span className="legend-dot incident-high" />High incident</li>
            <li><span className="legend-dot incident-medium" />Medium incident</li>
            <li><span className="legend-dot incident-low" />Low incident</li>
            <li><span className="legend-dot shelter-dot" />Shelter</li>
            <li><span className="legend-dot resource-dot" />Collection point</li>
          </ul>
          <p className="location-distance-note">
            Nearby results use straight-line estimates from your device; road distance and travel time can differ.
            Incident markers are district-level summaries, not exact addresses.
          </p>
          {incidents.loading && <p role="status">Loading incident summaries…</p>}
          {incidents.error && <p role="alert">Incident summaries are unavailable: {incidents.error}</p>}
          {shelters.loading && <p role="status">Loading mapped shelters…</p>}
          {shelters.error && <p role="alert">Shelter map data is unavailable: {shelters.error}</p>}
          {resources.error && <p role="alert">Collection point data is unavailable: {resources.error}</p>}
          <div className="location-recommendations">
            <DistanceList title="Nearby available shelters" rows={nearbyShelters}
              currentLocation={currentLocation} kind="shelters" />
            <DistanceList title="Nearby resource centers" rows={nearbyResources}
              currentLocation={currentLocation} kind="resources" />
          </div>
        </>
      ) : (
        <>
          {filters}
          <DistrictDirectory matches={matches} />
          <AdministrativeDivisionDirectory role={role} />
        </>
      )}

      <footer className="location-source">
        Province and district names from the <a href={censusUrl}>Sri Lanka 2024 census</a>.
        District boundaries from <a href={boundarySourceUrl}>geoBoundaries</a>; map tiles and
        directions from <a href="https://www.openstreetmap.org/copyright">OpenStreetMap contributors</a>.
      </footer>
    </section>
  )
}
