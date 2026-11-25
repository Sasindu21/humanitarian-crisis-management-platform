const colombo = new Intl.DateTimeFormat('en-LK', {
  dateStyle: 'medium',
  timeStyle: 'short',
  timeZone: 'Asia/Colombo',
})

export function formatSqlDate(value) {
  if (!value) return '—'
  // SQL Server returns persisted UTC DateTime fields without an offset.
  const source = /(?:Z|[+-]\d{2}:\d{2})$/i.test(value) ? value : `${value}Z`
  const date = new Date(source)
  return Number.isNaN(date.getTime()) ? '—' : colombo.format(date)
}
