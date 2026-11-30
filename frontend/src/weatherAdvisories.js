import { apiUrl } from './apiUrl.js'

export const WEATHER_SOURCE = 'https://was.meteo.gov.lk'
export const WEATHER_LANGUAGES = { en: 'English', si: 'සිංහල', ta: 'தமிழ்' }

function safeAdvisoryUrl(value) {
  try {
    const url = new URL(value)
    if (url.origin === WEATHER_SOURCE && url.pathname.startsWith('/cap/')) {
      return url.href
    }
  } catch {
    return null
  }
  return null
}

export function parseAdvisories(xml) {
  const document = new DOMParser().parseFromString(xml, 'application/xml')
  const channel = document.querySelector('rss > channel')
  if (!channel || document.querySelector('parsererror')) {
    throw new Error('The weather service returned an unreadable feed.')
  }

  return Array.from(channel.querySelectorAll(':scope > item'), (item) => ({
    title: item.querySelector('title')?.textContent.trim(),
    url: safeAdvisoryUrl(item.querySelector('link')?.textContent.trim()),
    publishedAt: item.querySelector('pubDate')?.textContent.trim(),
  })).map((item) => {
    if (!item.title || !item.url) {
      throw new Error('The feed included an advisory with missing or invalid details.')
    }
    return item
  })
}

export async function getAdvisories(language, signal) {
  const response = await fetch(apiUrl(`/api/weather-advisories/${language}`), {
    credentials: 'omit',
    signal: AbortSignal.any([signal, AbortSignal.timeout(12_000)]),
  })
  if (!response.ok) {
    throw new Error('Unable to load weather advisories.')
  }
  return parseAdvisories(await response.text())
}
