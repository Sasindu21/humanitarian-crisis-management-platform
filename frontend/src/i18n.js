// Website-wide translation. English text is the key; Sinhala and Tamil dictionaries map it to
// reviewed translations. Missing entries fall back to English rather than to generated text.
// Values sent to the API (statuses, categories, priorities) stay in English; only display text changes.
import { createContext, createElement, useContext, useMemo, useState } from 'react'
import { normalizeLanguage, readStoredLanguage, storeLanguage } from './authTranslations.js'
import si from './locales/si.js'
import ta from './locales/ta.js'
import { OFFICIAL_PLACE_NAMES, OFFICIAL_PLACE_NAMES_BY_CODE } from './officialPlaceNames.js'

export const LANGUAGES = { en: 'English', si: 'සිංහල', ta: 'தமிழ்' }
const DICTIONARIES = { en: {}, si, ta }
const LOCALES = { en: 'en-LK', si: 'si-LK', ta: 'ta-LK' }

let currentLanguage = 'en'

/** Called by I18nProvider; kept outside components so render stays free of direct reassignment. */
function activateLanguage(language) {
  currentLanguage = language
}

function interpolate(text, values) {
  if (!values) return text
  return text.replace(/\{(\w+)\}/g, (match, name) => (Object.hasOwn(values, name) ? String(values[name]) : match))
}

/** Translate English source text for the current language, filling {placeholders} from values. */
export function translate(text, values, language = currentLanguage) {
  if (typeof text !== 'string' || text === '') return text
  const dictionary = DICTIONARIES[normalizeLanguage(language)]
  const translated = Object.hasOwn(dictionary, text) ? dictionary[text] : text
  return interpolate(translated, values)
}

export const t = (text, values) => translate(text, values)

const OFFICIAL_BY_NAME = new Map(Object.entries(OFFICIAL_PLACE_NAMES).map(([english, names]) => [english.toLowerCase(), names]))

/**
 * Province or district name shown as text (for example "Colombo" in a report or a shelter's district) in the
 * active language. Only exact official English names are translated; any other text is shown unchanged.
 */
export function placeLabel(name, language = currentLanguage) {
  if (typeof name !== 'string' || name.trim() === '') return name
  const lang = normalizeLanguage(language)
  if (lang === 'en') return name
  return OFFICIAL_BY_NAME.get(name.trim().toLowerCase())?.[lang] || name
}

/** Province or district name for an application location code (for example LK-82), falling back to the given text. */
export function placeLabelByCode(code, fallback, language = currentLanguage) {
  const lang = normalizeLanguage(language)
  const names = OFFICIAL_PLACE_NAMES_BY_CODE[code]
  if (lang === 'en' || !names) return fallback ?? names?.english ?? code
  return names[lang] || fallback
}

/**
 * Name of a location record (province, district, DS or GN division) in the active language, using its stored
 * Sinhala/Tamil name and falling back to the official list, then English, when a translation is not recorded.
 */
export function placeName(row, language = currentLanguage) {
  if (!row) return ''
  const lang = normalizeLanguage(language)
  const stored = lang === 'si' ? row.nameSinhala : lang === 'ta' ? row.nameTamil : null
  return (typeof stored === 'string' && stored.trim()) ? stored : placeLabel(row.nameEnglish, lang)
}

export function currentLocale() {
  return LOCALES[currentLanguage]
}

/**
 * Sri Lanka date/time display in the active language. The Intl formatter is built on each call
 * so dates follow a language change instead of staying in the language active at module load.
 */
export function colomboDateTime(options = { dateStyle: 'medium', timeStyle: 'short' }) {
  return {
    format: (value) => new Intl.DateTimeFormat(currentLocale(), { timeZone: 'Asia/Colombo', ...options }).format(value),
  }
}

function getStorage() {
  try { return window.localStorage } catch { return null }
}

const I18nContext = createContext({ language: 'en', setLanguage: () => {}, t })

export function I18nProvider({ children, initialLanguage }) {
  const [language, setLanguageState] = useState(() => normalizeLanguage(initialLanguage ?? readStoredLanguage(getStorage())))
  // Set synchronously so every component rendered below reads the same language.
  activateLanguage(language)
  const value = useMemo(() => ({
    language,
    setLanguage(next) {
      const normalized = normalizeLanguage(next)
      storeLanguage(getStorage(), normalized)
      if (typeof document !== 'undefined') document.documentElement.lang = normalized
      setLanguageState(normalized)
    },
    t: (text, values) => translate(text, values, language),
  }), [language])
  return createElement(I18nContext.Provider, { value }, children)
}

export function useI18n() {
  return useContext(I18nContext)
}

export function hasTranslation(text, language) {
  return Object.hasOwn(DICTIONARIES[normalizeLanguage(language)], text)
}
