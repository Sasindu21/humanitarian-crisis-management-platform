import { useState } from 'react'
import { authenticatedFetch } from './authApi.js'
import { t } from './i18n.js'

const SRI_LANKA = { minLat: 5.7, maxLat: 10.1, minLon: 79.4, maxLon: 82.1 }
const inSriLanka = (lat, lon) =>
  lat >= SRI_LANKA.minLat && lat <= SRI_LANKA.maxLat && lon >= SRI_LANKA.minLon && lon <= SRI_LANKA.maxLon

async function lookup(path) {
  const response = await authenticatedFetch(path)
  const body = await response.json().catch(() => null)
  if (!response.ok) throw new Error(body?.message || 'The address lookup service is temporarily unavailable. Enter the location manually.')
  return body
}

/**
 * Optional location for an assistance request. The coordinate is sent only with the request
 * itself; address lookups go through the HUMANAID API (OpenStreetMap Nominatim), never directly.
 */
export default function LocationCapture({ value, onChange, language = 'en' }) {
  const [query, setQuery] = useState('')
  const [results, setResults] = useState([])
  const [status, setStatus] = useState({ busy: false, error: '', info: '' })

  function update(next) {
    onChange({ ...value, ...next })
  }

  function useMyLocation() {
    if (!('geolocation' in navigator)) {
      setStatus({ busy: false, error: 'This browser cannot share your location. Enter it manually.', info: '' })
      return
    }
    setStatus({ busy: true, error: '', info: '' })
    navigator.geolocation.getCurrentPosition(async ({ coords }) => {
      const latitude = Number(coords.latitude.toFixed(5))
      const longitude = Number(coords.longitude.toFixed(5))
      if (!inSriLanka(latitude, longitude)) {
        setStatus({ busy: false, error: 'Your location appears to be outside Sri Lanka. Enter the location manually.', info: '' })
        return
      }
      update({ latitude, longitude })
      try {
        const place = await lookup(`/api/geocoding/reverse?lat=${latitude}&lon=${longitude}&lang=${language}`)
        onChange({ ...value, latitude, longitude, locationDescription: value.locationDescription || place.displayName })
        setStatus({ busy: false, error: '', info: 'Location added. Check the address and add a nearby landmark if you can.' })
      } catch (error) {
        setStatus({ busy: false, error: error.message, info: 'Your coordinates were added without an address.' })
      }
    }, () => setStatus({ busy: false, error: 'Location permission was not granted. Enter the location manually.', info: '' }),
    { enableHighAccuracy: true, timeout: 15000, maximumAge: 60000 })
  }

  async function search(event) {
    event.preventDefault()
    if (query.trim().length < 3) return
    setStatus({ busy: true, error: '', info: '' })
    try {
      const found = await lookup(`/api/geocoding/search?q=${encodeURIComponent(query.trim())}&lang=${language}`)
      setResults(found)
      setStatus({ busy: false, error: '', info: found.length ? '' : 'No matching places were found in Sri Lanka.' })
    } catch (error) {
      setResults([])
      setStatus({ busy: false, error: error.message, info: '' })
    }
  }

  return (
    <fieldset className="location-capture request-full">
      <legend>{t('Location (optional)')}</legend>
      <label>{t('Address or nearby landmark')}
        <input name="locationDescription" maxLength={300} value={value.locationDescription}
          onChange={(event) => update({ locationDescription: event.target.value })}
          placeholder={t('Village, road and a nearby landmark')} />
      </label>
      <div className="operations-actions">
        <button type="button" className="outline-button" disabled={status.busy} onClick={useMyLocation}>{t('Use my location')}</button>
        {value.latitude != null && (
          <button type="button" className="small-button" onClick={() => update({ latitude: null, longitude: null })}>{t('Remove coordinates')}</button>
        )}
      </div>
      <div className="location-search" role="search">
        <label>{t('Find a place')}
          <input type="search" value={query} minLength={3} maxLength={200} onChange={(event) => setQuery(event.target.value)}
            onKeyDown={(event) => { if (event.key === 'Enter') search(event) }} />
        </label>
        <button type="button" className="outline-button" disabled={status.busy || query.trim().length < 3} onClick={search}>{t('Search')}</button>
      </div>
      {results.length > 0 && (
        <ul className="location-results" aria-label={t('Matching places')}>
          {results.map((place) => (
            <li key={`${place.latitude},${place.longitude}`}>
              <button type="button" className="small-button" onClick={() => {
                onChange({ ...value, latitude: place.latitude, longitude: place.longitude, locationDescription: place.displayName })
                setResults([])
                setStatus({ busy: false, error: '', info: 'Place selected.' })
              }}>{place.displayName}</button>
            </li>
          ))}
        </ul>
      )}
      {value.latitude != null && (
        <p className="operations-detail">{t('Coordinates: {latitude}, {longitude}', { latitude: value.latitude, longitude: value.longitude })}</p>
      )}
      {status.error && <p className="request-notice request-error" role="alert">{t(status.error)}</p>}
      {status.info && <p className="operations-detail" role="status">{t(status.info)}</p>}
      <p className="operations-detail">{t('Address search uses OpenStreetMap Nominatim. Your location is shared only with emergency staff handling this request.')}</p>
    </fieldset>
  )
}
