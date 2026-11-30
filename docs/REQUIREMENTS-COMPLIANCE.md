# SE205.3 requirement compliance matrix

Traced line by line against the coursework brief *SE205.3 Coursework 2026 – AI-Powered Humanitarian
Crisis Management and Aid Coordination Platform* (sections 1–10). The brief itself is not stored in the
repository. Evidence names the implementing code and the automated check that verifies it:

- **Unit/API**: `tests/HumanitarianCrisis.Api.Tests` (xUnit, real HTTP pipeline on SQLite).
- **E2E**: `tests/e2e` (published app on an isolated SQL Server database plus headless Chrome; see its README).
- **Frontend**: `frontend/test` (node:test).

Status values:

- **Done**: implemented and verified.
- **Partial**: implemented with a stated limitation.
- **Report**: belongs to the written report or presentation stage.
- **Blocked**: needs something outside the codebase.

## 1.1 Core platform components

### A. Affected Person / Citizen Portal

| Requirement | Evidence | Status |
|---|---|---|
| Registration and authentication | `AuthController`, Identity, JWT with security-stamp check; E2E registers 10 accounts and signs each in through the browser form | Done |
| Account deactivation and reactivation | `POST /api/staff-roles/deactivate` and `/reactivate` (Admin only; administrators and the caller cannot be suspended). Sign-in returns 403 and existing sessions end immediately; the account and password are kept. `FinalCompletionTests` | Done |
| Household or individual profile | `AccountController` (household size, accessibility needs, language, channel opt-in); `ProfilePage.jsx` | Done |
| Offline-first request capture | `offlineRequests.js`: unfinished form kept per account on the device (7-day expiry, removed on sign-out); offline submissions queued with a device `ClientRequestId` and resent on reconnect. The server returns the original request for a repeated id (unique filtered index), so retries never duplicate. `FinalCompletionTests`, `offlineRequests.test.js` | Done |
| Submit requests with category, urgency, description, location, supporting evidence | `EmergencyRequestsController` (location limited to Sri Lanka), `CaseCoordinationController` evidence upload (JPEG/PNG/WebP/PDF ≤ 5 MB, content-sniffed); `CaseCoordinationTests`, E2E | Done |
| Request food, medicine, shelter, transportation, accessibility assistance or other services | Request types Food, Water, Medicine, Shelter, Rescue, Transport, Accessibility | Done |
| Track status and receive notifications | `/api/emergency-requests/mine`, request timeline (`/history`), in-app, email, SMS and Web Push via the outbox | Done |
| Verified public alerts, approved shelters, service centres, safety guidance | Department of Meteorology feed (`AlertsPage`), staff-published announcements, shelter map and public collection points, official guidance links | Done |
| Multilingual communication and automated assistance through an AI support interface | Help assistant (`SupportAssistant`, `/api/assistant/messages`) in en/si/ta; localised notices | Done (rule-based, not generative) |
| Feedback after assistance | `AssistanceFeedbackController` (once, only after fulfilment) | Done |

### B. Emergency Coordination Dashboard

| Requirement | Evidence | Status |
|---|---|---|
| Create and manage crisis events and operational areas | Crisis reports CRUD with an operational area (`ProvinceId`/`DistrictId` foreign keys, district checked against province) and lifecycle `PUT /api/crisis-reports/{id}/status` (Pending, Active, Contained, Closed; closing is refused while requests are open, and a closed crisis accepts no new requests); Province/District/DS/GN directory; district-scoped announcements. Crisis types include floods, landslides, earthquakes, cyclones, severe storms, droughts, fires, disease outbreaks and mass displacement | Done |
| Review incoming requests and supporting information | Requests list for case readers, evidence download, timeline | Done |
| Classify, prioritise, escalate, assign, merge or close cases | Automatic classification note, AI triage plus human decision, `escalate`, volunteer/resource assignment, `merge` (duplicate kept and cancelled), closure on full delivery, `reopen` with a recorded reason (case roles only; merged duplicates stay closed), `cancel` with a recorded reason (requests with a case history are never hard-deleted) | Done |
| AI urgency and priority with confidence and rationale | `TriageController` (priority, score, confidence label, reasons) | Done |
| Monitor open, overdue, escalated and unresolved requests | `/api/operations-summary` (open, critical, overdue SLA, escalated, average first response) | Done |
| Coordinate across partner organisations | Partner organisations and contributions; supply requests that partners pledge against | Done |
| Operational summaries, workload statistics, resource shortages | Operations analytics dashboard, shortage ranking, crisis briefing | Done |
| Complete timeline of decisions and status changes | `RequestHistory`, recorded automatically on every status, priority, escalation or merge change, plus AI reviews and evidence | Done |

