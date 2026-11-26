import { t } from './i18n.js'
import { travelText } from './recommendationText.js'

const SOURCE_LABELS = {
  OSRM: 'Road route (OpenStreetMap)',
  StraightLine: 'Straight-line estimate',
  NoRoadRoute: 'No road route found',
  NotCalculated: 'Distance not calculated',
  Mixed: 'Road routes with some estimates',
}

/**
 * Distance-aware stock recommendations: the recommended source, ranked alternatives and an
 * advisory split plan. Nothing here reserves stock; an authorised person must act.
 */
export default function ResourceRecommendations({ resources = [], plan, routing, onUse }) {
  if (resources.length === 0) return <p>{t('No active resource with a matching type, unit and available quantity was found.')}</p>
  return (
    <div className="resource-recommendations">
      {routing && (
        <p className="operations-detail">
          <strong>{t(SOURCE_LABELS[routing.source] ?? routing.source)}</strong>{' · '}{t(routing.note)}
        </p>
      )}
      <ol className="operations-reasons">
        {resources.map((item) => (
          <li key={item.id}>
            <span className={`status-pill${item.role === 'Recommended' ? ' recommended' : ''}`}>{t(item.role === 'Recommended' ? 'Recommended' : 'Alternative')}</span>{' '}
            <strong>{item.resourceName}</strong> · {item.storageLocation}
            <br />
            {t('{quantity} {unit} available', { quantity: item.quantityAvailable, unit: t(item.unitOfMeasure) })}
            {' · '}{t('suggested up to {quantity} {unit}', { quantity: item.suggestedQuantity, unit: t(item.unitOfMeasure) })}
            {' · '}{travelText(item)}
            {' · '}{t('score {score}/100', { score: item.score })}
            <details>
              <summary>{t('Why this suggestion')}</summary>
              <ul>{item.reasons.map((reason) => <li key={reason}>{t(reason)}</li>)}</ul>
            </details>
            {onUse && (
              <button type="button" className="small-button" onClick={() => onUse(item)}
                aria-label={t('Use {name} at {location} in the reservation form', { name: item.resourceName, location: item.storageLocation })}>
                {t('Use this suggestion')}
              </button>
            )}
          </li>
        ))}
      </ol>
      {plan && (
        <div className="table-scroll">
          <table className="reports-table">
            <caption>{t('Advisory allocation plan')} · {t(plan.summary)}</caption>
            <thead><tr><th scope="col">{t('Source')}</th><th scope="col">{t('Quantity')}</th><th scope="col">{t('Travel time')}</th></tr></thead>
            <tbody>
              {plan.steps.map((step) => (
                <tr key={step.resourceInventoryId}>
                  <td>{step.resourceName} · {step.storageLocation}</td>
                  <td>{step.quantity} {t(step.unitOfMeasure)}</td>
                  <td>{step.travelMinutes == null ? '—' : t('about {minutes} min', { minutes: step.travelMinutes })}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <p className="operations-detail">{t('The plan is advice only. Each reservation must be made and approved by authorised staff.')}</p>
        </div>
      )}
    </div>
  )
}
