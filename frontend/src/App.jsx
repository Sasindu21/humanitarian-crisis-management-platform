
import { lazy, Suspense, useCallback, useEffect, useMemo, useRef, useState } from 'react'
import './App.css'
import './OperationsTheme.css'
import { authenticatedFetch } from './authApi.js'
import { formatSqlDate } from './sqlDate.js'
import { getWorkspaceAccess } from './workspaceAccess.js'
import AnnouncementsPanel from './AnnouncementsPanel.jsx'
import OperationsDashboard from './OperationsDashboard.jsx'
import NotificationsPanel from './NotificationsPanel.jsx'
import { colomboDateTime, LANGUAGES, placeLabel, placeName, t, useI18n } from './i18n.js'
import { BRAND } from './brand.js'
import BrandMark from './BrandMark.jsx'
import NavIcon from './NavIcon.jsx'

const API_URL = '/api/crisis-reports'
// Each workspace page loads on first use so the initial download stays small.
const LocationPage = lazy(() => import('./LocationPage.jsx'))
const RequestsPage = lazy(() => import('./RequestsPage.jsx'))
const InventoryPage = lazy(() => import('./InventoryPage.jsx'))
const ProfilePage = lazy(() => import('./ProfilePage.jsx'))
const AlertsPage = lazy(() => import('./AlertsPage.jsx'))
const AiReviewPage = lazy(() => import('./AiReviewPage.jsx'))
const SheltersPage = lazy(() => import('./SheltersPage.jsx'))
const VolunteersPage = lazy(() => import('./VolunteersPage.jsx'))
const OrganizationsPage = lazy(() => import('./OrganizationsPage.jsx'))
const TriagePage = lazy(() => import('./TriagePage.jsx'))
const AllocationsPage = lazy(() => import('./AllocationsPage.jsx'))
const StaffRolesPage = lazy(() => import('./StaffRolesPage.jsx'))

const pages = {
  dashboard: { title: 'Dashboard', icon: '▦', group: 'overview' },
  reports: { title: 'Crisis reports', icon: '☷', group: 'operations' },
  requests: { title: 'Assistance requests', icon: '✚', group: 'operations' },
  inventory: { title: 'Resource inventory', icon: '▤', group: 'operations', requires: 'logistics' },
  shelters: { title: 'Shelters', icon: '⌂', group: 'operations' },
  volunteers: { title: 'Volunteers', icon: '♧', group: 'operations' },
  organizations: { title: 'Organizations & donations', icon: '◇', group: 'operations' },
  directory: { title: 'Location directory', icon: '≡', group: 'operations' },
  map: { title: 'Sri Lanka map', icon: '◎', group: 'overview' },
  alerts: { title: 'Alerts', icon: '△', group: 'overview' },
  profile: { title: 'My profile', icon: '☺', group: 'account' },
  triage: { title: 'AI triage review', icon: '◈', group: 'intelligence', requires: 'cases' },
  allocations: { title: 'Resource allocations', icon: '▥', group: 'intelligence', requires: 'logistics' },
  roles: { title: 'User roles', icon: '⌑', group: 'account', requires: 'admin' },
  ai: { title: 'AI training demo', icon: '◇', group: 'intelligence', requires: 'cases', demoOnly: true },
}

const navGroups = [
  ['overview', 'Overview'],
  ['operations', 'Operations'],
  ['intelligence', 'Intelligence'],
  ['account', 'Account'],
]

const emptyForm = {
  title: '',
  description: '',
  location: '',
  crisisType: 'Flood',
  severity: 'Medium',
  affectedPeople: 0,
  provinceId: '',
  districtId: '',
}

const crisisTypes = [
  'Flood', 'Landslide', 'Earthquake', 'Fire', 'Cyclone', 'Severe storm',
  'Drought', 'Disease outbreak', 'Mass displacement', 'Other',
]
const crisisStatuses = ['Pending', 'Active', 'Contained', 'Closed']

const areaLabel = (report) => [report.districtName, report.provinceName].filter(Boolean).map((name) => placeLabel(name)).join(', ')

