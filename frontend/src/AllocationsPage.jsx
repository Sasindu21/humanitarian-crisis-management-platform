import { useState } from 'react'
import { CaseSelect, MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { operationRequest, useOperationsData, useOperationsMutation } from './useOperationsData.js'
import { t } from './i18n.js'
import ResourceRecommendations from './ResourceRecommendations.jsx'

const reviewed = (row) => ['Approved', 'InProgress', 'Fulfilled'].includes(row.status)
const nextActions = { Approved: ['Dispatched', 'Cancelled'], Dispatched: ['Delivered'] }
const actionLabels = { Dispatched: 'Mark dispatched', Delivered: 'Mark delivered', Cancelled: 'Cancel reservation' }

// Rebuilt from the numbers so the explanation can be shown in the selected language.
function shortageRationale(row, unit) {
  const values = { priority: t(row.priority), hours: Math.round(row.waitingHours), needed: `${row.remaining - row.proposedQuantity} ${t(unit)}` }
  if (row.proposedQuantity >= row.remaining) return t('{priority} priority, waiting {hours} h: fully covered from remaining stock.', values)
  if (row.proposedQuantity > 0) return t('{priority} priority, waiting {hours} h: partially covered; {needed} still needed.', values)
  return t('{priority} priority, waiting {hours} h: not covered; request partner support or alternatives.', values)
}

function ShortagesPanel() {
  const shortages = useOperationsData('/api/shortages')
  const groups = shortages.data?.groups

  return (
    <RecordsPanel title={t('Shortages and competing requests')}
      description={t('Where open demand exceeds available stock, requests are ranked by priority, then waiting time. The proposed split is advice only; nothing is reserved until you reserve it below.')}>
      <RequestFeedback data={shortages} />
      {groups?.length === 0 && <p role="status">{t('No resource shortages: available stock covers every open request.')}</p>}
      {groups?.map((group) => (
        <div className="table-scroll" key={`${group.requestType}-${group.unit}`}>
          <table className="reports-table">
            <caption>
              {t('{type} · {available} of {demand} {unit} available · shortfall {shortfall} {unit}', { type: t(group.requestType), available: group.available, demand: group.demand, shortfall: group.shortfall, unit: t(group.unit) })}
            </caption>
            <thead><tr><th scope="col">{t('Rank')}</th><th scope="col">{t('Request')}</th><th scope="col">{t('Priority')}</th><th scope="col">{t('Waiting (hours)')}</th><th scope="col">{t('Still needed')}</th><th scope="col">{t('Proposed')}</th><th scope="col">{t('Rationale')}</th></tr></thead>
            <tbody>{group.requests.map((row) => (
              <tr key={row.requestId}>
                <td>{row.rank}</td><td>#{row.requestId} · {row.crisisTitle}</td>
                <td><span className={`pill ${row.priority.toLowerCase()}`}>{t(row.priority)}</span></td>
                <td>{row.waitingHours}</td><td>{row.remaining} {t(group.unit)}</td><td>{row.proposedQuantity} {t(group.unit)}</td>
                <td>{shortageRationale(row, group.unit)}</td>
              </tr>
            ))}</tbody>
          </table>
        </div>
      ))}
      <button type="button" className="outline-button" onClick={shortages.reload} disabled={shortages.loading}>{t('Refresh shortages')}</button>
    </RecordsPanel>
  )
}

const REQUEST_TYPES = ['Food', 'Water', 'Medicine', 'Shelter', 'Rescue', 'Transport', 'Accessibility']

// What-if analysis on a copy of current stock and demand. The server never saves the scenario.
function ShortageSimulationPanel({ stock }) {
  const [result, setResult] = useState(null)
  const [state, setState] = useState({ busy: false, error: '' })
  const codes = [...new Map((stock.data ?? []).map((row) => [row.resourceCode, row])).keys()].filter(Boolean)

  async function simulate(event) {
    event.preventDefault()
    const fields = new FormData(event.currentTarget)
    const code = fields.get('resourceTypeCode')
    const quantity = Number(fields.get('quantity'))
    const body = {
      stockChanges: code ? [{ resourceTypeCode: code, percentChange: Number(fields.get('percentChange')) }] : [],
      additionalDemand: quantity > 0 ? [{
        requestType: fields.get('requestType'), unit: String(fields.get('unit')).trim() || 'units', quantity, priority: fields.get('priority'),
      }] : [],
    }
    setState({ busy: true, error: '' })
    try {
      setResult(await operationRequest('/api/shortages/simulation', { method: 'POST', body }))
      setState({ busy: false, error: '' })
    } catch (error) {
      setState({ busy: false, error: error.message })
    }
  }

  return (
    <RecordsPanel title={t('Shortage scenario simulation')}
      description={t('Test a what-if scenario, such as a stock loss or a surge in demand, against current open requests. Nothing is saved, reserved or sent.')}>
      <form className="operations-form" onSubmit={simulate}>
        <div className="operations-field">
          <label htmlFor="simulation-stock">{t('Resource type to change')}</label>
          <select id="simulation-stock" name="resourceTypeCode" defaultValue="">
            <option value="">{t('No stock change')}</option>
            {codes.map((code) => <option key={code} value={code}>{code}</option>)}
          </select>
        </div>
        <label>{t('Stock change (%)')}<input name="percentChange" type="number" min="-100" max="1000" step="1" defaultValue="-50" /></label>
        <div className="operations-field">
          <label htmlFor="simulation-type">{t('Extra demand type')}</label>
          <select id="simulation-type" name="requestType" defaultValue="Food">
            {REQUEST_TYPES.map((type) => <option key={type} value={type}>{t(type)}</option>)}
          </select>
        </div>
        <label>{t('Extra quantity (0 for none)')}<input name="quantity" type="number" min="0" max="1000000" step="0.01" defaultValue="0" /></label>
        <label>{t('Unit')}<input name="unit" maxLength={30} defaultValue="packs" /></label>
        <div className="operations-field">
          <label htmlFor="simulation-priority">{t('Priority')}</label>
          <select id="simulation-priority" name="priority" defaultValue="High">
            {['Low', 'Medium', 'High', 'Critical'].map((value) => <option key={value} value={value}>{t(value)}</option>)}
          </select>
        </div>
        <button className="primary-button" disabled={state.busy}>{t(state.busy ? 'Simulating…' : 'Run simulation')}</button>
      </form>
      {state.error && <p className="operations-feedback error-alert" role="alert">{t(state.error)}</p>}
      {result && (
        <div role="status">
          <p className="operations-detail">{t('Simulation only. Stock, requests and allocations are unchanged. Hypothetical requests have negative numbers.')}</p>
          <div className="table-scroll">
            <table className="reports-table">
              <caption>{t('Scenario compared with the current position')}</caption>
              <thead><tr><th scope="col">{t('Measure')}</th><th scope="col">{t('Current')}</th><th scope="col">{t('Scenario')}</th></tr></thead>
              <tbody>
                <tr><td>{t('Resource groups in shortage')}</td><td>{result.baseline.shortageGroups}</td><td>{result.simulated.shortageGroups}</td></tr>
                <tr><td>{t('Total shortfall')}</td><td>{result.baseline.totalShortfall}</td><td>{result.simulated.totalShortfall}</td></tr>
                <tr><td>{t('Requests left uncovered')}</td><td>{result.baseline.requestsNotCovered}</td><td>{result.simulated.requestsNotCovered}</td></tr>
              </tbody>
            </table>
          </div>
          {result.groups.map((group) => (
            <div className="table-scroll" key={`sim-${group.requestType}-${group.unit}`}>
              <table className="reports-table">
                <caption>{t('{type} · {available} of {demand} {unit} available · shortfall {shortfall} {unit}', { type: t(group.requestType), available: group.available, demand: group.demand, shortfall: group.shortfall, unit: t(group.unit) })}</caption>
                <thead><tr><th scope="col">{t('Rank')}</th><th scope="col">{t('Request')}</th><th scope="col">{t('Priority')}</th><th scope="col">{t('Proposed')}</th><th scope="col">{t('Rationale')}</th></tr></thead>
                <tbody>{group.requests.map((row) => (
                  <tr key={row.requestId}>
                    <td>{row.rank}</td><td>{row.requestId < 0 ? t('Hypothetical') : `#${row.requestId}`}</td>
                    <td><span className={`pill ${row.priority.toLowerCase()}`}>{t(row.priority)}</span></td>
                    <td>{row.proposedQuantity} {t(group.unit)}</td><td>{shortageRationale(row, group.unit)}</td>
                  </tr>
                ))}</tbody>
              </table>
            </div>
          ))}
        </div>
      )}
    </RecordsPanel>
  )
}

export default function AllocationsPage() {
  const cases = useOperationsData('/api/emergency-requests')
  const stock = useOperationsData('/api/resource-inventories')
  const [selectedId, setSelectedId] = useState(0)
  const [prefill, setPrefill] = useState(null)
  const selected = cases.data?.find((row) => row.id === selectedId)
  const recommendations = useOperationsData(selected && selected.status !== 'Fulfilled'
    ? `/api/resource-allocations/recommendations/${selectedId}` : null)
  const allocations = useOperationsData(selectedId ? `/api/resource-allocations?emergencyRequestId=${selectedId}` : null)
  const mutation = useOperationsMutation(() => {
    allocations.reload()
    cases.reload()
    stock.reload()
  })
  const matching = stock.data?.filter((row) =>
    row.quantityAvailable > 0 && row.unitOfMeasure?.toLowerCase() === selected?.unitOfMeasure.toLowerCase()) ?? []

  function selectCase(event) {
    event.preventDefault()
    setSelectedId(Number(new FormData(event.currentTarget).get('emergencyRequestId')))
    setPrefill(null)
  }

  async function allocate(event) {
    event.preventDefault()
    const form = event.currentTarget
    const fields = new FormData(form)
    const saved = await mutation.save('/api/resource-allocations', 'POST', {
      emergencyRequestId: selectedId, resourceInventoryId: Number(fields.get('resourceInventoryId')),
      quantity: fields.get('quantity'), note: fields.get('note'),
    }, 'Stock reserved for the request.')
    if (saved) {
      form.reset()
      setPrefill(null)
      recommendations.reload()
    }
  }

  return (
    <div className="module-stack">
      <ShortagesPanel />
      <ShortageSimulationPanel stock={stock} />
      <RecordsPanel title={t('Reserve and dispatch resources')} description={t('Choose an approved request. Reserving stock and recording dispatch or delivery are separate coordinator actions.')}>
        <RequestFeedback data={cases} />
        <RequestFeedback data={stock} />
        <MutationFeedback mutation={mutation} />
        {cases.data && (
          <form className="operations-form" onSubmit={selectCase}>
            <CaseSelect cases={cases} filter={reviewed} />
            <button className="outline-button" disabled={!cases.data.some(reviewed)}>{t('Open allocations')}</button>
          </form>
        )}
      </RecordsPanel>
      {selected && (
        <RecordsPanel title={t('Request #{id} · {status}', { id: selected.id, status: t(selected.status) })}
          description={t('Requested {quantity} {unit} for {crisis}.', { quantity: selected.quantityRequested, unit: t(selected.unitOfMeasure), crisis: selected.crisisReportTitle })}>
          <RequestFeedback data={allocations} empty={t('No allocations have been recorded for this request.')} />
          {allocations.data?.length > 0 && (
            <ul className="operations-list">
              {allocations.data.map((row) => (
                <li className="operations-row" key={row.id}>
                  <strong>{t('Allocation #{id}', { id: row.id })} · {t(row.status)}</strong>
                  <p>{row.quantityAllocated} {t(selected.unitOfMeasure)} · {row.storageLocation}</p>
                  {row.approvalNotes && <p className="operations-detail">{row.approvalNotes}</p>}
                  <div className="operations-actions">
                    {nextActions[row.status]?.map((status) => (
                      <button type="button" className="small-button" key={status} disabled={mutation.busy}
                        onClick={() => mutation.save(`/api/resource-allocations/${row.id}/status`, 'PUT',
                          { status }, t('Allocation marked {status}.', { status: t(status).toLowerCase() }))}>{t(actionLabels[status])}</button>
                    ))}
                  </div>
                </li>
              ))}
            </ul>
          )}
          {selected.status !== 'Fulfilled' && (
            <section aria-labelledby="stock-recommendations">
              <h3 id="stock-recommendations">{t('Recommended stock (nearest suitable first)')}</h3>
              <RequestFeedback data={recommendations} />
              {recommendations.data && (
                <ResourceRecommendations resources={recommendations.data.resources} plan={recommendations.data.plan}
                  routing={recommendations.data.routing}
                  onUse={(item) => setPrefill({ id: item.id, quantity: item.suggestedQuantity, at: Date.now() })} />
              )}
            </section>
          )}
          {selected.status !== 'Fulfilled' && (
            <form className="operations-form" onSubmit={allocate} key={prefill?.at ?? 'blank'}>
              <h3>{t('Reserve stock')}</h3>
              <div className="operations-fields">
                <div className="operations-field">
                  <label htmlFor="stock-entry">{t('Stock location')}</label>
                  <select id="stock-entry" name="resourceInventoryId" defaultValue={prefill ? String(prefill.id) : ''} required>
                    <option value="" disabled>{t(matching.length ? 'Choose stock' : 'No stock with this unit')}</option>
                    {matching.map((row) => <option key={row.id} value={row.id}>
                      {row.resourceName} · {row.storageLocation} · {row.quantityAvailable} {row.unitOfMeasure}
                    </option>)}
                  </select>
                </div>
                <label>{t('Quantity')}<input name="quantity" inputMode="decimal" required pattern="[0-9]{1,16}(\.[0-9]{1,2})?" defaultValue={prefill ? String(prefill.quantity) : ''} /></label>
                <label>{t('Note')}<input name="note" maxLength={1000} /></label>
              </div>
              <button className="primary-button" disabled={mutation.busy || !matching.length}>{t('Reserve supplies')}</button>
            </form>
          )}
        </RecordsPanel>
      )}
    </div>
  )
}
