import { useCallback, useEffect, useState } from 'react'
import { disablePush, enablePush, readPushState, sendTestPush } from './pushClient.js'
import { t } from './i18n.js'

function describe(state) {
  if (!state) return t('Checking this browser…')
  if (state.support === 'insecure') return t('Push notifications need a secure (HTTPS) connection.')
  if (state.support === 'unsupported') return t('This browser does not support push notifications. In-app notifications still work.')
  if (!state.enabled) return t('Push notifications are not configured on this server yet.')
  if (state.permission === 'denied') return t('Notifications are blocked for this site. Allow them in your browser settings to continue.')
  return state.subscribed ? t('Push notifications are on for this device.') : t('Push notifications are off for this device.')
}

export default function PushNotificationsPanel() {
  const [state, setState] = useState(null)
  const [busy, setBusy] = useState(false)
  const [message, setMessage] = useState({ error: '', notice: '' })

  const refresh = useCallback(() => readPushState().then(setState, (error) => {
    setState({ support: 'supported', enabled: false, permission: 'default', subscribed: false })
    setMessage({ error: error.message, notice: '' })
  }), [])

  useEffect(() => { refresh() }, [refresh])

  async function run(action, success) {
    setBusy(true)
    setMessage({ error: '', notice: '' })
    try {
      const result = await action()
      setMessage({ error: '', notice: typeof success === 'function' ? success(result) : success })
    } catch (error) {
      setMessage({ error: t(error.message), notice: '' })
    } finally {
      setBusy(false)
      refresh()
    }
  }

  const ready = state?.support === 'supported' && state.enabled && state.permission !== 'denied'
  return (
    <fieldset className="operations-checks" aria-describedby="push-status">
      <legend>{t('Browser push notifications')}</legend>
      <p className="operations-detail" id="push-status" role="status">{describe(state)}</p>
      <p className="operations-detail">{t('Push notices show the request number and status only. Turn them off before handing this device to someone else; signing out also turns them off.')}</p>
      {message.error && <p className="operations-feedback error-alert" role="alert">{message.error}</p>}
      {message.notice && <p className="operations-feedback" role="status">{message.notice}</p>}
      <div className="operations-actions">
        {ready && !state.subscribed && (
          <button type="button" className="primary-button" disabled={busy}
            onClick={() => run(enablePush, t('Push notifications are on for this device.'))}>
            {t('Turn on for this device')}
          </button>
        )}
        {ready && state.subscribed && (
          <>
            <button type="button" className="outline-button" disabled={busy}
              onClick={() => run(sendTestPush, (result) => result?.delivered
                ? t('Test notification sent to {count} device(s).', { count: result.delivered })
                : t('The push service did not accept the test notification. Try turning push off and on again.'))}>
              {t('Send a test notification')}
            </button>
            <button type="button" className="outline-button" disabled={busy}
              onClick={() => run(disablePush, t('Push notifications are off for this device.'))}>
              {t('Turn off for this device')}
            </button>
          </>
        )}
      </div>
    </fieldset>
  )
}
