import { useState } from 'react'
import { MutationFeedback, RecordsPanel } from './OperationsControls.jsx'
import { useOperationsData, useOperationsMutation } from './useOperationsData.js'
import { placeName, t } from './i18n.js'

const queryPath = (path, values) => {
  const query = new URLSearchParams(Object.entries(values).filter(([, value]) => value))
  return `${path}?${query}`
}

function DivisionFields({ row, parentName, parentId, parentLabel, tamilOptional = false }) {
  return (
    <div className="operations-fields">
      <label>{parentLabel}
        <select name={parentName} required defaultValue={row?.[parentId] ?? ''}>
          <option value="">{t('Choose {parent}', { parent: t(parentLabel).toLowerCase() })}</option>
          {row?.parentOptions?.map((option) => (
            <option key={option.id} value={option.id}>{placeName(option)}</option>
          ))}
        </select>
      </label>
      <label>{t('Official division code')}<input name="code" required maxLength={20} defaultValue={row?.code} /></label>
      <label>{t('English name')}<input name="nameEnglish" required maxLength={150} defaultValue={row?.nameEnglish} /></label>
      <label lang="si">සිංහල නම<input lang="si" name="nameSinhala" required maxLength={150} defaultValue={row?.nameSinhala} /></label>
      <label lang="ta">தமிழ் பெயர்<input lang="ta" name="nameTamil" required={!tamilOptional} maxLength={150}
        defaultValue={row?.nameTamil ?? ''} placeholder={tamilOptional ? t('Optional: only from an official Tamil source') : undefined} /></label>
      <label>{t('Official source URL')}<input name="officialSourceUrl" type="url" required maxLength={500}
        placeholder="https://...gov.lk/..." defaultValue={row?.officialSourceUrl} /></label>
    </div>
  )
}

