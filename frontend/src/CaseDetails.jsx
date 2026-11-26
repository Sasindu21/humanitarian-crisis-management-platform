import { useCallback, useState } from 'react'
import { authenticatedFetch } from './authApi.js'
import { colomboDateTime, t } from './i18n.js'
import { EVIDENCE_TYPES, evidenceProblem } from './evidence.js'

const ACTIONS = {
  Submitted: 'Request submitted',
  StatusChanged: 'Status changed',
  PriorityChanged: 'Priority changed',
  Escalated: 'Escalated for urgent attention',
  EscalationCleared: 'Escalation cleared',
  Merged: 'Combined into another request',
  MergedFrom: 'Duplicate request combined into this one',
  Reopened: 'Request reopened',
  Cancelled: 'Request cancelled',
  EvidenceAdded: 'Evidence added',
  AiReviewApprove: 'AI recommendation approved',
  AiReviewOverride: 'AI recommendation overridden',
  AiReviewReject: 'AI recommendation rejected',
  AiReviewDefer: 'AI recommendation deferred',
}

async function readJson(response) {
  const payload = await response.json().catch(() => undefined)
  if (!response.ok) {
    const validation = Object.values(payload?.errors || {}).flat().join(' ')
    throw new Error(validation || payload?.message || payload?.detail || payload?.title || t('Request failed (HTTP {status}).', { status: response.status }))
  }
  return payload
}

