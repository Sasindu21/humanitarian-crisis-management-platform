import { MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'
import { t } from './i18n.js'
import PushNotificationsPanel from './PushNotificationsPanel.jsx'

const LANGUAGES = { en: 'English', si: 'සිංහල', ta: 'தமிழ்' }

export default function ProfilePage() {
  const profile = useOperationsData('/api/account/profile')
  const mutation = useOperationsMutation(() => profile.reload())
  const data = profile.data

  async function save(event) {
    event.preventDefault()
    const fields = new FormData(event.currentTarget)
    const household = fields.get('householdSize')
    await mutation.save('/api/account/profile', 'PUT', {
      fullName: fields.get('fullName'),
      preferredLanguage: fields.get('preferredLanguage'),
      phoneNumber: fields.get('phoneNumber') || null,
      emailNotifications: fields.get('emailNotifications') === 'on',
      smsNotifications: fields.get('smsNotifications') === 'on',
      householdSize: household ? Number(household) : null,
      accessibilityNeeds: fields.get('accessibilityNeeds') || null,
    }, 'Your profile was saved.')
  }

  return (
    <RecordsPanel title={t('Your profile and notifications')}
      description={t('Household details help coordinators match shelter and support. Notification channels are used only if you turn them on.')}>
      <RequestFeedback data={profile} />
      <MutationFeedback mutation={mutation} />
      {data && (
        <form className="operations-form" onSubmit={save} key={JSON.stringify(data)}>
          <div className="operations-fields">
            <label>{t('Full name')}<input name="fullName" required minLength={2} maxLength={150} defaultValue={data.fullName} autoComplete="name" /></label>
            <label>{t('Email')}<input value={data.email ?? ''} readOnly aria-readonly="true" /></label>
            <label>{t('Mobile number')}
              <input name="phoneNumber" type="tel" maxLength={16} pattern="\+[1-9][0-9]{7,14}" placeholder="+94771234567"
                defaultValue={data.phoneNumber ?? ''} autoComplete="tel" aria-describedby="phone-help" />
            </label>
            <div className="operations-field">
              <label htmlFor="profile-language">{t('Preferred language for messages')}</label>
              <select id="profile-language" name="preferredLanguage" defaultValue={data.preferredLanguage}>
                {Object.entries(LANGUAGES).map(([code, name]) => <option key={code} value={code} lang={code}>{name}</option>)}
              </select>
            </div>
            <label>{t('People in household')}<input name="householdSize" type="number" min="1" max="50" defaultValue={data.householdSize ?? ''} /></label>
            <label className="request-full">{t('Accessibility or medical needs')}
              <input name="accessibilityNeeds" maxLength={300} defaultValue={data.accessibilityNeeds ?? ''} placeholder={t('For example wheelchair access or regular medication')} />
            </label>
          </div>
          <p className="operations-detail" id="phone-help">{t('Use international format starting with +94. SMS needs a mobile number.')}</p>
          <fieldset className="operations-checks">
            <legend>{t('Send updates about my assistance requests by')}</legend>
            <label><input type="checkbox" name="emailNotifications" defaultChecked={data.emailNotifications} />{' '}{t('Email')}</label>
            <label><input type="checkbox" name="smsNotifications" defaultChecked={data.smsNotifications} />{' '}{t('SMS')}</label>
          </fieldset>
          <p className="operations-detail">{t('In-app notifications are always available. Email and SMS are sent only when the platform administrator has configured a provider.')}</p>
          <p className="operations-detail">{t('Browser push notifications are turned on separately for each device below.')}</p>
          <button className="primary-button" disabled={mutation.busy}>{t('Save profile')}</button>
        </form>
      )}
      {data && <PushNotificationsPanel />}
    </RecordsPanel>
  )
}
