import { t } from './i18n.js'

/** Localised travel summary for a stock or shelter suggestion. */
export function travelText(item) {
  if (item?.distanceKm == null) return t('Distance not calculated')
  const values = { km: item.distanceKm, minutes: item.travelMinutes }
  return item.travelTimeEstimated || item.distanceSource === 'StraightLine' || item.distanceSource === 'NoRoadRoute'
    ? t('{km} km straight line · about {minutes} min (estimate)', values)
    : t('{km} km by road · about {minutes} min', values)
}
