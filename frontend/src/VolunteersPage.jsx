import { useState } from 'react'
import { MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'
import SupportPage from './SupportPage.jsx'
import { colomboDateTime, placeLabel, t } from './i18n.js'
import { availabilityLabel, availabilityState } from './volunteerAvailability.js'

const eligible = (row) => ['Approved', 'InProgress'].includes(row.status)

function localDateTime(date) {
  const adjusted = new Date(date.getTime() - date.getTimezoneOffset() * 60000)
  return adjusted.toISOString().slice(0, 16)
}

function initialSchedule() {
  const start = new Date(Date.now() + 60 * 60 * 1000)
  start.setMinutes(0, 0, 0)
  return { start: localDateTime(start), end: localDateTime(new Date(start.getTime() + 2 * 60 * 60 * 1000)) }
}

function utcValue(value) {
  return value ? new Date(value).toISOString() : null
}

function displayTime(value) {
  return value ? colomboDateTime().format(new Date(value)) : t('Not scheduled')
}

function AssignmentRow({ row, onTransition, busy, canCancel }) {
  const [showHistory, setShowHistory] = useState(false)
  const history = useOperationsData(showHistory ? `/api/volunteers/assignments/${row.id}/history` : null)
  const status = row.status ?? (row.completedAt ? 'Completed' : 'Assigned')
  const actions = canCancel
    ? ['PendingAcceptance', 'Accepted', 'InProgress', 'Assigned'].includes(status) ? ['Cancel'] : []
    : status === 'PendingAcceptance' ? ['Accept', 'Decline']
      : status === 'Accepted' ? ['Start']
        : status === 'InProgress' || status === 'Assigned' ? ['Complete'] : []
  return (
    <li className="operations-row">
      <strong>{row.task}</strong>
      <p>{t('Request #{id} · {status}', { id: row.emergencyRequestId, status: t(status) })}</p>
      {row.scheduledStart && <p className="operations-detail">
        {displayTime(row.scheduledStart)} – {displayTime(row.scheduledEnd)}
      </p>}
      <div className="operations-actions">
        {onTransition && actions.map((action) => (
          <button type="button" className="small-button" key={action} disabled={busy}
            onClick={() => onTransition(row.id, action)}>
            {action === 'Complete' ? 'Mark complete' : action === 'Cancel' ? 'Cancel assignment' : action}
          </button>
        ))}
        <button type="button" className="small-button" aria-expanded={showHistory}
          onClick={() => setShowHistory((visible) => !visible)}>{t('Assignment history')}</button>
      </div>
      {showHistory && (
        <div>
          <RequestFeedback data={history} empty={t('No assignment events are recorded.')} />
          {history.data?.length > 0 && <ul className="operations-reasons">
            {history.data.map((event, index) => (
              <li key={`${event.occurredAt}-${index}`}>
                {event.action} · {displayTime(event.occurredAt)}{event.note && ` · ${event.note}`}
              </li>
            ))}
          </ul>}
        </div>
      )}
    </li>
  )
}

function AssignmentList({ records, onTransition, busy, canCancel = false }) {
  return <ul className="operations-list">
    {records.map((row) => <AssignmentRow key={row.id} row={row}
      onTransition={onTransition} busy={busy} canCancel={canCancel} />)}
  </ul>
}

export default function VolunteersPage({ canCoordinate }) {
  const own = useOperationsData('/api/volunteers/me')
  const profiles = useOperationsData(canCoordinate ? '/api/volunteers' : null)
  const cases = useOperationsData(canCoordinate ? '/api/emergency-requests' : null)
  const [selectedId, setSelectedId] = useState(null)
  const [requestId, setRequestId] = useState('')
  const [schedule, setSchedule] = useState(initialSchedule)
  const selected = profiles.data?.find((row) => row.id === selectedId)
  const assignmentsPath = selectedId ? `/api/volunteers/${selectedId}/assignments` : null
  const assignments = useOperationsData(assignmentsPath)
  const matchPath = requestId && schedule.start && schedule.end
    ? `/api/volunteers/requests/${requestId}/matches?${new URLSearchParams({
      scheduledStart: utcValue(schedule.start), scheduledEnd: utcValue(schedule.end),
    })}`
    : null
  const matches = useOperationsData(matchPath)
  const mutation = useOperationsMutation(() => {
    own.reload()
    profiles.reload()
    assignments.reload()
    cases.reload()
    matches.reload()
  })

  function saveProfile(event) {
    event.preventDefault()
    const fields = new FormData(event.currentTarget)
    void mutation.save('/api/volunteers/me', 'PUT', {
      skills: fields.get('skills'),
      district: fields.get('district'),
      locationNotes: fields.get('locationNotes'),
      available: fields.has('available'),
      availableFrom: utcValue(fields.get('availableFrom')),
      availableUntil: utcValue(fields.get('availableUntil')),
    }, 'Volunteer profile saved.')
  }

  async function assign(event) {
    event.preventDefault()
    const form = event.currentTarget
    const fields = new FormData(form)
    const saved = await mutation.save(`/api/volunteers/${selectedId}/assignments`, 'POST', {
      emergencyRequestId: Number(requestId),
      task: fields.get('task'),
      scheduledStart: utcValue(schedule.start),
      scheduledEnd: utcValue(schedule.end),
      note: fields.get('note'),
    }, 'Assignment created and sent to the volunteer for acceptance.')
    if (saved) form.reset()
  }

  return (
    <div className="module-stack">
      <RecordsPanel title={t('Your volunteer profile')} description={t('Manage your skills, district, optional location notes and availability window. Profile changes to skills or location require coordinator verification.')}>
        <RequestFeedback data={own} />
        <MutationFeedback mutation={mutation} />
        {own.data && (
          <>
            <form className="operations-form" onSubmit={saveProfile}>
              <div className="operations-fields">
                <label>{t('Skills')}<input name="skills" maxLength={250} required defaultValue={own.data.profile?.skills} /></label>
                <label>{t('District')}<input name="district" maxLength={150} required defaultValue={own.data.profile?.district} /></label>
                <label>{t('Location notes')}<input name="locationNotes" maxLength={250} defaultValue={own.data.profile?.locationNotes ?? ''} /></label>
                <label>{t('Available from')}<input name="availableFrom" type="datetime-local"
                  defaultValue={own.data.profile?.availableFrom ? localDateTime(new Date(own.data.profile.availableFrom)) : ''} /></label>
                <label>{t('Available until')}<input name="availableUntil" type="datetime-local"
                  defaultValue={own.data.profile?.availableUntil ? localDateTime(new Date(own.data.profile.availableUntil)) : ''} /></label>
                <label>{t('Available for assignments')}<input type="checkbox" name="available" defaultChecked={own.data.profile?.available} /></label>
              </div>
              {own.data.profile && <p className="operations-detail">
                {t(own.data.profile.verified ? 'Verified by a coordinator' : 'Awaiting verification')}
                {' · '}{t(availabilityLabel[availabilityState(own.data.profile)])}
              </p>}
              {own.data.profile && availabilityState(own.data.profile) === 'expired' && <p className="operations-detail" role="status">
                {t('Your availability window has ended. Update it to receive new assignments.')}
              </p>}
              <button className="primary-button" disabled={mutation.busy}>{t('Save profile')}</button>
            </form>
            {own.data.assignments.length > 0 && (
              <AssignmentList records={own.data.assignments} busy={mutation.busy}
                onTransition={(id, action) => mutation.save(`/api/volunteers/assignments/${id}/status`,
                  'PUT', { action }, action === 'Complete' ? 'Task completed.' : `Assignment ${action.toLowerCase()}.`)} />
            )}
          </>
        )}
      </RecordsPanel>
      {canCoordinate && (
        <RecordsPanel title={t('Volunteer coordination')} description={t('Verify profiles, review schedule-specific skill and locality suggestions, then assign a task on an approved request. Volunteers must accept assignments before starting work.')}>
          <RequestFeedback data={profiles} empty={t('No volunteer profiles are registered.')} />
          <RequestFeedback data={cases} />
          <MutationFeedback mutation={mutation} />
          {profiles.data?.length > 0 && (
            <ul className="operations-list">
              {profiles.data.map((row) => (
                <li className="operations-row" key={row.id}>
                  <strong>{row.fullName}</strong><p>{placeLabel(row.district)} · {row.skills}</p>
                  {row.locationNotes && <p>{row.locationNotes}</p>}
                  <p className="operations-detail">
                    {t(row.verified ? 'Verified' : 'Awaiting verification')} · {t(availabilityLabel[availabilityState(row)])}
                    {row.availableFrom && ` · ${displayTime(row.availableFrom)} – ${displayTime(row.availableUntil)}`}
                  </p>
                  <div className="operations-actions">
                    {!row.verified && <button type="button" className="small-button" disabled={mutation.busy}
                      onClick={() => mutation.save(`/api/volunteers/${row.id}/verification`, 'PUT', undefined, 'Volunteer verified.')}>Verify {row.fullName}</button>}
                    <button type="button" className="small-button" aria-pressed={selectedId === row.id}
                      onClick={() => setSelectedId(row.id)}>Assignments for {row.fullName}</button>
                  </div>
                </li>
              ))}
            </ul>
          )}
          {selected && (
            <>
              <RequestFeedback data={assignments} empty={t('No tasks assigned to this volunteer.')} />
              {assignments.data?.length > 0 && <AssignmentList records={assignments.data} busy={mutation.busy} canCancel
                onTransition={(id, action) => mutation.save(`/api/volunteers/assignments/${id}/status`,
                  'PUT', { action }, 'Assignment cancelled.')} />}
              <div className="operations-form">
                <h3>{t('Find a suitable volunteer for an approved request')}</h3>
                <div className="operations-fields">
                  <div className="operations-field">
                    <label htmlFor="match-request">{t('Approved assistance request')}</label>
                    <select id="match-request" value={requestId} onChange={(event) => {
                      setRequestId(event.target.value)
                      setSelectedId(null)
                    }} disabled={!cases.data?.some(eligible)}>
                      <option value="">{t('Choose a request')}</option>
                      {cases.data?.filter(eligible).map((row) => (
                        <option key={row.id} value={row.id}>#{row.id} · {t(row.requestType)} · {row.crisisReportTitle}</option>
                      ))}
                    </select>
                  </div>
                  <label>{t('Schedule starts')}<input type="datetime-local" value={schedule.start}
                    onChange={(event) => setSchedule((value) => ({ ...value, start: event.target.value }))} /></label>
                  <label>{t('Schedule ends')}<input type="datetime-local" value={schedule.end}
                    onChange={(event) => setSchedule((value) => ({ ...value, end: event.target.value }))} /></label>
                </div>
              </div>
              {requestId && (
                <>
                  <RequestFeedback data={matches} empty={t('No verified volunteers with matching skills and availability were found for this schedule.')} />
                  {matches.data?.suggestions?.length > 0 && (
                    <ul className="operations-list">
                      {matches.data.suggestions.map((row) => (
                        <li className="operations-row" key={row.id}>
                          <strong>{row.fullName} · {t('Match score {score}', { score: row.score })}</strong>
                          <p>{placeLabel(row.district)} · {row.skills}</p>
                          <ul className="operations-reasons">
                            {row.reasons.map((reason) => <li key={reason}>{reason}</li>)}
                          </ul>
                          <button type="button" className="small-button" aria-pressed={selectedId === row.id}
                            onClick={() => setSelectedId(row.id)}>Select {row.fullName}</button>
                        </li>
                      ))}
                    </ul>
                  )}
                  {matches.data && <p className="operations-detail">
                    {t('Suggestions are advisory and do not assign or notify volunteers. A coordinator still creates each assignment.')}
                  </p>}
                </>
              )}
              {selectedId && requestId && selected && availabilityState(selected) === 'expired' && (
                <p className="operations-detail" role="status">
                  {t("This volunteer's availability window has ended, so no new task can be assigned. The volunteer must update their availability first.")}
                </p>
              )}
              {selectedId && requestId && selected?.verified && selected.available && availabilityState(selected) !== 'expired' && (
                <form className="operations-form" key={`${selected.id}-${requestId}`} onSubmit={assign}>
                  <h3>{t('Assign a task to {name}', { name: selected.fullName })}</h3>
                  <p className="operations-detail">
                    {displayTime(utcValue(schedule.start))} – {displayTime(utcValue(schedule.end))}
                  </p>
                  <div className="operations-fields">
                    <label>{t('Task')}<input name="task" maxLength={250} required /></label>
                    <label>{t('Assignment note')}<input name="note" maxLength={500} /></label>
                  </div>
                  <button className="primary-button" disabled={mutation.busy || !eligible(cases.data?.find((row) => row.id === Number(requestId)) ?? {})}>
                    {t('Assign task for volunteer acceptance')}
                  </button>
                </form>
              )}
            </>
          )}
        </RecordsPanel>
      )}
      <SupportPage page="volunteers" showAvailability={Boolean(own.error)} />
    </div>
  )
}
