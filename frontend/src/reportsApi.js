import { authenticatedFetch } from './authApi.js'

// Downloads an authenticated CSV report; the token never appears in a URL.
export async function downloadReport(path, fallbackName) {
  const response = await authenticatedFetch(path)
  if (!response.ok) throw new Error(`Report unavailable (HTTP ${response.status}).`)
  const blob = await response.blob()
  const disposition = response.headers.get('Content-Disposition') || ''
  const name = /filename\*?=(?:UTF-8'')?"?([^";]+)/i.exec(disposition)?.[1] || fallbackName
  const url = URL.createObjectURL(blob)
  try {
    const link = document.createElement('a')
    link.href = url
    link.download = decodeURIComponent(name)
    document.body.append(link)
    link.click()
    link.remove()
  } finally {
    setTimeout(() => URL.revokeObjectURL(url), 1000)
  }
}
