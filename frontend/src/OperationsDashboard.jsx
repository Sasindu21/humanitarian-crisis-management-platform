import { useState } from 'react'
import { RecordsPanel, RequestFeedback } from './OperationsControls.jsx'
import { downloadReport } from './reportsApi.js'
import { useOperationsData } from './useOperationsData.js'
import OperationsAnalyticsDashboard from './OperationsAnalyticsDashboard.jsx'

function OperationsSummary() {
  const summary = useOperationsData('/api/operations-summary')
  return (
    <RecordsPanel title="Current operations">
      <RequestFeedback data={summary} />
      {summary.data && (
        <dl className="stat-grid">
          {[
            ['Open assistance requests', summary.data.openRequests],
            ['Critical open requests', summary.data.criticalOpenRequests],
            ['Overdue requests', summary.data.overdueRequests ?? 0],
            ['Occupied shelter places', summary.data.occupiedShelterPlaces],
            ['Available shelter places', summary.data.availableShelterPlaces],
          ].map(([label, value]) => (
            <div className="stat-card" key={label}>
              <dt>{label}</dt><dd><strong>{value.toLocaleString('en-LK')}</strong></dd>
            </div>
          ))}
        </dl>
      )}
      {summary.data && (
        <p className="operations-detail">
          {summary.data.averageFirstResponseHours == null
            ? 'Average time to first allocation: no allocations recorded yet.'
            : `Average time to first allocation: ${summary.data.averageFirstResponseHours} hours.`}
          {' '}Overdue targets: Critical 6 h, High 24 h, Medium 72 h, Low 7 days.
        </p>
      )}
      <button type="button" className="primary-button" onClick={summary.reload} disabled={summary.loading}>Refresh totals</button>
    </RecordsPanel>
  )
}

function DemandForecast() {
  const forecast = useOperationsData('/api/demand-forecast')
  const rows = forecast.data?.rows

  return (
    <RecordsPanel title="Seven-day demand estimate" description="The estimate carries forward quantities requested during the last seven complete UTC days. It covers new demand and should be reviewed alongside current inventory and commitments.">
      <RequestFeedback data={forecast} />
      {rows?.length === 0 && <p>No eligible requests in the last seven complete days.</p>}
      {rows?.length > 0 && (
        <div className="table-scroll">
          <table className="reports-table">
            <caption>Forecast starting {forecast.data.forecastStart} (UTC)</caption>
            <thead><tr><th scope="col">Request type</th><th scope="col">Recent requests</th><th scope="col">Estimated quantity</th></tr></thead>
            <tbody>{rows.map((row) => (
              <tr key={JSON.stringify([row.requestType, row.unitOfMeasure])}>
                <td>{row.requestType}</td><td>{row.requestCount}</td><td>{row.estimatedQuantity} {row.unitOfMeasure}</td>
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
    access.caseReader && { path: '/api/reports/requests.csv', name: 'humanaid-requests.csv', label: 'Assistance requests (CSV)' },
    { path: '/api/reports/coverage.csv', name: 'humanaid-coverage.csv', label: 'District service coverage (CSV)' },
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
    <RecordsPanel title="Reports" description="Downloads contain no requester names, contact details or free-text descriptions.">
      {status.error && <p className="operations-feedback error-alert" role="alert">{status.error}</p>}
      <div className="operations-actions">
        {reports.map((report) => (
          <button key={report.path} type="button" className="outline-button" disabled={status.busy}
            onClick={() => download(report)}>{report.label}</button>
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

export default function OperationsDashboard({ role, access, pages, onNavigate, onCreate, stats, reportStatus, children }) {
  const content = roleContent[role] ?? roleContent.Viewer
  const isStaff = access.staff
  const canReport = access.cases

  return (
    <div className="dashboard">
      <section className="welcome-card">
        <div className="welcome-content">
          <h2>{content.heading}</h2>
          <p>{content.description}</p>
          <button type="button" className="welcome-button" onClick={canReport ? onCreate : () => onNavigate(isStaff ? content.shortcuts[0] : 'requests')}>
            {canReport ? 'Submit a crisis report' : isStaff ? `Open ${pages[content.shortcuts[0]].title.toLowerCase()}` : 'Request assistance'} <span aria-hidden="true">↗</span>
          </button>
        </div>
      </section>

      {isStaff && (
        <section className="stat-grid" aria-label="Crisis report statistics">
          {[
            ['Reports', stats.total],
            ['Critical reports', stats.critical],
            ['Pending reports', stats.pending],
            ['People affected (reported)', stats.affected.toLocaleString('en-LK')],
          ].map(([label, value]) => (
            <article className="stat-card" key={label}>
              <p>{label}</p>
              <strong>{reportStatus === 'ready' ? value : '—'}</strong>
              {reportStatus !== 'ready' && <span>{reportStatus === 'loading' ? 'Loading reports' : 'Reports unavailable'}</span>}
            </article>
          ))}
        </section>
      )}

      <section className="workspace-shortcuts" aria-labelledby="shortcut-heading">
        <h2 id="shortcut-heading">Quick access</h2>
        <div className="shortcut-grid">
          {content.shortcuts.map((id) => (
            <button className="shortcut-card" type="button" key={id} onClick={() => onNavigate(id)}>
              <span className="shortcut-icon" aria-hidden="true">{pages[id].icon}</span>
              <span>{pages[id].title}</span>
              <span className="shortcut-arrow" aria-hidden="true">↗</span>
            </button>
          ))}
        </div>
      </section>

      {isStaff && <OperationsSummary />}
      {isStaff && <DemandForecast />}
      {isStaff && <ReportDownloads access={access} />}
      {isStaff && <OperationsAnalyticsDashboard />}
      {canReport && children}
    </div>
  )
}
