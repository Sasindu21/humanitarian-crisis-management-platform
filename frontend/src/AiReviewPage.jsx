import { useEffect, useState } from 'react'
import {
  createDemoCase, demoScenarios, isFinalReview, listDemoCases, priorities,
  reviewActions, reviewDemoCase, reviewReasons,
} from './triageDemoApi.js'
import './AiReviewPage.css'
import { t } from './i18n.js'

const initialReview = { action: '', note: '', priority: '' }
const dateFormat = new Intl.DateTimeFormat('en-LK', {
  dateStyle: 'medium', timeStyle: 'short', timeZone: 'Asia/Colombo',
})

function formatDate(value) {
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? 'Date unavailable' : dateFormat.format(date)
}

function reviewStatus(record) {
  return record.reviews.at(-1)?.action ?? 'Awaiting review'
}

function DemoWorkspace() {
  const [records, setRecords] = useState([])
  const [selectedId, setSelectedId] = useState('')
  const [scenarioId, setScenarioId] = useState(demoScenarios[0].id)
  const [review, setReview] = useState(initialReview)
  const [busy, setBusy] = useState(true)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')

  const scenario = demoScenarios.find((candidate) => candidate.id === scenarioId)
  const selected = records.find((record) => record.id === selectedId)

  useEffect(() => {
    const request = new AbortController()
    async function load() {
      try {
        const cases = await listDemoCases(request.signal)
        if (request.signal.aborted) return
        setRecords(cases)
        setSelectedId(cases[0]?.id ?? '')
      } catch (cause) {
        if (!request.signal.aborted) setError(cause.message)
      } finally {
        if (!request.signal.aborted) setBusy(false)
      }
    }
    void load()
    return () => request.abort()
  }, [])

  function chooseCase(id) {
    setSelectedId(id)
    setReview(initialReview)
    setNotice('')
  }

  async function runTask(work) {
    if (busy) return
    setBusy(true)
    setError('')
    setNotice('')
    try {
      await work()
    } catch (cause) {
      setError(cause.message || 'Could not complete the demo action.')
    } finally {
      setBusy(false)
    }
  }

  async function refresh() {
    const cases = await listDemoCases()
    setRecords(cases)
    if (!cases.some((record) => record.id === selectedId)) chooseCase(cases[0]?.id ?? '')
  }

  async function submitScenario(event) {
    event.preventDefault()
    await runTask(async () => {
      const record = await createDemoCase(scenarioId)
      setRecords((current) => [record, ...current])
      chooseCase(record.id)
      setNotice('Training case submitted. Review the recommendation below.')
    })
  }

  async function submitReview(event) {
    event.preventDefault()
    await runTask(async () => {
      const updated = await reviewDemoCase(selected.id, review)
      setRecords((current) => current.map((record) => record.id === updated.id ? updated : record))
      setReview(initialReview)
      setNotice('Decision recorded in the demo audit history.')
    })
  }

  return (
    <section className="panel ai-review-panel" aria-labelledby="triage-title">
      <div className="panel-header">
        <div>
          <h2 id="triage-title">{t('AI triage and human review')}</h2>
          <p>{t('Training environment · Simulated coordinator · Built-in scenarios')}</p>
        </div>
        <button type="button" className="outline-button" disabled={busy} onClick={() => runTask(refresh)}>
          {t('Refresh demo cases')}
        </button>
      </div>
      <p className="triage-scope">
        {t('The local demo uses English rules to suggest priorities. A person records each decision, and the service keeps a local audit history. Decisions here only affect training cases.')}
      </p>
      {error && <p className="triage-feedback triage-error" role="alert">{error}</p>}
      {notice && <p className="triage-feedback" role="status">{notice}</p>}
      <div className="triage-workspace">
        <div className="triage-queue">
          <form className="triage-card" onSubmit={submitScenario}>
            <h3>{t('Start a training scenario')}</h3>
            <div className="triage-field">
              <label htmlFor="triage-scenario">{t('Scenario')}</label>
              <select id="triage-scenario" value={scenarioId} onChange={(event) => setScenarioId(event.target.value)} disabled={busy}>
                {demoScenarios.map(({ id, title }) => <option key={id} value={id}>{title}</option>)}
              </select>
            </div>
            <p>{t(scenario.description)} {t('Affected people in the exercise: {count}.', { count: scenario.people })}</p>
            <button type="submit" className="primary-button" disabled={busy}>{t('Run assessment')}</button>
          </form>
          <div className="triage-card">
            <h3>{t('Demo cases')}</h3>
            {records.length > 0 ? (
              <div className="triage-field">
                <label htmlFor="triage-case">{t('Case to review')}</label>
                <select id="triage-case" value={selectedId} onChange={(event) => chooseCase(event.target.value)} disabled={busy}>
                  {records.map((record) => (
                    <option value={record.id} key={record.id}>
                      {record.category} · {formatDate(record.submittedAt)} · {reviewStatus(record)}
                    </option>
                  ))}
                </select>
              </div>
            ) : <p role="status">{t(busy ? 'Loading demo cases…' : 'Run an assessment to add a demo case.')}</p>}
          </div>
        </div>

        {selected ? (
          <CaseReview record={selected} review={review} busy={busy} setReview={setReview} submitReview={submitReview} />
        ) : (
          <div className="triage-card triage-empty">
            <h3>{t('Recommendation and audit')}</h3>
            <p>{t('Choose a demo case to see its recommendation and record a review.')}</p>
          </div>
        )}
      </div>
    </section>
  )
}

