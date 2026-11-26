const openStates = new Set(['Pending', 'Deferred'])
const priorityRank = { Critical: 4, High: 3, Medium: 2, Low: 1 }

export function needsVerification(assessment) {
  return assessment.needsVerification === true || assessment.confidence === 'Needs verification'
}

export function selectTriageQueue(assessments, requests, filters) {
  const requestsById = new Map(requests.map((request) => [request.id, request]))
  const search = filters.search.trim().toLocaleLowerCase()
  return assessments.filter((assessment) => {
    if (filters.state === 'open' && !openStates.has(assessment.state)) return false
    if (!['all', 'open'].includes(filters.state) && assessment.state !== filters.state) return false
    if (filters.priority !== 'all' && assessment.priority !== filters.priority) return false
    if (filters.verifyOnly && !needsVerification(assessment)) return false
    const request = requestsById.get(assessment.emergencyRequestId)
    return [String(assessment.emergencyRequestId), request?.requestType, request?.crisisReportTitle, request?.description]
      .some((value) => String(value ?? '').toLocaleLowerCase().includes(search))
  }).sort((a, b) => {
    const openOrder = Number(!openStates.has(a.state)) - Number(!openStates.has(b.state))
    if (openOrder) return openOrder
    if (filters.sort === 'newest') return Date.parse(b.createdAt) - Date.parse(a.createdAt) || b.id - a.id
    return (priorityRank[b.priority] ?? 0) - (priorityRank[a.priority] ?? 0)
      || Date.parse(a.createdAt) - Date.parse(b.createdAt) || a.id - b.id
  })
}
