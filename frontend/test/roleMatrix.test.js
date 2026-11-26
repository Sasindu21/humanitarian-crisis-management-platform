import assert from 'node:assert/strict'
import { test } from 'node:test'
import { getWorkspaceAccess, ROLE_PROFILES } from '../src/workspaceAccess.js'

// Must match tests/HumanitarianCrisis.Api.Tests/RolePermissionMatrixTests.cs.
const expected = {
  Viewer: [],
  Volunteer: [],
  Coordinator: ['staff', 'cases', 'caseReader', 'logistics', 'shelters', 'volunteers', 'funding', 'partners', 'partnerContributions', 'supplies', 'supplyRequests'],
  CaseManager: ['staff', 'cases', 'caseReader'],
  LogisticsManager: ['staff', 'caseReader', 'logistics', 'supplies', 'supplyRequests'],
  ShelterAdministrator: ['staff', 'caseReader', 'shelters', 'supplies', 'supplyRequests'],
  VolunteerCoordinator: ['staff', 'caseReader', 'volunteers'],
  FundingOfficer: ['staff', 'funding', 'fundingAudit', 'partnerContributions'],
  PartnerOfficer: ['staff', 'partners', 'partnerContributions', 'supplies'],
  Admin: ['staff', 'cases', 'caseReader', 'logistics', 'shelters', 'volunteers', 'funding', 'fundingAudit', 'partners', 'partnerContributions', 'supplies', 'supplyRequests', 'admin'],
}

test('each of the ten roles receives exactly its capabilities and dashboard', () => {
  assert.equal(ROLE_PROFILES.length, 10)
  for (const [role, capabilities] of Object.entries(expected)) {
    const result = getWorkspaceAccess([role])
    assert.equal(result.role, role)
    assert.ok(result.title.endsWith('dashboard'))
    const granted = Object.entries(result.access).filter(([, value]) => value).map(([name]) => name).sort()
    assert.deepEqual(granted, [...capabilities].sort(), role)
  }
})

test('combined roles merge capabilities and pick the most privileged dashboard', () => {
  const result = getWorkspaceAccess(['Viewer', 'ShelterAdministrator', 'FundingOfficer'])
  assert.equal(result.role, 'ShelterAdministrator')
  assert.equal(result.access.shelters, true)
  assert.equal(result.access.funding, true)
  assert.equal(result.access.logistics, false)
  assert.equal(getWorkspaceAccess(['admin', 42, null]).access.admin, false)
})
