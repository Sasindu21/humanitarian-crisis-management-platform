import { useEffect, useRef, useState } from 'react'
import { deleteInventory, listInventories, listResourceTypes, saveInventory } from './inventoryApi.js'
import { MutationFeedback, RecordsPanel } from './OperationsControls.jsx'
import { useOperationsMutation } from './useOperationsData.js'
import { formatSqlDate } from './sqlDate.js'
import './InventoryPage.css'
import { t } from './i18n.js'

const blankInventory = {
  resourceTypeId: '',
  quantityAvailable: '',
  storageLocation: '',
  gnDivisionId: '',
  latitude: '',
  longitude: '',
  isPublicLocation: false,
}

const quantityFormat = new Intl.NumberFormat('en-LK', { maximumFractionDigits: 2 })

function ResourceTypeForm({ onSaved }) {
  const mutation = useOperationsMutation(onSaved)

  async function save(event) {
    event.preventDefault()
    const form = event.currentTarget
    const fields = Object.fromEntries(new FormData(form))
    if (await mutation.save('/api/resource-types', 'POST', { ...fields, isActive: true }, 'Resource type registered.')) {
      form.reset()
    }
  }

  return (
    <RecordsPanel title={t('Register a resource type')} description={t('Use the same unit on requests and stock entries that will be matched.')}>
      <MutationFeedback mutation={mutation} />
      <form className="operations-form" onSubmit={save}>
        <div className="operations-fields">
          <label>{t('Resource code')}<input name="code" required maxLength={30} /></label>
          <label>{t('English name')}<input name="nameEnglish" required maxLength={150} /></label>
          <label lang="si">සිංහල නම<input lang="si" name="nameSinhala" required maxLength={150} /></label>
          <label lang="ta">தமிழ் பெயர்<input lang="ta" name="nameTamil" required maxLength={150} /></label>
          <label>{t('Unit of measure')}<input name="unitOfMeasure" required maxLength={30} placeholder={t('litres')} /></label>
        </div>
        <button className="primary-button" disabled={mutation.busy}>{t('Register resource type')}</button>
      </form>
    </RecordsPanel>
  )
}

