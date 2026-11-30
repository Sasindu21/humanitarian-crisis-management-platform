# HUMANAID testing

| Layer | Command | Scope | Latest result (26 Nov 2026) |
|---|---|---|---|
| Backend unit and API | `dotnet test tests/HumanitarianCrisis.Api.Tests` | Real HTTP pipeline, Identity, JWT, controllers, outbox, AI rules, Web Push crypto, production checks (isolated in-memory SQLite) | see `FINAL-TEST-REPORT.md` |
| Frontend | `cd frontend; npm run lint; npm test; npm run build` | Role matrix, translations (every `t()` key has si/ta), push helpers, evidence checks, recovery flows | see `FINAL-TEST-REPORT.md` |
| SQL Server + browser E2E (UAT) | `node tests/e2e/e2e-api.mjs <app> <out> HUMANAID_E2E_FINAL_<date>_<nn> localhost` | Published app in the isolated `E2E` environment on a new SQL Server database, real Chrome, axe accessibility; email, SMS and Web Push are captured on loopback, never sent | see `tests/e2e/README.md` |
| Sustained load | `node tests/e2e/stability.mjs <app> <out> <db> <minutes>` | Throughput, latency, errors, memory, handles, threads | see `RUNTIME-STABILITY.md` |
| CI | `.github/workflows/backend-ci.yml`, `frontend-ci.yml` | Build, xUnit, SQL Server container plus API smoke tests (Production mode); frontend lint, test and build | runs on push and PR |

## Coverage by brief area

| Area | Where |
|---|---|
| Authentication and authorisation (all 10 roles) | `RolePermissionMatrixTests`, `SecurityReliabilityTests`, lockout test, E2E live matrix and browser menus |
| Business logic and priority/allocation logic | `OperationalRecommendationEngineTests`, `CommunicationAndDecisionSupportTests`, `CaseCoordinationTests`, E2E allocation and shortage checks |
| AI workflow and human approval | Triage tests, classifier theory, E2E approve, override, reject and the second-decision refusal |
| Notifications (duplicates, retries, languages, push) | `NotificationOutboxTests`, `CommunicationAndDecisionSupportTests`, `WebPushTests`, E2E ledger checks |
| Database migrations | EF `has-pending-model-changes`; every E2E run creates a new database through all 15 migrations on SQL Server and checks none is pending; CI migrates a SQL Server container |
| Security regression | Tampered JWT, revocation, SQL-injection text, disguised upload, rate limits, headers, host filtering, production fail-fast |
| Accessibility | axe-core WCAG 2.0/2.1 A and AA on every page for Admin and citizen (E2E) |
| Performance and stability | `stability.mjs` |

## Isolated databases

The E2E script only accepts names matching `HUMANAID_E2E_FINAL_<yyyymmdd>_<nn>` (older runs and the load script use `HUMANAID_E2E_<yyyymmdd>_<nn>`) and never touch
`HumanitarianCrisisDB`. They are left in place for evidence. On 26 November 2026 there were 16 such
databases, about 1.3 GB in total. To remove them, a database administrator can review the list and then drop
them. The script below drops **only** the E2E databases and requires typing the confirmation:

```powershell
$names = sqlcmd -S localhost -E -d master -h -1 -W -Q "SET NOCOUNT ON; SELECT name FROM sys.databases WHERE name LIKE 'HUMANAID[_]E2E[_]%' ORDER BY name"
$names
if ((Read-Host "Type DROP to delete the $($names.Count) databases listed above") -ne 'DROP') { return }
foreach ($name in $names) {
    if ($name -notmatch '^HUMANAID_E2E_(FINAL_)?\d{8}_\d{2}$') { throw "Refusing unexpected name $name" }
    sqlcmd -S localhost -E -d master -b -Q "ALTER DATABASE [$name] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$name];"
}
```

## Manual checks that remain human tasks

- Native-speaker review of Sinhala and Tamil text.
- A formal WCAG audit with assistive technology.
- Usability sessions (see `USABILITY-TESTING-CHECKLIST.md`).
- Real email or SMS delivery once provider credentials exist (see `DEPLOYMENT.md`).
