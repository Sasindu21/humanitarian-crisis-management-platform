import { useState } from 'react'
import { CaseSelect, MutationFeedback, RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'

const reviewed = (row) => ['Approved', 'InProgress', 'Fulfilled'].includes(row.status)
const nextActions = { Approved: ['Dispatched', 'Cancelled'], Dispatched: ['Delivered'] }
const actionLabels = { Dispatched: 'Mark dispatched', Delivered: 'Mark delivered', Cancelled: 'Cancel reservation' }

function ShortagesPanel() {
  const shortages = useOperationsData('/api/shortages')
  const groups = shortages.data?.groups

  return (
    <RecordsPanel title="Shortages and competing requests"
      description="Where open demand exceeds available stock, requests are ranked by priority, then waiting time. The proposed split is advice only; nothing is reserved until you reserve it below.">
      <RequestFeedback data={shortages} />
      {groups?.length === 0 && <p role="status">No resource shortages: available stock covers every open request.</p>}
      {groups?.map((group) => (
        <div className="table-scroll" key={`${group.requestType}-${group.unit}`}>
          <table className="reports-table">
            <caption>
              {group.requestType} · {group.available} of {group.demand} {group.unit} available · shortfall {group.shortfall} {group.unit}
            </caption>
            <thead><tr><th scope="col">Rank</th><th scope="col">Request</th><th scope="col">Priority</th><th scope="col">Waiting (hours)</th><th scope="col">Still needed</th><th scope="col">Proposed</th><th scope="col">Rationale</th></tr></thead>
            <tbody>{group.requests.map((row) => (
              <tr key={row.requestId}>
                <td>{row.rank}</td><td>#{row.requestId} · {row.crisisTitle}</td>
                <td><span className={`pill ${row.priority.toLowerCase()}`}>{row.priority}</span></td>
                <td>{row.waitingHours}</td><td>{row.remaining} {group.unit}</td><td>{row.proposedQuantity} {group.unit}</td>
                <td>{row.rationale}</td>
              </tr>
            ))}</tbody>
          </table>
        </div>
      ))}
      <button type="button" className="outline-button" onClick={shortages.reload} disabled={shortages.loading}>Refresh shortages</button>
    </RecordsPanel>
  )
}

export default function AllocationsPage() {
  const cases = useOperationsData('/api/emergency-requests')
  const stock = useOperationsData('/api/resource-inventories')
  const [selectedId, setSelectedId] = useState(0)
  const selected = cases.data?.find((row) => row.id === selectedId)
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
  }

  async function allocate(event) {
    event.preventDefault()
    const form = event.currentTarget
    const fields = new FormData(form)
    const saved = await mutation.save('/api/resource-allocations', 'POST', {
      emergencyRequestId: selectedId, resourceInventoryId: Number(fields.get('resourceInventoryId')),
      quantity: fields.get('quantity'), note: fields.get('note'),
    }, 'Stock reserved for the request.')
    if (saved) form.reset()
  }

  return (
    <div className="module-stack">
      <ShortagesPanel />
      <RecordsPanel title="Reserve and dispatch resources" description="Choose an approved request. Reserving stock and recording dispatch or delivery are separate coordinator actions.">
        <RequestFeedback data={cases} />
        <RequestFeedback data={stock} />
        <MutationFeedback mutation={mutation} />
        {cases.data && (
          <form className="operations-form" onSubmit={selectCase}>
            <CaseSelect cases={cases} filter={reviewed} />
            <button className="outline-button" disabled={!cases.data.some(reviewed)}>Open allocations</button>
          </form>
        )}
      </RecordsPanel>
      {selected && (
        <RecordsPanel title={`Request #${selected.id} · ${selected.status}`}
          description={`Requested ${selected.quantityRequested} ${selected.unitOfMeasure} for ${selected.crisisReportTitle}.`}>
          <RequestFeedback data={allocations} empty="No allocations have been recorded for this request." />
          {allocations.data?.length > 0 && (
            <ul className="operations-list">
              {allocations.data.map((row) => (
                <li className="operations-row" key={row.id}>
                  <strong>Allocation #{row.id} · {row.status}</strong>
                  <p>{row.quantityAllocated} {selected.unitOfMeasure} · {row.storageLocation}</p>
                  {row.approvalNotes && <p className="operations-detail">{row.approvalNotes}</p>}
                  <div className="operations-actions">
                    {nextActions[row.status]?.map((status) => (
                      <button type="button" className="small-button" key={status} disabled={mutation.busy}
                        onClick={() => mutation.save(`/api/resource-allocations/${row.id}/status`, 'PUT',
                          { status }, `Allocation marked ${status.toLowerCase()}.`)}>{actionLabels[status]}</button>
                    ))}
                  </div>
                </li>
              ))}
            </ul>
          )}
          {selected.status !== 'Fulfilled' && (
            <form className="operations-form" onSubmit={allocate}>
              <h3>Reserve stock</h3>
              <div className="operations-fields">
                <div className="operations-field">
                  <label htmlFor="stock-entry">Stock location</label>
                  <select id="stock-entry" name="resourceInventoryId" defaultValue="" required>
                    <option value="" disabled>{matching.length ? 'Choose stock' : 'No stock with this unit'}</option>
                    {matching.map((row) => <option key={row.id} value={row.id}>
                      {row.resourceName} · {row.storageLocation} · {row.quantityAvailable} {row.unitOfMeasure}
                    </option>)}
                  </select>
                </div>
                <label>Quantity<input name="quantity" inputMode="decimal" required pattern="[0-9]{1,16}(\.[0-9]{1,2})?" /></label>
                <label>Note<input name="note" maxLength={1000} /></label>
              </div>
              <button className="primary-button" disabled={mutation.busy || !matching.length}>Reserve supplies</button>
            </form>
          )}
        </RecordsPanel>
      )}
    </div>
  )
}
