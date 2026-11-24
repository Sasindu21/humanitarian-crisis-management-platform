# HUMANAID operations guide

The SE205.3 implementation uses a React workspace and an authenticated ASP.NET Core API with SQL Server. This integration checkout includes both the frontend and backend. The branches below record where the components were developed.

| Component | Branch |
| --- | --- |
| React workspace and district map | `feature/frontend-operations-20261118` |
| Identity, operations APIs and SQL migrations | `feature/operations-api-20261118` |
| Optional teammate training service | `feature/ai-testing` |

## Start the API

Install the .NET 11 SDK, SQL Server, and Node.js 24 or newer. Use a disposable local database and synthetic accounts for coursework demonstrations.

To build and serve the complete website from this checkout, run `./scripts/Start-Website.ps1 -SqlServer localhost -Database HUMANAID_Coursework_Demo` from the repository root. Open `http://localhost:5110` once the server is listening. Adjust the SQL Server instance name to match your installation.

```powershell
cd backend
$env:ConnectionStrings__DefaultConnection = 'Server=localhost;Database=HUMANAID_Local_Demo;Integrated Security=True;TrustServerCertificate=True'
$env:Jwt__Key = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
$env:Jwt__Issuer = 'HUMANAID-Local'
$env:Jwt__Audience = 'HUMANAID-Local'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Operations__MigrateOnStartup = 'true'
dotnet run --no-launch-profile --urls http://127.0.0.1:5000
```

Reuse the signing key for local restarts. The API applies pending EF Core migrations when explicitly enabled, then ensures the four Identity roles exist. For shared deployments, run reviewed migrations separately and keep startup migration disabled. Configure HTTPS and encrypted SQL transport. Store connection credentials and JWT configuration in the host's secret store.

Open `http://127.0.0.1:5000/swagger` in Development for the API contract. Registration creates a Viewer. To provision a local test administrator, register a synthetic account, stop the API, set `Operations__GrantAdminEmail` to the account's email in that terminal, and start the API once. Remove that variable before subsequent starts. Use **Assign roles** to grant Coordinator or Volunteer to another registered account. Sign in again after receiving a role so the JWT carries it.

## Data and decision flow

```mermaid
flowchart LR
    UI[React workspace] -->|Bearer JWT| API[ASP.NET Core API]
    API --> DB[(SQL Server)]
    API -->|Public CAP RSS| Weather[Department of Meteorology]
    UI -->|Public district or shelter directions| OSM[OpenStreetMap]
    Citizen[Citizen submits a case] --> Pending[Pending request]
    Pending --> Rules[Rule-based recommendation]
    Rules --> Review[Authorized human review and audit]
    Review -->|Approved or overridden| Reserve[Coordinator reserves stock]
    Reserve --> Dispatch[Coordinator records dispatch and delivery]
    Review --> Notice[Account-specific in-app updates]
    Reserve --> Notice
    Dispatch --> Notice
```

The Identity, assistance request, and inventory work was integrated from the existing local database checkout. The authenticated triage endpoint adapts the teammate rules from `feature/ai-testing` commit `4523b59`. It preserves the original recommendation, rationale, score, confidence signal, rule version, creator, and timestamp. Each decision records the signed-in actor, action, resulting priority where applicable, reason, and timestamp. Defer keeps the review open. Approval or override marks the request approved. Rejection closes that recommendation and leaves the request pending for follow-up. Stock reservation and dispatch require distinct coordinator actions. SQL row versions guard concurrent final reviews.

The reservation transaction validates stock, request status, outstanding amount, resource type and unit. Cancelling a reservation restores stock. Shelter placement conditionally increments occupancy in SQL and writes the placement and notification in the same transaction. Releasing a placement is idempotent.

## API and access

