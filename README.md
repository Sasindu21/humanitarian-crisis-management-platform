# HUMANAID

**SE205.3 — AI-Powered Humanitarian Crisis Management and Aid Coordination Platform**

HUMANAID is an integrated React and ASP.NET Core application backed by SQL Server. It supports crisis and assistance intake, role-protected operations, explainable triage recommendations with human review, resources and shelters, volunteer coordination, donation records, location mapping, aggregate analytics, and reliable in-application operational notifications.

## Architecture and technologies

- **Frontend:** React 19, Vite 8, Leaflet/OpenStreetMap, responsive role-aware workspaces, and Node's built-in test runner.
- **Backend:** ASP.NET Core 10 Web API, ASP.NET Core Identity, JWT bearer authentication, policy/role authorization, Swagger UI, health checks, and background hosted services.
- **Data:** Entity Framework Core 10 with SQL Server, code-first migrations, relational constraints, indexes, and audit-oriented operational records.
- **Operational design:** repository-backed triage, strategy/factory-based advisory rules, explicit human approval, and a transactional outbox dispatched to in-application notification subscribers.
- **Quality:** xUnit integration/unit tests, ESLint, frontend unit tests, production builds, and GitHub Actions workflows for frontend and SQL Server-backed API verification.

The React client calls the secured API over `/api`. Controllers enforce authorization and delegate persistence to EF Core services and repositories. State-changing operational workflows write domain data and outbox events in the same database transaction; a background dispatcher then delivers pending notifications without making the original request depend on an external messaging service.

## Local installation and startup

The single-command launcher is for Windows and is intentionally restricted to the verified local database `HumanitarianCrisisDB`. It checks that this database already exists, builds and deploys the frontend, applies pending EF Core migrations to that database, then runs the application on **http://localhost:5110**. It does not create or replace a database.

Prerequisites:

- Windows PowerShell, .NET 10 SDK, Node.js 24 or newer, and `sqlcmd`
- A running local SQL Server instance using Windows Integrated Authentication

On a fresh local SQL Server instance, first confirm the fixed target name is unused. This guarded command creates only that new database and stops if it already exists:

```powershell
$DatabaseName = 'HumanitarianCrisisDB'
if ($DatabaseName -ne 'HumanitarianCrisisDB') { throw 'Use only the documented HUMANAID database name.' }
$check = sqlcmd -S localhost -E -d master -h -1 -W -Q "SET NOCOUNT ON; SELECT CASE WHEN DB_ID(N'$DatabaseName') IS NULL THEN 'ABSENT' ELSE 'EXISTS' END"
if (($check -join '').Trim() -ne 'ABSENT') { throw 'Target already exists. Do not reuse it without verifying that it is the intended disposable HUMANAID database.' }
sqlcmd -S localhost -E -d master -b -Q "IF DB_ID(N'$DatabaseName') IS NOT NULL THROW 51000, 'Target exists; refusing to alter it.', 1; CREATE DATABASE [$DatabaseName];"
if ($LASTEXITCODE -ne 0) { throw 'Isolated database creation failed.' }
```

Do not run the creation command when `HumanitarianCrisisDB` already exists. The verified development database contains existing accounts, roles, administrative records, migrations, and synthetic smoke-test records; it is not an empty baseline and must never be reset or replaced.

Start the app from the repository root and keep the console open:

```powershell
.\START-WEBSITE.cmd
```

For SQL Express, pass its instance name:

```powershell
.\START-WEBSITE.cmd -SqlServer '.\SQLEXPRESS'
```

The launcher creates a local development JWT signing key outside the repository, sets development-only configuration, and disables SMTP delivery. Public registration creates a Viewer account. For local testing, the launcher supports an Admin bootstrap after you have registered a synthetic account: restart it with `.\START-WEBSITE.cmd -GrantAdminEmail 'registered-address@example.test'`. Use the Admin interface to grant other roles. Do not use this bootstrap procedure in production.

The launcher is deliberately fixed to the verified database; it will reject other database names. To use a different fresh database, follow the guarded manual setup and EF migration instructions in [the operations guide](docs/HUMANAID-operations.md) and run the API directly with that database configuration.

## Configuration and database