function CaseReview({ record, review, busy, setReview, submitReview }) {
  const { recommendation, reviews } = record
  const lastReview = reviews.at(-1)
  const final = isFinalReview(lastReview?.action)
  const reasons = reviewReasons[review.action] ?? []
  const reasonRequired = review.action === 'Override' || review.action === 'Reject'

  return (
    <div className="triage-case">
      <article className="triage-card triage-recommendation">
        <div className="triage-card-title">
          <div>
            <h3>{t('Original recommendation')}</h3>
            <p>{record.category} · {record.location}</p>
          </div>
          <span className={'pill ' + recommendation.priority.toLowerCase()}>{t(recommendation.priority)}</span>
        </div>
        <p>{t(record.description)} {t('Affected people in the exercise: {count}.', { count: record.people })}</p>
        <dl className="triage-metrics">
          <div><dt>{t('Severity score')}</dt><dd>{recommendation.score}/100</dd></div>
          <div><dt>{t('Confidence signal')}</dt><dd>{recommendation.confidence}</dd></div>
          <div><dt>{t('Method')}</dt><dd>{recommendation.method}</dd></div>
        </dl>
        <h4>{t('Rationale')}</h4>
        <ul className="triage-reasons">{recommendation.reasons.map((reason, index) => (
          <li key={index}>{reason}</li>
        ))}</ul>
      </article>
      <article className="triage-card">
        <div className="triage-card-title">
          <h3>{t('Human decision')}</h3>
          <span className="status-pill">{reviewStatus(record)}</span>
        </div>
        {final ? (
          <p>{lastReview.priority ? 'Final demo priority: ' + lastReview.priority + '.' : 'The demo recommendation was rejected.'}</p>
        ) : (
          <form className="triage-decision" onSubmit={submitReview}>
            <fieldset disabled={busy}>
              <legend className="triage-visually-hidden">{t('Record a training decision')}</legend>
              <div className="triage-field">
                <label htmlFor="triage-decision">{t('Decision')}</label>
                <select id="triage-decision" value={review.action} onChange={(event) => setReview({ ...initialReview, action: event.target.value })} required>
                  <option value="">{t('Choose a decision')}</option>
                  {reviewActions.map((action) => <option key={action}>{action}</option>)}
                </select>
              </div>
              {review.action === 'Override' && (
                <div className="triage-field">
                  <label htmlFor="triage-priority">{t('Replacement priority')}</label>
                  <select id="triage-priority" value={review.priority} onChange={(event) => setReview({ ...review, priority: event.target.value })} required>
                    <option value="">{t('Choose a priority')}</option>
                    {priorities.map((priority) => <option key={priority}>{priority}</option>)}
                  </select>
                </div>
              )}
              {reasons.length > 0 && (
                <div className="triage-field">
                  <label htmlFor="triage-reason">{t(reasonRequired ? 'Reason' : 'Reason (optional)')}</label>
                  <select id="triage-reason" value={review.note} onChange={(event) => setReview({ ...review, note: event.target.value })} required={reasonRequired}>
                    <option value="">{t(reasonRequired ? 'Choose a reason' : 'No reason selected')}</option>
                    {reasons.map((reason) => <option key={reason}>{reason}</option>)}
                  </select>
                </div>
              )}
              <button type="submit" className="primary-button" disabled={!review.action}>{t('Record demo decision')}</button>
            </fieldset>
          </form>
        )}
      </article>
      <article className="triage-card">
        <h3>{t('Audit history')}</h3>
        <ol className="triage-history">
          <li>
            <strong>{t('Assessment recorded')}</strong>
            <time dateTime={record.submittedAt}>{formatDate(record.submittedAt)}</time>
            <p>{t(recommendation.priority)} · {recommendation.confidence} · {recommendation.method}</p>
          </li>
          {reviews.map((entry, index) => (
            <li key={index}>
              <strong>{t(entry.action)}{entry.priority ? ' · ' + entry.priority : ''}</strong>
              <time dateTime={entry.at}>{formatDate(entry.at)}</time>
              <p>{entry.reviewer}{reviewReasons[entry.action]?.includes(entry.note) ? ' · ' + entry.note : ''}</p>
            </li>
          ))}
        </ol>
      </article>
    </div>
  )
}

export default function AiReviewPage() {
  const enabled = import.meta.env.DEV && import.meta.env.VITE_HUMANAID_TRIAGE_DEMO === 'true' &&
    ['localhost', '127.0.0.1', '[::1]'].includes(window.location.hostname)

  if (enabled) return <DemoWorkspace />

  return (
    <section className="panel ai-review-panel" aria-labelledby="triage-title">
      <div className="panel-header">
        <div><h2 id="triage-title">{t('AI triage and human review')}</h2></div>
      </div>
      <div className="triage-scope">
        <p>{t('Live recommendations and approval are awaiting an authenticated triage service.')}</p>
        <p>{t('The optional local training environment uses built-in scenarios to demonstrate recommendations, human decisions and audit history.')}</p>
      </div>
    </section>
  )
}
