# End-to-end, UAT and stability tests

These scripts run the **published application against an isolated SQL Server database** and drive it
through the real HTTP API and a real Chrome browser. They are the repeatable UAT scenario from the
coursework brief:

submit request → review → AI recommendation → approve/override → allocate resource and shelter → notify → complete and audit.

## Safety

- **Isolated database only.** The scripts refuse any database not named `HUMANAID_E2E_<yyyymmdd>_<nn>`, and EF creates it on first start. Never point them at `HumanitarianCrisisDB`.
- **No stored credentials.** Every synthetic account gets a random password that is held in memory only and never written to disk or printed.
- **No real email or SMS.** Email and SMS stay disabled, so deliveries are recorded as skipped. Web Push uses the developer's VAPID keys from user secrets, if they are set.
- **Results are written to the output folder you choose:** `e2e-api-results.json`, server logs and screenshots.

## Prerequisites

- .NET 10 SDK.
- Node 22 or later.
- Google Chrome (set `CHROME_PATH` if it is not installed in the default location).
- Local SQL Server with Windows authentication.
- The JWT settings in the backend user secrets; `scripts/Start-Website.ps1` creates them on first run.
- For push checks, VAPID keys created with `scripts/New-VapidKeys.ps1`.

## Run

```powershell
# 1. Publish the app with a fresh frontend build into a temporary folder
cd frontend; npm ci; npm run build; cd ..
dotnet publish backend/HumanitarianCrisis.Api.csproj -c Release -o $env:TEMP\humanaid-e2e\app
Remove-Item -Recurse -Force $env:TEMP\humanaid-e2e\app\wwwroot; Copy-Item -Recurse frontend\dist $env:TEMP\humanaid-e2e\app\wwwroot

# 2. API + browser end-to-end run (port 5120) on a new isolated database
node tests/e2e/e2e-api.mjs $env:TEMP\humanaid-e2e\app $env:TEMP\humanaid-e2e HUMANAID_E2E_20261126_01

# 3. Sustained-load stability run (port 5121), here for 10 minutes
node tests/e2e/stability.mjs $env:TEMP\humanaid-e2e\app $env:TEMP\humanaid-e2e HUMANAID_E2E_20261126_01 10
```

Use a new `_nn` suffix for each clean run. Old E2E databases can be dropped by a database administrator
once their results are no longer needed.

## What is covered

| Area | Checks |
|---|---|
| Accounts and roles | Registration; administrator bootstrap; granting all nine roles; JWT role claims; live permission matrix for 10 roles; anonymous 401 |
| Citizen | Profile and language; requests with location; Sri Lanka bounds; own-records filtering; evidence upload (type sniffing, sandboxed download); feedback once after delivery |
| AI and human decisions | Duplicate detection; anomaly signals; recommendation with score, confidence and reasons; approve, override (reason required) and reject; second decision refused |
| Operations | Stock limits; allocation lifecycle to Fulfilled; shelter over-allocation refused; volunteer verification, matching and assignment; supply request → partner pledge → receipt; escalation, merge and timeline; crisis briefing in Sinhala; Tamil help assistant; OSRM route |
| Lifecycle and records | Location reference import (admin only, 9/25/339/13,978, idempotent, hierarchy, GN search); crisis Pending→Active→Closed with closure blocked by open requests; request cancel (reason, audited) and DELETE refused once history exists; offline resubmission idempotency; authorised reopen; allocation cancel restores stock; negative stock and duplicate codes refused; shortage simulation saves nothing; expired volunteer windows not suggested or assignable; decline; donations review/receipt/collection/distribution limits, campaign progress, expenditure approval and audit; announcements publish/withdraw; map privacy; profile validation; password-reset enumeration; account deactivation and reactivation with audit |
| Notifications | In-app notices; one Email, SMS and Push ledger row per notice; preferred language; volunteer assignment notice |
| Security | Tampered JWT; immediate session end on role revocation; SQL-injection text; security headers; login rate limit 429 |
| Browser | Sign-in in si/ta; password toggle; menus per role; si/ta translation coverage; 375/768/1440 px layouts; mobile menu; assistant; case timeline; real Web Push subscription, test delivery and unsubscribe on sign-out |
| Runtime | EF command logging stays below Information; memory, handles and threads under sustained load (`stability.mjs`) |