| Feature | Entry points | Access |
| --- | --- | --- |
| Identity | `/api/auth/register`, `/api/auth/login`, `/api/staff-roles` | Public signup and sign-in. Role grants require Admin. |
| Crisis reports | `/api/crisis-reports` | Signed-in read/create. Staff edit/delete. |
| Assistance | `/api/emergency-requests`, `/api/emergency-requests/mine` | Signed-in intake and own records. Staff see the queue and older records without an owner. |
| Stock | `/api/resource-types`, `/api/resource-inventories`, `/api/resource-allocations` | Admin and Coordinator |
| Shelters | `/api/shelters`, `/api/shelters/{id}/placements` | Signed-in directory. Staff manage sites and placements. |
| Volunteers | `/api/volunteers/me`, `/api/volunteers/{id}/verification`, `/api/volunteers/{id}/assignments` | Account-owned profile and completion. Staff verification and assignment. |
| Organizations and donations | `/api/organizations`, `/api/organizations/{id}/donations`, `/api/organizations/{id}/donations/summary` | Signed-in directory and aggregate counts. Staff register organizations and record contributions. |
| Triage | `/api/triage`, `/api/triage/{requestId}`, `/api/triage/{id}/reviews` | Admin and Coordinator |
| Communications | `/api/notifications`, `/api/notifications/{id}/read`, `/api/weather-advisories/{language}` | Account-owned case notices. Public official weather feed supports en, si and ta. |

## Demonstration and UAT script

1. Register separate synthetic Viewer and Coordinator accounts. Use the local Admin to grant Coordinator.
2. As Viewer, create a flood report with public district information. Submit a related Water request in litres. Confirm the receipt and own request history.
3. As Coordinator, generate a recommendation in **AI triage review**. Inspect rationale and confidence, defer, and override with a reason. Verify the original recommendation is still displayed.
4. Register a resource type in litres and add stock. Reserve it for the approved request, then record dispatch and delivery. Verify inventory and request status.
5. As Viewer, open **Alerts**, check the case updates and mark one as read. Verify a second Viewer cannot see those updates.
6. Register a shelter with public coordinates, approve a Shelter request, place and release a group, and inspect the shelter on the map. Try exceeding the available capacity.
7. Save a volunteer profile on another account. Verify and assign it as Coordinator, then complete it as the profile owner. Register a relief organization, record a synthetic contribution, and compare public aggregate counts with staff records.

Run `dotnet build backend/HumanitarianCrisis.Api.csproj -c Release`. Backend CI builds the API, starts SQL Server, applies migrations and exercises the API with synthetic accounts. To run the HTTP tests locally, set `OPERATIONS_TEST_URL`, `OPERATIONS_TEST_ADMIN_EMAIL` and `OPERATIONS_TEST_ADMIN_PASSWORD` for the isolated loopback API and run `node --test tests/operations-api.test.mjs`.

Run `npm ci`, `npm run lint`, `npm test` and `npm run build` in the frontend checkout. Assess the walkthrough at desktop and mobile widths. Capture Swagger, migration, CI and UI results, AI decisions, and each contributor's reviewed Git work for the report and presentation.

## Limits to record in the report

- English rules yield a heuristic priority score and qualitative confidence. Accuracy measurement, multilingual triage and case reopening after a final rejection remain open.
- The map covers 25 districts and recorded public shelter points. OpenStreetMap opens directions externally. Live vehicles, in-app route distances, and comprehensive DS/GN data remain open. SQL retains the DS/GN relationships.
- Official weather advisories are cached at the API for two minutes. Other hazards link to the Disaster Management Centre. Case notifications are in-app. Password recovery supports SMTP after [private configuration](PASSWORD-RECOVERY.md). SMS and push delivery are outside the current prototype. [Official CAP and RSS documentation](https://was.meteo.gov.lk/api-docs)
- Donations record contributions received externally. Payment processing and finance reconciliation remain open. The aggregate view exposes counts without donor data.
- The shared crisis list assumes public incident details. Formal UAT, production security review, accessibility audit and load testing remain open.
