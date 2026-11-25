import { MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'
import { t } from './i18n.js'
import { translateNotice } from './noticeText.js'

const dateFormat = new Intl.DateTimeFormat('en-LK', {
  timeZone: 'Asia/Colombo', dateStyle: 'medium', timeStyle: 'short',
})

export default function NotificationsPanel() {
  const notices = useOperationsData('/api/notifications')
  const mutation = useOperationsMutation(notices.reload)
  return (
    <RecordsPanel title={t('Your assistance updates')} description={t('Updates from coordinators about your submitted requests.')}>
      <RequestFeedback data={notices} empty={t('You have no assistance updates.')} />
      <MutationFeedback mutation={mutation} />
      {notices.data?.length > 0 && (
        <ul className="operations-list">
          {notices.data.map((row) => (
            <li key={row.id} className="operations-row">
              <strong>{t('Request #{id} · {status}', { id: row.emergencyRequestId, status: t(row.readAt ? 'Read' : 'Unread') })}</strong>
              <p>{translateNotice(row.message)}</p>
              <p className="operations-detail">{t('{time} Sri Lanka time', { time: dateFormat.format(new Date(row.createdAt)) })}</p>
              {!row.readAt && <button type="button" className="small-button" disabled={mutation.busy}
                onClick={() => mutation.save(`/api/notifications/${row.id}/read`, 'PUT', undefined, 'Marked as read.')}>{t('Mark as read')}</button>}
            </li>
          ))}
        </ul>
      )}
    </RecordsPanel>
  )
}
