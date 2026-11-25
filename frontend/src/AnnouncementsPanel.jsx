import { MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'
import { t } from './i18n.js'

const SEVERITIES = ['Information', 'Advisory', 'Warning', 'Emergency']
const LANGUAGES = { en: 'English', si: 'සිංහල', ta: 'தமிழ்' }
const dateFormat = new Intl.DateTimeFormat('en-LK', { timeZone: 'Asia/Colombo', dateStyle: 'medium', timeStyle: 'short' })

export default function AnnouncementsPanel({ canPublish = false }) {
  const announcements = useOperationsData('/api/announcements')
  const districts = useOperationsData(canPublish ? '/api/locations/districts' : null)
  const mutation = useOperationsMutation(() => announcements.reload())

  async function publish(event) {
    event.preventDefault()
    const form = event.currentTarget
    const fields = Object.fromEntries(new FormData(form))
    const saved = await mutation.save('/api/announcements', 'POST', {
      title: fields.title, message: fields.message, severity: fields.severity, language: fields.language,
      districtId: fields.districtId ? Number(fields.districtId) : null,
      expiresInHours: fields.expiresInHours ? Number(fields.expiresInHours) : null,
    }, 'Announcement published.')
    if (saved) form.reset()
  }

  return (
    <RecordsPanel title={t('Emergency announcements')} description={t('Verified announcements from emergency coordination staff.')}>
      <RequestFeedback data={announcements} empty={t('There are no current announcements.')} />
      {announcements.data?.length > 0 && (
        <ul className="operations-list" aria-label={t('Current announcements')}>
          {announcements.data.map((row) => (
            <li className={`operations-row announcement-${row.severity.toLowerCase()}`} key={row.id} lang={row.language}>
              <strong><span className="status-pill" lang="en">{t(row.severity)}</span> {row.title}</strong>
              <p>{row.message}</p>
              <p className="operations-detail" lang="en">
                {row.district ?? 'Nationwide'} · {dateFormat.format(new Date(row.publishedAt))}
                {row.expiresAt && ` · until ${dateFormat.format(new Date(row.expiresAt))}`}
              </p>
              {canPublish && (
                <div className="operations-actions">
                  <button type="button" className="small-button" disabled={mutation.busy}
                    onClick={() => mutation.save(`/api/announcements/${row.id}/withdraw`, 'PUT', undefined, 'Announcement withdrawn.')}>
                    {t('Withdraw')}
                  </button>
                </div>
              )}
            </li>
          ))}
        </ul>
      )}
      {canPublish && (
        <form className="operations-form" onSubmit={publish}>
          <h3>{t('Publish an announcement')}</h3>
          <MutationFeedback mutation={mutation} />
          <div className="operations-fields">
            <label>{t('Title')}<input name="title" required minLength={3} maxLength={150} /></label>
            <label className="request-full">{t('Message')}<textarea name="message" required minLength={3} maxLength={1000} rows={3} /></label>
            <div className="operations-field">
              <label htmlFor="announcement-severity">{t('Severity')}</label>
              <select id="announcement-severity" name="severity" defaultValue="Advisory">
                {SEVERITIES.map((value) => <option key={value} value={value}>{value}</option>)}
              </select>
            </div>
            <div className="operations-field">
              <label htmlFor="announcement-language">{t('Language of the text')}</label>
              <select id="announcement-language" name="language" defaultValue="en">
                {Object.entries(LANGUAGES).map(([code, name]) => <option key={code} value={code}>{name}</option>)}
              </select>
            </div>
            <div className="operations-field">
              <label htmlFor="announcement-district">{t('Area')}</label>
              <select id="announcement-district" name="districtId" defaultValue="">
                <option value="">{t('Nationwide')}</option>
                {districts.data?.map((row) => <option key={row.id} value={row.id}>{row.nameEnglish}</option>)}
              </select>
            </div>
            <label>{t('Expires after (hours)')}<input name="expiresInHours" type="number" min="1" max="720" /></label>
          </div>
          <button className="primary-button" disabled={mutation.busy}>{t('Publish announcement')}</button>
        </form>
      )}
    </RecordsPanel>
  )
}
