import { useEffect, useMemo, useState } from 'react'
import { authenticatedFetch } from './authApi.js'
import './RequestsPage.css'

const types = ['Food', 'Water', 'Medicine', 'Shelter', 'Rescue']
const priorities = ['Low', 'Medium', 'High', 'Critical']
const blankRequest = {
  crisisReportId: '', requestType: 'Food', description: '',
  quantityRequested: '1', unitOfMeasure: 'units', priority: 'Medium',
}

async function readError(response) {
  const body = await response.json().catch(() => null)
  if (body?.errors) {
    const validation = Object.values(body.errors).flat().join(' ')
    if (validation) return validation
  }
  return body?.message || body?.title || 'Request failed with HTTP ' + response.status
}

function dateLabel(value) {
  if (!value) return '—'
  const time = new Date(value)
  return Number.isNaN(time.getTime()) ? '—' : time.toLocaleString('en-LK', {
    dateStyle: 'medium', timeStyle: 'short',
  })
}

export default function RequestsPage({ crisisReports = [] }) {
  const [requests, setRequests] = useState([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [reloadCount, setReloadCount] = useState(0)
  const [formOpen, setFormOpen] = useState(false)
  const [form, setForm] = useState(blankRequest)
  const [saving, setSaving] = useState(false)
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('All')

  useEffect(() => {
    let active = true
    async function load() {
      try {
        const response = await authenticatedFetch('/api/emergency-requests')
        if (!response.ok) throw new Error(await readError(response))
        const body = await response.json()
        if (!Array.isArray(body)) throw new Error('Unexpected request-list response.')
        if (active) {
          setRequests(body)
          setError('')
        }
      } catch (cause) {
        if (active) setError(cause?.message || 'Unable to load emergency requests.')
      } finally {
        if (active) setLoading(false)
      }
    }
    void load()
    return () => { active = false }
  }, [reloadCount])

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
        }),
      })
      if (!response.ok) throw new Error(await readError(response))
      setNotice('Assistance request submitted successfully.')
      setForm(blankRequest)
      setFormOpen(false)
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
          <h2>Emergency Assistance Requests</h2>
          <p>View requests and submit a genuine case to the ASP.NET Core API.</p>
        </div>
        <div className="request-toolbar">
          <button type="button" className="outline-button" onClick={() => {
            setLoading(true)
            setReloadCount((count) => count + 1)
          }}>↻ Refresh</button>
          <button type="button" className="primary-button" onClick={() => {
            setFormOpen((visible) => !visible)
            setError('')
          }}>{formOpen ? 'Close form' : '+ Request assistance'}</button>
        </div>
      </div>

      {error && <div className="request-notice request-error" role="alert">{error}</div>}
      {notice && <div className="request-notice" role="status">{notice}</div>}

      {formOpen && (
        <form className="request-form" onSubmit={submit}>
          <div className="request-context">
            <strong>New assistance request</strong>
            <p>Requests must be linked to a verified crisis report. Approval and fulfillment are handled by authorized backend workflows.</p>
          </div>
          <div className="request-fields">
            <label>Crisis event *
              <select name="crisisReportId" value={form.crisisReportId} required onChange={changeField}>
                <option value="">Select a crisis report</option>
                {crisisReports.map((report) => <option value={report.id} key={report.id}>
                  #{report.id} · {report.title} ({report.location})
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
            <label className="request-full">Description *
              <textarea required maxLength={2000} rows={4} name="description" value={form.description} onChange={changeField} placeholder="What is needed and why?" />
            </label>
          </div>
          {crisisReports.length === 0 && <p className="request-hint">No crisis reports available yet. Create a crisis report first, then return here.</p>}
          <button type="submit" disabled={saving || crisisReports.length === 0} className="primary-button">
            {saving ? 'Submitting…' : 'Submit assistance request'}
          </button>
        </form>
      )}

      <div className="request-filterbar">
        <input type="search" aria-label="Search requests" placeholder="Search category, priority, description…" value={search} onChange={(event) => setSearch(event.target.value)} />
        <select aria-label="Filter by status" value={status} onChange={(event) => setStatus(event.target.value)}>
          {['All', 'Pending', 'Approved', 'InProgress', 'Fulfilled', 'Cancelled'].map((value) =>
            <option key={value} value={value}>{value === 'All' ? 'All statuses' : value}</option>)}
        </select>
      </div>

      {loading ? <div className="state-message">Loading assistance requests…</div> :
        filtered.length === 0 ? <div className="empty-state"><h3>No matching requests</h3><p>Only records returned by the backend are displayed here.</p></div> :
          <div className="table-scroll"><table className="reports-table">
            <thead><tr><th>Case</th><th>Type</th><th>Priority</th><th>Quantity</th><th>Status</th><th>Requested</th></tr></thead>
            <tbody>{filtered.map((request) =>
              <tr key={request.id}>
                <td><strong className="report-title">Request #{request.id}</strong><div className="report-meta">Crisis #{request.crisisReportId}</div><p className="request-description">{request.description}</p></td>
                <td>{request.requestType}</td>
                <td><span className={'pill ' + String(request.priority || 'Medium').toLowerCase()}>{request.priority}</span></td>
                <td>{Number(request.quantityRequested || 0).toLocaleString('en-LK')} {request.unitOfMeasure}</td>
                <td><span className="status-pill">{request.status}</span></td>
                <td>{dateLabel(request.requestedAt)}</td>
              </tr>)}</tbody>
          </table></div>
      }
    </section>
  )
}
