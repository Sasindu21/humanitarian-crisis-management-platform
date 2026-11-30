export function getCrisisReportSelectionState({ loading = false, error = '', reportCount = 0 } = {}) {
  if (loading) return 'loading'
  if (error) return 'error'
  if (reportCount === 0) return 'empty'
  return 'ready'
}
