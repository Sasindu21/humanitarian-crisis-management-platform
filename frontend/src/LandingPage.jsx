import './LandingPage.css'
import { LANGUAGES, t, useI18n } from './i18n.js'

// Official Sri Lankan emergency numbers; shown before sign-in so people never need an account to call.
const HOTLINES = [
  { number: '117', label: 'Disaster Management Centre', tone: 'critical' },
  { number: '1990', label: 'Suwa Seriya ambulance', tone: 'warning' },
  { number: '119', label: 'Police emergency', tone: 'info' },
  { number: '110', label: 'Fire and rescue', tone: 'success' },
]

const FACTS = [
  ['25', 'districts in the location directory'],
  ['3', 'languages: Sinhala, Tamil and English'],
  ['Offline', 'requests saved and sent when the signal returns'],
  ['Human', 'review of every AI triage recommendation'],
]

const STEPS = [
  ['01', 'Report the need', 'Anyone can report an emergency or ask for help in Sinhala, Tamil or English, even offline. Requests are sent when the signal returns.'],
  ['02', 'AI triage and verify', 'AI suggests a priority for each case from its severity and vulnerability, and staff confirm it before any resources move.'],
  ['03', 'Dispatch and track', 'The nearest shelter, depot or volunteer team is matched and dispatched, and families can follow the progress of their request.'],
]

const ICONS = {
  map: <><path d="M9 4 3 6v14l6-2 6 2 6-2V4l-6 2-6-2Z" /><path d="M9 4v14M15 6v14" /></>,
  ai: <><rect x="5" y="5" width="14" height="14" rx="3" /><path d="M9 2v3M15 2v3M9 19v3M15 19v3M2 9h3M2 15h3M19 9h3M19 15h3" /><circle cx="12" cy="12" r="2" /></>,
  home: <path d="m3 11 9-7 9 7v9a1 1 0 0 1-1 1h-5v-6H9v6H4a1 1 0 0 1-1-1v-9Z" />,
  users: <><circle cx="9" cy="8" r="3.5" /><path d="M2.5 20c.8-3.5 3.4-5.5 6.5-5.5s5.7 2 6.5 5.5M16 4.5a3.5 3.5 0 0 1 0 7M18 14.6c1.8.7 3 2.5 3.5 5.4" /></>,
  box: <><path d="m12 3 8 4.5v9L12 21l-8-4.5v-9L12 3Z" /><path d="m4 7.5 8 4.5 8-4.5M12 12v9" /></>,
  bell: <><path d="M6 9a6 6 0 1 1 12 0c0 6 2.5 7.5 2.5 7.5h-17S6 15 6 9Z" /><path d="M10 20a2 2 0 0 0 4 0" /></>,
}

const FEATURES = [
  ['map', 'Live situation map', 'Incidents, shelters and supply depots on an OpenStreetMap view of Sri Lanka, down to GN division.'],
  ['ai', 'AI triage', 'Severity and vulnerability scoring helps staff see the most urgent cases first, always with human review.'],
  ['home', 'Shelter management', 'Capacity, placements and needs for every evacuation centre, kept within the available space.'],
  ['users', 'Volunteer coordination', 'Match volunteers by skill, language and distance, and track every assignment.'],
  ['box', 'Resource logistics', 'Inventory, allocations and distance-aware recommendations for every depot.'],
  ['bell', 'Multi-channel alerts', 'Push, SMS and email notices in three languages for the people who need them.'],
]

function Icon({ name }) {
  return (
    <svg viewBox="0 0 24 24" width="24" height="24" fill="none" stroke="currentColor" strokeWidth="1.8"
      strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{ICONS[name]}</svg>
  )
}

export function BrandMark({ size = 36 }) {
  return (
    <span className="landing-mark" style={{ width: size, height: size }} aria-hidden="true">
      <svg viewBox="0 0 24 24" width={size * 0.56} height={size * 0.56}>
        <path d="M12 21s-7-4.4-7-10.2A4.3 4.3 0 0 1 12 8a4.3 4.3 0 0 1 7 2.8C19 16.6 12 21 12 21Z" fill="#123541" />
        <path d="M12 10.5v5M9.5 13h5" stroke="#a9f3db" strokeWidth="1.8" strokeLinecap="round" />
      </svg>
    </span>
  )
}

