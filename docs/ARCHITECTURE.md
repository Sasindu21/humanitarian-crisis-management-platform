# HUMANAID architecture and database

## System overview

HUMANAID is a **modular monolith**: one ASP.NET Core (.NET 10) Web API, one SQL Server database and one
React 19 single-page client, deployed together.

```
Browser (React 19 + Vite SPA, service worker for push)
   │  HTTPS, JWT bearer
   ▼
ASP.NET Core API  ── Identity + JWT (role claims, security-stamp check on every request)
   │                 Rate limiting, validation, problem details, security headers, audit log
   │  Controllers (35) ─► Operations / Analytics / Services (business rules, AI strategies)
   │                       │
   │                       ├─► Transactional outbox ─► OutboxDispatcher (background)
   │                       │       ├─ InAppNotificationSubscriber
   │                       │       └─ ExternalChannelSubscriber ─► Email (SMTP) · SMS (Twilio) · Web Push (VAPID)
   │                       └─► External: OpenStreetMap tiles, Nominatim geocoding, OSRM routing,
   │                                     Department of Meteorology CAP feed
   ▼
SQL Server (EF Core 10, 12 migrations, 40 tables)
```

### Why a modular monolith

Chosen against both the functional and non-functional requirements:

- **Transactions:** every critical workflow writes several aggregates atomically. A triage decision, for example, changes the request, adds a review, adds history and adds an outbox event. One database transaction is simpler and safer than distributed sagas at this scale.
- **Team and hosting:** a coursework team and a single low-cost host need one deployable unit.
- **Separation:** boundaries are kept in code instead. Each area has its own controllers, business rules (`Operations/*`), integration services (`Services/*`) and access groups (`OperationsAccess`). AI and notification providers sit behind interfaces (`ITriageStrategy`, `INotificationChannel`), so they could be split out later without changing workflows.
- **Asynchronous parts:** they are isolated through the transactional outbox, so slow providers never block requests.

## Request flow (major workflow)

1. **Citizen submits a request:** `POST /api/emergency-requests` validates type, priority, quantity and Sri Lanka coordinates. `RequestHistory` records "Submitted".
2. **Citizen attaches evidence (optional):** content-sniffed, at most 5 MB, stored in `RequestEvidence`.
3. **Case manager runs AI triage:** `POST /api/triage/{id}`. A strategy produces priority, score, confidence and reasons. `RequestClassifier` adds an advisory category check. The recommendation is stored as pending.
4. **Human decision:** `POST /api/triage/{id}/reviews` (Approve, Override, Reject or Defer). The review records actor and time; the request becomes Approved; an outbox event is written in the same transaction.
5. **Logistics allocates stock:** `POST /api/resource-allocations`, then Dispatched, then Delivered (concurrency tokens; never more than stock). Full delivery sets the request to Fulfilled.
6. **Shelter and volunteers:** shelter placement (capacity check constraint) or volunteer assignment (verified, available, no overlap). The volunteer is notified.
7. **Notifications:** `OutboxDispatcher` delivers each event to in-app, email, SMS and push. The unique `(EventKey, Channel)` ledger prevents duplicates; failures retry with back-off.
8. **Closure and review:** the citizen gives feedback, and the timeline (`/history`) plus the triage history support post-incident review.

## Database

EF Core code-first with migrations (`backend/Data/Migrations`); SQL Server in all environments except the
automated tests (SQLite in-memory). Main groups:

| Area | Tables |
|---|---|
| Identity and access | `AspNetUsers` (profile, language, channel opt-in), `AspNetRoles` (10), `AspNetUserRoles`, claims, tokens |
| Crisis and cases | `CrisisReports`, `EmergencyRequests` (row version, escalation, merge link), `RequestHistory`, `RequestEvidence`, `AssistanceFeedback` |
| AI governance | `TriageRecommendations` (row version, priority, score, confidence, reasons JSON, method, state), `TriageReview` (action, priority, note, actor, time) |
| Logistics | `ResourceTypes`, `ResourceInventories` (concurrency check), `ResourceAllocations`, `ResourceRequests` (supply requests) |
| Shelters | `Shelters` (CHECK capacity/occupancy, coordinates in Sri Lanka), `ShelterPlacements` |
| Volunteers | `VolunteerProfiles`, `VolunteerAssignments`, `VolunteerAssignmentAudits` |
| Donations | `ReliefOrganizations`, `DonationCampaigns`, `DonationRecords`, `DonationMovements`, `DonationExpenditures`, `DonationAuditEvents` |
| Communication | `OutboxEvents`, `CaseNotifications`, `CommunicationDeliveries` (unique EventKey+Channel), `WebPushSubscriptions` (unique endpoint hash), `EmergencyAnnouncements` |
| Locations | `Provinces` (9), `Districts` (25), `DSDivisions` (339), `GNDivisions` (13,978) from Survey Department COD-AB v03 |

Design decisions:

- **Restrictive deletes everywhere.** History is never cascaded away; only a person's push subscriptions cascade with their account.
- **No soft-delete flags on cases.** Merges cancel the duplicate and keep it.
- **Concurrency.** Row-version or concurrency tokens on requests, triage, inventory, supply requests and shelters. Conflicts return 409.
- **Uniqueness.** Unique indexes enforce idempotency (`CaseNotifications.EventKey`, `CommunicationDeliveries(EventKey, Channel)`, `WebPushSubscriptions.EndpointHash`) and business uniqueness (province code; district and DS/GN codes within their parent; one feedback per request).
- **Evidence storage.** Files are stored in the database (`varbinary(max)`) so backups contain them and nothing is served from the web root.
- **Additive migrations only on this branch.** Both new migrations only create tables, columns and indexes.

## Front end

- **Structure:** React 19 with Vite. `App.jsx` holds the shell (sidebar, language switcher, role-aware navigation from `workspaceAccess.js`). Every page except the dashboard is lazy-loaded, so the initial chunk is about 281 kB (85 kB gzip).
- **Translation:** `i18n.js` translates with English text as the key (`locales/si.js`, `locales/ta.js`); `colomboDateTime()` formats dates in the selected language and the Sri Lanka time zone.
- **Data access:** `authenticatedFetch` adds the JWT and signs out on 401. Session tokens live in `sessionStorage`, so closing the tab ends the session.
- **Service worker:** `public/sw.js` only shows push notifications and never caches API data.

## Key folders

| Path | Contents |
|---|---|
| `backend/Controllers` | HTTP endpoints, `[Authorize(Roles = OperationsAccess.*)]` |
| `backend/Operations` | Business rules: access groups, triage, classification, shortages, anomaly signals, briefings, assistant, notices |
| `backend/Analytics` | Analytics queries and the caching decorator |
| `backend/Events` | Outbox, dispatcher, subscribers |
| `backend/Services` | Integrations: SMTP, SMS, Web Push, geocoding, routing, weather |
| `frontend/src` | Pages, panels, translations |
| `tests/HumanitarianCrisis.Api.Tests` | xUnit API and unit tests |
| `tests/e2e` | SQL Server, browser, accessibility and load tests |
| `scripts` | Launcher, release, VAPID keys, demo accounts, OpenAPI → Postman |
| `deploy` | Docker Compose, Caddy, environment template |