export default function AdministrativeDivisionDirectory({ role }) {
  const isAdmin = role === 'Admin'
  const [provinceId, setProvinceId] = useState('')
  const [districtId, setDistrictId] = useState('')
  const [dsDivisionId, setDsDivisionId] = useState('')
  const [search, setSearch] = useState('')
  const [editingDs, setEditingDs] = useState(null)
  const [editingGn, setEditingGn] = useState(null)
  const provinces = useOperationsData('/api/locations/provinces')
  const districts = useOperationsData(provinceId ? `/api/locations/districts?provinceId=${provinceId}` : null)
  const dsPath = districtId ? queryPath('/api/locations/ds-divisions', { districtId, search: search.trim() }) : null
  const dsDivisions = useOperationsData(dsPath)
  const gnPath = dsDivisionId ? queryPath('/api/locations/gn-divisions', { dsDivisionId, search: search.trim() }) : null
  const gnDivisions = useOperationsData(gnPath)
  const reload = () => {
    provinces.reload()
    districts.reload()
    dsDivisions.reload()
    gnDivisions.reload()
  }
  const mutation = useOperationsMutation(reload)

  function chooseProvince(value) {
    setProvinceId(value)
    setDistrictId('')
    setDsDivisionId('')
    setEditingDs(null)
    setEditingGn(null)
  }

  function chooseDistrict(value) {
    setDistrictId(value)
    setDsDivisionId('')
    setEditingDs(null)
    setEditingGn(null)
  }

  async function submitDivision(event, level) {
    event.preventDefault()
    const form = event.currentTarget
    const payload = Object.fromEntries(new FormData(form))
    for (const key of ['districtId', 'dsDivisionId']) {
      if (payload[key]) payload[key] = Number(payload[key])
    }
    const editing = level === 'ds' ? editingDs : editingGn
    const basePath = `/api/locations/${level}-divisions`
    const saved = await mutation.save(editing ? `${basePath}/${editing.id}` : basePath,
      editing ? 'PUT' : 'POST', payload, 'Administrative division saved in the verification queue.')
    if (saved) {
      if (level === 'ds') setEditingDs(null)
      else setEditingGn(null)
      form.reset()
    }
  }

  async function importOfficialBase() {
    await mutation.save('/api/locations/import-official-baseline', 'POST', {},
      'Missing official province and district records were imported; existing records were not overwritten.')
  }

  async function importDsGnReference() {
    await mutation.save('/api/locations/import-ds-gn-reference', 'POST', {},
      'Missing DS and GN divisions were imported from the Survey Department dataset. Divisions with conflicting Sinhala names need review.')
  }

  async function verifyDivision(level, id) {
    await mutation.save(`/api/locations/${level}-divisions/${id}/verify`, 'PUT', undefined,
      'Division marked verified after administrator review of its official source.')
  }

  return (
    <RecordsPanel title={t('DS and GN division directory')}
      description={t('Only existing records are shown. New records require an HTTPS .gov.lk source and explicit administrator verification. Imported DS and GN divisions come from the Survey Department of Sri Lanka (COD-AB v03, via OCHA HDX, CC BY-IGO).')}>
      <MutationFeedback mutation={mutation} />
      {isAdmin && (
        <div className="operations-actions">
          <button type="button" className="outline-button" disabled={mutation.busy} onClick={importOfficialBase}>
            {t('Import missing official provinces and districts')}
          </button>
          <button type="button" className="outline-button" disabled={mutation.busy} onClick={importDsGnReference}>
            {t('Import DS and GN divisions (Survey Department, COD-AB v03)')}
          </button>
        </div>
      )}
      {!isAdmin && provinces.data?.length === 0 && (
        <p className="operations-detail">{t('The administrative directory has not yet been imported by an administrator.')}</p>
      )}
      <div className="operations-fields">
        <label>{t('Province')}
          <select value={provinceId} onChange={(event) => chooseProvince(event.target.value)}>
            <option value="">{t('Choose a province')}</option>
            {provinces.data?.map((row) => <option key={row.id} value={row.id}>{placeName(row)}</option>)}
          </select>
        </label>
        <label>{t('District')}
          <select value={districtId} onChange={(event) => chooseDistrict(event.target.value)} disabled={!provinceId}>
            <option value="">{t('Choose a district')}</option>
            {districts.data?.map((row) => <option key={row.id} value={row.id}>{placeName(row)}</option>)}
          </select>
        </label>
        <label>{t('Search DS/GN divisions')}
          <input type="search" value={search} onChange={(event) => setSearch(event.target.value)}
            placeholder={t('Name, alternate language or code')} />
        </label>
        <label>{t('DS Division')}
          <select value={dsDivisionId} onChange={(event) => { setDsDivisionId(event.target.value); setEditingGn(null) }}
            disabled={!districtId}>
            <option value="">{t('Choose a DS division')}</option>
            {dsDivisions.data?.map((row) => <option key={row.id} value={row.id}>{placeName(row)} ({row.code})</option>)}
          </select>
        </label>
      </div>
      {districtId && (
        <>
          <h3>{t('DS Divisions')}</h3>
          {dsDivisions.loading && <p role="status">{t('Loading DS divisions…')}</p>}
          {dsDivisions.error && <p role="alert">{dsDivisions.error}</p>}
          {dsDivisions.data?.length === 0 && !dsDivisions.loading && (
            <p className="operations-detail">{t('No DS division records are available for this district. No placeholder records are created.')}</p>
          )}
          {dsDivisions.data?.map((row) => (
            <div className="operations-row" key={row.id}>
              <strong>{row.nameEnglish} ({row.code}) · {t(row.isOfficiallyVerified ? 'Verified' : 'Pending verification')}</strong>
              <p lang="si">{row.nameSinhala}</p>
              <p lang="ta">{row.nameTamil}</p>
              {row.officialSourceUrl && <a href={row.officialSourceUrl} target="_blank" rel="noreferrer">{t('Official source ↗')}</a>}
              {isAdmin && (
                <div className="operations-actions">
                  <button type="button" className="small-button" onClick={() => setEditingDs(row)}>{t('Edit')}</button>
                  {!row.isOfficiallyVerified && <button type="button" className="small-button"
                    disabled={mutation.busy} onClick={() => verifyDivision('ds', row.id)}>{t('Verify source')}</button>}
                </div>
              )}
            </div>
          ))}
          {isAdmin && (
            <form className="operations-form" key={`ds-${editingDs?.id ?? 'new'}`}
              onSubmit={(event) => submitDivision(event, 'ds')}>
              <h4>{t(editingDs ? 'Edit DS division' : 'Add source-cited DS division')}</h4>
              <DivisionFields row={{ ...editingDs, parentOptions: districts.data }}
                parentName="districtId" parentId="districtId" parentLabel="District" />
              <button className="primary-button" disabled={mutation.busy}>
                {t(editingDs ? 'Save changes for re-verification' : 'Submit DS division for verification')}
              </button>
              {editingDs && <button type="button" className="outline-button" onClick={() => setEditingDs(null)}>{t('Cancel edit')}</button>}
            </form>
          )}
        </>
      )}
      {dsDivisionId && (
        <>
          <h3>{t('GN Divisions')}</h3>
          {gnDivisions.loading && <p role="status">{t('Loading GN divisions…')}</p>}
          {gnDivisions.error && <p role="alert">{gnDivisions.error}</p>}
          {gnDivisions.data?.length === 0 && !gnDivisions.loading && (
            <p className="operations-detail">{t('No GN division records are available for this DS division. No placeholder records are created.')}</p>
          )}
          {gnDivisions.data?.map((row) => (
            <div className="operations-row" key={row.id}>
              <strong>{row.nameEnglish} ({row.code}) · {t(row.isOfficiallyVerified ? 'Verified' : 'Pending verification')}</strong>
              {row.nameSinhala ? <p lang="si">{row.nameSinhala}</p> : <p className="operations-detail">{t('Sinhala name not provided by the official source.')}</p>}
              {row.nameTamil ? <p lang="ta">{row.nameTamil}</p> : <p className="operations-detail">{t('No verified official Tamil name; the English name is used.')}</p>}
              {row.officialSourceUrl && <a href={row.officialSourceUrl} target="_blank" rel="noreferrer">{t('Official source ↗')}</a>}
              {isAdmin && (
                <div className="operations-actions">
                  <button type="button" className="small-button" onClick={() => setEditingGn(row)}>{t('Edit')}</button>
                  {!row.isOfficiallyVerified && <button type="button" className="small-button"
                    disabled={mutation.busy} onClick={() => verifyDivision('gn', row.id)}>{t('Verify source')}</button>}
                </div>
              )}
            </div>
          ))}
          {isAdmin && (
            <form className="operations-form" key={`gn-${editingGn?.id ?? 'new'}`}
              onSubmit={(event) => submitDivision(event, 'gn')}>
              <h4>{t(editingGn ? 'Edit GN division' : 'Add source-cited GN division')}</h4>
              <DivisionFields row={{ ...editingGn, parentOptions: dsDivisions.data }}
                parentName="dsDivisionId" parentId="dsDivisionId" parentLabel="DS Division" tamilOptional />
              <button className="primary-button" disabled={mutation.busy}>
                {t(editingGn ? 'Save changes for re-verification' : 'Submit GN division for verification')}
              </button>
              {editingGn && <button type="button" className="outline-button" onClick={() => setEditingGn(null)}>{t('Cancel edit')}</button>}
            </form>
          )}
        </>
      )}
    </RecordsPanel>
  )
}