export default function InventoryPage({ canEdit = false }) {
  const [inventories, setInventories] = useState([])
  const [resourceTypes, setResourceTypes] = useState([])
  const [loading, setLoading] = useState(true)
  const [loadError, setLoadError] = useState('')
  const [typesError, setTypesError] = useState('')
  const [refreshKey, setRefreshKey] = useState(0)
  const [search, setSearch] = useState('')
  const [form, setForm] = useState(null)
  const [deleteTarget, setDeleteTarget] = useState(null)
  const [submitting, setSubmitting] = useState(false)
  const [actionError, setActionError] = useState('')
  const [notice, setNotice] = useState('')
  const editorTitle = useRef(null)
  const deleteTitle = useRef(null)
  const editingId = form?.id
  const deletingId = deleteTarget?.id

  useEffect(() => {
    if (editingId !== undefined) editorTitle.current?.focus()
  }, [editingId])

  useEffect(() => {
    if (deletingId !== undefined) deleteTitle.current?.focus()
  }, [deletingId])

  useEffect(() => {
    const controller = new AbortController()

    async function load() {
      const [inventoryResult, typesResult] = await Promise.allSettled([
        listInventories(controller.signal),
        canEdit ? listResourceTypes(controller.signal) : Promise.resolve([]),
      ])
      if (controller.signal.aborted) return

      setInventories(inventoryResult.status === 'fulfilled' ? inventoryResult.value : [])
      setLoadError(inventoryResult.status === 'rejected' ? inventoryResult.reason.message : '')
      setResourceTypes(typesResult.status === 'fulfilled' ? typesResult.value : [])
      setTypesError(typesResult.status === 'rejected' ? typesResult.reason.message : '')
      setLoading(false)
    }

    void load()
    return () => controller.abort()
  }, [canEdit, refreshKey])

  function refresh() {
    setLoading(true)
    setLoadError('')
    setTypesError('')
    setRefreshKey((key) => key + 1)
  }

  function openForm(inventory) {
    setNotice('')
    setActionError('')
    setDeleteTarget(null)
    setForm(inventory ? {
      id: inventory.id,
      resourceTypeId: String(inventory.resourceTypeId),
      quantityAvailable: String(inventory.quantityAvailable),
      storageLocation: inventory.storageLocation,
      lastUpdatedAt: inventory.lastUpdatedAt,
      gnDivisionId: inventory.gnDivisionId == null ? '' : String(inventory.gnDivisionId),
      latitude: inventory.latitude == null ? '' : String(inventory.latitude),
      longitude: inventory.longitude == null ? '' : String(inventory.longitude),
      isPublicLocation: Boolean(inventory.isPublicLocation),
    } : { id: null, ...blankInventory })
  }

  function changeField(event) {
    const { name, value, type, checked } = event.target
    setForm((current) => ({ ...current, [name]: type === 'checkbox' ? checked : value }))
  }

  function selectForDeletion(inventory) {
    setNotice('')
    setActionError('')
    setForm(null)
    setDeleteTarget(inventory)
  }

  async function handleSave(event) {
    event.preventDefault()
    if (!canEdit || submitting || loading || !form || !hasActiveType) return
    setSubmitting(true)
    setActionError('')
    try {
      await saveInventory(form, form.id)
      setNotice(form.id === null ? 'Inventory added.' : 'Inventory updated.')
      setForm(null)
      refresh()
    } catch (error) {
      setActionError(error.message)
    } finally {
      setSubmitting(false)
    }
  }

  async function handleDelete() {
    if (!canEdit || submitting || loading || !deleteTarget) return
    setSubmitting(true)
    setActionError('')
    try {
      await deleteInventory(deleteTarget.id)
      setNotice('Inventory deleted.')
      setDeleteTarget(null)
      refresh()
    } catch (error) {
      setActionError(error.message)
    } finally {
      setSubmitting(false)
    }
  }

  const query = search.trim().toLowerCase()
  const visibleInventories = inventories.filter((inventory) => [
    inventory.resourceName, inventory.resourceCode, inventory.storageLocation, inventory.gnDivisionId,
  ].some((value) => String(value ?? '').toLowerCase().includes(query)))
  const hasActiveType = resourceTypes.some((type) => String(type.id) === form?.resourceTypeId)

  return (
    <div className="module-stack">
    <section className="panel inventory-panel" aria-labelledby="inventory-title" aria-busy={loading}>
      <div className="panel-header">
        <div>
          <h2 id="inventory-title">{t('Resource inventory')}</h2>
          <p>{t('Check available stock and storage locations.')}</p>
        </div>
        <div className="inventory-actions">
          <button type="button" className="outline-button" onClick={refresh} disabled={loading || submitting}>{t('Refresh')}</button>
          {canEdit && (
            <button type="button" className="primary-button" disabled={loading || submitting || !!loadError || !resourceTypes.length} onClick={() => openForm()}>
              {t('Add inventory')}
            </button>
          )}
        </div>
      </div>

      {loadError && <p className="inventory-feedback inventory-error" role="alert">{loadError}</p>}
      {typesError && <p className="inventory-feedback inventory-error" role="alert">{typesError}</p>}
      {canEdit && !loading && !typesError && !loadError && resourceTypes.length === 0 && (
        <p className="inventory-feedback">{t('An active resource type is required to add or edit inventory.')}</p>
      )}
      {notice && <p className="inventory-feedback" role="status">{notice}</p>}

      {canEdit && form && (
        <form className="inventory-form" onSubmit={handleSave}>
          <h3 ref={editorTitle} tabIndex={-1}>{t(form.id === null ? 'Add stock' : 'Edit stock')}</h3>
          {actionError && <p className="inventory-error" role="alert">{actionError}</p>}
          <div className="inventory-fields">
            <label>
              {t('Resource type')}
              <select required name="resourceTypeId" value={form.resourceTypeId} onChange={changeField} disabled={submitting}>
                <option value="">{t('Choose an active resource type')}</option>
                {form.resourceTypeId && !hasActiveType && <option value={form.resourceTypeId} disabled>{t('Current resource type is unavailable')}</option>}
                {resourceTypes.map((type) => <option key={type.id} value={type.id}>{type.nameEnglish} ({type.unitOfMeasure})</option>)}
              </select>
            </label>
            <label>
              {t('Quantity available')}
              <input required name="quantityAvailable" inputMode="decimal" value={form.quantityAvailable} onChange={changeField} disabled={submitting} />
            </label>
            <label>
              {t('Storage location')}
              <input required name="storageLocation" maxLength={200} value={form.storageLocation} onChange={changeField} disabled={submitting} />
            </label>
            <label>
              {t('GN division ID (optional)')}
              <input type="number" name="gnDivisionId" min="1" max="2147483647" step="1" value={form.gnDivisionId} onChange={changeField} disabled={submitting} />
            </label>
            <label>
              {t('Public latitude')}
              <input type="number" name="latitude" min="5.8" max="10.1" step="any"
                value={form.latitude} onChange={changeField} disabled={submitting} />
            </label>
            <label>
              {t('Public longitude')}
              <input type="number" name="longitude" min="79.4" max="82" step="any"
                value={form.longitude} onChange={changeField} disabled={submitting} />
            </label>
            <label className="inventory-public-location">
              <input type="checkbox" name="isPublicLocation" checked={form.isPublicLocation}
                onChange={changeField} disabled={submitting || !form.latitude || !form.longitude} />
              {t('Show this location as a public collection point')}
            </label>
          </div>
          <div className="inventory-actions">
            <button type="submit" className="primary-button" disabled={submitting || loading || !hasActiveType}>{t(submitting ? 'Saving…' : 'Save inventory')}</button>
            <button type="button" className="outline-button" disabled={submitting} onClick={() => setForm(null)}>{t('Cancel')}</button>
          </div>
        </form>
      )}

      {canEdit && deleteTarget && (
        <section className="inventory-form" aria-labelledby="delete-inventory-title">
          <h3 id="delete-inventory-title" ref={deleteTitle} tabIndex={-1}>{t('Delete inventory?')}</h3>
          <p>{t('{resource} at {location} will be removed.', { resource: deleteTarget.resourceName, location: deleteTarget.storageLocation })}</p>
          {actionError && <p className="inventory-error" role="alert">{actionError}</p>}
          <div className="inventory-actions">
            <button type="button" className="outline-button" disabled={submitting} onClick={() => setDeleteTarget(null)}>{t('Cancel')}</button>
            <button type="button" className="outline-button inventory-danger" disabled={submitting || loading} onClick={handleDelete}>
              {t(submitting ? 'Deleting…' : 'Delete inventory')}
            </button>
          </div>
        </section>
      )}

      {!loadError && (
        <div className="inventory-filter">
          <label>
            {t('Search inventory')}
            <input type="search" value={search} onChange={(event) => setSearch(event.target.value)} placeholder={t('Resource, code or location')} />
          </label>
        </div>
      )}

      {loading && <p className="state-message" role="status">{t('Loading resource inventory…')}</p>}
      {!loading && !loadError && visibleInventories.length === 0 && (
        <div className="empty-state"><h3>{t(query ? 'No matching inventory' : 'No inventory recorded')}</h3></div>
      )}
      {!loading && !loadError && visibleInventories.length > 0 && (
        <div className="table-scroll">
          <table className="reports-table" aria-label={t('Resource inventory')}>
            <thead><tr>
              <th scope="col">{t('Resource')}</th>
              <th scope="col">{t('Available')}</th>
              <th scope="col">{t('Storage location')}</th>
              <th scope="col">{t('Last updated')}</th>
              {canEdit && <th scope="col">{t('Actions')}</th>}
            </tr></thead>
            <tbody>
              {visibleInventories.map((inventory) => (
                <tr key={inventory.id}>
                  <td><strong className="report-title">{inventory.resourceName}</strong><div className="report-meta">{inventory.resourceCode}</div></td>
                  <td>{quantityFormat.format(inventory.quantityAvailable)} {inventory.unitOfMeasure}</td>
                  <td>
                    {inventory.storageLocation}
                    {inventory.isPublicLocation && <div className="report-meta">{t('Public collection point')}</div>}
                    {inventory.latitude != null && inventory.longitude != null
                      && <div className="report-meta">{t('Coordinates recorded')}</div>}
                    {inventory.gnDivisionId != null && <div className="report-meta">GN division #{inventory.gnDivisionId}</div>}
                  </td>
                    <td>{formatSqlDate(inventory.lastUpdatedAt)}</td>
                  {canEdit && (
                    <td>
                      <div className="inventory-actions inventory-row-actions">
                        <button type="button" className="outline-button" aria-label={t('Edit {resource} at {location}', { resource: inventory.resourceName, location: inventory.storageLocation })} disabled={submitting || !resourceTypes.length} onClick={() => openForm(inventory)}>{t('Edit')}</button>
                        <button type="button" className="outline-button inventory-danger" aria-label={t('Delete {resource} at {location}', { resource: inventory.resourceName, location: inventory.storageLocation })} disabled={submitting} onClick={() => selectForDeletion(inventory)}>{t('Delete')}</button>
                      </div>
                    </td>
                  )}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
    {canEdit && !typesError && <ResourceTypeForm onSaved={refresh} />}
    </div>
  )
}
