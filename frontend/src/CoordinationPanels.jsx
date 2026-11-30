import { useState } from 'react'
import { authenticatedFetch } from './authApi.js'
import { MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'
import { t, useI18n } from './i18n.js'

async function postJson(path, body) {
  const response = await authenticatedFetch(path, {
    method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body),
  })
  const payload = await response.json().catch(() => undefined)
  if (!response.ok) throw new Error(payload?.detail || payload?.title || t('Request failed (HTTP {status}).', { status: response.status }))
  return payload
}

/** Automatic crisis briefing in the interface language (template-based; advisory). */
export function CrisisBriefingPanel() {
  const { language } = useI18n()
  const reports = useOperationsData('/api/crisis-reports')
  const [reportId, setReportId] = useState('')
  const chosen = reportId || reports.data?.[0]?.id || ''
  const briefing = useOperationsData(chosen ? `/api/crisis-reports/${chosen}/briefing?language=${language}` : null)
  return (
    <RecordsPanel title="Crisis briefing" description="Generated automatically from current platform data in your language. Verify before sharing.">
      <RequestFeedback data={reports} />
      {reports.data?.length > 0 && (
        <label className="operations-field">{t('Crisis')}
          <select value={chosen} onChange={(event) => setReportId(event.target.value)}>
            {reports.data.map((report) => <option key={report.id} value={report.id}>{report.title}</option>)}
          </select>
        </label>
      )}
      <RequestFeedback data={briefing} />
      {briefing.data && (
        <ul className="briefing-lines" lang={language}>
          {briefing.data.lines.map((line, index) => <li key={index}>{line}</li>)}
        </ul>
      )}
    </RecordsPanel>
  )
}

/** Automated, multilingual guidance for citizens; danger always shows emergency numbers first. */
export function SupportAssistantPanel({ onNavigate }) {
  const { language } = useI18n()
  const [conversation, setConversation] = useState([])
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  async function ask(event) {
    event.preventDefault()
    const form = event.currentTarget
    const message = new FormData(form).get('message').trim()
    if (message.length < 2) return
    setBusy(true)
    setError('')
    try {
      const reply = await postJson('/api/assistant/messages', { message, language })
      setConversation((items) => [...items.slice(-5), { message, reply }])
      form.reset()
    } catch (problem) {
      setError(t(problem.message))
    } finally {
      setBusy(false)
    }
  }

  const emergencyNotice = t('In immediate danger call 119 (police) or 1990 (ambulance).')

  return (
    <RecordsPanel title="Help assistant" description="Ask about emergencies, shelter, supplies, request status, volunteering, donations or alerts. Answers are fixed guidance, not a person.">
      <div className="emergency-info-banner" role="note" aria-label={t('Emergency contact numbers')}>
        <svg className="emergency-info-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <path d="M10.29 3.86L1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0z" />
          <line x1="12" y1="9" x2="12" y2="13" />
          <line x1="12" y1="17" x2="12.01" y2="17" />
        </svg>
        <p className="emergency-info-text" lang={language}>
          {emergencyNotice.split(/(119|1990)/g).map((part, index) =>
            part === '119' || part === '1990' ? (
              <a key={index} href={`tel:${part}`} className="emergency-tel-link">
                {part}
              </a>
            ) : (
              part
            )
          )}
        </p>
      </div>
      <div className="assistant-log" aria-live="polite">
        {conversation.map((item, index) => (
          <div key={index} className="assistant-turn">
            <p className="assistant-question">{item.message}</p>
            <p className={`assistant-answer${item.reply.emergency ? ' error-alert' : ''}`} lang={language}>{item.reply.reply}</p>
            {item.reply.page && onNavigate && (
              <button type="button" className="small-button" onClick={() => onNavigate(item.reply.page)}>{t('Open the relevant page')}</button>
            )}
          </div>
        ))}
      </div>
      {error && <p className="operations-feedback error-alert" role="alert">{error}</p>}
      <form className="operations-form compact" onSubmit={ask}>
        <label>{t('Your question')}<input name="message" required minLength={2} maxLength={500} autoComplete="off" /></label>
        <button className="primary-button" disabled={busy}>{t('Ask')}</button>
      </form>
    </RecordsPanel>
  )
}

const URGENCIES = ['Low', 'Medium', 'High', 'Critical']

