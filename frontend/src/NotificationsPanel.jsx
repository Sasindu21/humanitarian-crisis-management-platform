import { MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'

const dateFormat = new Intl.DateTimeFormat('en-LK', {
  timeZone: 'Asia/Colombo', dateStyle: 'medium', timeStyle: 'short',
})

export default function NotificationsPanel() {
  const notices = useOperationsData('/api/notifications')
  const mutation = useOperationsMutation(notices.reload)
  return (
    <RecordsPanel title="Your assistance updates" description="Updates from coordinators about your submitted requests.">
      <RequestFeedback data={notices} empty="You have no assistance updates." />
      <MutationFeedback mutation={mutation} />
      {notices.data?.length > 0 && (
        <ul className="operations-list">
          {notices.data.map((row) => (
            <li key={row.id} className="operations-row">
              <strong>Request #{row.emergencyRequestId} · {row.readAt ? 'Read' : 'Unread'}</strong>
              <p>{row.message}</p>
              <p className="operations-detail">{dateFormat.format(new Date(row.createdAt))} Sri Lanka time</p>
              {!row.readAt && <button type="button" className="small-button" disabled={mutation.busy}
                onClick={() => mutation.save(`/api/notifications/${row.id}/read`, 'PUT', undefined, 'Marked as read.')}>Mark as read</button>}
            </li>
          ))}
        </ul>
      )}
    </RecordsPanel>
  )
}
