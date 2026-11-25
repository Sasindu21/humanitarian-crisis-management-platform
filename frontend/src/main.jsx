import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'
import AuthGateway from './AuthGateway.jsx'
import { I18nProvider } from './i18n.js'
import { createPasswordRecoveryEntry } from './passwordRecoveryApi.js'

const recoveryEntry = createPasswordRecoveryEntry(window.location, window.history)

createRoot(document.getElementById('root')).render(
  <StrictMode>
    <I18nProvider>
      <AuthGateway recoveryEntry={recoveryEntry} />
    </I18nProvider>
  </StrictMode>,
)
