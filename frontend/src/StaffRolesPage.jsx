import { useState } from 'react'
import { MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'
import { ROLE_PROFILES } from './workspaceAccess.js'
import { t } from './i18n.js'

const GRANTABLE = ['Coordinator', 'CaseManager', 'LogisticsManager', 'ShelterAdministrator',
  'VolunteerCoordinator', 'FundingOfficer', 'PartnerOfficer', 'Volunteer']
const roleLabel = (role) => ROLE_PROFILES.find((item) => item.role === role)?.label ?? role

function CommunicationsPanel() {
  const status = useOperationsData('/api/communications/status')
  const deliveries = useOperationsData('/api/communications/deliveries')
  return (
    <RecordsPanel title={t('Notification channels')} description={t('Email and SMS are sent only to people who opted in, and only when a provider is configured on the server. Delivery records never include message text or contact details.')}>
      <RequestFeedback data={status} />
      {status.data && (
        <ul className="operations-list">
          {status.data.channels.map((channel) => (
            <li className="operations-row" key={channel.name}>
              <strong>{channel.name} · {channel.provider}</strong>
              <p>{t(channel.isConfigured ? 'Configured' : 'Not configured: deliveries are recorded as skipped.')}</p>
              <p className="operations-detail">
                {status.data.totals.filter((row) => row.channel === channel.name)
                  .map((row) => `${t(row.status)}: ${row.count}`).join(' · ') || t('No deliveries recorded.')}
              </p>
            </li>
          ))}
        </ul>
      )}
      <RequestFeedback data={deliveries} empty={t('No external deliveries have been recorded.')} />
      {deliveries.data?.length > 0 && (
        <div className="table-scroll">
          <table className="reports-table">
            <caption>{t('Most recent 100 deliveries')}</caption>
            <thead><tr><th scope="col">{t('Channel')}</th><th scope="col">{t('Status')}</th><th scope="col">{t('Reason')}</th><th scope="col">{t('Language')}</th><th scope="col">{t('Attempts')}</th><th scope="col">{t('Request')}</th><th scope="col">{t('Created')}</th></tr></thead>
            <tbody>{deliveries.data.map((row) => (
              <tr key={row.id}>
                <td>{t(row.channel === 'Sms' ? 'SMS' : row.channel)}</td><td>{t(row.status)}</td><td>{t(row.reason ?? row.lastError ?? '')}</td><td>{row.language}</td>
                <td>{row.attempts}</td><td>{row.emergencyRequestId ? `#${row.emergencyRequestId}` : ''}</td>
                <td>{new Date(row.createdAt).toLocaleString('en-LK')}</td>
              </tr>
            ))}</tbody>
          </table>
        </div>
      )}
    </RecordsPanel>
  )
}

export default function StaffRolesPage() {
  const [search, setSearch] = useState('')
  const [query, setQuery] = useState('')
  const accounts = useOperationsData(`/api/staff-roles${query ? `?search=${encodeURIComponent(query)}` : ''}`)
  const mutation = useOperationsMutation(() => accounts.reload())

  async function grant(event) {
    event.preventDefault()
    const form = event.currentTarget
    const fields = Object.fromEntries(new FormData(form))
    if (await mutation.save('/api/staff-roles', 'POST', fields, 'Role assigned. The account can sign in again to use the new role.')) {
      form.reset()
    }
  }

  function revoke(email, role) {
    mutation.save('/api/staff-roles', 'DELETE', { email, role },
      'Role removed. The account was signed out and must sign in again.')
  }

  return (
    <div className="module-stack">
      <RecordsPanel title={t('Assign workspace access')} description={t('Choose a role for a registered HUMANAID account. The System Administrator role cannot be granted here.')}>
        <MutationFeedback mutation={mutation} />
        <form className="operations-form" onSubmit={grant}>
          <label>{t('Account email')}<input name="email" type="email" required maxLength={256} /></label>
          <div className="operations-field">
            <label htmlFor="assign-role">{t('Role')}</label>
            <select id="assign-role" name="role">
              {GRANTABLE.map((role) => <option key={role} value={role}>{t(roleLabel(role))}</option>)}
            </select>
          </div>
          <button className="primary-button" disabled={mutation.busy}>{t('Assign role')}</button>
        </form>
      </RecordsPanel>

      <RecordsPanel title={t('Accounts and roles')} description={t("Search registered accounts by email or name. Removing a role ends that account's current sessions.")}>
        <form className="operations-form" role="search" onSubmit={(event) => { event.preventDefault(); setQuery(search.trim()) }}>
          <label>{t('Search accounts')}<input type="search" value={search} maxLength={256} onChange={(event) => setSearch(event.target.value)} /></label>
          <button className="outline-button" type="submit">{t('Search')}</button>
        </form>
        <RequestFeedback data={accounts} empty={t('No accounts match this search.')} />
        {accounts.data?.length > 0 && (
          <div className="table-scroll">
            <table className="reports-table">
              <caption>{t('Up to 50 matching accounts')}</caption>
              <thead><tr><th scope="col">{t('Name')}</th><th scope="col">{t('Email')}</th><th scope="col">{t('Roles')}</th></tr></thead>
              <tbody>
                {accounts.data.map((account) => (
                  <tr key={account.id}>
                    <td>{account.fullName}</td>
                    <td>{account.email}</td>
                    <td>
                      <ul className="role-chips">
                        {account.roles.map((role) => (
                          <li key={role}>
                            <span>{t(roleLabel(role))}</span>
                            {GRANTABLE.includes(role) && (
                              <button type="button" className="small-button" disabled={mutation.busy}
                                aria-label={t('Remove {role} from {email}', { role: t(roleLabel(role)), email: account.email })}
                                onClick={() => revoke(account.email, role)}>{t('Remove')}</button>
                            )}
                          </li>
                        ))}
                      </ul>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </RecordsPanel>

      <CommunicationsPanel />
    </div>
  )
}
