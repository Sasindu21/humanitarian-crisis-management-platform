export function buildAnalyticsPath(filters) {
  const query = new URLSearchParams()
  for (const key of ['from', 'to', 'provinceId', 'districtId', 'reportStatus']) {
    const value = filters[key]
    if (value !== '' && value !== null && value !== undefined) query.set(key, value)
  }
  return `/api/operations-analytics?${query.toString()}`
}

function csvCell(value) {
  let text = String(value ?? '')
  if (typeof value === 'string' && /^[\s]*[=+\-@]/.test(value)) text = `'${text}`
  return `"${text.replaceAll('"', '""')}"`
}

function addRows(rows, section, data, columns) {
  rows.push([section, ...columns.map(([, title]) => title)])
  for (const item of data || []) {
    rows.push([section, ...columns.map(([key]) => item[key])])
  }
}

export function operationsAnalyticsToCsv(data) {
  if (!data?.kpis || !data?.filters) throw new TypeError('Analytics data is required for export.')

  const rows = [
    ['Rakawarana Operations Analytics'],
    ['From', data.filters.from],
    ['To', data.filters.to],
    ['Province ID', data.filters.provinceId ?? 'All'],
    ['District ID', data.filters.districtId ?? 'All'],
    ['Crisis report status', data.filters.reportStatus ?? 'All'],
    [],
    ['Summary', 'Value'],
    ...Object.entries(data.kpis),
  ]
  addRows(rows, 'Reports by type', data.reportsByType, [['label', 'Category'], ['count', 'Count']])
  addRows(rows, 'Reports by severity', data.reportsBySeverity, [['label', 'Severity'], ['count', 'Count']])
  addRows(rows, 'Reports by status', data.reportsByStatus, [['label', 'Status'], ['count', 'Count']])
  addRows(rows, 'Reports by date', data.reportsByDate, [['date', 'Date'], ['count', 'Count'], ['affectedPeople', 'Affected people']])
  addRows(rows, 'Requests by status', data.requestsByStatus, [['label', 'Status'], ['count', 'Count']])
  addRows(rows, 'Requests by district', data.requestsByDistrict, [['province', 'Province'], ['district', 'District'], ['requests', 'Requests'], ['crisisReports', 'Crisis reports']])
  addRows(rows, 'Inventory and shortage', data.inventoryByResource, [
    ['resourceType', 'Resource type'], ['unit', 'Unit'], ['availableQuantity', 'Available'],
    ['outstandingRequestQuantity', 'Outstanding demand'], ['allocatedQuantity', 'Allocated'], ['shortageQuantity', 'Shortage'],
  ])
  addRows(rows, 'Allocations by status', data.allocationsByStatus, [['status', 'Status'], ['unit', 'Unit'], ['count', 'Count'], ['quantity', 'Quantity']])
  addRows(rows, 'Shelters by district', data.sheltersByDistrict, [['district', 'District'], ['shelters', 'Shelters'], ['capacity', 'Capacity'], ['occupied', 'Occupied'], ['available', 'Available']])
  addRows(rows, 'Volunteers by availability', data.volunteersByAvailability, [['label', 'Availability'], ['count', 'Count']])
  addRows(rows, 'Assignments by status', data.assignmentsByStatus, [['label', 'Status'], ['count', 'Count']])
  addRows(rows, 'Campaign progress', data.campaignProgress, [['name', 'Campaign'], ['kind', 'Kind'], ['status', 'Status'], ['target', 'Target'], ['progress', 'Progress'], ['unit', 'Unit'], ['percentComplete', 'Percent complete']])
  addRows(rows, 'Donations by kind and status', data.donationsByKindAndStatus, [['kind', 'Kind'], ['status', 'Status'], ['unit', 'Unit'], ['count', 'Count'], ['quantity', 'Quantity'], ['flaggedForReview', 'Flagged for review']])
  addRows(rows, 'Donation movements', data.donationMovements, [['kind', 'Movement'], ['unit', 'Unit'], ['count', 'Count'], ['quantity', 'Quantity']])
  addRows(rows, 'Financial donations received', data.financialDonationsByCurrency, [['currency', 'Currency'], ['count', 'Count'], ['amount', 'Amount']])
  addRows(rows, 'Expenditures', data.expendituresByStatusAndCurrency, [['status', 'Status'], ['currency', 'Currency'], ['count', 'Count'], ['amount', 'Amount']])
  addRows(rows, 'AI recommendations by state', data.recommendationsByState, [['label', 'State'], ['count', 'Count']])
  addRows(rows, 'Human recommendation reviews', data.recommendationReviewsByAction, [['label', 'Action'], ['count', 'Count']])
  return rows.map((row) => row.map(csvCell).join(',')).join('\r\n')
}