- EF Core migrations are the authoritative database setup mechanism. The repository includes 15 ordered, additive migrations (latest: `CorrectMannarSinhalaName`). The SQL file at [database/schema/HumanitarianCrisisDB_Schema.sql](database/schema/HumanitarianCrisisDB_Schema.sql) is a schema-only reference; it contains no migration-history rows or application records and must not be executed for setup.
- A new database receives the Identity roles at startup. An Admin imports the nine provinces and 25 districts, then the 339 DS and 13,978 GN divisions (Survey Department COD-AB v03), through the authorized import operations in **Location directory**. Nothing is seeded automatically.
- The launcher disables password-reset email even if SMTP credentials are present in the environment or .NET User Secrets. SMTP has not been approved or tested with a live provider. See [password recovery and SMTP configuration](docs/PASSWORD-RECOVERY.md) for the exact keys and private setup instructions; do not enable live delivery without approval.
- Store local development values in environment variables or .NET User Secrets, never in checked-in configuration. Do not add credentials, tokens, private exports, or database files to Git.
- Vite development uses `http://localhost:5173` and proxies `/api` to the backend at `http://localhost:5083`. The integrated production-style launcher serves the frontend and API on port 5110.

For feature-specific setup and operational details, see the [operations guide](docs/HUMANAID-operations.md), [volunteer and donation guide](docs/VOLUNTEER-DONATION-MANAGEMENT.md), [location and mapping guide](docs/LOCATION-AND-MAPPING.md), and [analytics guide](docs/OPERATIONS-ANALYTICS.md).

## Verification

Current results (backend, frontend, SQL Server and browser end-to-end, accessibility, load) are in the [final test report](docs/FINAL-TEST-REPORT.md); how to run every layer is in [docs/TESTING.md](docs/TESTING.md) and [tests/e2e](tests/e2e/README.md).

Run the automated checks from the repository root:

```powershell
dotnet build backend\HumanitarianCrisis.Api.csproj -c Release
dotnet test tests\HumanitarianCrisis.Api.Tests\HumanitarianCrisis.Api.Tests.csproj -c Release
Push-Location frontend
npm ci
npm run lint
npm test
npm run build
Pop-Location
```

## Demo accounts (local development only)

No credentials are committed. To demonstrate every role on your own machine:

