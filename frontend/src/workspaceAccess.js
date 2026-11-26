// Mirrors backend/Operations/OperationsAccess.cs. The API enforces every rule; these flags only
// decide which navigation and controls are shown, so hidden UI is never the security boundary.

const STAFF = ['Admin', 'Coordinator', 'CaseManager', 'LogisticsManager', 'ShelterAdministrator', 'VolunteerCoordinator', 'FundingOfficer', 'PartnerOfficer']
const GROUPS = {
  staff: STAFF,
  cases: ['Admin', 'Coordinator', 'CaseManager'],
  caseReader: ['Admin', 'Coordinator', 'CaseManager', 'LogisticsManager', 'ShelterAdministrator', 'VolunteerCoordinator'],
  logistics: ['Admin', 'Coordinator', 'LogisticsManager'],
  shelters: ['Admin', 'Coordinator', 'ShelterAdministrator'],
  volunteers: ['Admin', 'Coordinator', 'VolunteerCoordinator'],
  funding: ['Admin', 'Coordinator', 'FundingOfficer'],
  fundingAudit: ['Admin', 'FundingOfficer'],
  partners: ['Admin', 'Coordinator', 'PartnerOfficer'],
  partnerContributions: ['Admin', 'Coordinator', 'PartnerOfficer', 'FundingOfficer'],
  supplies: ['Admin', 'Coordinator', 'LogisticsManager', 'ShelterAdministrator', 'PartnerOfficer'],
  supplyRequests: ['Admin', 'Coordinator', 'LogisticsManager', 'ShelterAdministrator'],
  admin: ['Admin'],
}

// Highest-privilege first; the first match names the dashboard.
export const ROLE_PROFILES = [
  { role: 'Admin', label: 'System Administrator', title: 'Administration dashboard' },
  { role: 'Coordinator', label: 'Emergency Coordinator', title: 'Coordination dashboard' },
  { role: 'CaseManager', label: 'Incident / Case Manager', title: 'Case management dashboard' },
  { role: 'LogisticsManager', label: 'Resource and Logistics Manager', title: 'Logistics dashboard' },
  { role: 'ShelterAdministrator', label: 'Shelter Administrator', title: 'Shelter management dashboard' },
  { role: 'VolunteerCoordinator', label: 'Volunteer Coordinator', title: 'Volunteer coordination dashboard' },
  { role: 'FundingOfficer', label: 'Donor / Funding Officer', title: 'Funding dashboard' },
  { role: 'PartnerOfficer', label: 'Partner Organisation Officer', title: 'Partner organisation dashboard' },
  { role: 'Volunteer', label: 'Volunteer', title: 'Volunteer dashboard' },
  { role: 'Viewer', label: 'Affected Person / Citizen', title: 'Citizen dashboard' },
]

export function getWorkspaceAccess(roles) {
  const assignedRoles = Array.isArray(roles) ? roles.filter((role) => typeof role === 'string') : []
  const profile = ROLE_PROFILES.find((item) => assignedRoles.includes(item.role)) ?? ROLE_PROFILES.at(-1)
  const access = Object.fromEntries(Object.entries(GROUPS)
    .map(([name, members]) => [name, members.some((role) => assignedRoles.includes(role))]))
  return {
    role: profile.role,
    label: profile.label,
    title: profile.title,
    // Backwards-compatible flag: may manage crisis reports and cases.
    canCoordinate: access.cases,
    access,
  }
}
