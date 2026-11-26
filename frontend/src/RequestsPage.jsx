import { useEffect, useMemo, useState } from 'react'
import { authenticatedFetch } from './authApi.js'
import { formatSqlDate } from './sqlDate.js'
import LocationCapture from './LocationCapture.jsx'
import './RequestsPage.css'
import { t } from './i18n.js'
import CaseDetails from './CaseDetails.jsx'

const types = ['Food', 'Water', 'Medicine', 'Shelter', 'Rescue', 'Transport', 'Accessibility']
const PAGE_SIZE = 25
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
      {!open && <button type="button" className="small-button" onClick={() => setOpen(true)}>{t('Rate this assistance')}</button>}
      {open && (
        <form onSubmit={submit} className="request-feedback-form">
          <label>{t('Rating')}
            <select name="rating" defaultValue="5" required>
              {[5, 4, 3, 2, 1].map((value) => <option key={value} value={value}>{'★'.repeat(value)} ({value})</option>)}
            </select>
          </label>
          <label>{t('Comment (optional)')}<input name="comment" maxLength={500} /></label>
          <button className="small-button" disabled={state.busy}>{t('Send feedback')}</button>
          <button type="button" className="small-button" onClick={() => setOpen(false)}>{t('Cancel')}</button>
        </form>
      )}
      {state.error && <p className="request-notice request-error" role="alert">{t(state.error)}</p>}
    </div>
  )
}

async function readError(response) {
  const body = await response.json().catch(() => null)
  if (body?.errors) {
    const validation = Object.values(body.errors).flat().join(' ')
    if (validation) return validation
  }
  return body?.message || body?.title || t('Request failed (HTTP {status}).', { status: response.status })
}