/** Supply requests: logistics and shelters ask, partners pledge, requesters confirm receipt. */
export function SupplyRequestsPanel({ canRequest = false, canPledge = false, shelters = [] }) {
  const list = useOperationsData('/api/resource-requests')
  const organizations = useOperationsData(canRequest ? '/api/organizations' : null)
  const mutation = useOperationsMutation(() => list.reload())

  async function create(event) {
    event.preventDefault()
    const form = event.currentTarget
    const fields = new FormData(form)
    const optional = (name) => (fields.get(name) ? Number(fields.get(name)) : null)
    const saved = await mutation.save('/api/resource-requests', 'POST', {
      itemDescription: fields.get('itemDescription'), quantity: Number(fields.get('quantity')), unit: fields.get('unit'),
      reason: fields.get('reason'), urgency: fields.get('urgency'), shelterId: optional('shelterId'),
      reliefOrganizationId: optional('reliefOrganizationId'), resourceTypeId: null, emergencyRequestId: null,
    }, 'Supply request sent to partner organisations.')
    if (saved) form.reset()
  }

  const act = (row, action, message) => mutation.save(`/api/resource-requests/${row.id}/${action}`, 'PUT', { note: null, version: row.version }, message)
  const organizationRows = Array.isArray(organizations.data) ? organizations.data : organizations.data?.items ?? []

  return (
    <RecordsPanel title="Supply requests" description="Ask partner organisations for supplies when stock or shelter capacity is short. A pledge is a record only; it does not move stock.">
      <RequestFeedback data={list} />
      <MutationFeedback mutation={mutation} />
      {list.data?.length === 0 && <p className="operations-detail">{t('No supply requests yet.')}</p>}
      {list.data?.length > 0 && (
        <div className="table-scroll"><table className="reports-table">
          <thead><tr><th>{t('Item')}</th><th>{t('Quantity')}</th><th>{t('For')}</th><th>{t('Urgency')}</th><th>{t('Status')}</th><th>{t('Actions')}</th></tr></thead>
          <tbody>{list.data.map((row) => (
            <tr key={row.id}>
              <td><strong>{row.itemDescription}</strong><p className="operations-detail">{row.reason}</p>{row.responseNote && <p className="operations-detail">{row.responseNote}</p>}</td>
              <td>{Number(row.quantity).toLocaleString('en-LK')} {row.unit}</td>
              <td>{row.shelterName ?? t('Logistics stock')}{row.organizationName ? ` → ${row.organizationName}` : ''}</td>
              <td><span className={`pill ${row.urgency.toLowerCase()}`}>{t(row.urgency)}</span></td>
              <td><span className="status-pill">{t(row.status)}</span></td>
              <td>
                {canPledge && row.status === 'Open' && <button type="button" className="small-button" disabled={mutation.busy} onClick={() => act(row, 'pledge', 'Pledge recorded.')}>{t('Pledge supplies')}</button>}
                {canRequest && ['Open', 'Pledged'].includes(row.status) && <>
                  <button type="button" className="small-button" disabled={mutation.busy} onClick={() => act(row, 'fulfil', 'Marked as received.')}>{t('Mark received')}</button>{' '}
                  <button type="button" className="small-button" disabled={mutation.busy} onClick={() => act(row, 'cancel', 'Supply request withdrawn.')}>{t('Withdraw')}</button>
                </>}
              </td>
            </tr>
          ))}</tbody>
        </table></div>
      )}
      {canRequest && (
        <form className="operations-form" onSubmit={create}>
          <h4>{t('Request supplies from partners')}</h4>
          <div className="operations-fields">
            <label>{t('Item')}<input name="itemDescription" required minLength={2} maxLength={200} /></label>
            <label>{t('Quantity')}<input name="quantity" type="number" min="0.01" step="0.01" required /></label>
            <label>{t('Unit')}<input name="unit" required maxLength={30} placeholder={t('for example packs')} /></label>
            <label>{t('Urgency')}<select name="urgency" defaultValue="High">{URGENCIES.map((value) => <option key={value} value={value}>{t(value)}</option>)}</select></label>
            <label>{t('Shelter')}<select name="shelterId" defaultValue=""><option value="">{t('Logistics stock (no shelter)')}</option>{shelters.map((shelter) => <option key={shelter.id} value={shelter.id}>{shelter.name}</option>)}</select></label>
            <label>{t('Partner organisation')}<select name="reliefOrganizationId" defaultValue=""><option value="">{t('Any partner')}</option>{organizationRows.map((organization) => <option key={organization.id} value={organization.id}>{organization.name}</option>)}</select></label>
            <label className="request-full">{t('Reason')}<input name="reason" required minLength={5} maxLength={500} /></label>
          </div>
          <button className="primary-button" disabled={mutation.busy}>{t('Send supply request')}</button>
        </form>
      )}
    </RecordsPanel>
  )
}
