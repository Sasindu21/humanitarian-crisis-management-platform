import { useEffect, useState } from 'react'
import { getAdvisories, WEATHER_LANGUAGES, WEATHER_SOURCE } from './weatherAdvisories.js'
import { t } from './i18n.js'

const formatter = new Intl.DateTimeFormat('en-LK', {
  timeZone: 'Asia/Colombo',
  dateStyle: 'medium',
  timeStyle: 'short',
})

function advisoryDate(value) {
  const time = Date.parse(value)
  return Number.isFinite(time) ? formatter.format(time) : null
}

export default function AlertsPage() {
  const [language, setLanguage] = useState('en')
  const [refreshCount, setRefreshCount] = useState(0)
  const [feed, setFeed] = useState({ status: 'loading', advisories: [] })

  useEffect(() => {
    const controller = new AbortController()
    getAdvisories(language, controller.signal).then(
      (advisories) => setFeed({ status: 'ready', advisories, checkedAt: Date.now() }),
      () => {
        if (!controller.signal.aborted) setFeed({ status: 'error', advisories: [] })
      },
    )
    return () => controller.abort()
  }, [language, refreshCount])

  function changeLanguage(event) {
    setFeed({ status: 'loading', advisories: [] })
    setLanguage(event.target.value)
  }

  function refresh() {
    setFeed({ status: 'loading', advisories: [] })
    setRefreshCount((count) => count + 1)
  }

  return (
    <section className="panel" aria-labelledby="alerts-heading">
      <div className="panel-header advisory-header">
        <div>
          <h2 id="alerts-heading">{t('Official weather advisories')}</h2>
          <p>{t('Active notices published by Sri Lanka’s Department of Meteorology.')}</p>
        </div>
        <div className="advisory-controls">
          <label htmlFor="advisory-language">{t('Feed language')}</label>
          <select id="advisory-language" value={language} onChange={changeLanguage}>
            {Object.entries(WEATHER_LANGUAGES).map(([code, label]) => <option key={code} value={code}>{label}</option>)}
          </select>
          <button type="button" className="outline-button" disabled={feed.status === 'loading'} onClick={refresh}>{t('Refresh')}</button>
        </div>
      </div>

      {feed.status === 'loading' && <p className="state-message" role="status">{t('Checking the official feed…')}</p>}
      {feed.status === 'error' && (
        <p className="advisory-error" role="alert">{t('The weather feed is unavailable. Check the official sources below.')}</p>
      )}
      {feed.status === 'ready' && (
        <>
          {feed.advisories.length > 0 ? (
            <ul className="support-links" lang={language}>
              {feed.advisories.map((advisory) => {
                const published = advisoryDate(advisory.publishedAt)
                return (
                  <li key={advisory.url}>
                    <a href={advisory.url}>
                      <strong>{advisory.title}</strong>
                      {published && <span lang="en">Published {published} Sri Lanka time</span>}
                    </a>
                  </li>
                )
              })}
            </ul>
          ) : (
            <p className="state-message" role="status">{t('The weather feed returned no active advisories. Check the DMC for other hazards.')}</p>
          )}
          <p className="module-status">{t('Feed checked at {time} Sri Lanka time.', { time: formatter.format(feed.checkedAt) })}</p>
        </>
      )}

      <div className="advisory-sources">
        <a href={WEATHER_SOURCE}>{t('Department of Meteorology advisory system')}</a>
        <a href="https://www.dmc.gov.lk/index.php?lang=en">{t('Disaster Management Centre warnings')}</a>
      </div>
    </section>
  )
}
