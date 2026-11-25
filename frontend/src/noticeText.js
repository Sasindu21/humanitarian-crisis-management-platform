import { t } from './i18n.js'

// Case notices are stored as fixed English sentences (see backend NoticeLocalizer); show them in the
// selected language. Unknown messages are shown unchanged.
const ALLOCATION = /^A coordinator marked a resource allocation as ([a-z]+)\.$/
const PLACEMENT = /^A coordinator recorded a shelter placement for (\d+) people on your request\.$/

export function translateNotice(message) {
  if (typeof message !== 'string') return message
  const allocation = ALLOCATION.exec(message)
  if (allocation) {
    const status = allocation[1].charAt(0).toUpperCase() + allocation[1].slice(1)
    return t('A coordinator marked a resource allocation as {status}.', { status: t(status).toLowerCase() })
  }
  const placement = PLACEMENT.exec(message)
  if (placement) return t('A coordinator recorded a shelter placement for {people} people on your request.', { people: placement[1] })
  return t(message)
}