### C. AI Decision-Support Services

| Requirement | Evidence | Status |
|---|---|---|
| Automatic request classification | `RequestClassifier` (en/si/ta keywords); suggestion shown in triage reasons, never applied automatically | Done (advisory) |
| Urgency and priority scoring | `RuleBasedTriageStrategy` with `CategoryBaselineTriageStrategy` fallback | Done |
| Duplicate or near-duplicate detection | `/api/triage/{id}/possible-duplicates`; E2E confirms the duplicate is kept | Done |
| Resource-to-request matching | `OperationalRecommendationEngine` (category match and quantity coverage; shelters also location and suitability) | Done |
| Shelter recommendation | Capacity and suitability (accessibility) scoring | Done |
| Volunteer-to-task matching | Skills, availability window, district; E2E | Done |
| Demand forecasting | `DemandForecastController` | Done |
| Suspicious or anomalous request detection | `AnomalyDetector` signals; donation flags | Done (advisory) |
| Multilingual response and notification generation | `NoticeLocalizer`, assistant, briefings (fixed reviewed templates) | Done (template-based) |
| AI-generated crisis summaries for coordinators | `CrisisBriefing` (`/api/crisis-reports/{id}/briefing?language=`), staff only | Done (template-based) |

All AI features are deterministic rules and statistics behind Strategy interfaces. No external machine-learning or LLM service is called, so no request data leaves the platform. An external model can be added as another `ITriageStrategy`.

### D. Human-in-the-Loop Governance

| Requirement | Evidence | Status |
|---|---|---|
| Approve, modify, reject or defer AI recommendations | `/api/triage/{id}/reviews` (Approve, Override, Reject, Defer; a reason is required for override and reject) | Done |
| Record recommendation, confidence, decision, timestamp, user | `TriageRecommendation` and `TriageReview`; E2E checks the actor and time | Done |
| Critical actions need role-appropriate approval | Cases roles for decisions; Admin-only approvals for money; separation of duties tested | Done |
| Post-incident review of AI-assisted decisions | Triage history, request timeline, AI override rate in analytics and briefings | Done |
| Prevent unauthorised automation | Recommendations never change status, stock or assignments; a second final decision is refused (409) | Done |

### E. Resource and Logistics Management

| Requirement | Evidence | Status |
|---|---|---|
| Manage food, medicine, water, vehicles, volunteers, specialist personnel | Configurable resource types and inventory; volunteer skills | Done |
| Track quantities, availability, allocation, dispatch, utilisation, replenishment | Inventory with optimistic concurrency; allocation states Approved → Dispatched → Delivered; utilisation analytics; supply requests for replenishment | Done |
| Match resources using multiple constraints | Type, unit, available quantity, quantity coverage, road travel time and distance, suitability (wheelchair, medical, child, elderly needs checked against the stock record) and urgency (priority-dependent weights). Shelters add capacity and accessibility. `GET /api/resource-allocations/recommendations/{id}` (Logistics) and the triage view (Cases). `DistanceAwareRecommendationTests`, `OperationalRecommendationEngineTests` | Done |
| Handle shortages and resource conflicts | `ShortageRanking`; over-allocation refused; atomic conditional stock decrement in a serializable transaction. E2E on SQL Server: two simultaneous reservations of the same stock give exactly one 201 and one 409, and stock never goes negative (the deadlock victim was previously returned as 500; fixed) | Done |
| Request assistance from partner organisations | `ResourceRequestsController` (request → partner pledge → receipt) | Done |
| Alternative allocation recommendations | Ranked list marked Recommended / Alternative, plus an advisory split plan across sources (covered and uncovered quantity, slowest travel time, supply-request advice). "Use this suggestion" only pre-fills the reservation form; staff must still reserve | Done |

### F. Shelter Management

| Requirement | Evidence | Status |
|---|---|---|
| Register and manage shelters and assistance centres | `SheltersController` | Done |
| Capacity, occupancy, facilities, accessibility, service availability | Capacity and occupancy with a database check constraint; accessibility text | Done |
| Allocate people by capacity and suitability | Placements; suitability-based shelter recommendation | Done |
| Prevent over-allocation | Check constraint plus API validation; E2E | Done |
| Request more resources when capacity or supplies are short | Shelter supply requests (`ResourceRequests` with `ShelterId`) | Done |

### G. Volunteer Management

