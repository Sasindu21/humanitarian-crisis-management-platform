# HUMANAID Final System Verification

## Current verification: 25–26 November 2026

**Branch:** `feature/web-push-production-readiness-20261125` (uncommitted).
**Database:** `HumanitarianCrisisDB` (renamed from `HUMANAID_FinalIntegration_20261124`).

The 24 November evidence further below is kept for traceability and is superseded by these results.

| Check | Result |
|---|---|
| Backend automated tests (xUnit, real HTTP pipeline on SQLite) | **204/204 passed**: 189 earlier, 6 in `FinalCompletionTests`, 7 in `DistanceAwareRecommendationTests`, 2 exception-handling tests |
| Frontend lint, tests, production build | lint clean; **43/43 passed**; build succeeded; initial chunk 285 kB (86 kB gzip), no chunk above 500 kB |
| SQL Server + browser end-to-end UAT (`tests/e2e`, isolated `HUMANAID_E2E_20261126_12`, final build) | **173/173 checks passed**, including distance-aware recommendations via the real OSRM table service, Logistics-only access and a concurrent-allocation race (one 201, one 409, stock 10); axe WCAG A/AA: 0 violations; 0 unhandled server errors in the server log |
| Automated accessibility (axe-core 4.10, WCAG 2.0/2.1 A + AA, every page for Admin and citizen) | **0 violations** after fixing colour contrast (pills, count chip, active language button) |
| CI configuration rehearsal (published app, `Production`, CI environment values) | starts; `/health/ready` 200; anonymous 401; foreign `Host` 400; CSP sent |
| Paging (5,360 requests) | unpaged list 97 ms / 2.2 MB → paged 9 ms / 10 kB |
| Lockout | 5 wrong passwords lock the account for 15 min; correct password refused with the generic message |
| Real Web Push | Chrome subscription stored; test notice accepted by the real push service; device unsubscribed on sign-out |
| Real routing | OSRM: Colombo → Kandy 114.4 km, about 131 min |
| Dependency audits | NuGet (API and tests) and npm: no known vulnerabilities |
| EF model drift | none (`has-pending-model-changes`) |
| Production fail-fast | the published app refuses to start in Production with the repository defaults and lists 4 problems |
| Sustained load | see `RUNTIME-STABILITY.md` (0 errors, memory plateau, logging fix verified) |

The end-to-end run, all on SQL Server and Chrome, covers:
- Registration of 10 synthetic accounts; the administrator grants all nine roles; JWT role claims.
- The live permission matrix for 10 roles, plus anonymous 401.
- The full citizen → AI → human decision → allocation → shelter → volunteer → notification → feedback workflow.
- Escalation, merge and timeline.
- Evidence upload (including a disguised script rejected with 415) and sandboxed download.
- Supply request → partner pledge → receipt.
- Sinhala crisis briefing and Tamil assistant.
- The notification ledger (one Email, SMS and Push row per notice; no duplicates).
- Security probes: tampered JWT, role revocation ending sessions, SQL-injection text, headers, login rate limit.
- Browser: sign-in in si/ta, password toggle, menus per role, si/ta coverage, 375/768/1440 px layouts, mobile menu, assistant, case timeline, Web Push.

Defects found and fixed during this verification:
- Three OpenAPI schema-name collisions (wrong request bodies in Swagger/Postman).
- English-only dates and seven untranslated UI strings.
- The EF logging category bug.
- A 25–50 s analytics stall under load: SQL Server `RESOURCE_SEMAPHORE` memory-grant waits, fixed with a short-lived analytics cache.
- An evidence upload form shown to roles the server refuses.
- Brief gaps implemented:
  - evidence upload, escalation, merge and request timeline
  - Transport and Accessibility request types and automatic classification
  - partner and shelter supply requests
  - crisis briefings and the help assistant
  - OSRM routing
  - volunteer assignment notices