export default function RequestsPage({ crisisReports = [], canCoordinate = true, canManageCases = false }) {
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
  const [type, setType] = useState('All')
  const [sort, setSort] = useState('newest')
  const [page, setPage] = useState(1)
  const [paging, setPaging] = useState({ total: 0, totalPages: 1 })
  const [query, setQuery] = useState('')

  // Debounce typing so the server is queried once the user pauses.
  useEffect(() => {
    const timer = setTimeout(() => { setQuery(search.trim()); setPage(1) }, 350)
    return () => clearTimeout(timer)
  }, [search])

  useEffect(() => {
    const controller = new AbortController()
    async function load() {
      try {
        // Staff lists are paged, filtered and sorted on the server; a citizen's own list is small.
        const params = new URLSearchParams({ page: String(page), pageSize: String(PAGE_SIZE), sort })
        if (status !== 'All') params.set('status', status)
        if (type !== 'All') params.set('type', type)
        if (query) params.set('search', query)
        const endpoint = canCoordinate ? `/api/emergency-requests/search?${params}` : '/api/emergency-requests/mine'
        const response = await authenticatedFetch(endpoint, { signal: controller.signal })
        if (response.status === 404 && !canCoordinate) throw new Error('Your request history is unavailable.')
        if (!response.ok) throw new Error(await readError(response))
        const body = await response.json()
        const items = canCoordinate ? body?.items : body
        if (!Array.isArray(items)) throw new Error('Unexpected request-list response.')
        if (!controller.signal.aborted) {
          setRequests(items)
          if (canCoordinate) setPaging({ total: body.total, totalPages: Math.max(1, body.totalPages) })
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
  }, [reloadCount, canCoordinate, page, status, type, sort, query])

  const filtered = useMemo(() => canCoordinate ? requests : requests.filter((request) => {
    const text = [request.requestType, request.description, request.priority,
      request.crisisReportId, request.status].join(' ').toLowerCase()
    return text.includes(search.trim().toLowerCase()) &&
      (status === 'All' || request.status === status)
  }), [requests, search, status, canCoordinate])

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
      setNotice(t('Assistance request #{id} submitted.', { id: saved.id }))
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
          <h2>{t(canCoordinate ? 'Incoming assistance requests' : 'Request emergency assistance')}</h2>
          <p>{t(canCoordinate ? 'Review submitted requests or record a new case.' : 'Link your request to an existing crisis report.')}</p>
        </div>
        {canCoordinate && <div className="request-toolbar">
          <button type="button" className="outline-button" onClick={() => {
            setLoading(true)
            setReloadCount((count) => count + 1)
          }}>{t('↻ Refresh')}</button>
          <button type="button" className="primary-button" onClick={() => {
            setFormOpen((visible) => !visible)
            setError('')
          }}>{t(formOpen ? 'Close form' : '+ Request assistance')}</button>
        </div>}
      </div>

      {error && <div className="request-notice request-error" role="alert">{t(error)}</div>}
      {notice && <div className="request-notice" role="status">{t(notice)}</div>}

      {formOpen && (
        <form className="request-form" onSubmit={submit}>
          <div className="request-fields">
            <label>{t('Crisis event *')}
              <select name="crisisReportId" value={form.crisisReportId} required onChange={changeField}>
                <option value="">{t('Select a crisis report')}</option>
                {crisisReports.map((report) => <option value={report.id} key={report.id}>
                  #{report.id} · {report.title} ({report.location || t('Location restricted')})
                </option>)}
              </select>
            </label>
            <label>{t('Assistance type *')}
              <select name="requestType" value={form.requestType} onChange={changeField}>
                {types.map((type) => <option key={type} value={type}>{t(type)}</option>)}
              </select>
            </label>
            <label>{t('Quantity *')}
              <input type="number" min="0.01" step="0.01" required name="quantityRequested" value={form.quantityRequested} onChange={changeField} />
            </label>
            <label>{t('Unit of measure *')}
              <input required maxLength={30} name="unitOfMeasure" value={form.unitOfMeasure} onChange={changeField} placeholder={t('packs, litres, people...')} />
            </label>
            <label>{t('Priority *')}
              <select name="priority" value={form.priority} onChange={changeField}>
                {priorities.map((priority) => <option key={priority} value={priority}>{t(priority)}</option>)}
              </select>
            </label>
            <LocationCapture value={form} onChange={setForm} />
            <label className="request-full">{t('Description *')}
              <textarea required maxLength={2000} rows={4} name="description" value={form.description} onChange={changeField} placeholder={t('What is needed and why? English, Sinhala or Tamil are supported.')} />
            </label>
          </div>
          {crisisReports.length === 0 && <p className="request-hint">{t('No crisis reports available yet. Create a crisis report first, then return here.')}</p>}
          <button type="submit" disabled={saving || crisisReports.length === 0} className="primary-button">
            {t(saving ? 'Submitting…' : 'Submit assistance request')}
          </button>
        </form>
      )}

      {!canCoordinate && <div className="panel-header"><h2>{t('Your submitted requests')}</h2></div>}
      {!loading && listError && <div className="request-notice request-error" role="alert">{t(listError)}</div>}
      {!listError && <div className="request-filterbar">
        <input type="search" aria-label={t('Search requests')} placeholder={t('Search category, priority, description…')} value={search} onChange={(event) => setSearch(event.target.value)} />
        <select aria-label={t('Filter by status')} value={status} onChange={(event) => { setStatus(event.target.value); setPage(1) }}>
          {['All', 'Pending', 'Approved', 'InProgress', 'Fulfilled', 'Cancelled'].map((value) =>
            <option key={value} value={value}>{t(value === 'All' ? 'All statuses' : value)}</option>)}
        </select>
        {canCoordinate && <>
          <select aria-label={t('Filter by type')} value={type} onChange={(event) => { setType(event.target.value); setPage(1) }}>
            {['All', ...types].map((value) => <option key={value} value={value}>{t(value === 'All' ? 'All types' : value)}</option>)}
          </select>
          <select aria-label={t('Sort requests')} value={sort} onChange={(event) => { setSort(event.target.value); setPage(1) }}>
            <option value="newest">{t('Newest first')}</option>
            <option value="oldest">{t('Oldest first')}</option>
            <option value="priority">{t('Highest priority first')}</option>
          </select>
        </>}
      </div>}

      {loading ? <div className="state-message" role="status">{t('Loading assistance requests…')}</div> : !listError && (
        filtered.length === 0 ? <div className="empty-state"><h3>{t('No matching requests')}</h3><p>{t('Only records returned by the backend are displayed here.')}</p></div> :
          <div className="table-scroll"><table className="reports-table">
            <thead><tr><th>{t('Case')}</th><th>{t('Type')}</th><th>{t('Priority')}</th><th>{t('Quantity')}</th><th>{t('Status')}</th><th>{t('Requested')}</th></tr></thead>
            <tbody>{filtered.map((request) =>
              <tr key={request.id}>
                <td><strong className="report-title">{t('Request #{id}', { id: request.id })}</strong><div className="report-meta">{t('Crisis #{id}', { id: request.crisisReportId })}</div><p className="request-description">{request.description}</p>
                  {request.locationDescription && <p className="report-meta">📍 {request.locationDescription}</p>}
                  {request.isEscalated && <p><span className="pill critical">{t('Escalated')}</span> {request.escalationReason}</p>}
                  {request.mergedIntoRequestId && <p className="report-meta">{t('Combined into request #{id}', { id: request.mergedIntoRequestId })}</p>}
                  {!canCoordinate && request.status === 'Fulfilled' && <FeedbackForm requestId={request.id} />}
                  <CaseDetails request={request} canManage={canManageCases} canUpload={!canCoordinate || canManageCases} onChanged={() => setReloadCount((count) => count + 1)} /></td>
                <td>{t(request.requestType)}</td>
                <td><span className={'pill ' + String(request.priority || 'Medium').toLowerCase()}>{t(request.priority)}</span></td>
                <td>{Number(request.quantityRequested || 0).toLocaleString('en-LK')} {t(request.unitOfMeasure)}</td>
                <td><span className="status-pill">{t(request.status)}</span></td>
                <td>{formatSqlDate(request.requestedAt)}</td>
              </tr>)}</tbody>
          </table></div>
      )}
      {canCoordinate && !listError && paging.total > 0 && (
        <nav className="pagination" aria-label={t('Request pages')}>
          <button type="button" className="small-button" disabled={page <= 1 || loading} onClick={() => setPage((value) => value - 1)}>{t('Previous')}</button>
          <span role="status">{t('Page {page} of {pages} · {total} requests', { page, pages: paging.totalPages, total: paging.total })}</span>
          <button type="button" className="small-button" disabled={page >= paging.totalPages || loading} onClick={() => setPage((value) => value + 1)}>{t('Next')}</button>
        </nav>
      )}
    </section>
  )
}