async function getApiError(response) {
  const body = await response.json().catch(() => null)
  const validation = Object.values(body?.errors || {}).flat().join(' ')
  if (validation) return validation
  return body?.message || body?.title ||
    `Request failed with status ${response.status}`
}

async function fetchReportList(signal) {
  const response = await authenticatedFetch(API_URL, { signal })
  if (!response.ok) throw new Error(await getApiError(response))
  const data = await response.json()
  if (!Array.isArray(data)) throw new Error('Unexpected crisis report response.')
  return data
}

function ReportTable({ reports, canManage, onEdit, onDelete, deletingId, onStatus }) {
  if (reports.length === 0) {
    return (
      <div className="empty-state">
        <div className="empty-icon">◇</div>
        <h3>{t('No crisis reports found')}</h3>
        <p>{t('New reports will appear here when they are submitted.')}</p>
      </div>
    )
  }

  return (
    <div className="table-scroll">
      <table className="reports-table">
        <thead>
          <tr>
            <th>{t('Report')}</th>
            <th>{t('Location')}</th>
            <th>{t('Operational area')}</th>
            <th>{t('Severity')}</th>
            <th>{t('Status')}</th>
            <th>{t('Affected')}</th>
            {canManage && <th>{t('Actions')}</th>}
          </tr>
        </thead>
        <tbody>
          {reports.map((report) => (
            <tr key={report.id}>
              <td>
                <div className="report-title">{report.title}</div>
                <div className="report-meta">
                  #{report.id} · {t(report.crisisType)}
                </div>
                <div className="report-meta">
                  {formatSqlDate(report.reportedAt)}
                </div>
              </td>
              <td>{report.location || (canManage ? '—' : t('Details restricted'))}</td>
              <td>{areaLabel(report) || '—'}</td>
              <td>
                <span className={`pill ${String(report.severity).toLowerCase()}`}>
                  {t(report.severity)}
                </span>
              </td>
              <td>
                {canManage && onStatus ? (
                  <select aria-label={t('Status of report #{id}', { id: report.id })} value={report.status}
                    onChange={(event) => onStatus(report, event.target.value)}>
                    {crisisStatuses.map((value) => <option key={value} value={value}>{t(value)}</option>)}
                  </select>
                ) : (
                  <span className="status-pill">
                    {t(report.status)}
                  </span>
                )}
              </td>
              <td>{Number(report.affectedPeople || 0).toLocaleString()}</td>
              {canManage && <td>
                <div className="table-actions">
                  <button
                    type="button"
                    className="small-button"
                    onClick={() => onEdit(report)}
                  >
                    {t('Edit')}
                  </button>
                  <button
                    type="button"
                    className="small-button danger-button"
                    disabled={deletingId === report.id}
                    onClick={() => onDelete(report)}
                  >
                    {t(deletingId === report.id ? 'Deleting...' : 'Delete')}
                  </button>
                </div>
              </td>}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

function App({ user, onLogout }) {
  const { role, label: roleLabel, canCoordinate, title, access } = getWorkspaceAccess(user?.roles)
  // Subscribing to the language re-renders the whole workspace when it changes.
  const { language, setLanguage } = useI18n()
  const showDemo = import.meta.env.DEV && import.meta.env.VITE_HUMANAID_TRIAGE_DEMO === 'true'
  const [page, setPage] = useState('dashboard')
  const [menuOpen, setMenuOpen] = useState(false)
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
  const [districts, setDistricts] = useState([])
  const reportRequest = useRef(null)
  const heading = useRef(null)

  const loadReports = useCallback((controller) => {
    reportRequest.current?.abort()
    reportRequest.current = controller

    return fetchReportList(controller.signal).then(
      (data) => {
        if (controller.signal.aborted) return
        setReports(data)
        setApiError('')
        setLoading(false)
      },
      (error) => {
        if (controller.signal.aborted) return
        setApiError(error.message || 'Unable to connect to the backend.')
        setLoading(false)
      },
    )
  }, [])

  function refreshReports() {
    setLoading(true)
    setApiError('')
    return loadReports(new AbortController())
  }

  useEffect(() => {
    void loadReports(new AbortController())
    return () => reportRequest.current?.abort()
  }, [loadReports])

  useEffect(() => {
    heading.current?.focus()
  }, [page])

  // Districts for the operational-area selector, loaded once when the form is first opened.
  useEffect(() => {
    if (page !== 'form' || districts.length) return
    const controller = new AbortController()
    authenticatedFetch('/api/locations/districts', { signal: controller.signal })
      .then((response) => (response.ok ? response.json() : []))
      .then((rows) => { if (Array.isArray(rows)) setDistricts(rows) })
      .catch(() => {})
    return () => controller.abort()
  }, [page, districts.length])

  const provinces = useMemo(() => [...new Map(districts.map((row) => [row.provinceId, row.provinceName])).entries()]
    .sort((a, b) => a[1].localeCompare(b[1])), [districts])

  function navigate(nextPage) {
    setMenuOpen(false)
    setPage(nextPage)
    if (page === nextPage) heading.current?.focus()
  }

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
    if (!canCoordinate) return
    setEditingId(report.id)
    setForm({
      title: report.title,
      description: report.description,
      location: report.location,
      crisisType: report.crisisType,
      severity: report.severity,
      affectedPeople: report.affectedPeople,
      provinceId: report.provinceId ? String(report.provinceId) : '',
      districtId: report.districtId ? String(report.districtId) : '',
    })
    setNotice('')
    setPage('form')
  }

  function updateField(event) {
    const { name, value } = event.target
    setForm((current) => ({
      ...current,
      [name]: value,
      // Changing the province clears a district that belongs to another province.
      ...(name === 'provinceId' ? { districtId: '' } : {}),
    }))
  }

  async function changeStatus(report, status) {
    if (!canCoordinate || status === report.status) return
    if (status === 'Closed' && !window.confirm(t('Close crisis #{id}? New assistance requests will no longer be accepted for it.', { id: report.id }))) return
    setNotice('')
    try {
      const response = await authenticatedFetch(`${API_URL}/${report.id}/status`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ status }),
      })
      if (!response.ok) throw new Error(await getApiError(response))
      await refreshReports()
      setNotice(t('Crisis #{id} is now {status}.', { id: report.id, status: t(status) }))
    } catch (error) {
      setNotice(error.message || 'Unable to change the crisis status.')
    }
  }

  async function saveReport(event) {
    event.preventDefault()
    if (saving || (editingId !== null && !canCoordinate)) return
    setNotice('')

    const payload = {
      title: form.title.trim(),
      description: form.description.trim(),
      location: form.location.trim(),
      crisisType: form.crisisType,
      severity: form.severity,
      affectedPeople: Number(form.affectedPeople),
      provinceId: form.provinceId ? Number(form.provinceId) : null,
      districtId: form.districtId ? Number(form.districtId) : null,
    }

    if (!payload.title || !payload.description || !payload.location) {
      setNotice('Title, description and location are required.')
      return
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

      await refreshReports()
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
    if (!canCoordinate || deletingId !== null) return
    const confirmed = window.confirm(
      t('Delete report #{id}: "{title}"?', { id: report.id, title: report.title })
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

      await refreshReports()
      setNotice(t('Report #{id} deleted successfully.', { id: report.id }))
    } catch (error) {
      setNotice(error.message || 'Unable to delete report.')
    } finally {
      setDeletingId(null)
    }
  }

  const recentReports = [...reports]
    .sort((a, b) => new Date(b.reportedAt) - new Date(a.reportedAt))
    .slice(0, 5)
  const showReportStatus = ['reports', 'form', 'requests'].includes(page) ||
    (page === 'dashboard' && canCoordinate)
  const pageTitle = page === 'dashboard' ? title : page === 'form'
    ? (editingId === null ? 'Submit crisis report' : 'Edit crisis report')
    : pages[page].title

  return (
    <div className="app-shell">
      <a className="skip-link" href="#workspace-content">{t('Skip to content')}</a>
      <aside className="sidebar">
        <div className="brand">
          <BrandMark size={38} />
          <div>
            <strong>{BRAND.name}</strong>
            <small>{t('Crisis coordination')}</small>
          </div>
        </div>

        <button type="button" className="workspace-menu" aria-expanded={menuOpen}
          aria-controls="workspace-navigation" onClick={() => setMenuOpen((open) => !open)}>
          {t(menuOpen ? 'Close menu' : 'Menu')}
        </button>
        <nav id="workspace-navigation" aria-label={t('Main navigation')} className={`navigation${menuOpen ? ' is-open' : ''}`}>
          {navGroups.map(([group, label]) => {
            const items = Object.entries(pages).filter(([, item]) => item.group === group &&
              (!item.requires || access[item.requires]) && (!item.demoOnly || showDemo))
            if (items.length === 0) return null
            return (
              <div className="nav-group" key={group}>
                <p className="nav-group-label">{t(label)}</p>
                {items.map(([id, item]) => {
                  const active = page === id || (page === 'form' && id === 'reports')
                  return (
                    <button key={id} type="button" className={`nav-link ${active ? 'active' : ''}`}
                      aria-current={active ? 'page' : undefined} onClick={() => navigate(id)}>
                      <NavIcon name={id} /> <span className="nav-text">{t(item.title)}</span>
                    </button>
                  )
                })}
              </div>
            )
          })}
        </nav>

        {access.cases && (
          <div className="sidebar-governance">
            <span className="sidebar-governance-icon"><NavIcon name="shield" size={18} /></span>
            <strong>{t('Human decisions first')}</strong>
            <p>{t('AI recommendations always require authorised review.')}</p>
            <button type="button" className="text-button" onClick={() => navigate('triage')}>{t('Open AI triage review')}</button>
          </div>
        )}

        <div className="sidebar-bottom signed-in-user" aria-label={t('Signed in user')}>
          <div className="account-mark" aria-hidden="true">
            {(user?.fullName || user?.email || 'U').charAt(0).toUpperCase()}
          </div>
          <div><strong>{user?.fullName || user?.email || t('User')}</strong><small>{t(roleLabel)}</small></div>
        </div>
      </aside>

      <div className="main-area">
        <header className="topbar">
          <div>
            {page === 'dashboard' && <p className="topbar-date">{colomboDateTime({ dateStyle: 'full' }).format(new Date())}</p>}
            <h1 tabIndex={-1} ref={heading}>{t(pageTitle)}</h1>
          </div>

          <div className="header-actions">
            <span className={`connection-pill ${apiError ? 'offline' : 'online'}`} role="status">
              <span aria-hidden="true" /> {t(apiError ? 'Service unavailable' : 'Operations live')}
            </span>
            {page === 'reports' && <button type="button" className="outline-button"
              onClick={refreshReports} disabled={loading}>{t('Refresh reports')}</button>}
            {(page === 'reports' || (page === 'dashboard' && !canCoordinate)) &&
              <button type="button" className="primary-button" onClick={openCreate}>{t('+ New report')}</button>}
            <div className="language-switcher" role="group" aria-label={t('Language')}>
              {Object.entries(LANGUAGES).map(([code, name]) => (
                <button key={code} type="button" lang={code} aria-pressed={language === code}
                  onClick={() => setLanguage(code)}>{name}</button>
              ))}
            </div>
            <button type="button" className="outline-button" onClick={onLogout}>{t('Log out')}</button>
          </div>
        </header>

        <main className="content" id="workspace-content" tabIndex={-1}>
          {showReportStatus && apiError && (
            <div className="alert error-alert" role="alert">
              <strong>{t('Crisis reports unavailable')}</strong>
              <p>{t(apiError)}</p>
              <button type="button" onClick={refreshReports}>{t('Retry loading reports')}</button>
            </div>
          )}

          {notice && (page === 'reports' || page === 'form') && (
            <div className="alert" role="status">
              {t(notice)}
              <button onClick={() => setNotice('')}>{t('Dismiss')}</button>
            </div>
          )}

          {page === 'dashboard' && (
            <OperationsDashboard role={role} access={access} pages={pages} onNavigate={navigate}
              onCreate={openCreate} stats={stats} reports={reports} reportStatus={loading ? 'loading' : apiError ? 'error' : 'ready'}>
              <section className="panel">
                <div className="panel-header">
                  <div>
                    <h2>{t('Recent Crisis Reports')}</h2>
                    <p>{t('Latest reported incidents')}</p>
                  </div>
                  <button
                    className="text-button"
                    onClick={() => setPage('reports')}
                  >
                    {t('View all reports →')}
                  </button>
                </div>
                {loading ? (
                  <div className="state-message">{t('Loading reports...')}</div>
                ) : !apiError && (
                  <ReportTable
                    reports={recentReports}
                    canManage={canCoordinate}
                    onEdit={openEdit}
                    onDelete={deleteReport}
                    deletingId={deletingId}
                    onStatus={changeStatus}
                  />
                )}
              </section>
            </OperationsDashboard>
          )}

          {page === 'reports' && (
            <section className="panel">
              <div className="panel-header">
                <div>
                  <h2>{t('All Crisis Reports')}</h2>
                  <p>{t(canCoordinate ? 'Search and manage submitted incidents.' : 'Search submitted incidents.')}</p>
                </div>
                {!loading && !apiError && <span className="count-chip">
                  {t('{count} reports', { count: filteredReports.length })}
                </span>}
              </div>

              <div className="filters">
                <input
                  type="search"
                  placeholder={t('Search reports, locations or crisis types...')}
                  value={search}
                  onChange={(event) => setSearch(event.target.value)}
                  aria-label={t('Search crisis reports')}
                />
                <select
                  value={severityFilter}
                  onChange={(event) => setSeverityFilter(event.target.value)}
                  aria-label={t('Filter by severity')}
                >
                  <option value="All">{t('All Severities')}</option>
                  <option value="Low">{t('Low')}</option>
                  <option value="Medium">{t('Medium')}</option>
                  <option value="High">{t('High')}</option>
                  <option value="Critical">{t('Critical')}</option>
                </select>
              </div>

              {loading ? (
                <div className="state-message">{t('Loading reports...')}</div>
              ) : !apiError && (
                <ReportTable
                  reports={filteredReports}
                  canManage={canCoordinate}
                  onEdit={openEdit}
                  onDelete={deleteReport}
                  deletingId={deletingId}
                  onStatus={changeStatus}
                />
              )}
            </section>
          )}

          <Suspense fallback={<p className="state-message" role="status">{t('Loading…')}</p>}>
          {page === 'requests' && <RequestsPage
            crisisReports={apiError ? [] : reports}
            canCoordinate={canCoordinate}
            canManageCases={access.cases}
            loadingReports={loading}
            reportsError={apiError}
            onCreateReport={openCreate}
            onRetryReports={refreshReports}
          />}
          {page === 'inventory' && access.logistics && <InventoryPage canEdit={access.logistics} />}
          </Suspense>
          {(page === 'map' || page === 'directory') && (
            <Suspense fallback={<p role="status">{t('Loading location data…')}</p>}>
              <LocationPage key={page} mapOnly={page === 'map'} role={role} />
            </Suspense>
          )}
          <Suspense fallback={<p className="state-message" role="status">{t('Loading…')}</p>}>
          {page === 'alerts' && <div className="module-stack"><AnnouncementsPanel canPublish={access.cases} /><AlertsPage /><NotificationsPanel /></div>}
          {page === 'profile' && <ProfilePage />}
          {page === 'ai' && canCoordinate && showDemo && <AiReviewPage />}
          {page === 'triage' && canCoordinate && <TriagePage />}
          {page === 'allocations' && access.logistics && <AllocationsPage />}
          {page === 'roles' && access.admin && <StaffRolesPage />}
          {page === 'shelters' && <SheltersPage canCoordinate={access.shelters} canSeeSupplies={access.supplies} canRequestSupplies={access.supplyRequests}
            canPledgeSupplies={access.partners || access.logistics} />}
          {page === 'volunteers' && <VolunteersPage canCoordinate={access.volunteers} />}
          {page === 'organizations' && <OrganizationsPage access={access} />}
          </Suspense>

          {page === 'form' && (
            <section className="panel form-panel">
              <div className="panel-header">
                <div>
                  <h2>
                    {editingId !== null
                      ? t('Update Report #{id}', { id: editingId })
                      : t('New Incident Report')}
                  </h2>
                  <p>
                    {t('Provide accurate information to help coordinate humanitarian response activities.')}
                  </p>
                </div>
              </div>

              <form onSubmit={saveReport} className="report-form">
                <div className="form-field">
                  <label htmlFor="title">{t('Report Title *')}</label>
                  <input
                    id="title"
                    name="title"
                    value={form.title}
                    onChange={updateField}
                    maxLength={150}
                    required
                    placeholder={t('Enter incident title')}
                  />
                </div>

                <div className="form-field">
                  <label htmlFor="description">{t('Description *')}</label>
                  <textarea
                    id="description"
                    name="description"
                    value={form.description}
                    onChange={updateField}
                    maxLength={2000}
                    required
                    rows={5}
                    placeholder={t('Describe the incident and its impact')}
                  />
                </div>

                <div className="form-grid">
                  <div className="form-field">
                    <label htmlFor="location">{t('Location *')}</label>
                    <input
                      id="location"
                      name="location"
                      value={form.location}
                      onChange={updateField}
                      maxLength={200}
                      required
                      placeholder={t('City or affected area')}
                    />
                  </div>

                  <div className="form-field">
                    <label htmlFor="provinceId">{t('Province (operational area)')}</label>
                    <select id="provinceId" name="provinceId" value={form.provinceId} onChange={updateField}>
                      <option value="">{t('Not specified')}</option>
                      {provinces.map(([id, name]) => <option key={id} value={id}>{placeLabel(name)}</option>)}
                    </select>
                  </div>

                  <div className="form-field">
                    <label htmlFor="districtId">{t('District (operational area)')}</label>
                    <select id="districtId" name="districtId" value={form.districtId} onChange={updateField}>
                      <option value="">{t('Not specified')}</option>
                      {districts.filter((row) => !form.provinceId || String(row.provinceId) === form.provinceId)
                        .map((row) => <option key={row.id} value={row.id}>{placeName(row)}</option>)}
                    </select>
                  </div>

                  <div className="form-field">
                    <label htmlFor="crisisType">{t('Crisis Type *')}</label>
                    <select
                      id="crisisType"
                      name="crisisType"
                      value={form.crisisType}
                      onChange={updateField}
                      required
                    >
                      {crisisTypes.map((type) => (
                        <option key={type} value={type}>{t(type)}</option>
                      ))}
                    </select>
                  </div>

                  <div className="form-field">
                    <label htmlFor="severity">{t('Severity Level *')}</label>
                    <select
                      id="severity"
                      name="severity"
                      value={form.severity}
                      onChange={updateField}
                      required
                    >
                      <option value="Low">{t('Low')}</option>
                      <option value="Medium">{t('Medium')}</option>
                      <option value="High">{t('High')}</option>
                      <option value="Critical">{t('Critical')}</option>
                    </select>
                  </div>

                  <div className="form-field">
                    <label htmlFor="affectedPeople">
                      {t('Number of People Affected')}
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
                    {t('Cancel')}
                  </button>
                  <button
                    type="submit"
                    className="primary-button"
                    disabled={saving}
                  >
                    {t(saving
                      ? 'Saving...'
                      : editingId !== null
                        ? 'Save Changes'
                        : 'Submit Report')}
                  </button>
                </div>
              </form>
            </section>
          )}
        </main>

        <footer className="footer">
          <span>{t('Rakawarana · Coursework prototype')}</span>
        </footer>
      </div>
    </div>
  )
}

export default App
