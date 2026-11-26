import { useState } from 'react'
import { CaseSelect, MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'
import { SupplyRequestsPanel } from './CoordinationPanels.jsx'
import SupportPage from './SupportPage.jsx'
import { placeLabel, t } from './i18n.js'

const eligible = (row) => row.requestType === 'Shelter' && ['Approved', 'InProgress'].includes(row.status)

export default function SheltersPage({ canCoordinate, canSeeSupplies = false, canRequestSupplies = false, canPledgeSupplies = false }) {
  const shelters = useOperationsData('/api/shelters')
  const cases = useOperationsData(canCoordinate ? '/api/emergency-requests' : null)
  const [selectedId, setSelectedId] = useState(null)
  const selected = shelters.data?.find((row) => row.id === selectedId)
  const shelterPath = selectedId ? `/api/shelters/${selectedId}` : null
  const placements = useOperationsData(shelterPath ? `${shelterPath}/placements` : null)
  const mutation = useOperationsMutation(() => {
    shelters.reload()
    placements.reload()
  })

  async function saveShelter(event) {
    event.preventDefault()
    const form = event.currentTarget
    const fields = Object.fromEntries(new FormData(form))
    const optionalNumber = (value) => value === '' ? null : Number(value)
    const saved = await mutation.save(shelterPath || '/api/shelters', shelterPath ? 'PUT' : 'POST',
      { ...fields, capacity: Number(fields.capacity), latitude: optionalNumber(fields.latitude),
        longitude: optionalNumber(fields.longitude) }, 'Shelter details saved.')
    if (saved && !shelterPath) form.reset()
  }

  async function place(event) {
    event.preventDefault()
    const form = event.currentTarget
    const fields = new FormData(form)
    await mutation.save(`${shelterPath}/placements`, 'POST', {
      emergencyRequestId: Number(fields.get('emergencyRequestId')),
      people: Number(fields.get('people')),
    }, 'Placement recorded.')
  }

  return (
    <div className="module-stack">
      <RecordsPanel title={t('Shelter directory')} description={t('Capacity and occupancy recorded by coordinators. Contact the district unit to confirm local conditions.')}>
        <RequestFeedback data={shelters} empty={t('No shelters are registered in the workspace.')} />
        <MutationFeedback mutation={mutation} />
        {shelters.data?.length > 0 && (
          <ul className="operations-list">
            {shelters.data.map((row) => (
              <li className="operations-row" key={row.id}>
                <strong>{row.name}</strong>
                <p>{placeLabel(row.district)} · {row.address}</p>
                <p className="operations-detail">{row.accessibility}</p>
                <p>{t('{occupied} occupied · {available} available · {capacity} capacity', { occupied: row.occupied, available: row.capacity - row.occupied, capacity: row.capacity })}</p>
                {canCoordinate && <button className="small-button" type="button" aria-pressed={selectedId === row.id}
                  onClick={() => setSelectedId(row.id)}>Manage {row.name}</button>}
              </li>
            ))}
          </ul>
        )}
        {canCoordinate && Array.isArray(shelters.data) && (
          <form className="operations-form" key={selected?.id ?? 'new'} onSubmit={saveShelter}>
            <h3>{selected ? `Edit ${selected.name}` : 'Register shelter'}</h3>
            <div className="operations-fields">
              <label>{t('Shelter name')}<input name="name" maxLength={150} required defaultValue={selected?.name} /></label>
              <label>{t('District')}<input name="district" maxLength={150} required defaultValue={selected?.district} /></label>
              <label>{t('Address')}<input name="address" maxLength={300} required defaultValue={selected?.address} /></label>
              <label>{t('Accessibility and facilities')}<input name="accessibility" maxLength={250} required defaultValue={selected?.accessibility} /></label>
              <label>{t('Capacity')}<input name="capacity" type="number" min={selected?.occupied || 1} max={100000} required defaultValue={selected?.capacity} /></label>
              <label>{t('Public latitude')}<input name="latitude" type="number" min={5.8} max={10.1} step="any" defaultValue={selected?.latitude} /></label>
              <label>{t('Public longitude')}<input name="longitude" type="number" min={79.4} max={82} step="any" defaultValue={selected?.longitude} /></label>
            </div>
            <div className="operations-actions">
              <button className="primary-button" disabled={mutation.busy}>{t('Save shelter')}</button>
              {selectedId && <button type="button" className="outline-button" onClick={() => setSelectedId(null)}>{t('Register another shelter')}</button>}
            </div>
          </form>
        )}
      </RecordsPanel>
      {canCoordinate && selected && (
        <RecordsPanel title={t('Placements at {name}', { name: selected.name })}>
          <RequestFeedback data={placements} empty={t('No placements have been recorded here.')} />
          <RequestFeedback data={cases} />
          {placements.data?.length > 0 && (
            <ul className="operations-list">
              {placements.data.map((row) => (
                <li className="operations-row" key={row.id}>
                  <strong>{t('Request #{id} · {people} people', { id: row.emergencyRequestId, people: row.people })}</strong>
                  <p>{t(row.releasedAt ? 'Released' : 'Placed')}</p>
                  {!row.releasedAt && <button type="button" className="small-button" disabled={mutation.busy}
                    onClick={() => mutation.save(`${shelterPath}/placements/${row.id}/release`, 'PUT', undefined, 'Placement released.')}>
                    {t('Release placement')}
                  </button>}
                </li>
              ))}
            </ul>
          )}
          <form className="operations-form" onSubmit={place}>
            <h3>{t('Place a group')}</h3>
            <div className="operations-fields">
              <CaseSelect cases={cases} filter={eligible} />
              <label>{t('People')}<input type="number" name="people" required min={1} max={selected.capacity - selected.occupied} /></label>
            </div>
            <button className="primary-button" disabled={mutation.busy || selected.capacity <= selected.occupied ||
              !cases.data?.some(eligible)}>{t('Record placement')}</button>
          </form>
        </RecordsPanel>
      )}
      {canSeeSupplies && <SupplyRequestsPanel canRequest={canRequestSupplies} canPledge={canPledgeSupplies}
        shelters={Array.isArray(shelters.data) ? shelters.data : []} />}
      <SupportPage page="shelters" showAvailability={Boolean(shelters.error)} />
    </div>
  )
}
