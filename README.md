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

The single-command launcher is for Windows and is intentionally restricted to the isolated database `HUMANAID_FinalIntegration_20261124`. It checks that this database already exists, builds and deploys the frontend, applies pending EF Core migrations to that database, then runs the application on **http://localhost:5110**. It does not create or replace a database.

Prerequisites:

- Windows PowerShell, .NET 10 SDK, Node.js 24 or newer, and `sqlcmd`
- A running local SQL Server instance using Windows Integrated Authentication

On a fresh local SQL Server instance, first confirm the fixed target name is unused. This guarded command creates only that new database and stops if it already exists:

```powershell
$DatabaseName = 'HUMANAID_FinalIntegration_20261124'
if ($DatabaseName -ne 'HUMANAID_FinalIntegration_20261124') { throw 'Use only the documented isolated HUMANAID database name.' }
$check = sqlcmd -S localhost -E -d master -h -1 -W -Q "SET NOCOUNT ON; SELECT CASE WHEN DB_ID(N'$DatabaseName') IS NULL THEN 'ABSENT' ELSE 'EXISTS' END"
if (($check -join '').Trim() -ne 'ABSENT') { throw 'Target already exists. Do not reuse it without verifying that it is the intended disposable HUMANAID database.' }
sqlcmd -S localhost -E -d master -b -Q "IF DB_ID(N'$DatabaseName') IS NOT NULL THROW 51000, 'Target exists; refusing to alter it.', 1; CREATE DATABASE [$DatabaseName];"
if ($LASTEXITCODE -ne 0) { throw 'Isolated database creation failed.' }
```

Do not run the creation command against a database containing records. The final-verification database on the original development machine contains synthetic smoke-test records and is not an empty baseline. Never target `HumanitarianCrisisDB` or another existing database.

Start the app from the repository root and keep the console open:

```powershell
.\START-WEBSITE.cmd
```

For SQL Express, pass its instance name:

```powershell
.\START-WEBSITE.cmd -SqlServer '.\SQLEXPRESS'
```

The launcher creates a local development JWT signing key outside the repository, sets development-only configuration, and disables SMTP delivery. Public registration creates a Viewer account. For local testing, the launcher supports an Admin bootstrap after you have registered a synthetic account: restart it with `.\START-WEBSITE.cmd -GrantAdminEmail 'registered-address@example.test'`. Use the Admin interface to grant other roles. Do not use this bootstrap procedure in production.

The launcher is deliberately fixed to the verified isolated database; it will reject other database names. To use a different fresh database, follow the guarded manual setup and EF migration instructions in [the operations guide](docs/HUMANAID-operations.md) and run the API directly with that database configuration.

## Configuration and database

- EF Core migrations are the authoritative database setup mechanism. The repository includes eight ordered migrations, including the notification-outbox migration. The SQL file at [database/schema/HumanitarianCrisisDB_Schema.sql](database/schema/HumanitarianCrisisDB_Schema.sql) is a schema-only reference; it contains no migration-history rows or application records and must not be executed for setup.
- A new database receives the Identity roles at startup. An Admin can import the verified nine provinces and 25 districts through the authorized import operation. No DS or GN division records are seeded.
- The launcher disables password-reset email even if SMTP credentials are present in the environment or .NET User Secrets. SMTP has not been approved or tested with a live provider. See [password recovery and SMTP configuration](docs/PASSWORD-RECOVERY.md) for the exact keys and private setup instructions; do not enable live delivery without approval.
- Store local development values in environment variables or .NET User Secrets, never in checked-in configuration. Do not add credentials, tokens, private exports, or database files to Git.
- Vite development uses `http://localhost:5173` and proxies `/api` to the backend at `http://localhost:5083`. The integrated production-style launcher serves the frontend and API on port 5110.

For feature-specific setup and operational details, see the [operations guide](docs/HUMANAID-operations.md), [volunteer and donation guide](docs/VOLUNTEER-DONATION-MANAGEMENT.md), [location and mapping guide](docs/LOCATION-AND-MAPPING.md), and [analytics guide](docs/OPERATIONS-ANALYTICS.md).

## Verification

The [final test report](docs/FINAL-TEST-REPORT.md) records the full browser and isolated SQL Server verification performed on the preceding integration tip. On the current feature tip, the backend Release build passes with 0 warnings and 0 errors, backend tests pass 80/80, frontend lint and production build pass, frontend tests pass 22/22, the dependency audit reports 0 vulnerabilities, and EF Core reports no pending model changes. The report's external-service and operational limitations still apply.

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

## Roles, languages and API

- Ten roles cover the nine SE205.3 actors (Admin, Coordinator, CaseManager, LogisticsManager, ShelterAdministrator, VolunteerCoordinator, FundingOfficer, PartnerOfficer, Viewer, plus Volunteer). See the permission matrix in [docs/API.md](docs/API.md#permission-matrix).
- The whole website is available in English, Sinhala and Tamil; choose the language on the sign-in screen or in the workspace header.
- API guide: [docs/API.md](docs/API.md). Endpoint list: [docs/API-ENDPOINTS.md](docs/API-ENDPOINTS.md). Postman collection: [docs/postman](docs/postman). Design patterns: [docs/DESIGN-PATTERNS.md](docs/DESIGN-PATTERNS.md).
- DS and GN divisions can be imported by an Admin from the bundled Survey Department of Sri Lanka dataset (COD-AB v03); see [backend/Data/Reference/README.md](backend/Data/Reference/README.md).

## Known limitations

- Email and SMS delivery are implemented but need provider credentials. Without them, deliveries are recorded as skipped and in-app notifications still work. Push notifications are not implemented.
- The source dataset has no Tamil names for GN divisions, and 65 GN features without English names are excluded; 530 GN divisions with conflicting Sinhala names are imported unverified for administrator review.
- Sinhala and Tamil interface text and notices were prepared for the prototype and should be reviewed by native speakers. Free-text explanations generated by the server (for example AI rationales) remain in English.
- Device geolocation permission and live map-marker scenarios were not end-to-end verified. Displayed distances are estimates, not road distances or travel times. Address search depends on the public OpenStreetMap Nominatim service.
- Financial donation and expenditure processing is disabled; the application records manual bookkeeping entries only. It does not move money or supplies.
- Triage, matching, shortage ranking and anomaly signals are rule-based and advisory. An authorized human must approve operational decisions.
- See the final test report for the full list of unverified external-service and operational scenarios.
