# Isolated end-to-end testing

`e2e-api.mjs` runs the real ASP.NET Core application against a newly created local SQL Server database and uses Chrome for browser workflows. It writes a case-by-case ledger, API results, server logs, and numbered screenshots to a new evidence directory outside the worktree.

## Safety controls

- The API harness accepts only a local instance (`localhost` or `localhost\SQLEXPRESS`) and a database named `HUMANAID_E2E_FINAL_<yyyymmdd>_<nn>`. It refuses the named protected databases and refuses an already-existing target before creating the new database.
- Backend E2E mode requires both `ASPNETCORE_ENVIRONMENT=E2E` and `Testing:E2E=true`; it validates the effective connection string at startup. Production cannot enable these registrations accidentally.
- Test accounts and passwords are synthetic and kept in memory. The runner creates no more than five accounts, uses one loopback client, and stops if registration returns HTTP 429.
- `IEmailSender`, `ISmsSender`, and `IWebPushSender` are replaced by a capture-only sender. Captures go to an HTTP loopback endpoint. No real email, SMS, or Web Push service is called.
- E2E `HttpClient` requests to non-loopback hosts are rejected before sending. Chrome uses a deny-only local proxy for non-loopback requests; the proxy has no upstream.
- Frontend browser checks use normal form authentication where relevant and reuse tokens obtained through normal API authentication for additional role workspaces. Chrome uses a fresh temporary profile, which is removed during cleanup.
- JWT, VAPID, account passwords, reset tokens, and temporary Data Protection keys are not written to evidence files. Evidence and logs must still be reviewed before sharing.
- No production/Azure services, existing databases, source worktrees, or real notification providers are test targets.

## Prerequisites

- .NET 10 SDK and Node.js 22 or later.
- Google Chrome at the default path, or `CHROME_PATH` pointing to the local executable.
- A running local SQL Server instance (default `localhost`, or Express `localhost\SQLEXPRESS`) with Windows authentication and permission to create a disposable database.
- `sqlcmd.exe` available on `PATH`.
- Frontend dependencies already installed from the checked-in lockfile.

The harness does not use Development user secrets. Do not copy production credentials into its environment.

## Run from a fresh isolated worktree

Use a unique, currently absent temporary root and evidence directory. Example PowerShell commands:

```powershell
$repo = 'C:\path\to\isolated-worktree'
$runRoot = Join-Path $env:TEMP 'humanaid-e2e-final-20261127-01'
$evidence = Join-Path $runRoot 'evidence'
$database = 'HUMANAID_E2E_FINAL_20261127_01'

if (Test-Path $runRoot) { throw 'Choose a new, absent run directory.' }
New-Item -ItemType Directory -Path $runRoot | Out-Null
Set-Location (Join-Path $repo 'frontend')
npm.cmd run build
if (-not $?) { throw 'Frontend build failed.' }

Set-Location $repo
dotnet publish backend\HumanitarianCrisis.Api.csproj --configuration Release --no-restore --output (Join-Path $runRoot 'app')
if (-not $?) { throw 'Backend publish failed.' }
Copy-Item -Path frontend\dist\* -Destination (Join-Path $runRoot 'app\wwwroot') -Recurse -Force

node tests\e2e\e2e-api.mjs (Join-Path $runRoot 'app') $evidence $database 'localhost'   # or 'localhost\SQLEXPRESS'
```

The API runner validates that `$evidence` does not already exist. It creates the database only after the local SQL Server and absent-database preflight succeeds. Existing databases and Azure targets are not accepted.

The evidence directory includes `e2e-test-ledger.json`, `e2e-api-results.json`, `e2e-server.log`, `evidence-index.json`, and `screens\`. Counts are derived from ledger entries; `PASS`, `FAIL`, `BLOCKED`, and `NOT TESTED` are distinct statuses.

## Scope and limitations

The actual case ledger records authentication, role authorization, citizen requests, request idempotency, rule-based triage and human reviews, resource allocation/concurrency/cancellation, shelter and volunteer workflows, donations/cases, location data, notifications, and browser behavior when those cases execute.

The browser runner checks sign-in and password reset, logout, role-based workspace access, English/Sinhala/Tamil switching, axe WCAG A/AA findings, keyboard focus, request validation, delayed loading, offline queue synchronization, responsive widths, mobile navigation, and browser error recovery. Browser PushManager subscription is deliberately not attempted.

Real SMTP/SMS/Web Push, external routing/geocoding/weather services, physical-device review, native-speaker review, and actual screen-reader testing are not represented as passing. See `BLOCKED` and `NOT TESTED` ledger entries.

`stability.mjs` is not approved by this safety setup. It inherits the invoking environment, uses `Development`, accepts a broader database pattern, can load user secrets, registers accounts, and generates sustained write traffic. Do not run it against any database until it is independently rewritten and reviewed for the same database, network, notification, rate-limit, workload, and cleanup safeguards.
