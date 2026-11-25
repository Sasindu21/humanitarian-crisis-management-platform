import { useId } from 'react'
import './OperationsControls.css'
import { t } from './i18n.js'

export function RequestFeedback({ data, empty }) {
  if (data.loading) return <p className="state-message" role="status">{t('Loading…')}</p>
  if (data.error) return (
    <div className="operations-feedback error-alert" role="alert">
      <p>{t(data.error)}</p>
      <button className="outline-button" type="button" onClick={data.reload}>{t('Retry')}</button>
    </div>
  )
  if (Array.isArray(data.data) && !data.data.length && empty)
    return <p className="state-message" role="status">{t(empty)}</p>
  return null
}

export function MutationFeedback({ mutation }) {
  return (
    <>
      {mutation.error && <p className="operations-feedback error-alert" role="alert">{t(mutation.error)}</p>}
      {mutation.notice && <p className="operations-feedback" role="status">{t(mutation.notice)}</p>}
    </>
  )
}

export function RecordsPanel({ title, description, children }) {
  return (
    <section className="panel records-panel">
      <div className="panel-header">
        <div>
          <h2>{t(title)}</h2>
          {description && <p>{t(description)}</p>}
        </div>
      </div>
      {children}
    </section>
  )
}

export function CaseSelect({ cases, name = 'emergencyRequestId', label = 'Assistance request', filter = () => true, required = true }) {
  const id = useId()
  const matching = Array.isArray(cases.data) ? cases.data.filter(filter) : []
  return (
    <div className="operations-field">
      <label htmlFor={id}>{t(label)}</label>
      <select id={id} name={name} defaultValue="" required={required} disabled={!matching.length}>
        <option value="" disabled={required}>{t(cases.loading ? 'Loading requests…' : required ? 'Choose a request' : 'None')}</option>
        {matching.map((row) => <option key={row.id} value={row.id}>#{row.id} · {t(row.requestType)} · {row.crisisReportTitle}</option>)}
      </select>
    </div>
  )
}