export default function CaseDetails({ request, canManage = false, canUpload = false, onChanged = () => {} }) {
  const [history, setHistory] = useState(null)
  const [evidence, setEvidence] = useState([])
  const [status, setStatus] = useState({ busy: false, error: '', notice: '' })
  const base = `/api/emergency-requests/${request.id}`
  const closed = ['Fulfilled', 'Cancelled'].includes(request.status)

  const load = useCallback(async () => {
    try {
      const [timeline, files] = await Promise.all([
        authenticatedFetch(`${base}/history`).then(readJson),
        authenticatedFetch(`${base}/evidence`).then(readJson),
      ])
      setHistory(timeline)
      setEvidence(files)
    } catch (error) {
      setStatus({ busy: false, error: error.message, notice: '' })
    }
  }, [base])

  async function run(action, notice) {
    setStatus({ busy: true, error: '', notice: '' })
    try {
      await action()
      setStatus({ busy: false, error: '', notice })
      await load()
      onChanged()
    } catch (error) {
      setStatus({ busy: false, error: t(error.message), notice: '' })
    }
  }

  function upload(event) {
    event.preventDefault()
    const form = event.currentTarget
    const file = form.elements.file.files[0]
    const problem = evidenceProblem(file)
    if (problem) {
      setStatus({ busy: false, error: t(problem), notice: '' })
      return
    }
    const body = new FormData()
    body.append('file', file)
    run(() => authenticatedFetch(`${base}/evidence`, { method: 'POST', body }).then(readJson), t('Evidence uploaded.'))
      .then(() => form.reset())
  }

  async function download(item) {
    try {
      const response = await authenticatedFetch(`${base}/evidence/${item.id}`)
      if (!response.ok) throw new Error(t('Request failed (HTTP {status}).', { status: response.status }))
      const url = URL.createObjectURL(await response.blob())
      const link = Object.assign(document.createElement('a'), { href: url, download: item.fileName })
      link.click()
      setTimeout(() => URL.revokeObjectURL(url), 1000)
    } catch (error) {
      setStatus({ busy: false, error: error.message, notice: '' })
    }
  }

  const post = (path, body, method = 'POST') => authenticatedFetch(`${base}/${path}`, {
    method, headers: { 'Content-Type': 'application/json' }, body: body === undefined ? undefined : JSON.stringify(body),
  }).then((response) => (response.status === 204 ? null : readJson(response)))

  function escalate(event) {
    event.preventDefault()
    const reason = new FormData(event.currentTarget).get('reason')
    run(() => post('escalate', { reason }), t('The request was escalated.'))
  }

  function reopen(event) {
    event.preventDefault()
    const reason = new FormData(event.currentTarget).get('reason')
    run(() => post('reopen', { reason }), t('The request was reopened.'))
  }

  function cancel(event) {
    event.preventDefault()
    const reason = new FormData(event.currentTarget).get('reason')
    run(() => post('cancel', { reason }), t('The request was cancelled.'))
  }

  function merge(event) {
    event.preventDefault()
    const fields = new FormData(event.currentTarget)
    run(() => post('merge', { intoRequestId: Number(fields.get('intoRequestId')), note: fields.get('note') || null }),
      t('The duplicate was combined into request #{id}.', { id: fields.get('intoRequestId') }))
  }

  return (
    <details className="case-details" onToggle={(event) => { if (event.currentTarget.open && history === null) load() }}>
      <summary>{t('Case timeline and evidence')}</summary>
      {status.error && <p className="operations-feedback error-alert" role="alert">{status.error}</p>}
      {status.notice && <p className="operations-feedback" role="status">{status.notice}</p>}

      {history === null ? <p className="operations-detail" role="status">{t('Loading…')}</p> : (
        <ol className="case-timeline">
          {history.map((entry, index) => (
            <li key={index}>
              <strong>{t(ACTIONS[entry.action] ?? entry.action)}</strong>
              {(entry.fromValue || entry.toValue) && <span> · {t(entry.fromValue ?? '')}{entry.fromValue && entry.toValue ? ' → ' : ''}{t(entry.toValue ?? '')}</span>}
              {entry.note && <span> · {entry.note}</span>}
              <span className="operations-detail"> · {colomboDateTime().format(new Date(entry.occurredAt))}</span>
            </li>
          ))}
        </ol>
      )}

      <h4>{t('Supporting evidence')}</h4>
      {evidence.length === 0 ? <p className="operations-detail">{t('No evidence attached.')}</p> : (
        <ul className="case-evidence">
          {evidence.map((item) => (
            <li key={item.id}>
              <button type="button" className="small-button" onClick={() => download(item)}>{t('Download')}</button>{' '}
              {item.fileName} · {Math.ceil(item.sizeBytes / 1024)} KB
            </li>
          ))}
        </ul>
      )}
      {canUpload && (!closed || canManage) && (
        <form className="operations-form compact" onSubmit={upload}>
          <label>{t('Attach a photo or PDF (up to 5 MB)')}
            <input type="file" name="file" accept={EVIDENCE_TYPES.join(',')} required />
          </label>
          <button className="small-button" disabled={status.busy}>{t('Upload evidence')}</button>
        </form>
      )}

      {canManage && !closed && (
        <div className="case-actions">
          {request.isEscalated ? (
            <button type="button" className="outline-button" disabled={status.busy}
              onClick={() => run(() => post('escalation', undefined, 'DELETE'), t('Escalation cleared.'))}>{t('Clear escalation')}</button>
          ) : (
            <form className="operations-form compact" onSubmit={escalate}>
              <label>{t('Reason for escalation')}<input name="reason" required minLength={5} maxLength={500} /></label>
              <button className="outline-button" disabled={status.busy}>{t('Escalate')}</button>
            </form>
          )}
          <form className="operations-form compact" onSubmit={merge}>
            <label>{t('Combine this duplicate into request number')}<input name="intoRequestId" type="number" min="1" required /></label>
            <label>{t('Note (optional)')}<input name="note" maxLength={500} /></label>
            <button className="outline-button" disabled={status.busy}>{t('Combine duplicate')}</button>
          </form>
          <form className="operations-form compact" onSubmit={cancel}>
            <label>{t('Reason for cancelling')}<input name="reason" required minLength={5} maxLength={500} /></label>
            <button className="outline-button" disabled={status.busy}>{t('Cancel request')}</button>
          </form>
        </div>
      )}
      {canManage && closed && !request.mergedIntoRequestId && (
        <form className="operations-form compact case-actions" onSubmit={reopen}>
          <label>{t('Reason for reopening')}<input name="reason" required minLength={5} maxLength={500} /></label>
          <button className="outline-button" disabled={status.busy}>{t('Reopen request')}</button>
        </form>
      )}
    </details>
  )
}
