import { useState } from 'react'
import { CaseSelect, MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'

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
          <label htmlFor={`review-${id}`}>Decision for assessment #{id}</label>
          <select id={`review-${id}`} value={action} onChange={(event) => setAction(event.target.value)}>
            {['Approve', 'Override', 'Reject', 'Defer'].map((value) => <option key={value}>{value}</option>)}
          </select>
        </div>
        {action === 'Override' && (
          <div className="operations-field">
            <label htmlFor={`priority-${id}`}>Replacement priority</label>
            <select id={`priority-${id}`} name="priority" required defaultValue="">
              <option value="" disabled>Choose a priority</option>
              {['Low', 'Medium', 'High', 'Critical'].map((value) => <option key={value}>{value}</option>)}
            </select>
          </div>
        )}
        <label>Reason<textarea name="note" rows={2} maxLength={500} required={['Override', 'Reject'].includes(action)} /></label>
      </div>
      <button className="primary-button" disabled={mutation.busy}>Record decision</button>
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
      }}>Check for possible duplicates</button>
      {checked && <RequestFeedback data={matches} />}
      {matches.data?.length === 0 && <p role="status">No similar recent requests found.</p>}
      {matches.data?.length > 0 && (
        <div aria-live="polite">
          <h3>Possible duplicates</h3>
          <p>Compare these requests before deciding. Similar wording can describe separate needs.</p>
          <ul className="operations-reasons">{matches.data.map((item) => (
            <li key={item.id}>Request #{item.id} · {item.status}<br />{item.description}</li>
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
      }}>Check for unusual patterns</button>
      {checked && <RequestFeedback data={result} />}
      {signals?.length === 0 && <p role="status">No unusual patterns were found for this request.</p>}
      {signals?.length > 0 && (
        <div aria-live="polite">
          <h3>Patterns to review</h3>
          <p>These signals support your judgement only. They do not change the request's status or priority.</p>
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
        {expanded ? 'Hide operational suggestions' : 'Find resource, shelter and volunteer suggestions'}
      </button>
      {expanded && <RequestFeedback data={data} />}
      {data.data && (
        <div aria-live="polite">
          <p className="operations-detail">
            Advisory suggestions only. A coordinator must approve the request before reserving resources,
            placing people, assigning volunteers or dispatching supplies.
          </p>
          <h3>Resource matches</h3>
          {data.data.resources.length === 0 ? <p>No active resource with a matching type, unit and available quantity was found.</p> : (
            <ul className="operations-reasons">{data.data.resources.map((item) => (
              <li key={item.id}>
                <strong>{item.resourceName}</strong> · {item.quantityAvailable} {item.unitOfMeasure} available
                {' · '}suggested up to {item.suggestedQuantity} {item.unitOfMeasure} · score {item.score}/100
                <br />{item.storageLocation}
                <ul>{item.reasons.map((reason) => <li key={reason}>{reason}</li>)}</ul>
              </li>
            ))}</ul>
          )}
          {request.requestType === 'Shelter' && <>
            <h3>Shelter matches</h3>
            {data.data.shelters.length === 0 ? <p>No shelter with available places was found.</p> : (
              <ul className="operations-reasons">{data.data.shelters.map((item) => (
                <li key={item.id}>
                  <strong>{item.name}</strong> · {item.district} · {item.availablePlaces} places available · score {item.score}/100
                  <br />{item.address}
                  <ul>{item.reasons.map((reason) => <li key={reason}>{reason}</li>)}</ul>
                </li>
              ))}</ul>
            )}
          </>}
          <h3>Volunteer matches</h3>
          {data.data.volunteers.length === 0 ? <p>No verified, available volunteer with a matching skill was found.</p> : (
            <ul className="operations-reasons">{data.data.volunteers.map((item) => (
              <li key={item.id}>
                <strong>{item.fullName}</strong> · {item.district} · {item.skills} · score {item.score}/100
                <ul>{item.reasons.map((reason) => <li key={reason}>{reason}</li>)}</ul>
              </li>
            ))}</ul>
          )}
          <p className="operations-detail">Location ranking uses recorded GN division, district or location labels; the system has no reliable travel-distance or road-condition data.</p>
        </div>
      )}
    </div>
  )
}

export default function TriagePage() {
  const cases = useOperationsData('/api/emergency-requests')
  const assessments = useOperationsData('/api/triage')
  const mutation = useOperationsMutation(() => {
    assessments.reload()
    cases.reload()
  })
  const assessed = new Set(assessments.data?.map((row) => row.emergencyRequestId))
  const eligible = (row) => row.status === 'Pending' && !assessed.has(row.id)
  const available = assessments.data && cases.data?.some(eligible)

  function generate(event) {
    event.preventDefault()
    const id = Number(new FormData(event.currentTarget).get('emergencyRequestId'))
    void mutation.save(`/api/triage/${id}`, 'POST', undefined, 'Assessment recorded for human review.')
  }

  return (
    <div className="module-stack">
      <RecordsPanel title="Assistance triage" description="Rule-based English, Sinhala and Tamil signals suggest a priority using request type, description and reported impact. Language coverage is limited, so a coordinator must verify every recommendation.">
        <RequestFeedback data={assessments} />
        <RequestFeedback data={cases} />
        <MutationFeedback mutation={mutation} />
        {assessments.data && (
          <form className="operations-form" onSubmit={generate}>
            <CaseSelect cases={cases} label="Pending request to assess" filter={eligible} />
            <button className="primary-button" disabled={mutation.busy || !available}>Generate recommendation</button>
            {cases.data && !available && <p className="operations-detail">No unassessed pending requests.</p>}
          </form>
        )}
      </RecordsPanel>
      {assessments.data?.map((row) => {
        const request = cases.data?.find((item) => item.id === row.emergencyRequestId)
        return (
          <RecordsPanel title={`Request #${row.emergencyRequestId} · ${row.state}`} key={row.id}>
            <div className="operations-form">
              {request && <p>{request.requestType} · {request.crisisReportTitle}<br />{request.description}</p>}
              <strong>Suggested priority {row.priority} · Score {row.score}/100</strong>
              <p className="operations-detail">Confidence signal: {row.confidence} · {row.method} · {dateFormat.format(new Date(row.createdAt))} Sri Lanka time</p>
              <ul className="operations-reasons">{row.reasons.map((reason) => <li key={reason}>{reason}</li>)}</ul>
              <DuplicateCheck requestId={row.emergencyRequestId} />
              <AnomalySignals requestId={row.emergencyRequestId} />
              {request && <OperationalRecommendations request={request} />}
              {row.reviews.length > 0 && (
                <div>
                  <h3>Decision history</h3>
                  <ul className="operations-reasons">{row.reviews.map((review) => (
                    <li key={`${review.reviewedAt}-${review.actorId}`}>
                      {review.action}{review.priority && ` · ${review.priority}`} · {dateFormat.format(new Date(review.reviewedAt))}<br />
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
