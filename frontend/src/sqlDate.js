import { colomboDateTime } from './i18n.js'
const colombo = colomboDateTime()

export function formatSqlDate(value) {
  if (!value) return '—'
  // SQL Server returns persisted UTC DateTime fields without an offset.
  const source = /(?:Z|[+-]\d{2}:\d{2})$/i.test(value) ? value : `${value}Z`
  const date = new Date(source)
  return Number.isNaN(date.getTime()) ? '—' : colombo.format(date)
}
