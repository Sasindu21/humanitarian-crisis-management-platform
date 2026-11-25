# HUMANAID operations guide

The SE205.3 implementation uses a React workspace and an authenticated ASP.NET Core API with SQL Server. This integration checkout includes both the frontend and backend. The branches below record where the components were developed.

| Component | Branch |
| --- | --- |
| React workspace and district map | `feature/frontend-operations-20261118` |
| Identity, operations APIs and SQL migrations | `feature/operations-api-20261118` |
| Optional teammate training service | `feature/ai-testing` |

## Start the API

Install the .NET 10 SDK, SQL Server with `sqlcmd`, and Node.js 24 or newer. The checked-in SQL connection default and website launcher use the verified isolated database `HUMANAID_FinalIntegration_20261124`; neither targets `HumanitarianCrisisDB`.

For the complete production frontend + API on one local origin, double-click `START-WEBSITE.cmd` or run `.\START-WEBSITE.cmd` from the repository root. The script verifies that the isolated database already exists, builds the frontend, synchronizes its referenced hashed assets into `backend/wwwroot`, applies any pending EF migrations to that database, then starts the API and static site at **http://localhost:5110**. Keep the console open. If using SQL Express, pass its instance name through, for example `.\START-WEBSITE.cmd -SqlServer '.\SQLEXPRESS'`; the database name is deliberately fixed to the verified isolated target.

The launcher disables password-recovery email delivery even if SMTP credentials exist in User Secrets or the environment. No real emails are sent by this integration startup. SMTP remains pending explicit approval.

For frontend development with Vite, start the API separately at its launch-profile URL `http://localhost:5083`, then run `npm run dev` in `frontend`. Vite serves `http://localhost:5173` and proxies `/api/*` to `http://localhost:5083`. The single-command launcher instead serves the production bundle and API together on port 5110.

```powershell
cd backend
$env:ConnectionStrings__DefaultConnection = 'Server=localhost;Database=HUMANAID_FinalIntegration_20261124;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
$env:Jwt__Key = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
$env:Jwt__Issuer = 'HUMANAID-Local'
$env:Jwt__Audience = 'HUMANAID-Local'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Operations__MigrateOnStartup = 'true'
$env:PasswordReset__FrontendOrigin = ''
$env:Email__Smtp__Host = ''
$env:Email__Smtp__Username = ''
$env:Email__Smtp__Password = ''
$env:Email__Smtp__Sender = ''
dotnet run --no-launch-profile --urls http://127.0.0.1:5110
```

Reuse the signing key for local restarts. The API applies pending EF Core migrations when explicitly enabled, then ensures the four Identity roles exist. For shared deployments, run reviewed migrations separately and keep startup migration disabled. Configure HTTPS and encrypted SQL transport. Store connection credentials and JWT configuration in the host's secret store.

Open `http://127.0.0.1:5110/swagger` in Development for the API contract. Registration creates a Viewer. To provision a local test administrator, register a synthetic account, stop the API, set `Operations__GrantAdminEmail` to the account's email in that terminal, and start the API once. Remove that variable before subsequent starts. Use **Assign roles** to grant Coordinator or Volunteer to another registered account. Sign in again after receiving a role so the JWT carries it.

## Isolated SQL Server integration database

Final integration verification used the isolated SQL Server database `HUMANAID_FinalIntegration_20261124`, after checking that the name was absent before its creation. It now contains synthetic smoke-test records and is not an empty baseline. Do not point these commands at `HumanitarianCrisisDB` or another database containing existing records.

The single-command launcher is deliberately restricted to that exact verified database. For a fresh local setup, choose a new unique name, keep the existence guard below, and use the manual EF migration procedure. The launcher will reject a custom database name; start the API directly with the new connection string instead. Never reuse an existing target without confirming that it is the intended disposable HUMANAID database.

```powershell
$DatabaseName = 'HUMANAID_FinalIntegration_20261124'
if ($DatabaseName -notmatch '^HUMANAID_FinalIntegration_[A-Za-z0-9_]+$') { throw 'Use an isolated HUMANAID_FinalIntegration_* database name.' }
$check = sqlcmd -S localhost -E -d master -h -1 -W -Q "SET NOCOUNT ON; SELECT CASE WHEN DB_ID(N'$DatabaseName') IS NULL THEN 'ABSENT' ELSE 'EXISTS' END"
if ($check.Trim() -ne 'ABSENT') { throw 'Choose a new isolated database name; existing databases are never reused.' }
sqlcmd -S localhost -E -d master -b -Q "IF DB_ID(N'$DatabaseName') IS NOT NULL THROW 51000, 'Target exists; refusing to alter it.', 1; CREATE DATABASE [$DatabaseName];"

$env:ConnectionStrings__DefaultConnection = "Server=localhost;Database=$DatabaseName;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
$env:Jwt__Key = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
$env:Jwt__Issuer = 'HUMANAID-Local'
$env:Jwt__Audience = 'HUMANAID-Local'
$env:Operations__MigrateOnStartup = 'false'
dotnet ef database update --project backend\HumanitarianCrisis.Api.csproj --startup-project backend\HumanitarianCrisis.Api.csproj
```