| Requirement | Evidence | Status |
|---|---|---|
| Registration and skill profiles | `PUT /api/volunteers/me` | Done |
| Availability scheduling | Availability window and scheduled assignment times | Done |
| Task assignment and acceptance | Accept, Start, Complete, Decline, Cancel; E2E | Done |
| Verification and role-based access | Verification by the volunteer coordinator; Volunteer role | Done |
| AI-assisted volunteer-task matching | `/api/volunteers/requests/{id}/matches` | Done |
| Activity tracking and completion records | Assignment audit history | Done |

### H. Donor and Donation Management

| Requirement | Evidence | Status |
|---|---|---|
| Donor registration and campaign participation | Donations linked to campaigns; donors see their own records | Done |
| Monetary and material donation recording | `DonationsController` | Done (bookkeeping only) |
| Categorisation and allocation | Distributions to requests | Done |
| Campaign and expenditure tracking | Campaigns and expenditures with Admin approval | Done |
| Donor transparency reports | Organisation donation summaries | Done |
| Suspicious donation or allocation flagging | Flags for human review | Done |

### I. Communication Services

| Requirement | Evidence | Status |
|---|---|---|
| Email notifications | SMTP channel, opt-in, ledger, retry; `scripts/Configure-Smtp.ps1` (hidden prompt); `Start-Website.ps1 -EnableMessaging` keeps configured SMTP for local runs | Blocked: no SMTP credentials are configured (checked 26 Nov 2026); live delivery unverified |
| SMS notifications | Twilio channel (null object when disabled); `scripts/Configure-Twilio.ps1` (hidden token prompt, validated SID and E.164 sender) | Blocked: no Twilio credentials are configured (checked 26 Nov 2026); live delivery unverified |
| Push notifications where supported | Web Push with VAPID, service worker and subscription API; E2E: a real subscription in Chrome, the test notice accepted by the push service, unsubscribe on sign-out | Done |
| Application-status updates | Case notices for approval, allocation, delivery, placement, escalation and merge | Done |
| Shelter or assignment notifications | Placement notices to requesters; assignment notices to volunteers (localised) | Done |
| Emergency announcements | `AnnouncementsController` | Done |
| Multilingual communication | en/si/ta in the UI and all external channels | Done (native-speaker review pending) |

### J. Mapping and Location Services

| Requirement | Evidence | Status |
|---|---|---|
| Location capture for requests | Address search (Nominatim) and device location; limited to Sri Lanka | Done |
| Interactive maps | OpenStreetMap district map with shelters and collection points | Done |
| Distance and route calculation through an external service | `/api/routing/route` via OSRM (E2E: Colombo–Kandy 114.4 km, 131 min), labelled straight-line fallback | Done |
| Location-aware resource matching | `ResourceRecommendationService`: stock and shelters ranked by road distance and driving time (one batched OSRM table request per recommendation), with labelled straight-line estimates when routing fails and administrative-area matching when coordinates are missing. Volunteers matched by district. `DistanceAwareRecommendationTests`; E2E against the real OSRM service | Done |
| Geographical reporting and coverage analysis | District analytics, `coverage.csv` | Done |

## 2. Backend services and data architecture

| Requirement | Evidence | Status |
|---|---|---|
| ASP.NET Web API with justified architecture | Modular monolith (`backend/`) | Done (justification: Report) |
| 2.1 Database: users, roles, permissions, organisations, crises, areas, requests, request histories, AI decisions, shelters, resources, dispatch, volunteers, donations, notifications, mapping references, audit, KPIs | EF Core migrations on SQL Server (11 migrations; the two added on this branch are additive) | Done: role grants and revocations, deactivation and reactivation are stored in `AdministrativeAuditEvents` (`GET /api/staff-roles/audit`); KPIs are computed live with date filters rather than snapshotted |
| 2.2 APIs for every listed area | 148 operations ([API-ENDPOINTS.md](API-ENDPOINTS.md)) | Done |
| 2.3 JWT, RBAC, hashing, HTTPS, validation, secure upload, audit, sensitive-data protection, rate limiting, API- and logic-level checks | See [API.md](API.md); E2E security probes (tampered JWT, role revocation, SQL-injection text, disguised upload, rate limit 429) | Done (TLS terminates at the host) |
| 2.4 Graceful degradation, retry and timeout, duplicate prevention, transactions, notification recovery, partial workflows | Geocoding, routing, weather and triage fallbacks; outbox retry; unique ledger keys; concurrency tokens; merge and allocation guards | Done |

## 3. External integrations

