import { useId, useState } from 'react'
import { buildAnalyticsPath, operationsAnalyticsToCsv } from './operationsAnalytics.js'
import { useOperationsData } from './useOperationsData.js'
import './OperationsAnalyticsDashboard.css'
import { placeLabel, placeName, t } from './i18n.js'

const numberFormat = new Intl.NumberFormat('en-LK', { maximumFractionDigits: 2 })

function formatNumber(value) {
  return numberFormat.format(Number(value || 0))
}

function localDateValue(date) {
  const year = date.getFullYear()
  const month = String(date.getMonth() + 1).padStart(2, '0')
  const day = String(date.getDate()).padStart(2, '0')
  return `${year}-${month}-${day}`
}

function defaultFilters() {
  const to = new Date()
  const from = new Date(to)
  from.setDate(from.getDate() - 29)
  return { from: localDateValue(from), to: localDateValue(to), provinceId: '', districtId: '', reportStatus: '' }
}

function MetricBars({ title, rows, label, value, valueLabel = 'records', onActivate, selectedLabel }) {
  const maximum = Math.max(1, ...(rows || []).map((row) => Number(row[value]) || 0))
  const titleId = useId()

  return (
    <section className="analytics-panel" aria-labelledby={titleId}>
      <h3 id={titleId}>{title}</h3>
      {!rows?.length ? <p className="analytics-empty">{t('No records for the selected filters.')}</p> : (
        <div className="analytics-bars">
          {rows.map((row, index) => {
            const text = label(row)
            const content = (
              <>
                <span className="analytics-bar-label">{t(text)}</span>
                <span className="analytics-bar-value">{formatNumber(row[value])} {t(valueLabel)}</span>
                <span className="analytics-bar-track" aria-hidden="true">
                  <span style={{ width: `${Math.min(100, Math.max(0, (Number(row[value]) || 0) / maximum * 100))}%` }} />
                </span>
              </>
            )
            const key = `${text}-${index}`
            return onActivate ? (
              <button
                type="button"
                className="analytics-bar-row analytics-bar-button"
                key={key}
                aria-label={t('{label}: {count} {unit}. Filter reports by this status.', { label: t(text), count: formatNumber(row[value]), unit: t(valueLabel) })}
                aria-pressed={selectedLabel === text}
                onClick={() => onActivate(row)}
              >
                {content}
              </button>
            ) : (
              <div className="analytics-bar-row" key={key}>
                {content}
              </div>
            )
          })}
        </div>
      )}
    </section>
  )
}

function MetricTable({ title, columns, rows }) {
  const titleId = useId()
  return (
    <section className="analytics-panel" aria-labelledby={titleId}>
      <h3 id={titleId}>{title}</h3>
      {!rows?.length ? <p className="analytics-empty">{t('No records for the selected filters.')}</p> : (
        <div className="analytics-table-scroll">
          <table className="analytics-table">
            <thead><tr>{columns.map((column) => <th scope="col" key={column.title}>{t(column.title)}</th>)}</tr></thead>
            <tbody>{rows.map((row, index) => (
              <tr key={`${row.id ?? row.name ?? row.district ?? row.resourceType ?? row.kind ?? row.status ?? 'row'}-${index}`}>
                {columns.map((column) => <td key={column.title}>{column.render(row)}</td>)}
              </tr>
            ))}</tbody>
          </table>
        </div>
      )}
    </section>
  )
}

function KpiCards({ data }) {
  const metrics = [
    ['Crisis reports', data.crisisReports],
    ['Critical reports', data.criticalReports],
    ['Pending reports', data.pendingReports],
    ['People affected (reported)', data.affectedPeople],
    ['Emergency requests', data.emergencyRequests],
    ['Open requests', data.openRequests],
    ['Resource types with shortages', data.resourceTypesWithShortages],
    ['Available shelter places', data.availableShelterPlaces],
    ['Volunteers available now', data.volunteersAvailableNow],
    ['Assignments completed', data.completedAssignments],
    ['Flagged donations pending review', data.flaggedDonationsPendingReview],
    ['Pending AI recommendations', data.pendingAiRecommendations],
    ['AI override rate', data.aiOverrideRatePercent, '%'],
    ['Average response time', data.averageResponseHours, ' h'],
  ]

  return (
    <dl className="stat-grid analytics-kpis" aria-label={t('Operational KPI summary')}>
      {metrics.map(([label, value, unit]) => (
        <div className="stat-card" key={label}>
          <dt>{t(label)}</dt>
          <dd><strong>{unit === undefined ? formatNumber(value)
            : value === null || value === undefined ? t('No data') : `${formatNumber(value)}${unit}`}</strong></dd>
        </div>
      ))}
    </dl>
  )
}

