import { useId, useState } from 'react'
import boundaries from './assets/sri-lanka-districts.json'
import {
  buildDistrictShapes,
  districtMapViewBox,
  districts,
  filterDistricts,
  projectPoint,
  provinces,
} from './locationDirectory.js'
import { useOperationsData } from './useOperationsData.js'
import './LocationPage.css'

const censusUrl = 'https://www.statistics.gov.lk/Resource/en/Population/CPH_2024/CPH2024_Final_Eng.pdf'
const boundarySourceUrl = 'https://github.com/wmgeolab/geoBoundaries/tree/9469f09/releaseData/gbOpen/LKA/ADM2'
const mapShapes = buildDistrictShapes(boundaries.features)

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
      <p className="location-result-count" role="status">
        {resultCount} of {districts.length} districts
      </p>
    </>
  )
}

function DistrictDirectory({ matches }) {
  if (matches.length === 0) {
    return <p className="location-empty">No districts match these filters.</p>
  }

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

function DistrictMap({ matches, selected, zoomed, onSelect, shelters }) {
  const matchingCodes = new Set(matches.map(({ code }) => code))
  const selectedCode = selected?.code
  const viewBox = selected && zoomed ? mapShapes.get(selectedCode).zoomViewBox : districtMapViewBox
  const mapDistricts = selected
    ? [...districts.filter(({ code }) => code !== selectedCode), selected]
    : districts

  return (
    <figure className="location-map">
      <div className="location-map-canvas">
        <svg viewBox={viewBox} aria-hidden="true">
          {mapDistricts.map(({ code, name }) => {
            const matchesFilter = matchingCodes.has(code)
            return (
              <path
                key={code}
                className="location-district"
                data-match={matchesFilter}
                data-selected={code === selectedCode}
                d={mapShapes.get(code).path}
                fillRule="evenodd"
                vectorEffect="non-scaling-stroke"
                onClick={matchesFilter ? () => onSelect(code) : undefined}
              >
                <title>{name}</title>
              </path>
            )
          })}
          {shelters.map((shelter) => {
            const [x, y] = projectPoint([shelter.longitude, shelter.latitude])
            return <circle key={shelter.id} className="location-shelter-marker" cx={x} cy={y} r={zoomed ? 2 : 4.5}><title>{shelter.name}</title></circle>
          })}
        </svg>
      </div>
      <figcaption>
        Boundary data from <a href={boundarySourceUrl}>geoBoundaries</a> (2017, simplified).
        © <a href="https://www.openstreetmap.org/copyright">OpenStreetMap contributors</a>, Wambacher.
        Licensed under <a href="https://opendatacommons.org/licenses/odbl/1-0/">ODbL 1.0</a>.
      </figcaption>
    </figure>
  )
}

export default function LocationPage({ mapOnly = false }) {
  const headingId = useId()
  const [search, setSearch] = useState('')
  const [province, setProvince] = useState('')
  const [selectedCode, setSelectedCode] = useState('')
  const [zoomed, setZoomed] = useState(false)
  const matches = filterDistricts(search, province)
  const selected = matches.find(({ code }) => code === selectedCode)
  const shelters = useOperationsData(mapOnly ? '/api/shelters' : null)
  const mapFiltered = Boolean(selected || province || search.trim())
  const districtNames = new Set((selected ? [selected] : matches).flatMap((row) =>
    [row.name, row.alternateName].filter(Boolean).map((name) => name.toLowerCase())))
  const locations = Array.isArray(shelters.data) ? shelters.data.filter((row) =>
    Number.isFinite(row.latitude) && Number.isFinite(row.longitude) &&
      (!mapFiltered || districtNames.has(row.district.trim().toLowerCase()))) : []

  function selectDistrict(code) {
    setSelectedCode(code)
    setZoomed(false)
  }

  function updateSearch(value) {
    setSearch(value)
    selectDistrict('')
  }

  function updateProvince(value) {
    setProvince(value)
    selectDistrict('')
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

  return (
    <section className="location-page" aria-labelledby={headingId}>
      <header className="location-intro">
        <h2 id={headingId}>{mapOnly ? 'Sri Lanka district map' : 'Sri Lanka location directory'}</h2>
        <p>
          {mapOnly
            ? 'Explore district boundaries and public shelters with coordinates recorded by coordinators.'
            : 'Find the districts of Sri Lanka by name, province or administrative code.'}
        </p>
      </header>

      {mapOnly ? (
        <div className="location-map-layout">
          <div className="location-map-controls">
            {filters}
            <div className="location-field">
              <label htmlFor={`${headingId}-district`}>District</label>
              <select
                id={`${headingId}-district`}
                value={selectedCode}
                onChange={(event) => selectDistrict(event.target.value)}
                disabled={matches.length === 0}
              >
                <option value="">Choose a district</option>
                {matches.map(({ code, name }) => <option key={code} value={code}>{name}</option>)}
              </select>
            </div>
            <div className="location-selection" aria-live="polite">
              {selected ? (
                <>
                  <h3>{selected.name} District</h3>
                  <p>{selected.province} Province · {selected.code}</p>
                </>
              ) : (
                <p>{matches.length ? 'Select a district on the map or in the list.' : 'No districts match these filters.'}</p>
              )}
            </div>
            {selected && (
              <div className="location-map-actions">
                <button type="button" onClick={() => setZoomed(!zoomed)}>
                  {zoomed ? 'Show all boundaries' : 'Zoom to district'}
                </button>
                <a
                  className="location-map-link"
                  href={mapShapes.get(selected.code).streetMapUrl}
                  target="_blank"
                  rel="noreferrer"
                  aria-label="Open in OpenStreetMap (new tab)"
                >
                  Open in OpenStreetMap <span aria-hidden="true">↗</span>
                </a>
              </div>
            )}
          </div>
          <DistrictMap matches={matches} selected={selected} zoomed={zoomed} onSelect={selectDistrict} shelters={locations} />
        </div>
      ) : (
        <>
          {filters}
          <DistrictDirectory matches={matches} />
        </>
      )}

      {mapOnly && (
        <div className="location-shelters">
          <h3>Public shelter locations</h3>
          {shelters.loading && <p role="status">Loading shelters…</p>}
          {shelters.error && <p role="status">Shelter locations are unavailable. District boundaries are available above.</p>}
          {Array.isArray(shelters.data) && (locations.length ? (
            <ul>
              {locations.map((row) => (
                <li key={row.id}>
                  <strong>{row.name}</strong> · {row.district} · {row.capacity - row.occupied} places recorded available
                  <br />
                  <a href={`https://www.openstreetmap.org/directions?to=${row.latitude}%2C${row.longitude}`}>
                    Directions to {row.name} in OpenStreetMap
                  </a>
                </li>
              ))}
            </ul>
          ) : <p>No shelters with public coordinates {selected ? 'in this district' : 'are recorded'}.</p>)}
        </div>
      )}
      <footer className="location-source">
        District names and provinces from the <a href={censusUrl}>Sri Lanka 2024 census, table 3.2</a>.
      </footer>
    </section>
  )
}
