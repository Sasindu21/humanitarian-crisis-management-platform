import assert from 'node:assert/strict'
import test from 'node:test'
import { buildAnalyticsPath, operationsAnalyticsToCsv } from '../src/operationsAnalytics.js'

test('buildAnalyticsPath omits unset filters and URL-encodes selected values', () => {
  assert.equal(
    buildAnalyticsPath({
      from: '2026-01-01',
      to: '2026-01-31',
      provinceId: '4',
      districtId: '',
      reportStatus: 'Pending review',
    }),
    '/api/operations-analytics?from=2026-01-01&to=2026-01-31&provinceId=4&reportStatus=Pending+review',
  )
})

test('operationsAnalyticsToCsv includes filtered aggregates and escapes formula-like labels', () => {
  const csv = operationsAnalyticsToCsv({
    filters: { from: '2026-01-01', to: '2026-01-31', provinceId: null, districtId: null, reportStatus: null },
    kpis: { crisisReports: 1, affectedPeople: 3 },
    reportsByType: [{ label: '=HYPERLINK("https://example.invalid")', count: 1 }],
    reportsBySeverity: [],
    reportsByStatus: [],
    reportsByDate: [],
    requestsByStatus: [],
    requestsByDistrict: [],
    inventoryByResource: [],
    allocationsByStatus: [],
    sheltersByDistrict: [],
    volunteersByAvailability: [],
    assignmentsByStatus: [],
    campaignProgress: [],
    donationsByKindAndStatus: [],
    donationMovements: [],
    financialDonationsByCurrency: [],
    expendituresByStatusAndCurrency: [],
    recommendationsByState: [],
    recommendationReviewsByAction: [],
  })

  assert.match(csv, /"From","2026-01-01"/)
  assert.match(csv, /"'=HYPERLINK\(""https:\/\/example\.invalid""\)","1"/)
})

test('operationsAnalyticsToCsv rejects missing analytics data', () => {
  assert.throws(() => operationsAnalyticsToCsv(null), TypeError)
})
