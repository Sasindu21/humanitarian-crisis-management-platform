import { useEffect, useState } from 'react'
import { authenticatedFetch } from './authApi.js'
import { t } from './i18n.js'
import './CaseWorkflow.css'

async function read(response) {
  const body = await response.json().catch(() => null)
  if (!response.ok) throw new Error(body?.message || 'Could not load or update case management.')
  return body
}

function WorkflowForm({ requestId, onUpdated }) {
  const [data, setData] = useState(null)
  const [staff, setStaff] = useState([])
  const [reload, setReload] = useState(0)
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [action, setAction] = useState('Assign')
  const [assignee, setAssignee] = useState('')
  const [note, setNote] = useState('')

  useEffect(() => {
    const controller = new AbortController()
    async function load() {
      try {
        const [current, people] = await Promise.all([
          authenticatedFetch(`/api/case-workflow/${requestId}`, { signal: controller.signal }).then(read),
          authenticatedFetch('/api/case-workflow/staff', { signal: controller.signal }).then(read),
        ])
        if (!Array.isArray(people)) throw new Error('Unexpected staff response.')
        if (!controller.signal.aborted) {
          setData(current)
          setStaff(people)
          setAssignee(current.assignedCaseWorkerId || '')
          setError('')
        }
      } catch (cause) {
        if (!controller.signal.aborted) setError(cause.message)
      } finally {
        if (!controller.signal.aborted) setLoading(false)
      }
    }
    void load()
    return () => controller.abort()
  }, [requestId, reload])

  async function submit(event) {
    event.preventDefault()
    if (busy) return
    setBusy(true)
    setError('')
    setNotice('')
    try {
      const response = await authenticatedFetch(`/api/case-workflow/${requestId}`, {
        method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ action, note: note.trim(), version: data.version,
          assignedCaseWorkerId: action === 'Assign' ? assignee : null }),
      })
      const saved = await read(response)
      setData(saved)
      setNote('')
      setNotice('Case management updated. Refresh progress to see the history entry.')
      onUpdated?.()
    } catch (cause) {
      setError(cause.message)
    } finally {
      setBusy(false)
    }
  }

  return <div className="case-workflow">
    <div className="case-workflow-heading"><strong>{t('Case management')}</strong>
      <button className="small-button" type="button" disabled={loading || busy}
        onClick={() => { setLoading(true); setReload((value) => value + 1) }}>{t('Refresh')}</button></div>
    {loading && <p role="status">{t('Loading…')}</p>}
    {error && <p role="alert">{t(error)}</p>}
    {notice && <p role="status">{t(notice)}</p>}
    {!loading && data && <>
      <p>{t('Assigned to')}: {staff.find((person) => person.id === data.assignedCaseWorkerId)?.fullName ||
        t(data.assignedCaseWorkerId ? 'Staff account unavailable' : 'Unassigned')}</p>
      <span className={data.isEscalated ? 'pill critical' : 'status-pill'}>
        {t(data.isEscalated ? 'Escalated — coordinator attention required' : 'No active escalation')}</span>
      {['Fulfilled', 'Cancelled'].includes(data.status) ? <p>{t('This case is closed.')}</p> :
        <form onSubmit={submit}>
          <label>{t('Action')}<select value={action} disabled={busy} onChange={(event) => setAction(event.target.value)}>
            <option value="Assign">{t('Assign staff member')}</option>
            <option value="Escalate" disabled={data.isEscalated}>{t('Escalate to coordinator')}</option>
            <option value="ResolveEscalation" disabled={!data.isEscalated}>{t('Resolve escalation (coordinator only)')}</option>
          </select></label>
          {action === 'Assign' && <label>{t('Staff member')}<select required value={assignee}
            disabled={busy} onChange={(event) => setAssignee(event.target.value)}>
            <option value="">{t('Choose staff member')}</option>
            {staff.map((person) => <option key={person.id} value={person.id}>{person.fullName}</option>)}
          </select></label>}
          <label>{t('Internal reason')}<textarea required maxLength={500} rows={3} value={note}
            disabled={busy} onChange={(event) => setNote(event.target.value)} /></label>
          <small>{t('The reason is visible to case staff only. The citizen receives a general progress update.')}</small>
          <button className="small-button" disabled={busy || !note.trim()}>{t(busy ? 'Saving…' : 'Save case update')}</button>
        </form>}
    </>}
  </div>
}

export default function CaseWorkflow({ requestId, onUpdated }) {
  const [open, setOpen] = useState(false)
  return <div>
    <button type="button" className="small-button" aria-expanded={open}
      onClick={() => setOpen((value) => !value)}>{t(open ? 'Hide case management' : 'Manage case')}</button>
    {open && <WorkflowForm key={requestId} requestId={requestId} onUpdated={onUpdated} />}
  </div>
}
