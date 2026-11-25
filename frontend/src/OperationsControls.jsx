import { useId } from 'react'
import './OperationsControls.css'

export function RequestFeedback({ data, empty }) {
  if (data.loading) return <p className="state-message" role="status">Loading…</p>
  if (data.error) return (
    <div className="operations-feedback error-alert" role="alert">
      <p>{data.error}</p>
      <button className="outline-button" type="button" onClick={data.reload}>Retry</button>
    </div>
  )
  if (Array.isArray(data.data) && !data.data.length && empty)
    return <p className="state-message" role="status">{empty}</p>
  return null
}

export function MutationFeedback({ mutation }) {
  return (
    <>
      {mutation.error && <p className="operations-feedback error-alert" role="alert">{mutation.error}</p>}
      {mutation.notice && <p className="operations-feedback" role="status">{mutation.notice}</p>}
    </>
  )
}

export function RecordsPanel({ title, description, children }) {
  return (
    <section className="panel records-panel">
      <div className="panel-header">
        <div>
          <h2>{title}</h2>
          {description && <p>{description}</p>}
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
      <label htmlFor={id}>{label}</label>
      <select id={id} name={name} defaultValue="" required={required} disabled={!matching.length}>
        <option value="" disabled={required}>{cases.loading ? 'Loading requests…' : required ? 'Choose a request' : 'None'}</option>
        {matching.map((row) => <option key={row.id} value={row.id}>#{row.id} · {row.requestType} · {row.crisisReportTitle}</option>)}
      </select>
    </div>
  )
}
