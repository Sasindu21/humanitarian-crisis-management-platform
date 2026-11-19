import { useState } from 'react'
import { CaseSelect, MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'
import SupportPage from './SupportPage.jsx'

const reviewed = (row) => ['Approved', 'InProgress', 'Fulfilled'].includes(row.status)

export default function OrganizationsPage({ canCoordinate }) {
  const organizations = useOperationsData('/api/organizations')
  const cases = useOperationsData(canCoordinate ? '/api/emergency-requests' : null)
  const [selected, setSelected] = useState(null)
  const donationPath = selected ? `/api/organizations/${selected.id}/donations` : null
  const summary = useOperationsData(donationPath ? `${donationPath}/summary` : null)
  const donations = useOperationsData(canCoordinate ? donationPath : null)
  const mutation = useOperationsMutation(() => {
    organizations.reload()
    summary.reload()
    donations.reload()
  })

  async function saveOrganization(event) {
    event.preventDefault()
    const form = event.currentTarget
    const fields = Object.fromEntries(new FormData(form))
    const saved = await mutation.save('/api/organizations', 'POST', fields, 'Organization registered.')
    if (saved) form.reset()
  }

  async function saveDonation(event) {
    event.preventDefault()
    const form = event.currentTarget
    const fields = Object.fromEntries(new FormData(form))
    const saved = await mutation.save(donationPath, 'POST', {
      ...fields, emergencyRequestId: Number(fields.emergencyRequestId) || null,
    }, 'Donation recorded.')
    if (saved) form.reset()
  }

  return (
    <div className="module-stack">
      <RecordsPanel title="Registered relief organizations">
        <RequestFeedback data={organizations} empty="No organizations are registered in the workspace." />
        <MutationFeedback mutation={mutation} />
        {organizations.data?.length > 0 && (
          <ul className="operations-list">
            {organizations.data.map((organization) => (
              <li className="operations-row" key={organization.id}>
                <strong>{organization.name}</strong>
                <p>{organization.district}</p>
                {organization.publicWebsite?.startsWith('https://') && <p><a href={organization.publicWebsite}>Organization website</a></p>}
                <button className="small-button" type="button" aria-pressed={selected?.id === organization.id}
                  onClick={() => setSelected(organization)}>Donations for {organization.name}</button>
              </li>
            ))}
          </ul>
        )}
        {canCoordinate && organizations.data && (
          <form className="operations-form" onSubmit={saveOrganization}>
            <h3>Register an organization</h3>
            <div className="operations-fields">
              <label>Name<input name="name" required maxLength={150} /></label>
              <label>District<input name="district" required maxLength={150} /></label>
              <label>Public website<input name="publicWebsite" type="url" maxLength={300} placeholder="https://" /></label>
            </div>
            <button className="primary-button" disabled={mutation.busy}>Register organization</button>
          </form>
        )}
      </RecordsPanel>
      {selected && (
        <RecordsPanel title={`Donations for ${selected.name}`}>
          <RequestFeedback data={summary} empty="No donations are recorded for this organization." />
          {summary.data?.length > 0 && (
            <ul className="operations-list">
              {summary.data.map((row) => (
                <li className="operations-row" key={JSON.stringify([row.campaign, row.kind, row.unit])}>
                  <strong>{row.campaign || 'General donations'}</strong>
                  <p>{row.entries} recorded contributions · {row.kind} · {row.unit}</p>
                </li>
              ))}
            </ul>
          )}
          {canCoordinate && (
            <>
              <RequestFeedback data={donations} />
              {donations.data?.length > 0 && (
                <ul className="operations-list" aria-label="Donation records">
                  {donations.data.map((row) => (
                    <li className="operations-row" key={row.id}>
                      <strong>{row.donorName} · {row.quantity} {row.unit}</strong>
                      <p>{row.description}{row.emergencyRequestId && ` · Request #${row.emergencyRequestId}`}</p>
                    </li>
                  ))}
                </ul>
              )}
              {donations.data && (
                <form className="operations-form" key={selected.id} onSubmit={saveDonation}>
                  <h3>Record a contribution already received</h3>
                  <div className="operations-fields">
                    <label>Donor name<input name="donorName" required maxLength={150} /></label>
                    <label>Campaign<input name="campaign" maxLength={150} /></label>
                    <div className="operations-field">
                      <label htmlFor="donation-kind">Contribution type</label>
                      <select id="donation-kind" name="kind"><option>Material</option><option>Monetary</option></select>
                    </div>
                    <label>Amount or quantity<input name="quantity" required inputMode="decimal" pattern="[0-9]{1,16}(\.[0-9]{1,2})?" /></label>
                    <label>Currency or unit<input name="unit" required maxLength={30} placeholder="LKR or boxes" /></label>
                    <label>Description<input name="description" required maxLength={200} /></label>
                    <CaseSelect cases={cases} filter={reviewed} required={false} label="Related assistance request" />
                  </div>
                  <button className="primary-button" disabled={mutation.busy}>Record donation</button>
                </form>
              )}
            </>
          )}
        </RecordsPanel>
      )}
      <SupportPage page="organizations" showAvailability={Boolean(organizations.error)} />
    </div>
  )
}
