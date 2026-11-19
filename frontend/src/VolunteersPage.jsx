import { useState } from 'react'
import { CaseSelect, MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'
import SupportPage from './SupportPage.jsx'

const eligible = (row) => ['Approved', 'InProgress'].includes(row.status)

function AssignmentList({ records, onComplete, busy }) {
  return (
    <ul className="operations-list">
      {records.map((row) => (
        <li className="operations-row" key={row.id}>
          <strong>{row.task}</strong>
          <p>Request #{row.emergencyRequestId} · {row.completedAt ? 'Completed' : 'Assigned'}</p>
          {onComplete && !row.completedAt && <button type="button" className="small-button" disabled={busy}
            onClick={() => onComplete(row.id)}>Mark complete</button>}
        </li>
      ))}
    </ul>
  )
}

export default function VolunteersPage({ canCoordinate }) {
  const own = useOperationsData('/api/volunteers/me')
  const profiles = useOperationsData(canCoordinate ? '/api/volunteers' : null)
  const cases = useOperationsData(canCoordinate ? '/api/emergency-requests' : null)
  const [selectedId, setSelectedId] = useState(null)
  const selected = profiles.data?.find((row) => row.id === selectedId)
  const assignmentsPath = selectedId ? `/api/volunteers/${selectedId}/assignments` : null
  const assignments = useOperationsData(assignmentsPath)
  const mutation = useOperationsMutation(() => {
    own.reload()
    profiles.reload()
    assignments.reload()
  })

  function saveProfile(event) {
    event.preventDefault()
    const fields = new FormData(event.currentTarget)
    void mutation.save('/api/volunteers/me', 'PUT', {
      skills: fields.get('skills'), district: fields.get('district'), available: fields.has('available'),
    }, 'Volunteer profile saved.')
  }

  async function assign(event) {
    event.preventDefault()
    const form = event.currentTarget
    const fields = new FormData(form)
    const saved = await mutation.save(assignmentsPath, 'POST', {
      emergencyRequestId: Number(fields.get('emergencyRequestId')), task: fields.get('task'),
    }, 'Task assigned.')
    if (saved) form.reset()
  }

  return (
    <div className="module-stack">
      <RecordsPanel title="Your volunteer profile" description="Give coordinators your skills and current availability.">
        <RequestFeedback data={own} />
        <MutationFeedback mutation={mutation} />
        {own.data && (
          <>
            <form className="operations-form" onSubmit={saveProfile}>
              <div className="operations-fields">
                <label>Skills<input name="skills" maxLength={250} required defaultValue={own.data.profile?.skills} /></label>
                <label>District<input name="district" maxLength={150} required defaultValue={own.data.profile?.district} /></label>
                <label>Available for assignments<input type="checkbox" name="available" defaultChecked={own.data.profile?.available} /></label>
              </div>
              {own.data.profile && <p className="operations-detail">{own.data.profile.verified ? 'Verified by a coordinator' : 'Awaiting verification'}</p>}
              <button className="primary-button" disabled={mutation.busy}>Save profile</button>
            </form>
            {own.data.assignments.length > 0 && (
              <AssignmentList records={own.data.assignments} busy={mutation.busy}
                onComplete={(id) => mutation.save(`/api/volunteers/assignments/${id}/complete`, 'PUT', undefined, 'Task completed.')} />
            )}
          </>
        )}
      </RecordsPanel>
      {canCoordinate && (
        <RecordsPanel title="Volunteer coordination" description="Verify profiles and assign available volunteers to approved requests.">
          <RequestFeedback data={profiles} empty="No volunteer profiles are registered." />
          {profiles.data?.length > 0 && (
            <ul className="operations-list">
              {profiles.data.map((row) => (
                <li className="operations-row" key={row.id}>
                  <strong>{row.fullName}</strong><p>{row.district} · {row.skills}</p>
                  <p className="operations-detail">{row.verified ? 'Verified' : 'Awaiting verification'} · {row.available ? 'Available' : 'Unavailable'}</p>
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
              <RequestFeedback data={assignments} empty="No tasks assigned to this volunteer." />
              {assignments.data?.length > 0 && <AssignmentList records={assignments.data} />}
              {selected.verified && selected.available && (
                <form className="operations-form" key={selected.id} onSubmit={assign}>
                  <h3>Assign a task to {selected.fullName}</h3>
                  <RequestFeedback data={cases} />
                  <div className="operations-fields">
                    <CaseSelect cases={cases} filter={eligible} />
                    <label>Task<input name="task" maxLength={250} required /></label>
                  </div>
                  <button className="primary-button" disabled={mutation.busy || !cases.data?.some(eligible)}>Assign task</button>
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