Further defects fixed on 26 November 2026:
- WCAG colour-contrast failures on every page.
- CI would have failed: it starts the API in Production without the new required settings, and its EF logging variable used underscores.
- CI never ran the xUnit suite.
- Account lockout had no test.
- Untranslated report-form headings.
- The stale reference schema (31 of 39 tables) and stale README facts.
- Launcher-copied static files showing as modified (line endings).
- The unpaged staff request list (2.2 MB at 5,360 requests).
- A 694 kB initial JavaScript bundle.

Still unverified:
- **Live email and SMS:** need SMTP or Twilio credentials.
- **Native-speaker review** of Sinhala and Tamil.
- **Formal WCAG audit.**
- **Usability study** with real participants.
- **Public hosting:** TLS, proxy and production load or penetration testing.

- **Verification date:** 2026-11-24
- **Branch:** `integration/final-review-20261121`
- **Application:** `http://localhost:5110`
- **Database:** `HUMANAID_FinalIntegration_20261124`

## Result

**Submission readiness: Ready for review, with the limitations below.** No confirmed product defect was found, so no product source code was changed during this verification. This report is the only file added for this task. Existing uncommitted changes were preserved.

All browser-created records described here are synthetic test data in the isolated final-integration database. No pre-existing production or unrelated database was modified. The isolated target received new synthetic test rows; its pre-existing rows were left untouched.

## Build and automated tests

| Check | Result |
|---|---|
| Backend Release build (`dotnet build backend\HumanitarianCrisis.Api.csproj -c Release --no-restore`) | Passed; 0 warnings, 0 errors |
| Full backend suite (`dotnet test tests\HumanitarianCrisis.Api.Tests\HumanitarianCrisis.Api.Tests.csproj -c Release --no-restore`) | Passed; 71/71 |
| Frontend lint (`npm run lint`) | Passed |
| Frontend tests (`npm test`) | Passed; 22/22 |
| Frontend production build (`npm run build`) | Passed; Vite 8.3.8 |

These completed suite results were not rerun: the request explicitly prohibited rebuilding or repeating completed tests. No source changes were made after those runs.

## Database and startup

The startup procedure was run with `START-WEBSITE.cmd` against the isolated database. Startup reported that no migrations were pending. The app served the production frontend at `http://localhost:5110`; `/health/live` and `/health/ready` both returned HTTP 200. Port 5083, used by the Vite development proxy, was not listening in this production-mode run.

Read-only SQL Server checks confirmed:

| Item | Result |
|---|---:|
| Database | `HUMANAID_FinalIntegration_20261124` |
| Applied EF Core migrations | 7 |
| User tables | 31 |
| Primary keys / foreign keys | 31 / 31 |
| User-table indexes | 70 |
| Check constraints | 6 |
| Provinces / districts | 9 / 25 |
| DS divisions / GN divisions | 0 / 0 |
| Seeded roles | Admin, Coordinator, Viewer, Volunteer |

Migrations were present in order:

1. `20261116185934_InitialCrisisAndLocationSchema`
2. `20261116195701_AddResourceManagementSchema`
3. `20261117183040_AddIdentityAndRoles`
4. `20261118060332_AddCoordinatedOperations`
5. `20261118061052_AddPublicShelterCoordinates`
6. `20261124091525_AddAdvancedVolunteerDonationManagement`
7. `20261124095010_AddAdvancedLocationAndMapping`

The browser workflow used synthetic accounts assigned to all four roles. The final database checks did not read or export password hashes or credentials.

## Browser and API scenario results