function campaignProgress(row) {
  const percent = Number(row.percentComplete)
  return (
    <span className="analytics-progress">
      <span>{formatNumber(row.progress)} / {formatNumber(row.target)} {row.unit} ({formatNumber(percent)}%)</span>
      <span className="analytics-progress-track" aria-hidden="true">
        <span style={{ width: `${Math.min(100, Math.max(0, Number.isFinite(percent) ? percent : 0))}%` }} />
      </span>
    </span>
  )
}

function downloadCsv(data) {
  const csv = operationsAnalyticsToCsv(data)
  const url = URL.createObjectURL(new Blob([`\uFEFF${csv}`], { type: 'text/csv;charset=utf-8' }))
  const link = document.createElement('a')
  link.href = url
  link.download = `rakawarana-operations-analytics-${data.filters.from}-${data.filters.to}.csv`
  document.body.append(link)
  link.click()
  link.remove()
  URL.revokeObjectURL(url)
}

export default function OperationsAnalyticsDashboard() {
  const [draft, setDraft] = useState(defaultFilters)
  const [applied, setApplied] = useState(defaultFilters)
  const [filterError, setFilterError] = useState('')
  const analytics = useOperationsData(buildAnalyticsPath(applied))
  const provinces = useOperationsData('/api/locations/provinces')
  const districts = useOperationsData(draft.provinceId
    ? `/api/locations/districts?provinceId=${encodeURIComponent(draft.provinceId)}`
    : null)
  const reportStatusLabel = applied.reportStatus || 'All'

  function applyFilters(event) {
    event.preventDefault()
    setFilterError('')
    if (draft.from > draft.to) {
      setFilterError('The start date must be on or before the end date.')
      return
    }
    const days = (Date.parse(`${draft.to}T00:00:00Z`) - Date.parse(`${draft.from}T00:00:00Z`)) / 86_400_000
    if (days > 365) {
      setFilterError('Choose a reporting period of 366 days or less.')
      return
    }
    setApplied({ ...draft })
  }

  function updateReportStatus(row) {
    const reportStatus = row.label === 'All' ? '' : row.label
    setDraft((current) => ({ ...current, reportStatus }))
    setApplied((current) => ({ ...current, reportStatus }))
    setFilterError('')
  }

  const data = analytics.data
  const reportStatusRows = data?.reportsByStatus || []
  const reportStatuses = [...new Set([
    'Pending', 'Active', 'Resolved', 'Closed',
    ...reportStatusRows.map((row) => row.label),
  ])]
  const provinceName = placeName(provinces.data?.find((row) => row.id === data?.filters.provinceId))
  const districtName = placeName(districts.data?.find((row) => row.id === data?.filters.districtId))

  return (
    <section className="analytics-dashboard" aria-labelledby="analytics-heading">
      <div className="analytics-heading">
        <div>
          <p className="analytics-eyebrow">{t('Operational intelligence')}</p>
          <h2 id="analytics-heading">{t('Analytics & reporting')}</h2>
          <p>{t('Aggregate operational data from authorized backend records. No donor, citizen or volunteer identities are included.')}</p>
        </div>
        <div className="analytics-actions">
          <button type="button" className="outline-button" onClick={() => data && downloadCsv(data)} disabled={!data || analytics.loading}>
            {t('Export CSV')}
          </button>
          <button type="button" className="outline-button" onClick={() => window.print()} disabled={!data || analytics.loading}>
            {t('Print report')}
          </button>
        </div>
      </div>

      <form className="analytics-filters" onSubmit={applyFilters}>
        <label>{t('From')}
          <input type="date" value={draft.from} required onChange={(event) => setDraft((current) => ({ ...current, from: event.target.value }))} />
        </label>
        <label>{t('To')}
          <input type="date" value={draft.to} required onChange={(event) => setDraft((current) => ({ ...current, to: event.target.value }))} />
        </label>
        <label>{t('Province')}
          <select value={draft.provinceId} onChange={(event) => setDraft((current) => ({ ...current, provinceId: event.target.value, districtId: '' }))} disabled={provinces.loading}>
            <option value="">{t('All provinces')}</option>
            {provinces.data?.map((row) => <option key={row.id} value={row.id}>{placeName(row)}</option>)}
          </select>
        </label>
        <label>{t('District')}
          <select value={draft.districtId} onChange={(event) => setDraft((current) => ({ ...current, districtId: event.target.value }))} disabled={!draft.provinceId || districts.loading}>
            <option value="">{t('All districts')}</option>
            {districts.data?.map((row) => <option key={row.id} value={row.id}>{placeName(row)}</option>)}
          </select>
        </label>
        <label>{t('Crisis report status')}
          <select value={draft.reportStatus} onChange={(event) => setDraft((current) => ({ ...current, reportStatus: event.target.value }))}>
            <option value="">{t('All statuses')}</option>
            {reportStatuses.map((status) => <option value={status} key={status}>{status}</option>)}
          </select>
        </label>
        <button type="submit" className="primary-button" disabled={analytics.loading}>{t('Apply filters')}</button>
      </form>

      {filterError && <p className="analytics-alert" role="alert">{filterError}</p>}
      {provinces.error && <div className="analytics-alert" role="alert">{t('Province filters unavailable: {error}', { error: t(provinces.error) })} <button type="button" onClick={provinces.reload}>{t('Retry')}</button></div>}
      {districts.error && <div className="analytics-alert" role="alert">{t('District filters unavailable: {error}', { error: t(districts.error) })} <button type="button" onClick={districts.reload}>{t('Retry')}</button></div>}
      {analytics.loading && <p className="analytics-state" role="status">{t('Loading analytics…')}</p>}
      {analytics.error && (
        <div className="analytics-alert" role="alert">
          <p>{t('Analytics are unavailable: {error}', { error: t(analytics.error) })}</p>
          <button type="button" className="outline-button" onClick={analytics.reload}>{t('Retry')}</button>
        </div>
      )}
      {!analytics.loading && !analytics.error && data && (
        <>
          <p className="analytics-filter-summary" role="status">
            {t('{from} to {to}', { from: data.filters.from, to: data.filters.to })} · {provinceName || t(data.filters.provinceId ? 'Selected province' : 'All provinces')} · {districtName || t(data.filters.districtId ? 'Selected district' : 'All districts')} · {t('Crisis reports: {status}', { status: data.filters.reportStatus ? t(data.filters.reportStatus) : t('all statuses') })}
          </p>
          <KpiCards data={data.kpis} />
          <div className="analytics-grid">
            <MetricBars title={t('Crisis reports by type')} rows={data.reportsByType} label={(row) => row.label} value="count" />
            <MetricBars title={t('Crisis reports by severity')} rows={data.reportsBySeverity} label={(row) => row.label} value="count" />
            <MetricBars title={t('Crisis reports by status')} rows={reportStatusRows} label={(row) => row.label} value="count" onActivate={updateReportStatus} selectedLabel={reportStatusLabel} />
            <MetricBars title={t('Daily crisis reports')} rows={data.reportsByDate} label={(row) => row.date} value="count" />
            <MetricBars title={t('Assistance requests by status')} rows={data.requestsByStatus} label={(row) => row.label} value="count" />
            <MetricBars title={t('Daily assistance requests')} rows={data.requestsByDate} label={(row) => row.date} value="count" />
            <MetricBars title={t('Volunteer availability')} rows={data.volunteersByAvailability} label={(row) => row.label} value="count" />
            <MetricBars title={t('Volunteer assignments')} rows={data.assignmentsByStatus} label={(row) => row.label} value="count" />
            <MetricBars title={t('AI recommendations by state')} rows={data.recommendationsByState} label={(row) => row.label} value="count" />
            <MetricBars title={t('Human recommendation reviews')} rows={data.recommendationReviewsByAction} label={(row) => row.label} value="count" />
            <MetricTable title={t('Requests by province and district')} rows={data.requestsByDistrict} columns={[
              { title: 'Province', render: (row) => row.province },
              { title: 'District', render: (row) => placeLabel(row.district) },
              { title: 'Requests', render: (row) => formatNumber(row.requests) },
              { title: 'Crisis reports', render: (row) => formatNumber(row.crisisReports) },
            ]} />
            <MetricTable title={t('Inventory and shortages')} rows={data.inventoryByResource} columns={[
              { title: 'Resource', render: (row) => row.resourceType },
              { title: 'Unit', render: (row) => row.unit },
              { title: 'Available', render: (row) => formatNumber(row.availableQuantity) },
              { title: 'Outstanding demand', render: (row) => formatNumber(row.outstandingRequestQuantity) },
              { title: 'Allocated', render: (row) => formatNumber(row.allocatedQuantity) },
              { title: 'Shortage', render: (row) => formatNumber(row.shortageQuantity) },
            ]} />
            <MetricTable title={t('Resource allocations')} rows={data.allocationsByStatus} columns={[
              { title: 'Status', render: (row) => t(row.status) },
              { title: 'Count', render: (row) => formatNumber(row.count) },
              { title: 'Quantity', render: (row) => `${formatNumber(row.quantity)} ${row.unit}` },
            ]} />
            <MetricTable title={t('Shelter capacity by district')} rows={data.sheltersByDistrict} columns={[
              { title: 'District', render: (row) => placeLabel(row.district) },
              { title: 'Shelters', render: (row) => formatNumber(row.shelters) },
              { title: 'Capacity', render: (row) => formatNumber(row.capacity) },
              { title: 'Occupied', render: (row) => formatNumber(row.occupied) },
              { title: 'Available', render: (row) => formatNumber(row.available) },
            ]} />
            <MetricTable title={t('Donation campaign progress')} rows={data.campaignProgress} columns={[
              { title: 'Campaign', render: (row) => row.name },
              { title: 'Kind', render: (row) => t(row.kind) },
              { title: 'Status', render: (row) => t(row.status) },
              { title: 'Progress / target', render: campaignProgress },
            ]} />
            <MetricTable title={t('Donations by kind and status')} rows={data.donationsByKindAndStatus} columns={[
              { title: 'Kind', render: (row) => t(row.kind) },
              { title: 'Status', render: (row) => t(row.status) },
              { title: 'Count', render: (row) => formatNumber(row.count) },
              { title: 'Quantity', render: (row) => `${formatNumber(row.quantity)} ${row.unit}` },
              { title: 'Flagged for review', render: (row) => formatNumber(row.flaggedForReview) },
            ]} />
            <MetricTable title={t('Material donation movements')} rows={data.donationMovements} columns={[
              { title: 'Movement', render: (row) => t(row.kind) },
              { title: 'Count', render: (row) => formatNumber(row.count) },
              { title: 'Quantity', render: (row) => `${formatNumber(row.quantity)} ${row.unit}` },
            ]} />
            <MetricTable title={t('Financial donations received')} rows={data.financialDonationsByCurrency} columns={[
              { title: 'Currency', render: (row) => row.currency },
              { title: 'Count', render: (row) => formatNumber(row.count) },
              { title: 'Received', render: (row) => formatNumber(row.amount) },
            ]} />
            <MetricTable title={t('Expenditure by status')} rows={data.expendituresByStatusAndCurrency} columns={[
              { title: 'Status', render: (row) => t(row.status) },
              { title: 'Currency', render: (row) => row.currency },
              { title: 'Count', render: (row) => formatNumber(row.count) },
              { title: 'Amount', render: (row) => formatNumber(row.amount) },
            ]} />
          </div>
        </>
      )}
    </section>
  )
}