| Requirement | Evidence | Status |
|---|---|---|
| 3.1 AI service integration (classification, scoring, multilingual text, matching, forecasting, suspicious activity, response generation) | In-process strategies (see C) | Done (no external AI provider) |
| 3.2 Email, SMS, push | See I | Push done; email and SMS blocked on credentials |
| 3.3 Mapping provider, geocoding and reverse geocoding, routing | OpenStreetMap tiles, Nominatim, OSRM route and table services: 1-hour cache per pair, 1 request/s gate, timeout, 60 s circuit breaker after a failure, origin coarsened to about 110 m before leaving the platform | Done |
| 3.4 Optional payment | Not implemented by design; donations are bookkeeping only | Not attempted (optional) |

## 4. Development tasks

| Requirement | Evidence | Status |
|---|---|---|
| Role-based UIs | Menus match permissions for all 10 roles (browser E2E) | Done |
| Responsive (desktop, tablet, mobile) | No horizontal overflow at 320, 360, 375, 390, 412, 430, 768, 1024, 1366, 1440 and 1920 px; the mobile menu opens with `aria-expanded` at every mobile width | Done |
| Client-side validation, secure authentication, error feedback | Form constraints, evidence pre-checks, problem details | Done |
| Accessible interfaces | Labels, skip link, focus styles, reduced motion; axe-core WCAG A/AA scan of every page: 0 violations | Partial: automated only, no formal WCAG audit |
| Dashboard visualisations | Analytics dashboard, statistics, briefings | Done |
| Paging, filtering, sorting, search at scale | `GET /api/emergency-requests/search` (server-side), staff requests screen | Done |
| Usability testing and evidence-based improvements | — | Report (needs real participants) |
| OOP, design patterns, Swagger/OpenAPI | [DESIGN-PATTERNS.md](DESIGN-PATTERNS.md); `/swagger` | Done |
| Unit, integration and UAT testing | Final integration: 232/232 backend tests, 55/55 frontend tests and 260/260 executed SQL Server/browser E2E checks; 4 blocked and 4 not tested are retained as limitations (see [FINAL-TEST-REPORT.md](FINAL-TEST-REPORT.md)) | Done |
| UAT: submit → review → AI recommendation → approve/override → allocate resource/shelter → notify → complete and audit | `tests/e2e` follows exactly this flow on SQL Server | Done |

## 5. Deliverables (prototype)

Every prototype item is delivered:

- citizen portal
- coordination dashboard
- logistics
- shelters
- volunteers
- administration
- ASP.NET API
- SQL Server
- AI features
- communication integration (Web Push verified live; in-app always)
- mapping integration (OpenStreetMap, Nominatim, OSRM)
- Postman and Swagger

The report sections (diagrams, decisions, evidence, individual contributions) are **Report**.

## 7. Advanced requirements

| # | Requirement | Evidence | Status |
|---|---|---|---|
| 1 | AI recommendations reviewable and overridable | Triage reviews | Done |
| 2 | Audit record with recommendation, confidence, action, time | `TriageReview`; timeline | Done |
| 3 | Duplicates identified, never auto-deleted | Duplicate check plus merge that keeps and cancels the duplicate | Done |
| 4 | Allocation considers multiple constraints | Recommendation engine | Done |
| 5 | Shortage with competing urgent requests | `ShortageRanking` | Done |
| 6 | No duplicate notifications on reprocessing | Unique `(EventKey, Channel)` ledger; per-device push; tests | Done |
| 7 | Temporary failure of an AI, mapping or communication service | Triage fallback strategy, geocoding 503, routing straight-line, outbox retry | Done |
| 8 | Asynchronous or event-driven workflow | Transactional outbox and dispatcher | Done |
| 9 | Operational metrics | Unresolved, overdue, escalated, average response, utilisation, occupancy, AI override rate | Done |

## 9–10. Submission and technical expectations

| Requirement | Status |
|---|---|
| README with installation, configuration, API information, known limitations | Done |
| README "test credentials" | Done safely: `scripts/New-DemoAccounts.ps1` creates one account per role on a local Development site and stores the random passwords only in the user's profile. The README explains how; no credentials are committed. |
| Repeatable test scenario for critical features | Done (`tests/e2e`) |
| Third-party services documented (service, method, limits, privacy, fallback) | Done ([API.md](API.md#external-integrations)) |
| Git traceability | Done; branch and PR history preserved |

## Bonus features delivered

- AI-generated multilingual crisis briefings
- Demand forecasting dashboard
- Explainable AI reasons
- Duplicate check and merge
- Volunteer recommendation engine
- Anomaly signals
- Cross-organisation supply requests
- Shortage scenario simulation (`POST /api/shortages/simulation`): stock changes and hypothetical demand applied to an in-memory copy; nothing is saved, reserved or sent
- Offline-first, mobile-friendly request capture with duplicate-safe synchronisation
