# HUMANAID

**SE205.3 — AI-Powered Humanitarian Crisis Management and Aid Coordination Platform**

HUMANAID is an integrated React and ASP.NET Core application backed by SQL Server. It supports crisis and assistance intake, role-protected operations, explainable triage recommendations with human review, resources and shelters, volunteer coordination, donation records, location mapping, and aggregate analytics.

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

- EF Core migrations are the authoritative database setup mechanism. The repository includes seven ordered migrations. The SQL file at [database/schema/HumanitarianCrisisDB_Schema.sql](database/schema/HumanitarianCrisisDB_Schema.sql) is a schema-only reference; it contains no migration-history rows or application records and must not be executed for setup.
- A new database receives the Identity roles at startup. An Admin can import the verified nine provinces and 25 districts through the authorized import operation. No DS or GN division records are seeded.
- The launcher disables password-reset email even if SMTP credentials are present in the environment or .NET User Secrets. SMTP has not been approved or tested with a live provider. See [password recovery and SMTP configuration](docs/PASSWORD-RECOVERY.md) for the exact keys and private setup instructions; do not enable live delivery without approval.
- Store local development values in environment variables or .NET User Secrets, never in checked-in configuration. Do not add credentials, tokens, private exports, or database files to Git.
- Vite development uses `http://localhost:5173` and proxies `/api` to the backend at `http://localhost:5083`. The integrated production-style launcher serves the frontend and API on port 5110.

For feature-specific setup and operational details, see the [operations guide](docs/HUMANAID-operations.md), [volunteer and donation guide](docs/VOLUNTEER-DONATION-MANAGEMENT.md), [location and mapping guide](docs/LOCATION-AND-MAPPING.md), and [analytics guide](docs/OPERATIONS-ANALYTICS.md).

## Verification

The [final test report](docs/FINAL-TEST-REPORT.md) records the completed verification: backend Release build passed with 0 warnings and 0 errors; backend tests passed 71/71; frontend lint and production build passed; frontend tests passed 22/22; and the isolated SQL Server migration and browser checks passed for the scenarios listed there. Unverified scenarios are listed explicitly in that report.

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

## Known limitations

- Live SMTP delivery remains disabled and pending approval.
- Verified DS/GN administrative data is unavailable; the application does not fabricate those records.
- Device geolocation permission and live map-marker scenarios were not end-to-end verified. Displayed distances are estimates, not road distances or travel times.
- Financial donation and expenditure processing is disabled; the application records manual bookkeeping entries only. It does not move money or supplies.
- Triage and matching recommendations are rule-based and advisory. An authorized human must approve operational decisions.
- See the final test report for the full list of unverified external-service and operational scenarios.
