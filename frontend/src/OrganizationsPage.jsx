import { useState } from 'react'
import { CaseSelect, MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'
import SupportPage from './SupportPage.jsx'

const reviewed = (row) => ['Approved', 'InProgress', 'Fulfilled'].includes(row.status)
const distributable = (row) => ['Approved', 'PartiallyCollected', 'Collected', 'PartiallyDistributed'].includes(row.status)

function isoDate(value) {
  return value ? new Date(value).toISOString() : null
}

function CampaignReviewForm({ row, onSubmit, busy }) {
  return (
    <form className="operations-form" onSubmit={(event) => onSubmit(event, row.id)}>
      <label>Administrator review note<input name="note" required minLength={5} maxLength={500} /></label>
      <div className="operations-actions">
        <button className="small-button" type="submit" name="action" value="Approve" disabled={busy}>Approve campaign</button>
        <button className="small-button" type="submit" name="action" value="Reject" disabled={busy}>Reject campaign</button>
      </div>
    </form>
  )
}

function CampaignCloseForm({ row, onSubmit, busy }) {
  return (
    <form className="operations-form" onSubmit={(event) => onSubmit(event, row.id)}>
      <label>Closeout note<input name="note" required minLength={3} maxLength={500} /></label>
      <button className="small-button" disabled={busy}>Close campaign</button>
    </form>
  )
}

export default function OrganizationsPage({ canCoordinate, role }) {
  const organizations = useOperationsData('/api/organizations')
  const cases = useOperationsData(canCoordinate ? '/api/emergency-requests' : null)
  const campaigns = useOperationsData('/api/donations/campaigns')
  const mine = useOperationsData('/api/donations/mine')
  const allDonations = useOperationsData(canCoordinate ? '/api/donations' : null)
  const expenditures = useOperationsData('/api/donations/expenditures')
  const audit = useOperationsData(role === 'Admin' ? '/api/donations/audit' : null)
  const [selected, setSelected] = useState(null)
  const donationPath = selected ? `/api/organizations/${selected.id}/donations` : null
  const summary = useOperationsData(donationPath ? `${donationPath}/summary` : null)
  const organizationDonations = useOperationsData(canCoordinate ? donationPath : null)
  const mutation = useOperationsMutation(() => {
    organizations.reload()
    cases.reload()
    campaigns.reload()
    mine.reload()
    allDonations.reload()
    expenditures.reload()
    audit.reload()
    summary.reload()
    organizationDonations.reload()
  })

  function submitForm(event, path, method, body, message) {
    event.preventDefault()
    const form = event.currentTarget
    void mutation.save(path, method, body(new FormData(form)), message).then((saved) => {
      if (saved) form.reset()
    })
  }

  function saveOrganization(event) {
    submitForm(event, '/api/organizations', 'POST', (data) => Object.fromEntries(data), 'Organization registered.')
  }

  function saveLegacyDonation(event) {
    submitForm(event, donationPath, 'POST', (data) => ({
      ...Object.fromEntries(data),
      emergencyRequestId: Number(data.get('emergencyRequestId')) || null,
    }), 'Donation submitted for review. No payment was processed.')
  }

  function saveCampaign(event) {
    submitForm(event, '/api/donations/campaigns', 'POST', (data) => ({
      name: data.get('name'),
      description: data.get('description'),
      kind: data.get('kind'),
      targetAmount: data.get('targetAmount'),
      targetUnit: data.get('targetUnit'),
      startsAt: isoDate(data.get('startsAt')),
      endsAt: isoDate(data.get('endsAt')),
    }), 'Campaign submitted for administrator approval.')
  }

  function reviewCampaign(event, id) {
    const action = event.nativeEvent.submitter?.value
    const note = new FormData(event.currentTarget).get('note')
    if (!action) return
    submitForm(event, `/api/donations/campaigns/${id}/review`, 'PUT', () => ({ action, note }),
      `Campaign ${action === 'Approve' ? 'approved' : 'rejected'}.`)
  }

  function closeCampaign(event, id) {
    const note = new FormData(event.currentTarget).get('note')
    submitForm(event, `/api/donations/campaigns/${id}/close`, 'PUT', () => ({ note }), 'Campaign closed.')
  }

  function saveDonation(event) {
    submitForm(event, '/api/donations', 'POST', (data) => ({
      reliefOrganizationId: Number(data.get('reliefOrganizationId')),
      donorName: data.get('donorName'),
      campaignId: Number(data.get('campaignId')) || null,
      kind: data.get('kind'),
      description: data.get('description'),
      quantity: data.get('quantity'),
      unit: data.get('unit'),
      emergencyRequestId: Number(data.get('emergencyRequestId')) || null,
    }), 'Donation registered for human review. No financial transaction was processed.')
  }

  function reviewDonation(event, id) {
    const action = event.nativeEvent.submitter?.value
    const note = new FormData(event.currentTarget).get('note')
    if (!action) return
    submitForm(event, `/api/donations/${id}/review`, 'PUT', () => ({ action, note }),
      `Donation ${action === 'Approve' ? 'approved' : 'rejected'}.`)
  }

  function recordReceipt(event, id) {
    const note = new FormData(event.currentTarget).get('note')
    submitForm(event, `/api/donations/${id}/receipt`, 'PUT', () => ({ note }),
      'Receipt confirmation recorded; no transfer was initiated.')
  }

  function recordCollection(event, id) {
    submitForm(event, `/api/donations/${id}/collections`, 'POST', (data) => ({
      quantity: data.get('quantity'), note: data.get('note'),
    }), 'Material collection recorded.')
  }

  function recordDistribution(event, id) {
    submitForm(event, `/api/donations/${id}/distributions`, 'POST', (data) => ({
      quantity: data.get('quantity'),
      emergencyRequestId: Number(data.get('emergencyRequestId')),
      note: data.get('note'),
    }), 'Material distribution recorded against the approved request.')
  }

  function saveExpenditure(event) {
    submitForm(event, '/api/donations/expenditures', 'POST', (data) => ({
      amount: data.get('amount'),
      currency: data.get('currency'),
      description: data.get('description'),
      campaignId: Number(data.get('campaignId')) || null,
      emergencyRequestId: Number(data.get('emergencyRequestId')) || null,
    }), 'Expenditure entry submitted for administrator approval. No payment was made.')
  }

  function reviewExpenditure(event, id) {
    const action = event.nativeEvent.submitter?.value
    const note = new FormData(event.currentTarget).get('note')
    if (!action) return
    submitForm(event, `/api/donations/expenditures/${id}/review`, 'PUT', () => ({ action, note }),
      `Expenditure ${action === 'Approve' ? 'approved' : 'rejected'}.`)
  }

  const visibleDonations = canCoordinate ? allDonations.data : mine.data

  return (
    <div className="module-stack">
      <MutationFeedback mutation={mutation} />
      <RecordsPanel title="Registered relief organizations">
        <RequestFeedback data={organizations} empty="No organizations are registered in the workspace." />
        {organizations.data?.length > 0 && (
          <ul className="operations-list">
            {organizations.data.map((organization) => (
              <li className="operations-row" key={organization.id}>
                <strong>{organization.name}</strong>
                <p>{organization.district}</p>
                {organization.publicWebsite?.startsWith('https://') && <p><a href={organization.publicWebsite}>Organization website</a></p>}
                <button className="small-button" type="button" aria-pressed={selected?.id === organization.id}
                  onClick={() => setSelected(organization)}>View records for {organization.name}</button>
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
        <RecordsPanel title={`Donation overview · ${selected.name}`}>
          <RequestFeedback data={summary} empty="No contributions are recorded for this organization." />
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
              <RequestFeedback data={organizationDonations} />
              {organizationDonations.data?.length > 0 && (
                <ul className="operations-list" aria-label="Organization donation records">
                  {organizationDonations.data.map((row) => (
                    <li className="operations-row" key={row.id}>
                      <strong>{row.donorName} · {row.quantity} {row.unit} · {row.status ?? 'Recorded legacy entry'}</strong>
                      <p>{row.description}{row.emergencyRequestId && ` · Request #${row.emergencyRequestId}`}</p>
                      {row.flaggedForReview && <p className="operations-detail">Flagged for human review: {row.flagReason}</p>}
                    </li>
                  ))}
                </ul>
              )}
              {organizationDonations.data && (
                <form className="operations-form" key={selected.id} onSubmit={saveLegacyDonation}>
                  <h3>Record a contribution for review</h3>
                  <p className="operations-detail">This creates a record only; it does not process a payment or move supplies.</p>
                  <div className="operations-fields">
                    <label>Donor name<input name="donorName" required maxLength={150} /></label>
                    <label>Campaign label<input name="campaign" maxLength={150} /></label>
                    <div className="operations-field">
                      <label htmlFor="donation-kind-legacy">Contribution type</label>
                      <select id="donation-kind-legacy" name="kind"><option>Material</option><option>Monetary</option></select>
                    </div>
                    <label>Amount or quantity<input name="quantity" required inputMode="decimal" pattern="[0-9]{1,16}(\.[0-9]{1,2})?" /></label>
                    <label>Currency or unit<input name="unit" required maxLength={30} placeholder="LKR or boxes" /></label>
                    <label>Description<input name="description" required maxLength={200} /></label>
                    <CaseSelect cases={cases} filter={reviewed} required={false} label="Related assistance request" />
                  </div>
                  <button className="primary-button" disabled={mutation.busy}>Submit for review</button>
                </form>
              )}
            </>
          )}
        </RecordsPanel>
      )}

      <RecordsPanel title="Donation campaigns" description="Progress reflects administrator-approved financial receipts or documented material collections. Campaign creation is held for administrator approval.">
        <RequestFeedback data={campaigns} empty="No approved campaigns are available." />
        {campaigns.data?.length > 0 && (
          <ul className="operations-list">
            {campaigns.data.map((row) => (
              <li className="operations-row" key={row.id}>
                <strong>{row.name} · {row.status}</strong>
                <p>{row.description}</p>
                <p>{row.progressAmount} / {row.targetAmount} {row.targetUnit} · {row.progressPercent.toFixed(1)}% · {row.kind}</p>
                <p className="operations-detail">{new Date(row.startsAt).toLocaleDateString()} – {new Date(row.endsAt).toLocaleDateString()}</p>
                {row.reviewNote && <p className="operations-detail">Review note: {row.reviewNote}</p>}
                {role === 'Admin' && row.status === 'PendingApproval' &&
                  <CampaignReviewForm row={row} onSubmit={reviewCampaign} busy={mutation.busy} />}
                {role === 'Admin' && ['Active', 'Scheduled', 'Expired'].includes(row.status) &&
                  <CampaignCloseForm row={row} onSubmit={closeCampaign} busy={mutation.busy} />}
              </li>
            ))}
          </ul>
        )}
        {canCoordinate && (
          <form className="operations-form" onSubmit={saveCampaign}>
            <h3>Create a campaign</h3>
            <div className="operations-fields">
              <label>Name<input name="name" required maxLength={150} /></label>
              <label>Description<input name="description" required maxLength={2000} /></label>
              <div className="operations-field">
                <label htmlFor="campaign-kind">Target type</label>
                <select id="campaign-kind" name="kind"><option>Material</option><option>Monetary</option></select>
              </div>
              <label>Target amount or quantity<input name="targetAmount" type="number" min="0.01" step="0.01" required /></label>
              <label>Currency or unit<input name="targetUnit" required maxLength={30} placeholder="LKR or boxes" /></label>
              <label>Starts<input name="startsAt" type="datetime-local" required /></label>
              <label>Ends<input name="endsAt" type="datetime-local" required /></label>
            </div>
            <button className="primary-button" disabled={mutation.busy}>Submit campaign for approval</button>
          </form>
        )}
      </RecordsPanel>

      <RecordsPanel title="Register a donation" description="Record a financial contribution or material pledge for review. This platform does not process payments or transfers.">
        <RequestFeedback data={organizations} />
        <RequestFeedback data={campaigns} />
        <form className="operations-form" onSubmit={saveDonation}>
          <div className="operations-fields">
            <div className="operations-field">
              <label htmlFor="donation-organization">Relief organization</label>
              <select id="donation-organization" name="reliefOrganizationId" defaultValue="" required disabled={!organizations.data?.length}>
                <option value="" disabled>Choose an organization</option>
                {organizations.data?.map((row) => <option key={row.id} value={row.id}>{row.name} · {row.district}</option>)}
              </select>
            </div>
            <label>Donor name<input name="donorName" required maxLength={150} /></label>
            <div className="operations-field">
              <label htmlFor="donation-campaign">Campaign (optional)</label>
              <select id="donation-campaign" name="campaignId" defaultValue="">
                <option value="">General contribution</option>
                {campaigns.data?.filter((row) => row.status === 'Active').map((row) => (
                  <option key={row.id} value={row.id}>{row.name}</option>
                ))}
              </select>
            </div>
            <div className="operations-field">
              <label htmlFor="donation-kind">Contribution type</label>
              <select id="donation-kind" name="kind"><option>Material</option><option>Monetary</option></select>
            </div>
            <label>Amount or quantity<input name="quantity" type="number" min="0.01" step="0.01" required /></label>
            <label>Currency or unit<input name="unit" required maxLength={30} placeholder="LKR or boxes" /></label>
            <label>Description<input name="description" required maxLength={200} /></label>
            {canCoordinate && <CaseSelect cases={cases} filter={reviewed} required={false} label="Related assistance request" />}
          </div>
          <button className="primary-button" disabled={mutation.busy || !organizations.data?.length}>Submit donation for review</button>
        </form>
      </RecordsPanel>

      <RecordsPanel title={canCoordinate ? 'Donation history and review queue' : 'Your donation history'}>
        <RequestFeedback data={canCoordinate ? allDonations : mine}
          empty={canCoordinate ? 'No donations have been recorded.' : 'You have not submitted any donation records.'} />
        {visibleDonations?.length > 0 && (
          <ul className="operations-list">
            {visibleDonations.map((row) => (
              <li className="operations-row" key={row.id}>
                <strong>{row.donorName} · {row.quantity} {row.unit} · {row.kind} · {row.status}</strong>
                <p>{row.organizationName} · {row.description}</p>
                {row.campaign && <p>Campaign: {row.campaign}</p>}
                {row.emergencyRequestId && <p>Request #{row.emergencyRequestId}</p>}
                {row.flaggedForReview && <p className="operations-detail">Possible duplicate: {row.flagReason}</p>}
                {row.reviewNote && <p className="operations-detail">Review note: {row.reviewNote}</p>}
                {row.kind === 'Material' && <p className="operations-detail">
                  Collected {row.collectedQuantity} {row.unit} · Distributed {row.distributedQuantity} {row.unit}
                </p>}
                {role === 'Admin' && row.status === 'PendingReview' && (
                  <form className="operations-form" onSubmit={(event) => reviewDonation(event, row.id)}>
                    <label>Administrator review note<input name="note" required minLength={5} maxLength={500} /></label>
                    <div className="operations-actions">
                      <button className="small-button" type="submit" name="action" value="Approve" disabled={mutation.busy}>Approve</button>
                      <button className="small-button" type="submit" name="action" value="Reject" disabled={mutation.busy}>Reject</button>
                    </div>
                  </form>
                )}
                {canCoordinate && row.kind === 'Monetary' && row.status === 'Approved' && (
                  <form className="operations-form" onSubmit={(event) => recordReceipt(event, row.id)}>
                    <label>Receipt confirmation note<input name="note" required minLength={3} maxLength={500} /></label>
                    <button className="small-button" disabled={mutation.busy}>Record manual receipt</button>
                  </form>
                )}
                {canCoordinate && row.kind === 'Material' && distributable(row) && (
                  <>
                    <form className="operations-form" onSubmit={(event) => recordCollection(event, row.id)}>
                      <h3>Record a supply collection</h3>
                      <div className="operations-fields">
                        <label>Quantity<input name="quantity" type="number" min="0.01" max={row.quantity - row.collectedQuantity} step="0.01" required /></label>
                        <label>Collection note<input name="note" required maxLength={500} /></label>
                      </div>
                      <button className="small-button" disabled={mutation.busy || row.collectedQuantity >= row.quantity}>Record collection</button>
                    </form>
                    <form className="operations-form" onSubmit={(event) => recordDistribution(event, row.id)}>
                      <h3>Record distribution from collected stock</h3>
                      <div className="operations-fields">
                        <label>Quantity<input name="quantity" type="number" min="0.01"
                          max={row.collectedQuantity - row.distributedQuantity} step="0.01" required /></label>
                        <CaseSelect cases={cases} filter={(item) => ['Approved', 'InProgress'].includes(item.status)} />
                        <label>Distribution note<input name="note" required maxLength={500} /></label>
                      </div>
                      <button className="small-button" disabled={mutation.busy || row.distributedQuantity >= row.collectedQuantity}>Record distribution</button>
                    </form>
                  </>
                )}
              </li>
            ))}
          </ul>
        )}
        {canCoordinate && role !== 'Admin' && <p className="operations-detail">Donation approvals and rejections require an administrator.</p>}
      </RecordsPanel>

      <RecordsPanel title={canCoordinate ? 'Financial expenditure ledger' : 'Approved expenditure transparency'}
        description="Entries are transparent bookkeeping records. Recording or approving an entry does not initiate a payment.">
        <RequestFeedback data={expenditures}
          empty={canCoordinate ? 'No expenditures are recorded.' : 'No approved expenditures are available.'} />
        {expenditures.data?.length > 0 && (
          <ul className="operations-list">
            {expenditures.data.map((row) => (
              <li className="operations-row" key={row.id}>
                <strong>{row.amount} {row.currency} · {row.status}</strong>
                <p>{row.description}{row.campaignId && ` · Campaign #${row.campaignId}`}{row.emergencyRequestId && ` · Request #${row.emergencyRequestId}`}</p>
                {row.reviewNote && <p className="operations-detail">Review note: {row.reviewNote}</p>}
                {role === 'Admin' && row.status === 'PendingApproval' && (
                  <form className="operations-form" onSubmit={(event) => reviewExpenditure(event, row.id)}>
                    <label>Administrator review note<input name="note" required minLength={5} maxLength={500} /></label>
                    <div className="operations-actions">
                      <button className="small-button" type="submit" name="action" value="Approve" disabled={mutation.busy}>Approve</button>
                      <button className="small-button" type="submit" name="action" value="Reject" disabled={mutation.busy}>Reject</button>
                    </div>
                  </form>
                )}
              </li>
            ))}
          </ul>
        )}
        {canCoordinate && (
          <form className="operations-form" onSubmit={saveExpenditure}>
            <h3>Record an expenditure for review</h3>
            <div className="operations-fields">
              <label>Amount<input name="amount" type="number" min="0.01" step="0.01" required /></label>
              <label>Currency<input name="currency" required maxLength={3} minLength={3} pattern="[A-Z]{3}" defaultValue="LKR" /></label>
              <label>Description<input name="description" required maxLength={500} /></label>
              <div className="operations-field">
                <label htmlFor="expenditure-campaign">Campaign (optional)</label>
                <select id="expenditure-campaign" name="campaignId" defaultValue="">
                  <option value="">No campaign</option>
                  {campaigns.data?.map((row) => <option key={row.id} value={row.id}>{row.name}</option>)}
                </select>
              </div>
              <CaseSelect cases={cases} filter={reviewed} required={false} label="Related assistance request" />
            </div>
            <button className="primary-button" disabled={mutation.busy}>Submit expenditure for approval</button>
          </form>
        )}
        {canCoordinate && role !== 'Admin' && <p className="operations-detail">Only an administrator can approve or reject expenditure entries.</p>}
      </RecordsPanel>

      {role === 'Admin' && (
        <RecordsPanel title="Administrative audit history">
          <RequestFeedback data={audit} empty="No donation workflow events are recorded." />
          {audit.data?.length > 0 && (
            <ul className="operations-list">
              {audit.data.map((row) => (
                <li className="operations-row" key={row.id}>
                  <strong>{row.entityType} #{row.entityId} · {row.action}</strong>
                  {row.note && <p>{row.note}</p>}
                  <p className="operations-detail">{new Date(row.occurredAt).toLocaleString()} · Actor {row.actorId}</p>
                </li>
              ))}
            </ul>
          )}
        </RecordsPanel>
      )}
      <SupportPage page="organizations" showAvailability={Boolean(organizations.error)} />
    </div>
  )
}