After creating and migrating a fresh custom database, start the API directly with its connection string and the remaining local environment configuration above. Do not change the launcher's fixed-database guard to make it accept another target.

Keep the connection string and signing key in process environment variables or a local secret store, never in source control. Start the API against that same connection so `IdentityRoleSeeder` creates Admin, Coordinator, Volunteer, and Viewer. Use the existing Development-only `Operations__GrantAdminEmail` bootstrap procedure above to create a synthetic Admin, then call the Admin-only `POST /api/locations/import-official-baseline` endpoint or its UI action. The import is repeatable and inserts only the verified nine provinces and 25 districts; it does not invent DS/GN records. Check `__EFMigrationsHistory`, role names, and the province/district counts before using the database.

Resource types are an Admin-managed catalog in this application; no authoritative default catalog is bundled or fabricated. Create the required resource types through the existing authorized interface before recording inventory.

`database/schema/HumanitarianCrisisDB_Schema.sql` is a schema-only reference generated from the current EF model and checked against the migrated database. It contains DDL only (including the migration-history table definition), no migration-history rows or account/application records. Never use it to create or upgrade databases; EF Core migrations remain authoritative.

## Security configuration

Configure browser origins explicitly; do not use `*`. For the local Vite development server, set `Cors__AllowedOrigins__0=http://localhost:5173` in the API environment. Add further exact origins as `Cors__AllowedOrigins__1`, etc. Development permits HTTP only for loopback origins. Non-development environments require HTTPS origins containing only scheme, host, and optional port. An empty list denies cross-origin browser access. Same-origin deployments do not need a CORS entry.

When deployed behind a reverse proxy, set `ForwardedHeaders__KnownProxies__0` (and indexed siblings) to the proxy's exact IP address. The API trusts `X-Forwarded-For` and `X-Forwarded-Proto` only from configured proxies or the framework's loopback proxy addresses; do not accept forwarded headers from arbitrary clients. Without proxy configuration, remote clients are rate-limited by the direct peer address. Login is limited to 10 attempts per IP per 15 minutes and registration to 5 per IP per hour. Password recovery has its own limits. These in-memory limits are per application instance; multi-instance deployments need an equivalent shared gateway/distributed limiter.

The API adds security headers, production HSTS, HTTPS redirection, centralized RFC 7807 errors, and safe `/health/live` and database-backed `/health/ready` probes. Health responses do not include connection details. Viewer and Volunteer crisis-report reads omit descriptions and exact location strings; Admin and Coordinator reads retain them. Authorized staff mutations are logged with actor ID, endpoint, method, result, and trace ID only—request bodies, passwords, tokens, and query strings are not logged. Do not put citizen details in route names or administrative notes.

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
| Crisis reports | `/api/crisis-reports` | Signed-in read/create. Viewer and Volunteer reads redact descriptions and exact locations. Staff edit/delete and can read full details. |
| Assistance | `/api/emergency-requests`, `/api/emergency-requests/mine` | Signed-in intake and own records. Staff see the queue and older records without an owner. |
| Stock | `/api/resource-types`, `/api/resource-inventories`, `/api/resource-allocations` | Admin and Coordinator |
| Shelters | `/api/shelters`, `/api/shelters/{id}/placements` | Signed-in directory. Staff manage sites and placements. |
| Volunteers | `/api/volunteers/me`, `/api/volunteers/requests/{id}/matches`, `/api/volunteers/{id}/assignments`, `/api/volunteers/assignments/{id}/status` | Account-owned profile and assignment responses. Admin/Coordinator verification, matching and assignment. |
| Organizations and donations | `/api/organizations`, `/api/donations`, `/api/donations/campaigns`, `/api/donations/expenditures` | Signed-in users register contributions and view their own history. Admin/Coordinator manage operational records; Admin approves/rejects and reviews audit history. No payments are processed. |
| Location directory | `/api/locations/provinces`, `/api/locations/districts`, `/api/locations/ds-divisions`, `/api/locations/gn-divisions` | Signed-in directory reads. Admin imports the verified baseline and manages/verifies DS/GN records. |
| Interactive map | `/api/map/incidents`, `/api/map/shelters`, `/api/map/resources` | Signed-in users receive anonymized incident summaries and public locations; Admin/Coordinator may see staff-only resource details. |
| Analytics | `/api/operations-analytics` | Admin and Coordinator; aggregate database-backed metrics only. |
| Password recovery | `/api/auth/forgot-password`, `/api/auth/reset-password` | Anonymous, rate-limited generic responses. Email delivery is disabled by the integration launcher. |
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
- CORS origins, trusted reverse-proxy IPs, HTTPS termination, and multi-instance rate limiting must be configured and verified for each deployment. Formal UAT, production security review, accessibility audit and load testing remain open.
