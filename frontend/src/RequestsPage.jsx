import { useEffect, useMemo, useState } from 'react'
import { authenticatedFetch } from './authApi.js'
import { formatSqlDate } from './sqlDate.js'
import LocationCapture from './LocationCapture.jsx'
import RequestTimeline from './RequestTimeline.jsx'
import CaseWorkflow from './CaseWorkflow.jsx'
import RequestEvidence from './RequestEvidence.jsx'
import './RequestsPage.css'
import { t, useI18n } from './i18n.js'

const reviewMessages = {
  en: {
    heading: 'AI review',
    NotAssessed: 'Awaiting AI assessment',
    Pending: 'AI assessment completed — awaiting coordinator review',
    Deferred: 'Coordinator review deferred',
    Approved: 'Coordinator decision recorded',
    Rejected: 'AI recommendation declined — awaiting follow-up',
    unknown: 'Review progress unavailable',
  },
  si: {
    heading: 'AI සමාලෝචනය',
    NotAssessed: 'AI ඇගයීම සඳහා රැඳී සිටී',
    Pending: 'AI ඇගයීම අවසන් — නිලධාරියාගේ සමාලෝචනයට යොමු කර ඇත',
    Deferred: 'නිලධාරියාගේ සමාලෝචනය කල් දමා ඇත',
    Approved: 'නිලධාරියාගේ තීරණය සටහන් කර ඇත',
    Rejected: 'AI නිර්දේශය ප්‍රතික්ෂේප කර ඇත — වැඩිදුර සමාලෝචනයට යොමු කර ඇත',
    unknown: 'සමාලෝචන ප්‍රගතිය ලබාගත නොහැක',
  },
  ta: {
    heading: 'AI மதிப்பாய்வு',
    NotAssessed: 'AI மதிப்பீட்டிற்காகக் காத்திருக்கிறது',
    Pending: 'AI மதிப்பீடு முடிந்தது — ஒருங்கிணைப்பாளர் மதிப்பாய்விற்காகக் காத்திருக்கிறது',
    Deferred: 'ஒருங்கிணைப்பாளர் மதிப்பாய்வு ஒத்திவைக்கப்பட்டது',
    Approved: 'ஒருங்கிணைப்பாளரின் முடிவு பதிவு செய்யப்பட்டது',
    Rejected: 'AI பரிந்துரை நிராகரிக்கப்பட்டது — தொடர் மதிப்பாய்விற்காகக் காத்திருக்கிறது',
    unknown: 'மதிப்பாய்வு முன்னேற்றம் கிடைக்கவில்லை',
  },
}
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

