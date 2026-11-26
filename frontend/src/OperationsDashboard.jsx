import { useState } from 'react'
import { RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { downloadReport } from './reportsApi.js'
import { useOperationsData } from './useOperationsData.js'
import OperationsAnalyticsDashboard from './OperationsAnalyticsDashboard.jsx'
import { placeLabel, t } from './i18n.js'
import { BRAND } from './brand.js'
import LiveNetworkBackground from './LiveNetworkBackground.jsx'
import { CrisisBriefingPanel, SupportAssistantPanel } from './CoordinationPanels.jsx'
import NavIcon from './NavIcon.jsx'

function OperationsSummary() {
  const summary = useOperationsData('/api/operations-summary')
  return (
    <RecordsPanel title={t('Current operations')}>
      <RequestFeedback data={summary} />
      {summary.data && (
        <dl className="stat-grid">
          {[
            ['Open assistance requests', summary.data.openRequests],
            ['Critical open requests', summary.data.criticalOpenRequests],
            ['Overdue requests', summary.data.overdueRequests ?? 0],
            ['Escalated requests', summary.data.escalatedRequests ?? 0],
            ['Occupied shelter places', summary.data.occupiedShelterPlaces],
            ['Available shelter places', summary.data.availableShelterPlaces],
          ].map(([label, value]) => (
            <div className="stat-card" key={label}>
              <dt>{t(label)}</dt><dd><strong>{value.toLocaleString('en-LK')}</strong></dd>
            </div>
          ))}
        </dl>
      )}
      {summary.data && (
        <p className="operations-detail">
          {summary.data.averageFirstResponseHours == null
            ? t('Average time to first allocation: no allocations recorded yet.')
            : t('Average time to first allocation: {hours} hours.', { hours: summary.data.averageFirstResponseHours })}
          {' '}{t('Overdue targets: Critical 6 h, High 24 h, Medium 72 h, Low 7 days.')}
        </p>
      )}
      <button type="button" className="primary-button" onClick={summary.reload} disabled={summary.loading}>{t('Refresh totals')}</button>
    </RecordsPanel>
  )
}

function DemandForecast() {
  const forecast = useOperationsData('/api/demand-forecast')
  const rows = forecast.data?.rows

  return (
    <RecordsPanel title={t('Seven-day demand estimate')} description={t('The estimate carries forward quantities requested during the last seven complete UTC days. It covers new demand and should be reviewed alongside current inventory and commitments.')}>
      <RequestFeedback data={forecast} />
      {rows?.length === 0 && <p>{t('No eligible requests in the last seven complete days.')}</p>}
      {rows?.length > 0 && (
        <div className="table-scroll">
          <table className="reports-table">
            <caption>{t('Forecast starting {date} (UTC)', { date: forecast.data.forecastStart })}</caption>
            <thead><tr><th scope="col">{t('Request type')}</th><th scope="col">{t('Recent requests')}</th><th scope="col">{t('Estimated quantity')}</th></tr></thead>
            <tbody>{rows.map((row) => (
              <tr key={JSON.stringify([row.requestType, row.unitOfMeasure])}>
                <td>{t(row.requestType)}</td><td>{row.requestCount}</td><td>{row.estimatedQuantity} {t(row.unitOfMeasure)}</td>
              </tr>
            ))}</tbody>
          </table>
        </div>
      )}
    </RecordsPanel>
  )
}

function ReportDownloads({ access }) {
  const [status, setStatus] = useState({ busy: false, error: '' })
  const reports = [
    access.caseReader && { path: '/api/reports/requests.csv', name: `${BRAND.fileSlug}-requests.csv`, label: 'Assistance requests (CSV)' },
    { path: '/api/reports/coverage.csv', name: `${BRAND.fileSlug}-coverage.csv`, label: 'District service coverage (CSV)' },
  ].filter(Boolean)

  async function download(report) {
    setStatus({ busy: true, error: '' })
    try {
      await downloadReport(report.path, report.name)
      setStatus({ busy: false, error: '' })
    } catch (error) {
      setStatus({ busy: false, error: error.message })
    }
  }

  return (
    <RecordsPanel title={t('Reports')} description={t('Downloads contain no requester names, contact details or free-text descriptions.')}>
      {status.error && <p className="operations-feedback error-alert" role="alert">{status.error}</p>}
      <div className="operations-actions">
        {reports.map((report) => (
          <button key={report.path} type="button" className="outline-button" disabled={status.busy}
            onClick={() => download(report)}>{t(report.label)}</button>
        ))}
      </div>
    </RecordsPanel>
  )
}

const roleContent = {
  Admin: {
    heading: 'Oversee humanitarian operations',
    description: 'Review reported incidents, manage user roles and monitor assistance and inventory across the workspace.',
    shortcuts: ['roles', 'requests', 'triage', 'allocations'],
  },
  Coordinator: {
    heading: 'Coordinate the response',
    description: 'Review incoming reports and assistance requests, then check available inventory.',
    shortcuts: ['requests', 'triage', 'allocations', 'inventory'],
  },
  CaseManager: {
    heading: 'Manage incidents and cases',
    description: 'Verify, prioritise, merge and close assistance requests, and review AI triage recommendations.',
    shortcuts: ['requests', 'triage', 'reports', 'map'],
  },
  LogisticsManager: {
    heading: 'Manage resources and logistics',
    description: 'Track stock, reserve and dispatch resources, and resolve shortages between competing requests.',
    shortcuts: ['inventory', 'allocations', 'requests', 'map'],
  },
  ShelterAdministrator: {
    heading: 'Manage shelters and placements',
    description: 'Maintain shelter capacity and facilities, and place people without exceeding available space.',
    shortcuts: ['shelters', 'requests', 'map', 'alerts'],
  },
  VolunteerCoordinator: {
    heading: 'Coordinate volunteers',
    description: 'Verify volunteers, match skills and availability to approved requests, and track assignments.',
    shortcuts: ['volunteers', 'requests', 'map', 'alerts'],
  },
  FundingOfficer: {
    heading: 'Manage campaigns and donations',
    description: 'Record contributions, track campaigns and expenditure, and publish transparency information.',
    shortcuts: ['organizations', 'requests', 'alerts', 'directory'],
  },
  PartnerOfficer: {
    heading: 'Coordinate partner organisations',
    description: 'Register partner organisations and record the contributions they deliver to the response.',
    shortcuts: ['organizations', 'requests', 'map', 'alerts'],
  },
  Volunteer: {
    heading: 'Support your community',
    description: 'Find local contacts, see how to volunteer and check official weather advisories.',
    shortcuts: ['volunteers', 'directory', 'alerts', 'shelters'],
  },
  Viewer: {
    heading: 'Find help and report an incident',
    description: 'Submit an assistance request, find local disaster contacts or check official weather advisories.',
    shortcuts: ['requests', 'shelters', 'alerts', 'directory'],
  },
}

const SEVERITY_RANK = { Critical: 0, High: 1, Medium: 2, Low: 3 }
const OPEN_STATUSES = new Set(['Pending', 'Active'])

function PriorityIncidents({ reports, onNavigate }) {
  const ranked = [...reports]
    .sort((a, b) => (SEVERITY_RANK[a.severity] ?? 9) - (SEVERITY_RANK[b.severity] ?? 9) ||
      new Date(b.reportedAt) - new Date(a.reportedAt))
    .slice(0, 5)

  return (
    <section className="panel priority-panel" aria-labelledby="priority-heading">
      <div className="panel-header">
        <div>
          <h2 id="priority-heading">{t('Priority incidents')}</h2>
          <p>{t('Open reports, most severe first')}</p>
        </div>
        <button type="button" className="text-button" onClick={() => onNavigate('reports')}>{t('View all')}</button>
      </div>
      {ranked.length === 0 ? <p className="state-message">{t('No open incidents.')}</p> : (
        <ol className="priority-list">
          {ranked.map((report) => (
            <li key={report.id}>
              <div className="priority-title">
                <strong>{report.title}</strong>
                <span className={`pill ${String(report.severity).toLowerCase()}`}>{t(report.severity)}</span>
              </div>
              <p>{[placeLabel(report.districtName) || report.location,
                t('{count} affected', { count: Number(report.affectedPeople || 0).toLocaleString('en-LK') }),
                t(report.status)].filter(Boolean).join(' · ')}</p>
            </li>
          ))}
        </ol>
      )}
    </section>
  )
}

export default function OperationsDashboard({ role, access, pages, onNavigate, onCreate, stats, reports = [], reportStatus, children }) {
  const content = roleContent[role] ?? roleContent.Viewer
  const isStaff = access.staff
  const canReport = access.cases
  const openReports = reports.filter((report) => OPEN_STATUSES.has(report.status))
  const criticalOpen = openReports.filter((report) => report.severity === 'Critical')
  const activeCount = reports.filter((report) => report.status === 'Active').length
  const districtCount = new Set(reports.map((report) => report.districtName).filter(Boolean)).size

  return (
    <div className="dashboard">
      <section className="welcome-card">
        <LiveNetworkBackground density={0.6} />
        <div className="welcome-content">
          <p className="welcome-eyebrow"><span aria-hidden="true" /> {t('Humanitarian operations centre')}</p>
          <h2>{t(content.heading)}</h2>
          <p>{t(content.description)}</p>
          <button type="button" className="welcome-button" onClick={canReport ? onCreate : () => onNavigate(isStaff ? content.shortcuts[0] : 'requests')}>
            {canReport ? t('Submit a crisis report') : isStaff ? t('Open {page}', { page: t(pages[content.shortcuts[0]].title) }) : t('Request assistance')}
          </button>
        </div>
        <div className="welcome-status" aria-label={t('Operational overview')}>
          <div><NavIcon name="pulse" size={22} /><span><strong>{reportStatus === 'ready' ? openReports.length : '—'}</strong>{t('Open incidents')}</span></div>
          <div><NavIcon name="people" size={22} /><span><strong>{reportStatus === 'ready' ? stats.affected.toLocaleString('en-LK') : '—'}</strong>{t('People affected')}</span></div>
          <p><span aria-hidden="true" /> {t('Live information from authorised records')}</p>
        </div>
      </section>

      {isStaff && reportStatus === 'ready' && criticalOpen.length > 0 && (
        <section className="dashboard-alert" role="status" aria-labelledby="critical-alert-heading">
          <span className="dashboard-alert-icon" aria-hidden="true">!</span>
          <div>
            <h2 id="critical-alert-heading">{t('{count} critical incidents need attention', { count: criticalOpen.length })}</h2>
            <p>{criticalOpen.slice(0, 3).map((report) => report.title).join(' · ')}</p>
          </div>
          <button type="button" className="outline-button" onClick={() => onNavigate('reports')}>{t('Review reports')}</button>
        </section>
      )}

      {isStaff && (
        <section className="stat-grid" aria-label={t('Crisis report statistics')}>
          {[
            ['Reports', stats.total, t('{count} active', { count: activeCount }), 'accent'],
            ['Critical reports', stats.critical, t('{count} still open', { count: criticalOpen.length }), 'critical'],
            ['Pending reports', stats.pending, t('Awaiting review'), 'warning'],
            ['People affected (reported)', stats.affected.toLocaleString('en-LK'), t('Across {count} districts', { count: districtCount }), 'info'],
          ].map(([label, value, note, tone]) => (
            <article className={`stat-card tone-${tone}`} key={label}>
              <p>{t(label)}</p>
              <strong>{reportStatus === 'ready' ? value : '—'}</strong>
              <span>{reportStatus === 'ready' ? note : t(reportStatus === 'loading' ? 'Loading reports' : 'Reports unavailable')}</span>
            </article>
          ))}
        </section>
      )}

      {isStaff && reportStatus === 'ready' && (
        <div className="dashboard-columns">
          {canReport && children}
          <PriorityIncidents reports={openReports} onNavigate={onNavigate} />
        </div>
      )}

      <section className="workspace-shortcuts" aria-labelledby="shortcut-heading">
        <h2 id="shortcut-heading">{t('Quick access')}</h2>
        <div className="shortcut-grid">
          {content.shortcuts.map((id) => (
            <button className="shortcut-card" type="button" key={id} onClick={() => onNavigate(id)}>
              <span className="shortcut-icon" aria-hidden="true"><NavIcon name={id} size={20} /></span>
              <span>{t(pages[id].title)}</span>
              <span className="shortcut-arrow" aria-hidden="true"><NavIcon name="chevron" size={16} /></span>
            </button>
          ))}
        </div>
      </section>

      {isStaff && <OperationsSummary />}
      {isStaff && <CrisisBriefingPanel />}
      {isStaff && <DemandForecast />}
      {isStaff && <ReportDownloads access={access} />}
      {isStaff && <OperationsAnalyticsDashboard />}
      {canReport && !(isStaff && reportStatus === 'ready') && children}
      <SupportAssistantPanel onNavigate={onNavigate} />
    </div>
  )
}
