// Effective availability of a volunteer profile, mirroring the backend eligibility rules in
// VolunteersController: the Available flag alone is not enough once a recorded window has ended.
//   'unavailable' - the volunteer switched availability off
//   'expired'     - the window has ended; no future schedule can fit, so no task can be assigned
//   'upcoming'    - the window has not started yet; tasks inside it can still be scheduled
//   'available'   - no window recorded, or the current time is inside it
export function availabilityState(profile, now = new Date()) {
  if (!profile?.available) return 'unavailable'
  const until = profile.availableUntil ? new Date(profile.availableUntil) : null
  const from = profile.availableFrom ? new Date(profile.availableFrom) : null
  if (until && until.getTime() <= now.getTime()) return 'expired'
  if (from && from.getTime() > now.getTime()) return 'upcoming'
  return 'available'
}

export const availabilityLabel = {
  unavailable: 'Unavailable',
  expired: 'Availability expired',
  upcoming: 'Available later',
  available: 'Available',
}
