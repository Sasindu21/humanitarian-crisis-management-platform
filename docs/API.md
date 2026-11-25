# HUMANAID API guide

The backend is an ASP.NET Core Web API (.NET 10) over SQL Server. Every operation is listed in
[API-ENDPOINTS.md](API-ENDPOINTS.md), generated from the live OpenAPI document.

| Resource | Where |
|---|---|
| OpenAPI document | `GET /openapi/v1.json` (Development) |
| Swagger UI | `/swagger` (Development) |
| Postman collection | [`postman/HUMANAID.postman_collection.json`](postman/HUMANAID.postman_collection.json) |
| Regenerate both | `python scripts/openapi-to-postman.py openapi.json docs/postman/HUMANAID.postman_collection.json docs/API-ENDPOINTS.md` |

## Authentication

1. `POST /api/auth/register` creates an Affected Person / Citizen account (role `Viewer`). Public
   registration can never grant another role.
2. `POST /api/auth/login` returns `accessToken` (JWT, 60 minutes) and the user's roles.
3. Send `Authorization: Bearer <token>` on every other request.

Tokens carry one `role` claim per role and a `security_stamp` claim. The stamp is checked on every
request, so revoking a role, resetting a password or locking an account ends existing sessions
immediately. Passwords are hashed by ASP.NET Core Identity (PBKDF2). Five failed sign-ins lock the
account for 15 minutes.

In Postman, set `email` and `password` in a **local environment** (never in the collection), run
`POST /api/auth/login`, and the test script stores the token in `{{token}}` and checks that the JWT
carries role claims.

## Permission matrix

The nine SE205.3 actors map to these roles. Existing role names were kept so current accounts keep
working. Rules are enforced in the API with `[Authorize(Roles = …)]` and in business logic (for
example which records a list returns). The frontend hides what a role cannot use, but hidden UI is
never the security boundary.

| Coursework actor | Role |
|---|---|
| System Administrator | `Admin` |
| Emergency Coordinator | `Coordinator` |
| Incident / Case Manager | `CaseManager` |
| Resource and Logistics Manager | `LogisticsManager` |
| Shelter Administrator | `ShelterAdministrator` |
| Volunteer Coordinator | `VolunteerCoordinator` |
| Donor / Funding Officer | `FundingOfficer` |
| Partner Organisation Officer | `PartnerOfficer` |
| Affected Person / Citizen | `Viewer` |
| (registered volunteer) | `Volunteer` |

| Area (group in `OperationsAccess`) | Admin | Coord. | Case | Logistics | Shelter | Vol. coord. | Funding | Partner | Citizen / Volunteer |
|---|---|---|---|---|---|---|---|---|---|
| Dashboards, summary, analytics, forecast, coverage report (`Staff`) | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — |
| Crisis reports and requests: manage, AI triage review, announcements (`Cases`) | ✓ | ✓ | ✓ | — | — | — | — | — | — |
| Read all assistance requests, requests CSV (`CaseReaders`) | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | own only |
| Resource types, inventory, allocations, shortages (`Logistics`) | ✓ | ✓ | — | ✓ | — | — | — | — | — |
| Shelter registration and placements (`Shelters`) | ✓ | ✓ | — | — | ✓ | — | — | — | read only |
| Volunteer verification, matching, assignments (`Volunteers`) | ✓ | ✓ | — | — | — | ✓ | — | — | own profile |
| Campaigns, donations, collections, expenditure (`Funding`) | ✓ | ✓ | — | — | — | — | ✓ | — | own records |
| Donation audit trail (`FundingAudit`) | ✓ | — | — | — | — | — | ✓ | — | — |
| Register partner organisations (`Partners`) | ✓ | ✓ | — | — | — | — | — | ✓ | — |
| Partner contribution records (`PartnerContributions`) | ✓ | ✓ | — | — | — | — | ✓ | ✓ | — |
| Approve campaigns, donations, expenditure | ✓ | — | — | — | — | — | — | — | — |
| User roles, notification channels, DS/GN import | ✓ | — | — | — | — | — | — | — | — |
| Submit requests, profile, feedback, read alerts and notifications | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |

Admin and Coordinator kept every permission they had before the matrix was introduced; each
specialist role was added only to its own area. Approvals remain Admin-only so that recording and
approving money are separate duties. `tests/HumanitarianCrisis.Api.Tests/RolePermissionMatrixTests.cs`
checks this table through the real JWT pipeline for all ten roles.

Administrators manage roles with `GET/POST/DELETE /api/staff-roles`. `Admin` itself cannot be granted
or revoked through the API.

## Conventions

- JSON bodies; validation errors return `400` with RFC 9457 `application/problem+json` and an `errors`
  object. Domain conflicts (stale data, illegal transitions, duplicate submissions) return `409` with a
  `message`. Missing or other people's records return `404`.
- Optimistic concurrency on requests, stock, shelters and assignments; a `409` asks the client to refresh.
- Rate limits per client IP: login 10 / 15 min, registration 5 / hour, password recovery 5–10 / 15 min,
  and geocoding 20 / minute per user. Exceeding them returns `429` with `Retry-After`.
- Staff mutations are written to the `AdministrativeAudit` log with actor id, endpoint and status code.
- Coordinates must fall inside Sri Lanka (latitude 5.7–10.1, longitude 79.4–82.1).

## External integrations

| Integration | Behaviour when unavailable |
|---|---|
| Email (SMTP, `Email:Smtp:*`) | Deliveries recorded as `Skipped/NotConfigured`; failures retried by the outbox with back-off |
| SMS (`Sms:Provider=Twilio`, `Sms:Twilio:*`) | Disabled by default (null object); recorded as `Skipped/NotConfigured` |
| Geocoding (OpenStreetMap Nominatim) | `503` with "enter the location manually"; cached 24 h, 1 request/second, Sri Lanka only |
| Map tiles and directions (OpenStreetMap) | Map degrades to lists; directions open in a new tab |
| Weather (Department of Meteorology CAP feed) | Cached 2 minutes; the page shows official links when the feed fails |

Email and SMS go only to people who opted in on **My profile**, in their preferred language. The
`CommunicationDeliveries` ledger stores channel, status, reason, attempts and timestamps, never the
message text or contact details, and its unique `(EventKey, Channel)` index prevents duplicate messages.

To enable SMS for a demonstration, set these as environment variables or user secrets (never in
`appsettings.json` or Git): `Sms__Provider=Twilio`, `Sms__Twilio__AccountSid`,
`Sms__Twilio__AuthToken`, `Sms__Twilio__FromNumber`. A Twilio trial account can send only to
verified numbers.