| Scenario | Result and evidence |
|---|---|
| Registration, login and logout | Passed. Admin registration used the UI; Coordinator, Volunteer and Viewer registration requests returned 201. Each account then signed in and out in the browser. Admin role management assigned staff roles. |
| Dashboards, navigation and authorization | Passed. Each role loaded its expected dashboard and navigation. Authorized role probes returned 200; restricted Admin, triage, analytics and inventory probes returned 403 for lower-privilege roles. |
| Crisis reporting and assistance requests | Passed in the browser. A synthetic Flood report and Water and Shelter assistance requests were saved and displayed. Citizen-facing report location details were restricted. |
| AI triage and human approval | Passed. Rule-based assessments were advisory and included explainable factors. Resource and shelter suggestions displayed suitability/capacity reasons. A Coordinator explicitly approved both test requests before operational records were created. Duplicate checking completed and reported no similar recent request. |
| Resource inventory and allocation | Passed. Synthetic stock was created at 100 litres; an approved request reserved 10 litres and the available balance became 90 litres. The allocation remained Approved and was not dispatched. |
| Shelter capacity and placement | Passed. A synthetic shelter with capacity 8 recorded a 4-person placement, showing 4 occupied and 4 available. An additional person beyond the request quantity was rejected with HTTP 409 and a clear validation message. |
| Volunteer profile and assignments | Passed. A volunteer profile was saved, coordinator-verified and matched to an approved request (score 84, with reasons). The Coordinator assigned a synthetic task; the volunteer accepted, started and completed it. Assignment history showed all four events. |
| Donations and campaigns | Passed using material-only synthetic records. An Admin approved a campaign and donation; collection of 3 boxes and a 2-box distribution were recorded in the ledger, with corresponding audit history and 100% campaign progress. No money or physical supplies were transferred. |
| Location directory | Passed for the verified province/district directory: nine provinces and 25 districts; Western/Colombo filters returned the expected district. The division directory explicitly reported that no DS records were available and did not create placeholders. |
| Interactive map | Base OpenStreetMap rendering and district filters passed: 10/10 map tiles loaded and 25 district boundary shapes rendered. Live incident/resource/shelter markers and distance recommendations were not verified because this isolated dataset contains no active mapped incident and no verified public coordinates for the synthetic shelter/resource. Device location permission was not requested. |
| Analytics and reports | Passed for live database-driven dashboard metrics, date controls and invalid-range feedback, province/district filters, empty states, CSV generation and the print action. The backend automated suite covers report-status filtering. The CSV export trigger produced a 73-line report with the expected date-stamped filename. The filtered Colombo result was empty because the synthetic crisis report has no linked official division ID; this is a data limitation, not fabricated data. |
| Password recovery | Passed for the generic forgot-password response and invalid/missing reset-link handling. Reset-token and mock-email behavior are covered by the passing automated backend suite. Live SMTP remained disabled; no email was sent. |
| Desktop/tablet/mobile layout | Passed at 1440×900, 768×1024 and 390×844. No horizontal page overflow was observed. The mobile map fit within the 375-pixel layout viewport. |
| Health and access protection | Passed: live and ready health endpoints returned 200; unauthorized role checks returned 403 as expected. Automated security/reliability tests passed as part of the backend suite. |

## Failed and unverified scenarios

**Failed product scenarios:** None. No confirmed product defect was found.

**Not exercised against live external/operational services:**

- Real SMTP delivery and an end-to-end reset using a delivered email; SMTP configuration remains intentionally disabled.
- Real financial donation processing, payments, expenditure settlement, or physical collection/distribution. The application records tested were synthetic ledger entries only.
- Geolocation permission and live nearby recommendations; permission was not requested.
- Map markers for active incidents and publicly mapped shelters/resources; none had qualifying verified coordinates in this isolated dataset.
- DS/GN selection using official division records; no verified DS/GN rows are available, and none were fabricated.
- A crisis-report province/district analytics result; the synthetic report was not linked to an administrative division.

Straight-line distance estimates are not road distances or travel-time guarantees. Map coverage and external OpenStreetMap availability depend on network access.

## Safety and change summary

- Database verification and workflows used only `HUMANAID_FinalIntegration_20261124`; `HumanitarianCrisisDB` and unrelated databases were not modified.
- No migration was applied during this verification run.
- No credentials, reset tokens, password hashes, personal records or real email addresses were added to this report.
- No real email, payment, financial transaction or physical supply movement occurred.
- No commits were pushed and no branches were merged.
