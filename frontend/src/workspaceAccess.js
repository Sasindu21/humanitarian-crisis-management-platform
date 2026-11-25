export function getWorkspaceAccess(roles) {
  const assignedRoles = Array.isArray(roles) ? roles : []

  if (assignedRoles.includes('Admin')) {
    return { role: 'Admin', canCoordinate: true, title: 'Administration dashboard' }
  }
  if (assignedRoles.includes('Coordinator')) {
    return { role: 'Coordinator', canCoordinate: true, title: 'Coordination dashboard' }
  }
  if (assignedRoles.includes('Volunteer')) {
    return { role: 'Volunteer', canCoordinate: false, title: 'Volunteer dashboard' }
  }
  return { role: 'Viewer', canCoordinate: false, title: 'Citizen dashboard' }
}
