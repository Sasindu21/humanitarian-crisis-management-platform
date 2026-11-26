// Website-wide translation. English text is the key; Sinhala and Tamil dictionaries map it to
// reviewed translations. Missing entries fall back to English rather than to generated text.
// Values sent to the API (statuses, categories, priorities) stay in English; only display text changes.
import { createContext, createElement, useContext, useMemo, useState } from 'react'
import { normalizeLanguage, readStoredLanguage, storeLanguage } from './authTranslations.js'
import si from './locales/si.js'
import ta from './locales/ta.js'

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
