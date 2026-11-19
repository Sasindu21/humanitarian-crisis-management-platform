const roleContent = {
  Admin: {
    heading: 'Oversee humanitarian operations',
    description: 'Review reported incidents and monitor assistance and inventory across the workspace.',
    shortcuts: ['requests', 'triage', 'allocations', 'inventory'],
  },
  Coordinator: {
    heading: 'Coordinate the response',
    description: 'Review incoming reports and assistance requests, then check available inventory.',
    shortcuts: ['requests', 'triage', 'allocations', 'inventory'],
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

export default function OperationsDashboard({ role, pages, onNavigate, onCreate, stats, reportStatus, children }) {
  const content = roleContent[role]
  const isStaff = role === 'Admin' || role === 'Coordinator'

  return (
    <div className="dashboard">
      <section className="welcome-card">
        <div className="welcome-content">
          <h2>{content.heading}</h2>
          <p>{content.description}</p>
          <button type="button" className="welcome-button" onClick={isStaff ? onCreate : () => onNavigate('requests')}>
            {isStaff ? 'Submit a crisis report' : 'Request assistance'} <span aria-hidden="true">↗</span>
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

      {isStaff && children}
    </div>
  )
}