export default function RequestsPage({ crisisReports = [], canCoordinate = true }) {
  const { language } = useI18n()
  const reviewText = reviewMessages[language] || reviewMessages.en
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
  const [workflow, setWorkflow] = useState([])
  const [workflowFilter, setWorkflowFilter] = useState('All')
  const [workflowReload, setWorkflowReload] = useState(0)
  const [workflowError, setWorkflowError] = useState('')

  useEffect(() => {
    if (!canCoordinate) return
    const controller = new AbortController()
    async function loadWorkflow() {
      try {
        const response = await authenticatedFetch('/api/case-workflow', { signal: controller.signal })
        if (!response.ok) throw new Error('Case management filters are unavailable. Refresh before using them.')
        const rows = await response.json()
        if (!Array.isArray(rows)) throw new Error('Unexpected case management response.')
        if (!controller.signal.aborted) { setWorkflow(rows); setWorkflowError('') }
      } catch (cause) {
        if (!controller.signal.aborted) { setWorkflowError(cause.message); setWorkflow([]) }
      }
    }
    void loadWorkflow()
    return () => controller.abort()
  }, [canCoordinate, reloadCount, workflowReload])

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
    const assignment = workflow.find((row) => row.id === request.id)
    const matchesWorkflow = !canCoordinate || workflowError || workflowFilter === 'All' || (assignment && (
      workflowFilter === 'Escalated' ? assignment.isEscalated :
        workflowFilter === 'Unassigned' ? !assignment.assignedCaseWorkerId : !!assignment.assignedCaseWorkerId))
    return text.includes(search.trim().toLowerCase()) && matchesWorkflow &&
      (status === 'All' || request.status === status)
  }), [requests, search, status, workflow, workflowFilter, workflowError, canCoordinate])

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
        <div className="request-toolbar">
          <button type="button" className="outline-button" onClick={() => {
            setLoading(true)
            setReloadCount((count) => count + 1)
          }}>{t('↻ Refresh')}</button>
          {canCoordinate && <button type="button" className="primary-button" onClick={() => {
            setFormOpen((visible) => !visible)
            setError('')
          }}>{t(formOpen ? 'Close form' : '+ Request assistance')}</button>}
        </div>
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
      {canCoordinate && workflowError && <p role="alert" className="request-notice request-error">{t(workflowError)}</p>}
      {!listError && <div className="request-filterbar">
        {canCoordinate && <select aria-label={t('Filter by case management')} value={workflowFilter}
          disabled={!!workflowError} onChange={(event) => setWorkflowFilter(event.target.value)}>
          <option value="All">{t('All case assignments')}</option>
          <option value="Escalated">{t('Escalated cases')}</option>
          <option value="Unassigned">{t('Unassigned cases')}</option>
          <option value="Assigned">{t('Assigned cases')}</option>
        </select>}
        <input type="search" aria-label={t('Search requests')} placeholder={t('Search category, priority, description…')} value={search} onChange={(event) => setSearch(event.target.value)} />
        <select aria-label={t('Filter by status')} value={status} onChange={(event) => setStatus(event.target.value)}>
          {['All', 'Pending', 'Approved', 'InProgress', 'Fulfilled', 'Cancelled'].map((value) =>
            <option key={value} value={value}>{t(value === 'All' ? 'All statuses' : value)}</option>)}
        </select>
      </div>}

      {loading ? <div className="state-message" role="status">{t('Loading assistance requests…')}</div> : !listError && (
        filtered.length === 0 ? <div className="empty-state"><h3>{t('No matching requests')}</h3><p>{t('Only records returned by the backend are displayed here.')}</p></div> :
          <div className="table-scroll"><table className="reports-table">
            <thead><tr><th>{t('Case')}</th><th>{t('Type')}</th><th>{t('Priority')}</th><th>{t('Quantity')}</th><th>{t('Status')}</th><th>{reviewText.heading}</th><th>{t('Requested')}</th></tr></thead>
            <tbody>{filtered.map((request) =>
              <tr key={request.id}>
                <td><strong className="report-title">{t('Request #{id}', { id: request.id })}</strong><div className="report-meta">{t('Crisis #{id}', { id: request.crisisReportId })}</div><p className="request-description">{request.description}</p>
                  {request.locationDescription && <p className="report-meta">📍 {request.locationDescription}</p>}
                  <RequestTimeline requestId={request.id} />
                  <RequestEvidence requestId={request.id} closed={['Fulfilled', 'Cancelled'].includes(request.status)} />
                  {canCoordinate && <>
                    {workflow.find((row) => row.id === request.id)?.isEscalated &&
                      <p className="pill critical">{t('Escalated — coordinator attention required')}</p>}
                    <CaseWorkflow requestId={request.id} onUpdated={() => {
                      setWorkflowReload((value) => value + 1)
                      setReloadCount((value) => value + 1)
                    }} />
                  </>}
                  {!canCoordinate && request.status === 'Fulfilled' && <FeedbackForm requestId={request.id} />}</td>
                <td>{t(request.requestType)}</td>
                <td><span className={'pill ' + String(request.priority || 'Medium').toLowerCase()}>{t(request.priority)}</span></td>
                <td>{Number(request.quantityRequested || 0).toLocaleString('en-LK')} {t(request.unitOfMeasure)}</td>
                <td><span className="status-pill">{t(request.status)}</span></td>
                <td><span className="operations-detail">{Object.hasOwn(reviewText, request.aiReviewState) && request.aiReviewState !== 'heading' && request.aiReviewState !== 'unknown' ? reviewText[request.aiReviewState] : reviewText.unknown}</span></td>
                <td>{formatSqlDate(request.requestedAt)}</td>
              </tr>)}</tbody>
          </table></div>
      )}
    </section>
  )
}
