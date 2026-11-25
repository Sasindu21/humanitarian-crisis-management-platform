import { useEffect, useMemo, useState } from 'react'
import { authenticatedFetch } from './authApi.js'
import { formatSqlDate } from './sqlDate.js'
import LocationCapture from './LocationCapture.jsx'
import './RequestsPage.css'

const types = ['Food', 'Water', 'Medicine', 'Shelter', 'Rescue']
const priorities = ['Low', 'Medium', 'High', 'Critical']
const blankRequest = {
  crisisReportId: '', requestType: 'Food', description: '',
  quantityRequested: '1', unitOfMeasure: 'units', priority: 'Medium',
  locationDescription: '', latitude: null, longitude: null,
}

function FeedbackForm({ requestId }) {
  const [open, setOpen] = useState(false)
  const [state, setState] = useState({ busy: false, error: '', done: '' })

  async function submit(event) {
    event.preventDefault()
    const fields = new FormData(event.currentTarget)
    setState({ busy: true, error: '', done: '' })
    try {
      const response = await authenticatedFetch(`/api/emergency-requests/${requestId}/feedback`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ rating: Number(fields.get('rating')), comment: fields.get('comment') || null }),
      })
      if (!response.ok) throw new Error(await readError(response))
      setState({ busy: false, error: '', done: 'Thank you for your feedback.' })
      setOpen(false)
    } catch (cause) {
      setState({ busy: false, error: cause.message, done: '' })
    }
  }

  if (state.done) return <p className="operations-detail" role="status">{state.done}</p>
  return (
    <div className="request-feedback">
      {!open && <button type="button" className="small-button" onClick={() => setOpen(true)}>Rate this assistance</button>}
      {open && (
        <form onSubmit={submit} className="request-feedback-form">
          <label>Rating
            <select name="rating" defaultValue="5" required>
              {[5, 4, 3, 2, 1].map((value) => <option key={value} value={value}>{'★'.repeat(value)} ({value})</option>)}
            </select>
          </label>
          <label>Comment (optional)<input name="comment" maxLength={500} /></label>
          <button className="small-button" disabled={state.busy}>Send feedback</button>
          <button type="button" className="small-button" onClick={() => setOpen(false)}>Cancel</button>
        </form>
      )}
      {state.error && <p className="request-notice request-error" role="alert">{state.error}</p>}
    </div>
  )
}

async function readError(response) {
  const body = await response.json().catch(() => null)
  if (body?.errors) {
    const validation = Object.values(body.errors).flat().join(' ')
    if (validation) return validation
  }
  return body?.message || body?.title || 'Request failed with HTTP ' + response.status
}

