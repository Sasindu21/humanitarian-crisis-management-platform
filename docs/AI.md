# HUMANAID AI decision support

**What it is:** deterministic, explainable rules, statistics and fixed multilingual templates behind
replaceable interfaces.

**What it is not:** a trained machine-learning model or a generative language model. No request data is sent
to an external AI service.

Every output is **advisory**. No AI component changes a request's status, reserves stock, assigns people
or sends money; an authorised human does, and that decision is recorded.

## Components

| SE205.3 requirement | Component | How it works | Output shown to staff |
|---|---|---|---|
| Urgency and priority scoring | `RuleBasedTriageStrategy` (`TriageRules`) | Clause-aware keyword rules in English, Sinhala and Tamil (threat to life, vulnerable people, medical need) with negation and uncertainty handling, plus request type and affected-people bonuses | Priority, score 0–100, confidence label, numbered reasons, method version |
| Fallback when the primary strategy fails | `CategoryBaselineTriageStrategy` via `TriageStrategyFactory.CreateFallback` | Priority from request type only | Marked "Needs verification" |
| Automatic classification | `RequestClassifier` | Category keyword counts in en/si/ta; a tie gives no suggestion | A reason line: "agrees", "suggests X but the requester selected Y", or "no clear category". The category itself is never changed |
| Duplicate detection | `TriageController` possible-duplicates | Same crisis and type, token overlap on Unicode letters and digits | Candidate list; staff may **merge**, which keeps and cancels the duplicate |
| Suspicious or anomalous requests | `AnomalyDetector` | Request bursts from one account, locations spread across districts, a new account submitting Critical requests, unusual quantities | Signals with explanations; never rejects |
| Resource matching | `OperationalRecommendationEngine`, `ResourceRecommendationService` | Type and unit match; score = 100 x (proximity weight x nearness + coverage weight x quantity coverage + 0.15 x suitability). Weights by priority: Critical 45/40, High 40/45, Medium 30/55, Low 20/65. Nearness = 1 - travel minutes / 240 (OSRM driving time; when routing fails, straight-line km x 1.4 at 35 km/h, labelled as an estimate) | Ranked Recommended/Alternative list with reasons, travel data and an advisory split plan; never reserves stock |
| Shelter recommendation | same | Capacity coverage, location match, accessibility suitability | Ranked shelters with reasons |
| Volunteer matching | same | Skills for the request type, district, availability window, no overlap | Ranked volunteers |
| Shortage handling | `ShortageRanking` | Groups competing open requests where demand exceeds stock; orders by priority, then waiting time, then request number; proposes a split | Advisory proposed quantities (not reserved) |
| Demand forecasting | `DemandForecastController` | Persistence forecast: the previous complete week's requests and quantities per type and unit, carried forward as next week's estimate (independent of stock) | Forecast table |
| Multilingual crisis briefing | `CrisisBriefing` | Fixed sentences filled with live counts (open, critical, escalated, overdue, needs, shelters, supplies, AI override rate) | 6–7 lines in en/si/ta ending "verify before sharing" |
| Citizen help assistant | `SupportAssistant` | Intent keywords in en/si/ta; **danger is checked first** and always returns emergency numbers (119, 1990, 110, 117) | Fixed reviewed guidance plus a link to the right page; messages are not stored |
| Multilingual notifications | `NoticeLocalizer` | Fixed translations of each notice; unknown text stays English (never machine-translated) | Email, SMS and push in the user's language |

## Human-in-the-loop governance

1. A recommendation is created in state **Pending**. It is visible in **AI triage review** with its reasons.
2. A Case Manager, Coordinator or Admin chooses **Approve**, **Override** (new priority plus a reason), **Reject** (reason required) or **Defer**. Only one final decision is allowed (a second returns 409).
3. Each decision stores the original recommendation, score, confidence, method, the action, the replacement priority, the note, the reviewer's ID and the time (`TriageReview`). The request timeline shows it as `AiReview*`.
4. Post-incident review uses the triage history, the request timeline, and the **AI override rate** in analytics and briefings.

## Evidence

- **Unit and API:** `OperationalRecommendationEngineTests`, `OperationalRecommendationsApiTests`, `CommunicationAndDecisionSupportTests`, `CaseCoordinationTests` (classifier, briefings, assistant).
- **End to end on SQL Server:**
  - recommendation with score, confidence and reasons;
  - logistics refused to approve;
  - approve, override with a reason, reject;
  - second decision refused;
  - duplicate flagged and merged, not deleted;
  - matching returns the volunteer;
  - Sinhala briefing;
  - Tamil danger message returns emergency numbers.

## Limitations

- Keyword rules cannot understand context the way a trained model can. Sinhala and Tamil keyword lists need native-speaker review and field data to tune.
- Confidence is a calibrated label, not a statistical probability.
- An external model (for example a hosted LLM classifier) can be added as another `ITriageStrategy`. It would then need a privacy review, because request descriptions contain personal information.

## Distance-aware recommendations: limits

- These are fixed rules, not a trained model. The weights and constants are design choices, not values calibrated on outcomes, and the score is not a probability.
- OSRM driving times come from OpenStreetMap road data. They ignore traffic, flood damage and road closures, so staff must confirm the route.
- Straight-line fallbacks are labelled in the API (`distanceSource`, `travelTimeEstimated`) and in the UI.
- Requests without coordinates fall back to GN division and district matching, and the response says so.