1. Register an account through the website, then restart with `.\START-WEBSITE.cmd -GrantAdminEmail 'your-address@example.test'` to make it the local administrator. This works only in Development.
2. With the site running, run:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File scripts\New-DemoAccounts.ps1 -AdminEmail 'your-address@example.test'
   ```
   It asks for the administrator password, creates one account per role (Coordinator, CaseManager, LogisticsManager, ShelterAdministrator, VolunteerCoordinator, FundingOfficer, PartnerOfficer, Volunteer, Citizen), and writes their random passwords to `%LOCALAPPDATA%\HUMANAID\demo-accounts.txt`, readable only by you. It refuses non-local or non-Development sites.
3. Delete that file after the demonstration. Never put these passwords in Git, the report or screenshots.

## Documentation

| Topic | Document |
|---|---|
| Architecture and database | [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) |
| API, permission matrix, integrations | [docs/API.md](docs/API.md), [docs/API-ENDPOINTS.md](docs/API-ENDPOINTS.md), [Postman](docs/postman) |
| AI decision support | [docs/AI.md](docs/AI.md) |
| Security | [docs/SECURITY.md](docs/SECURITY.md) |
| Testing and results | [docs/TESTING.md](docs/TESTING.md), [docs/FINAL-TEST-REPORT.md](docs/FINAL-TEST-REPORT.md) |
| Final integration (IsumDilhara's repository) and change summary | [docs/FINAL-INTEGRATION-REPORT.md](docs/FINAL-INTEGRATION-REPORT.md) |
| Member 1 contribution, demonstration, presentation and evidence | [docs/MEMBER-1-INDIVIDUAL-CONTRIBUTION.md](docs/MEMBER-1-INDIVIDUAL-CONTRIBUTION.md), [docs/MEMBER-1-DEMO-GUIDE.md](docs/MEMBER-1-DEMO-GUIDE.md), [docs/MEMBER-1-PRESENTATION.md](docs/MEMBER-1-PRESENTATION.md), [docs/MEMBER-1-EVIDENCE-INDEX.md](docs/MEMBER-1-EVIDENCE-INDEX.md) |
| Runtime stability and performance | [docs/RUNTIME-STABILITY.md](docs/RUNTIME-STABILITY.md) |
| Deployment, hosting, backups, providers | [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md), [deploy/](deploy) |
| Troubleshooting | [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md) |
| Coursework compliance | [docs/REQUIREMENTS-COMPLIANCE.md](docs/REQUIREMENTS-COMPLIANCE.md) |
| Usability testing | [docs/USABILITY-TESTING-CHECKLIST.md](docs/USABILITY-TESTING-CHECKLIST.md) |
| Pull request plan | [docs/PR-READINESS.md](docs/PR-READINESS.md) |
| Progress log for the next agent | [docs/WORK-LOG.md](docs/WORK-LOG.md) |

## Roles, languages and API

- Ten roles cover the nine SE205.3 actors (Admin, Coordinator, CaseManager, LogisticsManager, ShelterAdministrator, VolunteerCoordinator, FundingOfficer, PartnerOfficer, Viewer, plus Volunteer). See the permission matrix in [docs/API.md](docs/API.md#permission-matrix).
- The whole website is available in English, Sinhala and Tamil; choose the language on the sign-in screen or in the workspace header.
- API guide: [docs/API.md](docs/API.md). Endpoint list: [docs/API-ENDPOINTS.md](docs/API-ENDPOINTS.md). Postman collection: [docs/postman](docs/postman). Design patterns: [docs/DESIGN-PATTERNS.md](docs/DESIGN-PATTERNS.md).
- DS and GN divisions can be imported by an Admin from the bundled Survey Department of Sri Lanka dataset (COD-AB v03); see [backend/Data/Reference/README.md](backend/Data/Reference/README.md).

## Known limitations

- Email (SMTP) and SMS (Twilio) are implemented but need provider credentials; without them deliveries are recorded as skipped and in-app notifications still work. Web Push works once VAPID keys are created with `scripts/New-VapidKeys.ps1` (verified end to end with a real Chrome subscription); it needs HTTPS except on localhost, and Chrome disables push in incognito windows.
- Location names:
  - Provinces, districts and DS divisions have official Sinhala and Tamil names.
  - 11,917 of 13,978 GN divisions have an official Tamil name, matched from the Ministry of Home Affairs LIFe code register. The other 2,061 show their English name; no Tamil name is translated or guessed.
  - 65 GN features without English names are excluded, and 530 GN divisions with conflicting Sinhala names are imported unverified for administrator review.
  - The official sources disagree on Kurunegala's Tamil name, so it needs authoritative confirmation.
  - Neither MOHA nor DCS publishes a reuse licence. The names are used as attributed reference data, and formal clearance should be obtained before public hosting.
  - See `docs/LOCATION-AND-MAPPING.md`.
- Sinhala and Tamil interface text and notices were prepared for the prototype and should be reviewed by native speakers. Free-text explanations generated by the server (for example AI rationales) remain in English.
- No formal usability study or independent WCAG audit has been carried out yet. Automated axe-core checks only cover WCAG A/AA rules that can be detected automatically (see `docs/USABILITY-TESTING-CHECKLIST.md`).
- Nearby lists show straight-line estimates; **Road distance** asks the routing API (OSRM public demo server by default, which allows light use only) and falls back to a labelled straight-line estimate. Address search depends on the public OpenStreetMap Nominatim service.
- Financial donation and expenditure processing is disabled; the application records manual bookkeeping entries only. It does not move money or supplies.
- AI features (classification, triage, matching, shortage ranking, anomaly signals, crisis briefings and the help assistant) are deterministic rules and fixed templates, not machine-learning or generative models. They are advisory; an authorized human approves operational decisions.
- Evidence files are stored in SQL Server (up to 5 MB, 5 per request); plan database storage accordingly.
- Separate frontend/backend hosting (Vercel + Railway templates) is documented but has not been deployed or tested. Behind a proxy with changing addresses, the per-IP login and registration limits are shared by all clients.
- See the final test report for the full list of unverified external-service and operational scenarios.

Production packaging, configuration and rollback are documented in [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md). The repeatable SQL Server, browser and stability tests are in [tests/e2e](tests/e2e/README.md). The implementation traceability matrix is in [docs/REQUIREMENTS-COMPLIANCE.md](docs/REQUIREMENTS-COMPLIANCE.md).
