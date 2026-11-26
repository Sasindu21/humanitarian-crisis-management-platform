import { useState } from 'react'
import { CaseSelect, MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'
import SupportPage from './SupportPage.jsx'
import { colomboDateTime, placeLabel, t } from './i18n.js'

const reviewed = (row) => ['Approved', 'InProgress', 'Fulfilled'].includes(row.status)
const distributable = (row) => ['Approved', 'PartiallyCollected', 'Collected', 'PartiallyDistributed'].includes(row.status)

function isoDate(value) {
  return value ? new Date(value).toISOString() : null
}

function CampaignReviewForm({ row, onSubmit, busy }) {
  return (
    <form className="operations-form" onSubmit={(event) => onSubmit(event, row.id)}>
      <label>{t('Administrator review note')}<input name="note" required minLength={5} maxLength={500} /></label>
      <div className="operations-actions">
        <button className="small-button" type="submit" name="action" value="Approve" disabled={busy}>{t('Approve campaign')}</button>
        <button className="small-button" type="submit" name="action" value="Reject" disabled={busy}>{t('Reject campaign')}</button>
      </div>
    </form>
  )
}

function CampaignCloseForm({ row, onSubmit, busy }) {
  return (
    <form className="operations-form" onSubmit={(event) => onSubmit(event, row.id)}>
      <label>{t('Closeout note')}<input name="note" required minLength={3} maxLength={500} /></label>
      <button className="small-button" disabled={busy}>{t('Close campaign')}</button>
    </form>
  )
}

export default function OrganizationsPage({ access }) {
  const canFund = access.funding
  const isAdmin = access.admin
  const organizations = useOperationsData('/api/organizations')
  const cases = useOperationsData(canFund ? '/api/emergency-requests' : null)
  const campaigns = useOperationsData('/api/donations/campaigns')
  const mine = useOperationsData('/api/donations/mine')
  const allDonations = useOperationsData(canFund ? '/api/donations' : null)
  const expenditures = useOperationsData('/api/donations/expenditures')
  const audit = useOperationsData(access.fundingAudit ? '/api/donations/audit' : null)
  const [selected, setSelected] = useState(null)
  const donationPath = selected ? `/api/organizations/${selected.id}/donations` : null
  const summary = useOperationsData(donationPath ? `${donationPath}/summary` : null)
  const organizationDonations = useOperationsData(access.partnerContributions ? donationPath : null)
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

  const visibleDonations = canFund ? allDonations.data : mine.data

  return (
    <div className="module-stack">
      <MutationFeedback mutation={mutation} />
      <RecordsPanel title={t('Registered relief organizations')}>
        <RequestFeedback data={organizations} empty={t('No organizations are registered in the workspace.')} />
        {organizations.data?.length > 0 && (
          <ul className="operations-list">
            {organizations.data.map((organization) => (
              <li className="operations-row" key={organization.id}>
                <strong>{organization.name}</strong>
                <p>{placeLabel(organization.district)}</p>
                {organization.publicWebsite?.startsWith('https://') && <p><a href={organization.publicWebsite}>{t('Organization website')}</a></p>}
                <button className="small-button" type="button" aria-pressed={selected?.id === organization.id}
                  onClick={() => setSelected(organization)}>{t('View records for {name}', { name: organization.name })}</button>
              </li>
            ))}
          </ul>
        )}
        {access.partners && organizations.data && (
          <form className="operations-form" onSubmit={saveOrganization}>
            <h3>{t('Register an organization')}</h3>
            <div className="operations-fields">
              <label>{t('Name')}<input name="name" required maxLength={150} /></label>
              <label>{t('District')}<input name="district" required maxLength={150} /></label>
              <label>{t('Public website')}<input name="publicWebsite" type="url" maxLength={300} placeholder="https://" /></label>
            </div>
            <button className="primary-button" disabled={mutation.busy}>{t('Register organization')}</button>
          </form>
        )}
      </RecordsPanel>

      {selected && (
        <RecordsPanel title={t('Donation overview · {name}', { name: selected.name })}>
          <RequestFeedback data={summary} empty={t('No contributions are recorded for this organization.')} />
          {summary.data?.length > 0 && (
            <ul className="operations-list">
              {summary.data.map((row) => (
                <li className="operations-row" key={JSON.stringify([row.campaign, row.kind, row.unit])}>
                  <strong>{row.campaign || t('General donations')}</strong>
                  <p>{t('{count} recorded contributions', { count: row.entries })} · {t(row.kind)} · {row.unit}</p>
                </li>
              ))}
            </ul>
          )}
          {access.partnerContributions && (
            <>
              <RequestFeedback data={organizationDonations} />
              {organizationDonations.data?.length > 0 && (
                <ul className="operations-list" aria-label={t('Organization donation records')}>
                  {organizationDonations.data.map((row) => (
                    <li className="operations-row" key={row.id}>
                      <strong>{row.donorName} · {row.quantity} {row.unit} · {row.status ? t(row.status) : t('Recorded legacy entry')}</strong>
                      <p>{row.description}{row.emergencyRequestId && ` · Request #${row.emergencyRequestId}`}</p>
                      {row.flaggedForReview && <p className="operations-detail">Flagged for human review: {row.flagReason}</p>}
                    </li>
                  ))}
                </ul>
              )}
              {organizationDonations.data && (
                <form className="operations-form" key={selected.id} onSubmit={saveLegacyDonation}>
                  <h3>{t('Record a contribution for review')}</h3>
                  <p className="operations-detail">{t('This creates a record only; it does not process a payment or move supplies.')}</p>
                  <div className="operations-fields">
                    <label>{t('Donor name')}<input name="donorName" required maxLength={150} /></label>
                    <label>{t('Campaign label')}<input name="campaign" maxLength={150} /></label>
                    <div className="operations-field">
                      <label htmlFor="donation-kind-legacy">{t('Contribution type')}</label>
                      <select id="donation-kind-legacy" name="kind"><option value="Material">{t('Material')}</option><option value="Monetary">{t('Monetary')}</option></select>
                    </div>
                    <label>{t('Amount or quantity')}<input name="quantity" required inputMode="decimal" pattern="[0-9]{1,16}(\.[0-9]{1,2})?" /></label>
                    <label>{t('Currency or unit')}<input name="unit" required maxLength={30} placeholder={t('LKR or boxes')} /></label>
                    <label>{t('Description')}<input name="description" required maxLength={200} /></label>
                    <CaseSelect cases={cases} filter={reviewed} required={false} label={t('Related assistance request')} />
                  </div>
                  <button className="primary-button" disabled={mutation.busy}>{t('Submit for review')}</button>
                </form>
              )}
            </>
          )}
        </RecordsPanel>
      )}

      <RecordsPanel title={t('Donation campaigns')} description={t('Progress reflects administrator-approved financial receipts or documented material collections. Campaign creation is held for administrator approval.')}>
        <RequestFeedback data={campaigns} empty={t('No approved campaigns are available.')} />
        {campaigns.data?.length > 0 && (
          <ul className="operations-list">
            {campaigns.data.map((row) => (
              <li className="operations-row" key={row.id}>
                <strong>{row.name} · {t(row.status)}</strong>
                <p>{row.description}</p>
                <p>{row.progressAmount} / {row.targetAmount} {row.targetUnit} · {row.progressPercent.toFixed(1)}% · {t(row.kind)}</p>
                <p className="operations-detail">{colomboDateTime({ dateStyle: 'medium' }).format(new Date(row.startsAt))} – {colomboDateTime({ dateStyle: 'medium' }).format(new Date(row.endsAt))}</p>
                {row.reviewNote && <p className="operations-detail">{t('Review note: {note}', { note: row.reviewNote })}</p>}
                {isAdmin && row.status === 'PendingApproval' &&
                  <CampaignReviewForm row={row} onSubmit={reviewCampaign} busy={mutation.busy} />}
                {isAdmin && ['Active', 'Scheduled', 'Expired'].includes(row.status) &&
                  <CampaignCloseForm row={row} onSubmit={closeCampaign} busy={mutation.busy} />}
              </li>
            ))}
          </ul>
        )}
        {canFund && (
          <form className="operations-form" onSubmit={saveCampaign}>
            <h3>{t('Create a campaign')}</h3>
            <div className="operations-fields">
              <label>{t('Name')}<input name="name" required maxLength={150} /></label>
              <label>{t('Description')}<input name="description" required maxLength={2000} /></label>
              <div className="operations-field">
                <label htmlFor="campaign-kind">{t('Target type')}</label>
                <select id="campaign-kind" name="kind"><option value="Material">{t('Material')}</option><option value="Monetary">{t('Monetary')}</option></select>
              </div>
              <label>{t('Target amount or quantity')}<input name="targetAmount" type="number" min="0.01" step="0.01" required /></label>
              <label>{t('Currency or unit')}<input name="targetUnit" required maxLength={30} placeholder={t('LKR or boxes')} /></label>
              <label>{t('Starts')}<input name="startsAt" type="datetime-local" required /></label>
              <label>{t('Ends')}<input name="endsAt" type="datetime-local" required /></label>
            </div>
            <button className="primary-button" disabled={mutation.busy}>{t('Submit campaign for approval')}</button>
          </form>
        )}
      </RecordsPanel>

      <RecordsPanel title={t('Register a donation')} description={t('Record a financial contribution or material pledge for review. This platform does not process payments or transfers.')}>
        <RequestFeedback data={organizations} />
        <RequestFeedback data={campaigns} />
        <form className="operations-form" onSubmit={saveDonation}>
          <div className="operations-fields">
            <div className="operations-field">
              <label htmlFor="donation-organization">{t('Relief organization')}</label>
              <select id="donation-organization" name="reliefOrganizationId" defaultValue="" required disabled={!organizations.data?.length}>
                <option value="" disabled>{t('Choose an organization')}</option>
                {organizations.data?.map((row) => <option key={row.id} value={row.id}>{row.name} · {placeLabel(row.district)}</option>)}
              </select>
            </div>
            <label>{t('Donor name')}<input name="donorName" required maxLength={150} /></label>
            <div className="operations-field">
              <label htmlFor="donation-campaign">{t('Campaign (optional)')}</label>
              <select id="donation-campaign" name="campaignId" defaultValue="">
                <option value="">{t('General contribution')}</option>
                {campaigns.data?.filter((row) => row.status === 'Active').map((row) => (
                  <option key={row.id} value={row.id}>{row.name}</option>
                ))}
              </select>
            </div>
            <div className="operations-field">
              <label htmlFor="donation-kind">{t('Contribution type')}</label>
              <select id="donation-kind" name="kind"><option value="Material">{t('Material')}</option><option value="Monetary">{t('Monetary')}</option></select>
            </div>
            <label>{t('Amount or quantity')}<input name="quantity" type="number" min="0.01" step="0.01" required /></label>
            <label>{t('Currency or unit')}<input name="unit" required maxLength={30} placeholder={t('LKR or boxes')} /></label>
            <label>{t('Description')}<input name="description" required maxLength={200} /></label>
            {canFund && <CaseSelect cases={cases} filter={reviewed} required={false} label={t('Related assistance request')} />}
          </div>
          <button className="primary-button" disabled={mutation.busy || !organizations.data?.length}>{t('Submit donation for review')}</button>
        </form>
      </RecordsPanel>

      <RecordsPanel title={canFund ? 'Donation history and review queue' : 'Your donation history'}>
        <RequestFeedback data={canFund ? allDonations : mine}
          empty={canFund ? 'No donations have been recorded.' : 'You have not submitted any donation records.'} />
        {visibleDonations?.length > 0 && (
          <ul className="operations-list">
            {visibleDonations.map((row) => (
              <li className="operations-row" key={row.id}>
                <strong>{row.donorName} · {row.quantity} {row.unit} · {t(row.kind)} · {t(row.status)}</strong>
                <p>{row.organizationName} · {row.description}</p>
                {row.campaign && <p>Campaign: {row.campaign}</p>}
                {row.emergencyRequestId && <p>Request #{row.emergencyRequestId}</p>}
                {row.flaggedForReview && <p className="operations-detail">Possible duplicate: {row.flagReason}</p>}
                {row.reviewNote && <p className="operations-detail">{t('Review note: {note}', { note: row.reviewNote })}</p>}
                {row.kind === 'Material' && <p className="operations-detail">
                  {t('Collected {collected} {unit} · Distributed {distributed} {unit}', { collected: row.collectedQuantity, distributed: row.distributedQuantity, unit: row.unit })}
                </p>}
                {isAdmin && row.status === 'PendingReview' && (
                  <form className="operations-form" onSubmit={(event) => reviewDonation(event, row.id)}>
                    <label>{t('Administrator review note')}<input name="note" required minLength={5} maxLength={500} /></label>
                    <div className="operations-actions">
                      <button className="small-button" type="submit" name="action" value="Approve" disabled={mutation.busy}>{t('Approve')}</button>
                      <button className="small-button" type="submit" name="action" value="Reject" disabled={mutation.busy}>{t('Reject')}</button>
                    </div>
                  </form>
                )}
                {canFund && row.kind === 'Monetary' && row.status === 'Approved' && (
                  <form className="operations-form" onSubmit={(event) => recordReceipt(event, row.id)}>
                    <label>{t('Receipt confirmation note')}<input name="note" required minLength={3} maxLength={500} /></label>
                    <button className="small-button" disabled={mutation.busy}>{t('Record manual receipt')}</button>
                  </form>
                )}
                {canFund && row.kind === 'Material' && distributable(row) && (
                  <>
                    <form className="operations-form" onSubmit={(event) => recordCollection(event, row.id)}>
                      <h3>{t('Record a supply collection')}</h3>
                      <div className="operations-fields">
                        <label>{t('Quantity')}<input name="quantity" type="number" min="0.01" max={row.quantity - row.collectedQuantity} step="0.01" required /></label>
                        <label>{t('Collection note')}<input name="note" required maxLength={500} /></label>
                      </div>
                      <button className="small-button" disabled={mutation.busy || row.collectedQuantity >= row.quantity}>{t('Record collection')}</button>
                    </form>
                    <form className="operations-form" onSubmit={(event) => recordDistribution(event, row.id)}>
                      <h3>{t('Record distribution from collected stock')}</h3>
                      <div className="operations-fields">
                        <label>{t('Quantity')}<input name="quantity" type="number" min="0.01"
                          max={row.collectedQuantity - row.distributedQuantity} step="0.01" required /></label>
                        <CaseSelect cases={cases} filter={(item) => ['Approved', 'InProgress'].includes(item.status)} />
                        <label>{t('Distribution note')}<input name="note" required maxLength={500} /></label>
                      </div>
                      <button className="small-button" disabled={mutation.busy || row.distributedQuantity >= row.collectedQuantity}>{t('Record distribution')}</button>
                    </form>
                  </>
                )}
              </li>
            ))}
          </ul>
        )}
        {canFund && !isAdmin && <p className="operations-detail">{t('Donation approvals and rejections require an administrator.')}</p>}
      </RecordsPanel>

      <RecordsPanel title={canFund ? 'Financial expenditure ledger' : 'Approved expenditure transparency'}
        description={t('Entries are transparent bookkeeping records. Recording or approving an entry does not initiate a payment.')}>
        <RequestFeedback data={expenditures}
          empty={canFund ? 'No expenditures are recorded.' : 'No approved expenditures are available.'} />
        {expenditures.data?.length > 0 && (
          <ul className="operations-list">
            {expenditures.data.map((row) => (
              <li className="operations-row" key={row.id}>
                <strong>{row.amount} {row.currency} · {t(row.status)}</strong>
                <p>{row.description}{row.campaignId && ` · Campaign #${row.campaignId}`}{row.emergencyRequestId && ` · Request #${row.emergencyRequestId}`}</p>
                {row.reviewNote && <p className="operations-detail">{t('Review note: {note}', { note: row.reviewNote })}</p>}
                {isAdmin && row.status === 'PendingApproval' && (
                  <form className="operations-form" onSubmit={(event) => reviewExpenditure(event, row.id)}>
                    <label>{t('Administrator review note')}<input name="note" required minLength={5} maxLength={500} /></label>
                    <div className="operations-actions">
                      <button className="small-button" type="submit" name="action" value="Approve" disabled={mutation.busy}>{t('Approve')}</button>
                      <button className="small-button" type="submit" name="action" value="Reject" disabled={mutation.busy}>{t('Reject')}</button>
                    </div>
                  </form>
                )}
              </li>
            ))}
          </ul>
        )}
        {canFund && (
          <form className="operations-form" onSubmit={saveExpenditure}>
            <h3>{t('Record an expenditure for review')}</h3>
            <div className="operations-fields">
              <label>{t('Amount')}<input name="amount" type="number" min="0.01" step="0.01" required /></label>
              <label>{t('Currency')}<input name="currency" required maxLength={3} minLength={3} pattern="[A-Z]{3}" defaultValue="LKR" /></label>
              <label>{t('Description')}<input name="description" required maxLength={500} /></label>
              <div className="operations-field">
                <label htmlFor="expenditure-campaign">{t('Campaign (optional)')}</label>
                <select id="expenditure-campaign" name="campaignId" defaultValue="">
                  <option value="">{t('No campaign')}</option>
                  {campaigns.data?.map((row) => <option key={row.id} value={row.id}>{row.name}</option>)}
                </select>
              </div>
              <CaseSelect cases={cases} filter={reviewed} required={false} label={t('Related assistance request')} />
            </div>
            <button className="primary-button" disabled={mutation.busy}>{t('Submit expenditure for approval')}</button>
          </form>
        )}
        {canFund && !isAdmin && <p className="operations-detail">{t('Only an administrator can approve or reject expenditure entries.')}</p>}
      </RecordsPanel>

      {access.fundingAudit && (
        <RecordsPanel title={t('Administrative audit history')}>
          <RequestFeedback data={audit} empty={t('No donation workflow events are recorded.')} />
          {audit.data?.length > 0 && (
            <ul className="operations-list">
              {audit.data.map((row) => (
                <li className="operations-row" key={row.id}>
                  <strong>{t(row.entityType)} #{row.entityId} · {t(row.action)}</strong>
                  {row.note && <p>{row.note}</p>}
                  <p className="operations-detail">{t('{time} · Actor {actor}', { time: colomboDateTime().format(new Date(row.occurredAt)), actor: row.actorId })}</p>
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
