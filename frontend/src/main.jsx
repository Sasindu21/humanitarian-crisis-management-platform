import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'
import AuthGateway from './AuthGateway.jsx'
import { createPasswordRecoveryEntry } from './passwordRecoveryApi.js'

const recoveryEntry = createPasswordRecoveryEntry(window.location, window.history)

createRoot(document.getElementById('root')).render(
  <StrictMode>
    <AuthGateway recoveryEntry={recoveryEntry} />
  </StrictMode>,
)
