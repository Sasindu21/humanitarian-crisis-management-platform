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
      <RecordsPanel title="Assistance triage" description="English-language rules suggest a priority using the request description, type and reported impact. A coordinator makes the decision. Resource dispatch requires a separate action.">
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