export default function RequestsPage({ crisisReports = [], canCoordinate = true }) {
  const [requests, setRequests] = useState([])
  const [loading, setLoading] = useState(true)
  const [listError, setListError] = useState('')
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [reloadCount, setReloadCount] = useState(0)
  const [formOpen, setFormOpen] = useState(!canCoordinate)
  const [form, setForm] = useState(blankRequest)
  const [saving, setSaving] = useState(false)
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('All')

  useEffect(() => {
    const controller = new AbortController()
    async function load() {
      try {
        const endpoint = canCoordinate ? '/api/emergency-requests' : '/api/emergency-requests/mine'
        const response = await authenticatedFetch(endpoint, { signal: controller.signal })
        if (response.status === 404 && !canCoordinate) throw new Error('Your request history is unavailable.')
        if (!response.ok) throw new Error(await readError(response))
        const body = await response.json()
        if (!Array.isArray(body)) throw new Error('Unexpected request-list response.')
        if (!controller.signal.aborted) {
          setRequests(body)
          setListError('')
        }
      } catch (cause) {
        if (!controller.signal.aborted) setListError(cause?.message || 'Unable to load emergency requests.')
      } finally {
        if (!controller.signal.aborted) setLoading(false)
      }
    }
    void load()
    return () => controller.abort()
  }, [reloadCount, canCoordinate])

  const filtered = useMemo(() => requests.filter((request) => {
    const text = [request.requestType, request.description, request.priority,
      request.crisisReportId, request.status].join(' ').toLowerCase()
    return text.includes(search.trim().toLowerCase()) &&
      (status === 'All' || request.status === status)
  }), [requests, search, status])

  function changeField(event) {
    const { name, value } = event.target
    setForm((current) => ({ ...current, [name]: value }))
  }

  async function submit(event) {
    event.preventDefault()
    if (saving) return
    const crisisReportId = Number(form.crisisReportId)
    const quantityRequested = Number(form.quantityRequested)
    if (!Number.isInteger(crisisReportId) || crisisReportId <= 0) {
      setError('Choose an existing crisis report before submitting.')
      return
    }
    if (!Number.isFinite(quantityRequested) || quantityRequested <= 0) {
      setError('Requested quantity must be greater than zero.')
      return
    }
    if (!form.description.trim() || !form.unitOfMeasure.trim()) {
      setError('Description and unit of measure are required.')
      return
    }
    setSaving(true)
    setError('')
    setNotice('')
    try {
      const response = await authenticatedFetch('/api/emergency-requests', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          crisisReportId,
          requestType: form.requestType,
          description: form.description.trim(),
          quantityRequested,
          unitOfMeasure: form.unitOfMeasure.trim(),
          priority: form.priority,
          locationDescription: form.locationDescription.trim() || null,
          latitude: form.latitude,
          longitude: form.longitude,
        }),
      })
      if (!response.ok) throw new Error(await readError(response))
      const saved = await response.json().catch(() => null)
      if (response.status !== 201 || !Number.isInteger(saved?.id) || saved.id < 1) {
        throw new Error('The server did not confirm submission. Check with your coordinator before retrying.')
      }
      setNotice(`Assistance request #${saved.id} submitted.`)
      setForm(blankRequest)
      if (canCoordinate) setFormOpen(false)
      setLoading(true)
      setReloadCount((count) => count + 1)
    } catch (cause) {
      setError(cause?.message || 'Could not submit assistance request.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <section className="panel request-panel">
      <div className="panel-header">
        <div>
          <h2>{canCoordinate ? 'Incoming assistance requests' : 'Request emergency assistance'}</h2>
          <p>{canCoordinate ? 'Review submitted requests or record a new case.' : 'Link your request to an existing crisis report.'}</p>
        </div>
        {canCoordinate && <div className="request-toolbar">
          <button type="button" className="outline-button" onClick={() => {
            setLoading(true)
            setReloadCount((count) => count + 1)
          }}>↻ Refresh</button>
          <button type="button" className="primary-button" onClick={() => {
            setFormOpen((visible) => !visible)
            setError('')
          }}>{formOpen ? 'Close form' : '+ Request assistance'}</button>
        </div>}
      </div>

      {error && <div className="request-notice request-error" role="alert">{error}</div>}
      {notice && <div className="request-notice" role="status">{notice}</div>}

      {formOpen && (
        <form className="request-form" onSubmit={submit}>
          <div className="request-fields">
            <label>Crisis event *
              <select name="crisisReportId" value={form.crisisReportId} required onChange={changeField}>
                <option value="">Select a crisis report</option>
                {crisisReports.map((report) => <option value={report.id} key={report.id}>
                  #{report.id} · {report.title} ({report.location || 'Location restricted'})
                </option>)}
              </select>
            </label>
            <label>Assistance type *
              <select name="requestType" value={form.requestType} onChange={changeField}>
                {types.map((type) => <option key={type}>{type}</option>)}
              </select>
            </label>
            <label>Quantity *
              <input type="number" min="0.01" step="0.01" required name="quantityRequested" value={form.quantityRequested} onChange={changeField} />
            </label>
            <label>Unit of measure *
              <input required maxLength={30} name="unitOfMeasure" value={form.unitOfMeasure} onChange={changeField} placeholder="packs, litres, people..." />
            </label>
            <label>Priority *
              <select name="priority" value={form.priority} onChange={changeField}>
                {priorities.map((priority) => <option key={priority}>{priority}</option>)}
              </select>
            </label>
            <LocationCapture value={form} onChange={setForm} />
            <label className="request-full">Description *
              <textarea required maxLength={2000} rows={4} name="description" value={form.description} onChange={changeField} placeholder="What is needed and why? English, Sinhala or Tamil are supported." />
            </label>
          </div>
          {crisisReports.length === 0 && <p className="request-hint">No crisis reports available yet. Create a crisis report first, then return here.</p>}
          <button type="submit" disabled={saving || crisisReports.length === 0} className="primary-button">
            {saving ? 'Submitting…' : 'Submit assistance request'}
          </button>
        </form>
      )}

      {!canCoordinate && <div className="panel-header"><h2>Your submitted requests</h2></div>}
      {!loading && listError && <div className="request-notice request-error" role="alert">{listError}</div>}
      {!listError && <div className="request-filterbar">
        <input type="search" aria-label="Search requests" placeholder="Search category, priority, description…" value={search} onChange={(event) => setSearch(event.target.value)} />
        <select aria-label="Filter by status" value={status} onChange={(event) => setStatus(event.target.value)}>
          {['All', 'Pending', 'Approved', 'InProgress', 'Fulfilled', 'Cancelled'].map((value) =>
            <option key={value} value={value}>{value === 'All' ? 'All statuses' : value}</option>)}
        </select>
      </div>}

      {loading ? <div className="state-message" role="status">Loading assistance requests…</div> : !listError && (
        filtered.length === 0 ? <div className="empty-state"><h3>No matching requests</h3><p>Only records returned by the backend are displayed here.</p></div> :
          <div className="table-scroll"><table className="reports-table">
            <thead><tr><th>Case</th><th>Type</th><th>Priority</th><th>Quantity</th><th>Status</th><th>Requested</th></tr></thead>
            <tbody>{filtered.map((request) =>
              <tr key={request.id}>
                <td><strong className="report-title">Request #{request.id}</strong><div className="report-meta">Crisis #{request.crisisReportId}</div><p className="request-description">{request.description}</p>
                  {request.locationDescription && <p className="report-meta">📍 {request.locationDescription}</p>}
                  {!canCoordinate && request.status === 'Fulfilled' && <FeedbackForm requestId={request.id} />}</td>
                <td>{request.requestType}</td>
                <td><span className={'pill ' + String(request.priority || 'Medium').toLowerCase()}>{request.priority}</span></td>
                <td>{Number(request.quantityRequested || 0).toLocaleString('en-LK')} {request.unitOfMeasure}</td>
                <td><span className="status-pill">{request.status}</span></td>
                <td>{formatSqlDate(request.requestedAt)}</td>
              </tr>)}</tbody>
          </table></div>
      )}
    </section>
  )
}
