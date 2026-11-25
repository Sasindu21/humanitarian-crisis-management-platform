import { useState } from 'react'
import { MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'
import { ROLE_PROFILES } from './workspaceAccess.js'

const GRANTABLE = ['Coordinator', 'CaseManager', 'LogisticsManager', 'ShelterAdministrator',
  'VolunteerCoordinator', 'FundingOfficer', 'PartnerOfficer', 'Volunteer']
const roleLabel = (role) => ROLE_PROFILES.find((item) => item.role === role)?.label ?? role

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
      <RecordsPanel title="Assign workspace access" description="Choose a role for a registered HUMANAID account. The System Administrator role cannot be granted here.">
        <MutationFeedback mutation={mutation} />
        <form className="operations-form" onSubmit={grant}>
          <label>Account email<input name="email" type="email" required maxLength={256} /></label>
          <div className="operations-field">
            <label htmlFor="assign-role">Role</label>
            <select id="assign-role" name="role">
              {GRANTABLE.map((role) => <option key={role} value={role}>{roleLabel(role)}</option>)}
            </select>
          </div>
          <button className="primary-button" disabled={mutation.busy}>Assign role</button>
        </form>
      </RecordsPanel>

      <RecordsPanel title="Accounts and roles" description="Search registered accounts by email or name. Removing a role ends that account's current sessions.">
        <form className="operations-form" role="search" onSubmit={(event) => { event.preventDefault(); setQuery(search.trim()) }}>
          <label>Search accounts<input type="search" value={search} maxLength={256} onChange={(event) => setSearch(event.target.value)} /></label>
          <button className="outline-button" type="submit">Search</button>
        </form>
        <RequestFeedback data={accounts} empty="No accounts match this search." />
        {accounts.data?.length > 0 && (
          <div className="table-scroll">
            <table className="reports-table">
              <caption>Up to 50 matching accounts</caption>
              <thead><tr><th scope="col">Name</th><th scope="col">Email</th><th scope="col">Roles</th></tr></thead>
              <tbody>
                {accounts.data.map((account) => (
                  <tr key={account.id}>
                    <td>{account.fullName}</td>
                    <td>{account.email}</td>
                    <td>
                      <ul className="role-chips">
                        {account.roles.map((role) => (
                          <li key={role}>
                            <span>{roleLabel(role)}</span>
                            {GRANTABLE.includes(role) && (
                              <button type="button" className="small-button" disabled={mutation.busy}
                                aria-label={`Remove ${roleLabel(role)} from ${account.email}`}
                                onClick={() => revoke(account.email, role)}>Remove</button>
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
    </div>
  )
}
