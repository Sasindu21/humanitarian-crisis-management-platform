import { useState } from 'react'
import { CaseSelect, MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'
import { t } from './i18n.js'
import { needsVerification, selectTriageQueue } from './triageQueue.js'
import './TriagePage.css'

const defaultFilters = { search: '', state: 'open', priority: 'all', verifyOnly: false, sort: 'priority' }

const dateFormat = new Intl.DateTimeFormat('en-LK', {
  timeZone: 'Asia/Colombo', dateStyle: 'medium', timeStyle: 'short',
})

function ReviewForm({ row, mutation }) {
  const [action, setAction] = useState('Approve')
  const id = row.id

  function review(event) {
    event.preventDefault()
    const fields = new FormData(event.currentTarget)
    void mutation.save(`/api/triage/${id}/reviews`, 'POST', {
      action, priority: action === 'Override' ? fields.get('priority') : null, note: fields.get('note'),
    }, 'Human decision recorded.')
  }

  return (
    <form className="operations-form" onSubmit={review}>
      <div className="operations-fields">
        <div className="operations-field">
          <label htmlFor={`review-${id}`}>{t('Decision for assessment #{id}', { id })}</label>
          <select id={`review-${id}`} value={action} onChange={(event) => setAction(event.target.value)}>
            {['Approve', 'Override', 'Reject', 'Defer'].map((value) => <option key={value}>{value}</option>)}
          </select>
        </div>
        {action === 'Override' && (
          <div className="operations-field">
            <label htmlFor={`priority-${id}`}>{t('Replacement priority')}</label>
            <select id={`priority-${id}`} name="priority" required defaultValue="">
              <option value="" disabled>{t('Choose a priority')}</option>
              {['Low', 'Medium', 'High', 'Critical'].map((value) => <option key={value}>{value}</option>)}
            </select>
          </div>
        )}
        <label>{t('Reason')}<textarea name="note" rows={2} maxLength={500} required={['Override', 'Reject'].includes(action)} /></label>
      </div>
      <button className="primary-button" disabled={mutation.busy}>{t('Record decision')}</button>
    </form>
  )
}

function DuplicateCheck({ requestId }) {
  const [checked, setChecked] = useState(false)
  const matches = useOperationsData(checked ? `/api/triage/${requestId}/possible-duplicates` : null)

  return (
    <div>
      <button type="button" className="primary-button" disabled={matches.loading} onClick={() => {
        if (checked) matches.reload()
        else setChecked(true)
      }}>{t('Check for possible duplicates')}</button>
      {checked && <RequestFeedback data={matches} />}
      {matches.data?.length === 0 && <p role="status">{t('No similar recent requests found.')}</p>}
      {matches.data?.length > 0 && (
        <div aria-live="polite">
          <h3>{t('Possible duplicates')}</h3>
          <p>{t('Compare these requests before deciding. Similar wording can describe separate needs.')}</p>
          <ul className="operations-reasons">{matches.data.map((item) => (
            <li key={item.id}>Request #{item.id} · {t(item.status)}<br />{item.description}</li>
          ))}</ul>
        </div>
      )}
    </div>
  )
}

function AnomalySignals({ requestId }) {
  const [checked, setChecked] = useState(false)
  const result = useOperationsData(checked ? `/api/triage/${requestId}/anomaly-signals` : null)
  const signals = result.data?.signals

  return (
    <div>
      <button type="button" className="outline-button" disabled={result.loading} onClick={() => {
        if (checked) result.reload()
        else setChecked(true)
      }}>{t('Check for unusual patterns')}</button>
      {checked && <RequestFeedback data={result} />}
      {signals?.length === 0 && <p role="status">{t('No unusual patterns were found for this request.')}</p>}
      {signals?.length > 0 && (
        <div aria-live="polite">
          <h3>{t('Patterns to review')}</h3>
          <p>{t("These signals support your judgement only. They do not change the request's status or priority.")}</p>
          <ul className="operations-reasons">{signals.map((item) => <li key={item.code}>{item.explanation}</li>)}</ul>
        </div>
      )}
    </div>
  )
}

function OperationalRecommendations({ request }) {
  const [expanded, setExpanded] = useState(false)
  const data = useOperationsData(expanded ? `/api/triage/${request.id}/recommendations` : null)

  return (
    <div>
      <button type="button" className="primary-button" aria-expanded={expanded} disabled={data.loading}
        onClick={() => setExpanded((current) => !current)}>
        {t(expanded ? 'Hide operational suggestions' : 'Find resource, shelter and volunteer suggestions')}
      </button>
      {expanded && <RequestFeedback data={data} />}
      {expanded && data.data && (
        <div aria-live="polite">
          <p className="operations-detail">
            {t('Advisory suggestions only. A coordinator must approve the request before reserving resources, placing people, assigning volunteers or dispatching supplies.')}
          </p>
          <h3>{t('Resource matches')}</h3>
          {data.data.resources.length === 0 ? <p>{t('No active resource with a matching type, unit and available quantity was found.')}</p> : (
            <ul className="operations-reasons">{data.data.resources.map((item) => (
              <li key={item.id}>
                <strong>{item.resourceName}</strong> · {t('{quantity} {unit} available', { quantity: item.quantityAvailable, unit: t(item.unitOfMeasure) })}
                {' · '}{t('suggested up to {quantity} {unit}', { quantity: item.suggestedQuantity, unit: t(item.unitOfMeasure) })} · {t('score {score}/100', { score: item.score })}
                <br />{item.storageLocation}
                <ul>{item.reasons.map((reason) => <li key={reason}>{reason}</li>)}</ul>
              </li>
            ))}</ul>
          )}
          {request.requestType === 'Shelter' && <>
            <h3>{t('Shelter matches')}</h3>
            {data.data.shelters.length === 0 ? <p>{t('No shelter with available places was found.')}</p> : (
              <ul className="operations-reasons">{data.data.shelters.map((item) => (
                <li key={item.id}>
                  <strong>{item.name}</strong> · {item.district} · {t('{count} places available', { count: item.availablePlaces })} · {t('score {score}/100', { score: item.score })}
                  <br />{item.address}
                  <ul>{item.reasons.map((reason) => <li key={reason}>{reason}</li>)}</ul>
                </li>
              ))}</ul>
            )}
          </>}
          <h3>{t('Volunteer matches')}</h3>
          {data.data.volunteers.length === 0 ? <p>{t('No verified, available volunteer with a matching skill was found.')}</p> : (
            <ul className="operations-reasons">{data.data.volunteers.map((item) => (
              <li key={item.id}>
                <strong>{item.fullName}</strong> · {item.district} · {item.skills} · {t('score {score}/100', { score: item.score })}
                <ul>{item.reasons.map((reason) => <li key={reason}>{reason}</li>)}</ul>
              </li>
            ))}</ul>
          )}
          <p className="operations-detail">{t('Location ranking uses recorded GN division, district or location labels; the system has no reliable travel-distance or road-condition data.')}</p>
        </div>
      )}
    </div>
  )
}

export default function TriagePage() {
  const [filters, setFilters] = useState(defaultFilters)
  const cases = useOperationsData('/api/emergency-requests')
  const assessments = useOperationsData('/api/triage')
  const mutation = useOperationsMutation(() => {
    assessments.reload()
    cases.reload()
  })
  const assessed = new Set(assessments.data?.map((row) => row.emergencyRequestId))
  const eligible = (row) => row.status === 'Pending' && !assessed.has(row.id)
  const available = assessments.data && cases.data?.some(eligible)
  const records = assessments.data ?? []
  const visible = selectTriageQueue(records, cases.data ?? [], filters)
  const pendingCount = records.filter((row) => ['Pending', 'Deferred'].includes(row.state)).length
  const updateFilter = (name, value) => setFilters((current) => ({ ...current, [name]: value }))

  function generate(event) {
    event.preventDefault()
    const id = Number(new FormData(event.currentTarget).get('emergencyRequestId'))
    void mutation.save(`/api/triage/${id}`, 'POST', undefined, 'Assessment recorded for human review.')
  }

  return (
    <div className="module-stack">
      <RecordsPanel title={t('Assistance triage')} description={t('Rule-based English, Sinhala and Tamil signals suggest a priority using request type, description and reported impact. Language coverage is limited, so a coordinator must verify every recommendation.')}>
        <RequestFeedback data={assessments} />
        <RequestFeedback data={cases} />
        <MutationFeedback mutation={mutation} />
        {assessments.data && (
          <form className="operations-form" onSubmit={generate}>
            <CaseSelect cases={cases} label={t('Pending request to assess')} filter={eligible} />
            <button className="primary-button" disabled={mutation.busy || !available}>{t('Generate recommendation')}</button>
            {cases.data && !available && <p className="operations-detail">{t('No unassessed pending requests.')}</p>}
          </form>
        )}
      </RecordsPanel>
      {assessments.data && (
        <RecordsPanel title={t('Review queue')} description={t('Open assessments appear first. Review the recommendation before recording a decision.')}>
          <div className="operations-form">
            <div className="triage-summary">
              <span>{t('{count} awaiting review', { count: pendingCount })}</span>
              <span>{t('{count} critical awaiting review', { count: records.filter((row) => ['Pending', 'Deferred'].includes(row.state) && row.priority === 'Critical').length })}</span>
            </div>
            <div className="triage-filters">
              <label>{t('Search assessments')}
                <input type="search" value={filters.search} onChange={(event) => updateFilter('search', event.target.value)}
                  placeholder={t('Request number, crisis, type or description')} />
              </label>
              <label>{t('Review status')}
                <select value={filters.state} onChange={(event) => updateFilter('state', event.target.value)}>
                  <option value="open">{t('Awaiting review')}</option>
                  <option value="all">{t('All statuses')}</option>
                  {['Pending', 'Deferred', 'Approved', 'Rejected'].map((state) => <option key={state} value={state}>{t(state)}</option>)}
                </select>
              </label>
              <label>{t('Suggested priority')}
                <select value={filters.priority} onChange={(event) => updateFilter('priority', event.target.value)}>
                  <option value="all">{t('All priorities')}</option>
                  {['Critical', 'High', 'Medium', 'Low'].map((priority) => <option key={priority} value={priority}>{t(priority)}</option>)}
                </select>
              </label>
              <label>{t('Sort assessments')}
                <select value={filters.sort} onChange={(event) => updateFilter('sort', event.target.value)}>
                  <option value="priority">{t('Priority, then oldest first')}</option>
                  <option value="newest">{t('Newest first')}</option>
                </select>
              </label>
            </div>
            <div className="triage-filter-actions">
              <label><input type="checkbox" checked={filters.verifyOnly}
                onChange={(event) => updateFilter('verifyOnly', event.target.checked)} />{t('Needs verification only')}</label>
              <button type="button" className="outline-button" onClick={() => setFilters(defaultFilters)}>{t('Clear filters')}</button>
            </div>
            <p role="status" className="operations-detail">{t('Showing {shown} of {total} loaded assessments', { shown: visible.length, total: records.length })}</p>
            {visible.length === 0 && <p>{t(records.length ? 'No assessments match these filters.' : 'Generate a recommendation for a pending request to start reviewing.')}</p>}
          </div>
        </RecordsPanel>
      )}
      {visible.map((row) => {
        const request = cases.data?.find((item) => item.id === row.emergencyRequestId)
        return (
          <RecordsPanel title={t('Request #{id} · {status}', { id: row.emergencyRequestId, status: t(row.state) })} key={row.id}>
            <div className="operations-form">
              {request && <p>{t(request.requestType)} · {request.crisisReportTitle}<br />{request.description}</p>}
              <strong>{t('Suggested priority {priority} · Score {score}/100', { priority: t(row.priority), score: row.score })}</strong>
              {needsVerification(row) && (
                <div className="triage-verification" role="note">
                  <strong>{t('Needs verification')}</strong>
                  <p>{t('The description contains uncertain or conflicting information. Verify the circumstances before deciding.')}</p>
                </div>
              )}
              <p className="operations-detail">{t('Confidence signal: {confidence} · {method} · {time} Sri Lanka time', { confidence: t(row.confidence), method: t(row.method), time: dateFormat.format(new Date(row.createdAt)) })}</p>
              <ul className="operations-reasons">{row.reasons.map((reason) => <li key={reason}>{reason}</li>)}</ul>
              <DuplicateCheck requestId={row.emergencyRequestId} />
              <AnomalySignals requestId={row.emergencyRequestId} />
              {request && <OperationalRecommendations request={request} />}
              {row.reviews.length > 0 && (
                <div>
                  <h3>{t('Decision history')}</h3>
                  <ul className="operations-reasons">{row.reviews.map((review) => (
                    <li key={`${review.reviewedAt}-${review.actorId}`}>
                      {t(review.action)}{review.priority && ` · ${review.priority}`} · {dateFormat.format(new Date(review.reviewedAt))}<br />
                      <span className="operations-detail">Reviewer {review.actorId}{review.note && ` · ${review.note}`}</span>
                    </li>
                  ))}</ul>
                </div>
              )}
            </div>
            {['Pending', 'Deferred'].includes(row.state) && <ReviewForm row={row} mutation={mutation} />}
          </RecordsPanel>
        )
      })}
    </div>
  )
}
