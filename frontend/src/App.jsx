
import { useCallback, useEffect, useMemo, useState } from 'react'
import './App.css'
import { authenticatedFetch } from './authApi.js'
import RequestsPage from './RequestsPage.jsx'

const API_URL = '/api/crisis-reports'

const emptyForm = {
  title: '',
  description: '',
  location: '',
  crisisType: 'Flood',
  severity: 'Medium',
  affectedPeople: 0,
}

const crisisTypes = [
  'Flood', 'Landslide', 'Earthquake', 'Fire',
  'Cyclone', 'Drought', 'Other',
]

function formatDate(value) {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime())
    ? '—'
    : date.toLocaleString('en-LK', {
        dateStyle: 'medium',
        timeStyle: 'short',
      })
}

async function getApiError(response) {
  const body = await response.json().catch(() => null)
  return body?.message || body?.title ||
    `Request failed with status ${response.status}`
}

function ReportTable({ reports, onEdit, onDelete, deletingId }) {
  if (reports.length === 0) {
    return (
      <div className="empty-state">
        <div className="empty-icon">◇</div>
        <h3>No crisis reports found</h3>
        <p>New reports will appear here when they are submitted.</p>
      </div>
    )
  }

  return (
    <div className="table-scroll">
      <table className="reports-table">
        <thead>
          <tr>
            <th>Report</th>
            <th>Location</th>
            <th>Severity</th>
            <th>Status</th>
            <th>Affected</th>
            <th>Actions</th>
          </tr>
        </thead>
        <tbody>
          {reports.map((report) => (
            <tr key={report.id}>
              <td>
                <div className="report-title">{report.title}</div>
                <div className="report-meta">
                  #{report.id} · {report.crisisType}
                </div>
                <div className="report-meta">
                  {formatDate(report.reportedAt)}
                </div>
              </td>
              <td>{report.location}</td>
              <td>
                <span className={`pill ${String(report.severity).toLowerCase()}`}>
                  {report.severity}
                </span>
              </td>
              <td>
                <span className="status-pill">
                  {report.status}
                </span>
              </td>
              <td>{Number(report.affectedPeople || 0).toLocaleString()}</td>
              <td>
                <div className="table-actions">
                  <button
                    type="button"
                    className="small-button"
                    onClick={() => onEdit(report)}
                  >
                    Edit
                  </button>
                  <button
                    type="button"
                    className="small-button danger-button"
                    disabled={deletingId === report.id}
                    onClick={() => onDelete(report)}
                  >
                    {deletingId === report.id ? 'Deleting...' : 'Delete'}
                  </button>
                </div>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

function App({ user, onLogout }) {
  const [page, setPage] = useState('dashboard')
  const [reports, setReports] = useState([])
  const [loading, setLoading] = useState(true)
  const [apiError, setApiError] = useState('')
  const [notice, setNotice] = useState('')
  const [search, setSearch] = useState('')
  const [severityFilter, setSeverityFilter] = useState('All')
  const [form, setForm] = useState({ ...emptyForm })
  const [editingId, setEditingId] = useState(null)
  const [saving, setSaving] = useState(false)
  const [deletingId, setDeletingId] = useState(null)

  const loadReports = useCallback(async () => {
    setLoading(true)
    setApiError('')

    try {
      const response = await authenticatedFetch(API_URL)

      if (!response.ok) {
        throw new Error(await getApiError(response))
      }

      const data = await response.json()

      if (!Array.isArray(data)) {
        throw new Error('Unexpected API response format.')
      }

      setReports(data)
    } catch (error) {
      setApiError(error.message || 'Unable to connect to the backend.')
    } finally {
      setLoading(false)
    }
  }, [])


useEffect(() => {
  let cancelled = false

  async function fetchInitialReports() {
    try {
      const response = await authenticatedFetch(API_URL)

      if (!response.ok) {
        throw new Error(await getApiError(response))
      }

      const data = await response.json()

      if (!Array.isArray(data)) {
        throw new Error('Unexpected API response format.')
      }

      if (!cancelled) {
        setReports(data)
        setApiError('')
      }
    } catch (error) {
      if (!cancelled) {
        setApiError(
          error.message || 'Unable to connect to the backend.'
        )
      }
    } finally {
      if (!cancelled) {
        setLoading(false)
      }
    }
  }

  fetchInitialReports()

  return () => {
    cancelled = true
  }
}, [])

  const filteredReports = useMemo(() => {
    const term = search.trim().toLowerCase()

    return reports.filter((report) => {
      const fields = [
        report.title,
        report.location,
        report.crisisType,
        report.description,
      ]

      const matchesSearch = fields.some((value) =>
        String(value || '').toLowerCase().includes(term)
      )

      const matchesSeverity =
        severityFilter === 'All' ||
        report.severity === severityFilter

      return matchesSearch && matchesSeverity
    })
  }, [reports, search, severityFilter])

  const stats = {
    total: reports.length,
    critical: reports.filter((r) => r.severity === 'Critical').length,
    pending: reports.filter((r) => r.status === 'Pending').length,
    affected: reports.reduce(
      (sum, report) => sum + Number(report.affectedPeople || 0),
      0
    ),
  }

  function openCreate() {
    setEditingId(null)
    setForm({ ...emptyForm })
    setNotice('')
    setPage('form')
  }

  function openEdit(report) {
    setEditingId(report.id)
    setForm({
      title: report.title,
      description: report.description,
      location: report.location,
      crisisType: report.crisisType,
      severity: report.severity,
      affectedPeople: report.affectedPeople,
    })
    setNotice('')
    setPage('form')
  }

  function updateField(event) {
    const { name, value } = event.target
    setForm((current) => ({
      ...current,
      [name]: value,
    }))
  }

  async function saveReport(event) {
    event.preventDefault()
    setNotice('')

    const payload = {
      title: form.title.trim(),
      description: form.description.trim(),
      location: form.location.trim(),
      crisisType: form.crisisType,
      severity: form.severity,
      affectedPeople: Number(form.affectedPeople),
    }

    if (
      !Number.isInteger(payload.affectedPeople) ||
      payload.affectedPeople < 0
    ) {
      setNotice('Affected people must be a non-negative whole number.')
      return
    }

    setSaving(true)

    try {
      const isEditing = editingId !== null
      const response = await authenticatedFetch(
        isEditing ? `${API_URL}/${editingId}` : API_URL,
        {
          method: isEditing ? 'PUT' : 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(payload),
        }
      )

      if (!response.ok) {
        throw new Error(await getApiError(response))
      }

      await loadReports()
      setEditingId(null)
      setForm({ ...emptyForm })
      setPage('reports')
      setNotice(
        isEditing
          ? 'Crisis report updated successfully.'
          : 'Crisis report submitted successfully.'
      )
    } catch (error) {
      setNotice(error.message || 'Unable to save report.')
    } finally {
      setSaving(false)
    }
  }

  async function deleteReport(report) {
    const confirmed = window.confirm(
      `Delete report #${report.id}: "${report.title}"?`
    )

    if (!confirmed) return

    setDeletingId(report.id)
    setNotice('')

    try {
      const response = await authenticatedFetch(`${API_URL}/${report.id}`, {
        method: 'DELETE',
      })

      if (!response.ok) {
        throw new Error(await getApiError(response))
      }

      await loadReports()
      setNotice(`Report #${report.id} deleted successfully.`)
    } catch (error) {
      setNotice(error.message || 'Unable to delete report.')
    } finally {
      setDeletingId(null)
    }
  }

  const recentReports = [...reports]
    .sort((a, b) => new Date(b.reportedAt) - new Date(a.reportedAt))
    .slice(0, 5)

  return (
    <div className="app-shell">
      <aside className="sidebar">
        <div className="brand">
          <div className="brand-mark">H</div>
          <div>
            <strong>HUMANAID</strong>
            <small>Crisis Management</small>
          </div>
        </div>

        <p className="nav-label">WORKSPACE</p>
        <div className="signed-in-user" aria-label="Signed in user"><strong>{user?.fullName || user?.email || 'User'}</strong><small>{Array.isArray(user?.roles) ? user.roles.join(' · ') : 'Viewer'}</small></div>

        <nav aria-label="Main navigation" className="navigation">
          <button
            className={`nav-link ${page === 'dashboard' ? 'active' : ''}`}
            onClick={() => setPage('dashboard')}
          >
            <span>▦</span> Dashboard
          </button>

          <button
            className={`nav-link ${page === 'reports' ? 'active' : ''}`}
            onClick={() => setPage('reports')}
          >
            <span>☷</span> Crisis Reports
          </button>

          <button
            className={`nav-link ${page === 'requests' ? 'active' : ''}`}
            onClick={() => setPage('requests')}
          >
            <span>✚</span> Assistance Requests
          </button>

          <button
            className={`nav-link ${page === 'form' ? 'active' : ''}`}
            onClick={openCreate}
          >
            <span>＋</span> New Report
          </button>
        </nav>

        <div className="sidebar-bottom">
          <span className="online-dot" />
          <div>
            <strong>Operations Portal</strong>
            <small>Development environment</small>
          </div>
        </div>
      </aside>

      <div className="main-area">
        <header className="topbar">
          <div>
            <span className="eyebrow">HUMANITARIAN OPERATIONS</span>
            <h1>
              {page === 'dashboard'
                ? 'Overview Dashboard'
                : page === 'reports'
                  ? 'Crisis Reports'
                  : page === 'requests'
                    ? 'Assistance Requests'
                    : editingId !== null
                    ? 'Edit Crisis Report'
                    : 'Submit Crisis Report'}
            </h1>
          </div>

          <div className="header-actions">
            <button type="button" className="outline-button" onClick={onLogout}>Log out</button>
            <button
              type="button"
              className="outline-button"
              onClick={loadReports}
              disabled={loading}
            >
              ↻ Refresh
            </button>
            <button
              type="button"
              className="primary-button"
              onClick={openCreate}
            >
              + New Report
            </button>
          </div>
        </header>

        <main className="content">
          {apiError && (
            <div className="alert error-alert" role="alert">
              <strong>Backend connection issue</strong>
              <p>{apiError}</p>
              <p>Check whether the ASP.NET Core API is running.</p>
              <button onClick={loadReports}>Retry Connection</button>
            </div>
          )}

          {notice && (
            <div className="alert" role="status">
              {notice}
              <button onClick={() => setNotice('')}>Dismiss</button>
            </div>
          )}

          {page === 'dashboard' && (
            <>
              <section className="welcome-card">
                <div>
                  <span className="welcome-label">OPERATIONS OVERVIEW</span>
                  <h2>Humanitarian response, organized.</h2>
                  <p>
                    Monitor reported crises, assess severity and manage
                    incident information in one workspace.
                  </p>
                  <button
                    className="welcome-button"
                    onClick={openCreate}
                  >
                    Submit a Crisis Report →
                  </button>
                </div>
                <div className="welcome-art" aria-hidden="true">
                  ◈
                </div>
              </section>

              <section className="stat-grid" aria-label="Crisis statistics">
                {[
                  { label: 'Total Reports', value: stats.total, symbol: '▤' },
                  { label: 'Critical Incidents', value: stats.critical, symbol: '!' },
                  { label: 'Pending Reports', value: stats.pending, symbol: '◷' },
                  {
                    label: 'People Affected',
                    value: stats.affected.toLocaleString(),
                    symbol: '◎',
                  },
                ].map((stat) => (
                  <article className="stat-card" key={stat.label}>
                    <div className="stat-icon">{stat.symbol}</div>
                    <p>{stat.label}</p>
                    <strong>{loading ? '...' : stat.value}</strong>
                    <span>Live report data</span>
                  </article>
                ))}
              </section>

              <section className="panel">
                <div className="panel-header">
                  <div>
                    <h2>Recent Crisis Reports</h2>
                    <p>Latest reported incidents</p>
                  </div>
                  <button
                    className="text-button"
                    onClick={() => setPage('reports')}
                  >
                    View all reports →
                  </button>
                </div>
                {loading ? (
                  <div className="state-message">Loading reports...</div>
                ) : (
                  <ReportTable
                    reports={recentReports}
                    onEdit={openEdit}
                    onDelete={deleteReport}
                    deletingId={deletingId}
                  />
                )}
              </section>
            </>
          )}

          {page === 'reports' && (
            <section className="panel">
              <div className="panel-header">
                <div>
                  <h2>All Crisis Reports</h2>
                  <p>Search, review and manage submitted incidents.</p>
                </div>
                <span className="count-chip">
                  {filteredReports.length} reports
                </span>
              </div>

              <div className="filters">
                <input
                  type="search"
                  placeholder="Search reports, locations or crisis types..."
                  value={search}
                  onChange={(event) => setSearch(event.target.value)}
                  aria-label="Search crisis reports"
                />
                <select
                  value={severityFilter}
                  onChange={(event) => setSeverityFilter(event.target.value)}
                  aria-label="Filter by severity"
                >
                  <option value="All">All Severities</option>
                  <option value="Low">Low</option>
                  <option value="Medium">Medium</option>
                  <option value="High">High</option>
                  <option value="Critical">Critical</option>
                </select>
              </div>

              {loading ? (
                <div className="state-message">Loading reports...</div>
              ) : (
                <ReportTable
                  reports={filteredReports}
                  onEdit={openEdit}
                  onDelete={deleteReport}
                  deletingId={deletingId}
                />
              )}
            </section>
          )}

          {page === 'requests' && <RequestsPage crisisReports={reports} />}

          {page === 'form' && (
            <section className="panel form-panel">
              <div className="panel-header">
                <div>
                  <h2>
                    {editingId !== null
                      ? `Update Report #${editingId}`
                      : 'New Incident Report'}
                  </h2>
                  <p>
                    Provide accurate information to help coordinate
                    humanitarian response activities.
                  </p>
                </div>
              </div>

              <form onSubmit={saveReport} className="report-form">
                <div className="form-field">
                  <label htmlFor="title">Report Title *</label>
                  <input
                    id="title"
                    name="title"
                    value={form.title}
                    onChange={updateField}
                    maxLength={150}
                    required
                    placeholder="Enter incident title"
                  />
                </div>

                <div className="form-field">
                  <label htmlFor="description">Description *</label>
                  <textarea
                    id="description"
                    name="description"
                    value={form.description}
                    onChange={updateField}
                    maxLength={2000}
                    required
                    rows={5}
                    placeholder="Describe the incident and its impact"
                  />
                </div>

                <div className="form-grid">
                  <div className="form-field">
                    <label htmlFor="location">Location *</label>
                    <input
                      id="location"
                      name="location"
                      value={form.location}
                      onChange={updateField}
                      maxLength={200}
                      required
                      placeholder="City or affected area"
                    />
                  </div>

                  <div className="form-field">
                    <label htmlFor="crisisType">Crisis Type *</label>
                    <select
                      id="crisisType"
                      name="crisisType"
                      value={form.crisisType}
                      onChange={updateField}
                      required
                    >
                      {crisisTypes.map((type) => (
                        <option key={type} value={type}>{type}</option>
                      ))}
                    </select>
                  </div>

                  <div className="form-field">
                    <label htmlFor="severity">Severity Level *</label>
                    <select
                      id="severity"
                      name="severity"
                      value={form.severity}
                      onChange={updateField}
                      required
                    >
                      <option value="Low">Low</option>
                      <option value="Medium">Medium</option>
                      <option value="High">High</option>
                      <option value="Critical">Critical</option>
                    </select>
                  </div>

                  <div className="form-field">
                    <label htmlFor="affectedPeople">
                      Number of People Affected
                    </label>
                    <input
                      id="affectedPeople"
                      name="affectedPeople"
                      type="number"
                      min="0"
                      max="2147483647"
                      step="1"
                      value={form.affectedPeople}
                      onChange={updateField}
                      required
                    />
                  </div>
                </div>

                <div className="form-actions">
                  <button
                    type="button"
                    className="outline-button"
                    onClick={() => setPage('reports')}
                  >
                    Cancel
                  </button>
                  <button
                    type="submit"
                    className="primary-button"
                    disabled={saving}
                  >
                    {saving
                      ? 'Saving...'
                      : editingId !== null
                        ? 'Save Changes'
                        : 'Submit Report'}
                  </button>
                </div>
              </form>
            </section>
          )}
        </main>

        <footer className="footer">
          HUMANAID · Humanitarian Crisis Management Platform
          <span>Development Prototype</span>
        </footer>
      </div>
    </div>
  )
}

export default App