export default function LandingPage({ onSignIn, onRegister }) {
  const { language, setLanguage } = useI18n()

  return (
    <div className="landing" lang={language}>
      <a className="skip-link" href="#landing-main">{t('Skip to content')}</a>
      <header className="landing-hero">
        <nav className="landing-nav" aria-label={t('Main navigation')}>
          <a className="landing-brand" href="#top" aria-label={t('HUMANAID')}>
            <BrandMark /> <strong>{t('HUMANAID')}</strong>
          </a>
          <div className="landing-links">
            <a href="#how-it-works">{t('How it works')}</a>
            <a href="#features">{t('Features')}</a>
            <a href="#emergency-contacts">{t('Emergency contacts')}</a>
            <a href="#get-involved">{t('Volunteer')}</a>
          </div>
          <div className="landing-language" role="group" aria-label={t('Language')}>
            {Object.entries(LANGUAGES).map(([code, name]) => (
              <button key={code} type="button" lang={code} aria-pressed={language === code}
                onClick={() => setLanguage(code)}>{name}</button>
            ))}
          </div>
          <button type="button" className="landing-signin" onClick={onSignIn}>{t('Sign in')}</button>
          <a className="landing-emergency" href="tel:117"><span aria-hidden="true">!</span> {t('Call 117')}</a>
        </nav>

        <div className="landing-hero-content" id="top">
          <div className="landing-hero-text">
            <p className="landing-pill"><span aria-hidden="true" /> {t('Crisis coordination for Sri Lanka')}</p>
            <h1>{t('Coordinated help, when every minute counts.')}</h1>
            <p className="landing-lead">{t('HUMANAID connects affected families, shelters, volunteers and relief agencies on one platform, with AI triage that helps staff put the most urgent needs first.')}</p>
            <div className="landing-ctas">
              <button type="button" className="landing-button primary" onClick={onRegister}>{t('Request assistance')}</button>
              <button type="button" className="landing-button secondary" onClick={onSignIn}>{t('Staff sign in')}</button>
            </div>
          </div>

          <aside className="landing-hotlines" id="emergency-contacts" aria-labelledby="hotline-heading">
            <div className="landing-hotlines-head">
              <h2 id="hotline-heading">{t('Emergency contacts')}</h2>
              <span className="landing-tag">{t('24 hours')}</span>
            </div>
            <p>{t('In immediate danger? Call now. You do not need an account.')}</p>
            <ul>
              {HOTLINES.map((line) => (
                <li key={line.number}>
                  <a href={`tel:${line.number}`} className={`landing-hotline ${line.tone}`}>
                    <strong>{line.number}</strong><span>{t(line.label)}</span>
                    <span className="landing-call" aria-hidden="true">↗</span>
                  </a>
                </li>
              ))}
            </ul>
          </aside>
        </div>
      </header>

      <main id="landing-main">
        <section className="landing-facts" aria-label={t('Platform facts')}>
          {FACTS.map(([value, label]) => (
            <div key={label}><strong>{t(value)}</strong><span>{t(label)}</span></div>
          ))}
        </section>

        <section className="landing-section" id="how-it-works" aria-labelledby="how-heading">
          <p className="landing-eyebrow">{t('How it works')}</p>
          <h2 id="how-heading">{t('From first report to delivered relief')}</h2>
          <ol className="landing-steps">
            {STEPS.map(([number, title, text]) => (
              <li key={number}>
                <span className="landing-step-number" aria-hidden="true">{number}</span>
                <h3>{t(title)}</h3>
                <p>{t(text)}</p>
              </li>
            ))}
          </ol>
        </section>

        <section className="landing-section landing-surface" id="features" aria-labelledby="features-heading">
          <p className="landing-eyebrow">{t('Built for the field')}</p>
          <h2 id="features-heading">{t('Everything a response team needs, in one place')}</h2>
          <ul className="landing-features">
            {FEATURES.map(([icon, title, text]) => (
              <li key={title}>
                <span className="landing-feature-icon"><Icon name={icon} /></span>
                <h3>{t(title)}</h3>
                <p>{t(text)}</p>
              </li>
            ))}
          </ul>
        </section>

        <section className="landing-section" id="get-involved" aria-labelledby="cta-heading">
          <div className="landing-band">
            <div>
              <h2 id="cta-heading">{t('Ready to help your community?')}</h2>
              <p>{t('Create an account to volunteer, request assistance or support partner organisations where help is needed most.')}</p>
            </div>
            <div className="landing-band-actions">
              <button type="button" className="landing-button secondary" onClick={onRegister}>{t('Create an account')}</button>
              <button type="button" className="landing-button ghost" onClick={onSignIn}>{t('Sign in')}</button>
            </div>
          </div>
        </section>
      </main>

      <footer className="landing-footer">
        <div>
          <strong>{t('HUMANAID')}</strong>
          <p>{t('AI-powered humanitarian crisis management and aid coordination for Sri Lanka.')}</p>
        </div>
        <nav aria-label={t('Footer')}>
          <a href="#how-it-works">{t('How it works')}</a>
          <a href="#features">{t('Features')}</a>
          <a href="#emergency-contacts">{t('Emergency contacts')}</a>
          <button type="button" onClick={onSignIn}>{t('Sign in')}</button>
        </nav>
      </footer>
    </div>
  )
}
