# Work log (for resuming)

The latest entry is first. Each entry records what was done, the evidence, and what remains, so another
coding agent can continue without repeating work.

## 30 November 2026: final integration of IsumDilhara's repository (Claude Code)

- Compared file contents against `IsumDilhara/humanitarian-crisis-management-platform-2026@4c6ae2a`; every decision is in `docs/FINAL-INTEGRATION-REPORT.md`.
- Integrated the capture-only E2E mode (with stronger database validation), SQL Server error helpers, the CSP fix for HOT map tiles and a safer `railway.env.example`; rebuilt `backend/wwwroot`.
- Rejected: PostgreSQL provider and migration, weaker Production checks, trusting every proxy, ignoring role-seeding failures.
- Results: xUnit 232/232, frontend 55/55, E2E 260/260 (`HUMANAID_E2E_FINAL_20261130_04`). E2E databases `_01`–`_04` left in place (drop only with owner approval).

## 27 November 2026: official Tamil GN names (Claude Code)

- **Git:** PR #17 merged; main fast-forwarded to `0039ea6` (107 commits) and main CI passed. The PR #17 branch was deleted after a bundle backup (`HUMANAID-after-pr17-0039ea6.bundle`).
- **Source:** Tamil GN names from the MOHA LIFe code register, all 25 districts retrieved directly. Evidence is in `D:\HUMANAID-Backups\Final-Verification-20261126\Evidence\moha-gn-tamil-20261127\`.
- **Coverage:** 11,917/13,978 GN divisions (85.26%) now have a Tamil name; the other 2,061 fall back to English.
- **Migration:** `20261126194437_AddMohaGnTamilNames`. Backup before applying it: `HumanitarianCrisisDB-before-gn-tamil-names-20261127.bak`.
- **Spelling concerns:**
  - Kegalle: confirmed by MOHA.
  - Mannar: MOHA and the DCS DS row print මන්නාරම. Corrected at the owner's request (migration `CorrectMannarSinhalaName`).
  - Kurunegala: the official sources disagree (DCS குருனாகல், MOHA குருணாகலை). Left unchanged.

## 27 November 2026: official multilingual location names (Claude Code)

- **Git:** PR #16 merged; main fast-forwarded to `c8324e3` (102 commits). The PR #16 branch was deleted after a bundle backup (`D:\HUMANAID-Backups\Final-Verification-20261126\Git\HUMANAID-after-pr16-c8324e3.bundle`).
- **Temporary databases dropped:** `HUMANAID_E2E_20261126_17`–`_20`, then this run's `HUMANAID_E2E_20261127_01` and `HUMANAID_MigTest_20261127_01`. Each was verified (no sessions, synthetic users or a restored copy) and backed up with CHECKSUM, VERIFYONLY and SHA-256 to `D:\HUMANAID-Backups\SQL\Final-Verification-20261126\Temporary-Databases\`.
- **Main database backup before the change:** `D:\HUMANAID-Backups\SQL\Final-Verification-20261126\HumanitarianCrisisDB-before-location-names-20261127.bak`.
- **Change:**
  - Official Sinhala and Tamil names for the 9 provinces and 25 districts, from DCS Statistical Abstract 2023, Table 1.2.
  - Data-only migration `20261126190729_AddOfficialProvinceDistrictNames`, now applied to `HumanitarianCrisisDB`.
  - Importer fill-in for new databases.
  - Language-aware place names across the website.
  - Collation-safe Sinhala/Tamil search.

  See `LOCATION-AND-MAPPING.md`.
- **Results:** xUnit 208/208; frontend 51/51; E2E 238/238.
- **Still open:**
  - Native-speaker review: Kurunegala is printed குருனாகல் in the source, and the other Sinhala/Tamil UI text also needs review.
  - Tamil GN names: there is no official source.
  - SMTP/Twilio credentials.

## 26 November 2026: final functional verification (Claude Code)

- **Base:** PR #15 merged (main `c1e43ae`, 96 commits).
- **Backups:**
  - `D:\HUMANAID-Backups\SQL\Final-Verification-20261126\HumanitarianCrisisDB-before-final-verification-20261126.bak` (CHECKSUM, VERIFYONLY passed, SHA-256 alongside).
  - `D:\HUMANAID-Backups\Final-Verification-20261126\Git\HUMANAID-before-final-verification-c1e43ae.bundle`.
- **Fixed:**
  - expired-availability label on Volunteers;
  - request DELETE 500 changed to 409;
  - new staff `cancel` action, so a crisis with abandoned requests can close.

  Details are in `FINAL-TEST-REPORT.md`.
- **E2E:** extended by 61 checks. Run `_20` passed 234/234; xUnit 206/206; frontend 47/47.
- **Live site:** restarted on the new build. `HumanitarianCrisisDB` counts and the password-hash checksum are unchanged; no schema change.
- **Note:** a new database has no location data until an administrator runs both location imports.
- **Still open:**
  - dropping `HUMANAID_E2E_20261126_17`–`_20` (needs owner approval);
  - province/district Sinhala/Tamil names (needs an official source);
  - SMTP/Twilio credentials;
  - native-speaker review.

## 26 November 2026: final repository and database cleanup (Claude Code, PR #15)

- **Branches.** Every temporary branch was confirmed merged (`git cherry` shows no unique patches) before it was deleted. `feature/humanaid-ui-ux-redesign` was deleted locally and on GitHub after PR #14 merged. Permanent branches: `main`, `feature/frontend`, `feature/backend`, `feature/database`, `feature/ai-testing`.
- **`feature/ai-testing` (commit `ba683f0`, kesarindu).** Preserved unchanged and not merged, by the owner's decision.
  - It is based on the PR #11 main.
  - Its `RequestEvidence` model and its `AddCaseWorkflow`/`AddRequestEvidence` migrations collide with main's existing `RequestEvidence` table (from `AddCaseCoordinationEvidenceAndSupplyRequests`).
  - Main already has escalation, request history/timeline, evidence upload and an email-enabled launcher (`-EnableMessaging`).
  - Its failed Frontend CI check is real: new `t()` keys lack Sinhala translations.
  - The triage-queue search/priority/verify filters (`frontend/src/triageQueue.js`) are the only part with no equivalent on main. They could be ported later with co-author credit.
- **Repository.** The cleanup removed:
  - 81 superseded Vite chunks;
  - the unreferenced `dashboard.js`/`dashboard.css`;
  - a redundant `database/.gitkeep`.

  The launcher now prunes all superseded hashed chunks. The E2E browser checks click through the landing page. Low-contrast accent and label colours were raised to WCAG AA.
- **SQL Server.** 24 temporary databases were dropped with the owner's approval: `HUMANAID_E2E_20261125_01`–`09`, `HUMANAID_E2E_20261126_01`–`08` and `10`–`15`, and `HUMANAID_MigTest_20261126_01`. Each one first got a CHECKSUM backup that passed `RESTORE VERIFYONLY`, in `D:\HUMANAID-Backups\SQL\Final-Cleanup-20261126\Temporary-Databases`. `HumanitarianCrisisDB` was not modified.

## 26 November 2026: distance-aware allocation and pre-merge fixes (PR #13, same branch)

**Added:**
- `ResourceRecommendationService`, shared by triage and the new `GET /api/resource-allocations/recommendations/{id}` (Logistics only). It ranks stock and shelters by:
  - OSRM road distance and driving time;
  - quantity coverage;
  - suitability;
  - urgency weights.
- Ranked Recommended and Alternative suggestions, plus an advisory split plan. Human approval is unchanged: nothing is reserved automatically.
- Routing: batched OSRM table requests with a per-pair cache, rate gate and timeout. A 60 s circuit breaker after a failure falls back to labelled straight-line estimates. The origin is coarsened to about 110 m before it is sent.
- UI: shared `ResourceRecommendations` component on Triage and Allocations. "Use this suggestion" pre-fills the reservation form only.
- `scripts/Configure-Twilio.ps1` (hidden prompt) and `Start-Website.ps1 -EnableMessaging`.

**Defects found and fixed:**
- Concurrent allocation of the same stock returned 500 for the deadlock victim, because EF's retrying strategy wraps SqlException 1205. Now 409 (`SqlErrors` searches the exception chain). Stock integrity was never affected.
- The exception handler logged browser-abandoned requests (SqlClient cancellation, SqlException 0) as unhandled 500s. They are now treated as client aborts. Logs now include the route template and the SQL error number.

**Checks:**
- No schema change. `HumanitarianCrisisDB` counts and the password-hash checksum are unchanged.
- No SMTP or Twilio credentials are configured.
- Docker engine not running.

**Results:**
- xUnit 204/204.
- Frontend 43/43, lint and build clean.
- E2E 173/173 on `HUMANAID_E2E_20261126_12`, with 0 unhandled server errors and axe 0 violations.

## 26 November 2026: final completion pass (Claude Code, branch `feature/final-system-completion-20261126`)

PR #12 was merged into `main` (`2c76847`). This branch starts from that commit.

**Added:**
- Migration `20261126055913_AddAccountStatusAuditCrisisAreasAndOfflineRequests` (additive). It adds:
  - the `AdministrativeAuditEvents` table;
  - the `AspNetUsers.DeactivatedAt` column;
  - the `CrisisReports.ProvinceId` and `DistrictId` foreign keys;
  - the `EmergencyRequests.ClientRequestId` column with a unique filtered index on (RequesterUserId, ClientRequestId). The existing requester index is kept.
- Account deactivation and reactivation. The audit trail records role changes and account status changes.
- Crisis operational area, crisis lifecycle status and extra crisis types.
- Authorised case reopening.
- Offline-first request drafts and queue with idempotent resubmission.
- Shortage scenario simulation (read-only).
- The UI for all of the above, with Sinhala and Tamil strings (machine-assisted; they need native-speaker review).

**Database procedure:**
1. Backup `D:\HUMANAID-Backups\SQL\HumanitarianCrisisDB-before-account-audit-20261126.bak`. Checksum and VERIFYONLY passed; SHA-256 is stored beside it.
2. Restored into `HUMANAID_MigTest_20261126_01`, then migrated. The migration was also reverted and reapplied there.
3. Counts were identical before and after, apart from the migration count. Applied to `HumanitarianCrisisDB`.
4. After migration:
   - migrations 12, users 7, admins 3, roles 10, user-role links 12;
   - provinces 9, districts 25, DS 339, GN 13,978;
   - the password-hash checksum is unchanged;
   - DBCC CHECKCONSTRAINTS is clean.

**Results:**
- xUnit 195/195.
- Frontend 42/42, lint and build clean.
- E2E 170/170 on `HUMANAID_E2E_20261126_08`, axe 0 violations.
- npm and NuGet audits: 0 vulnerabilities.
- No EF model drift.
- The live site was restarted on the new build and is healthy.

**Still open:**
- SMTP and Twilio credentials.
- Native-speaker review.
- Usability study and formal WCAG audit.
- Docker build.
- Distance-weighted stock suggestions (location-aware matching is still partial for stock).
- Dropping old `HUMANAID_E2E_*` and `HUMANAID_MigTest_*` databases needs approval.

## 26 November 2026: GitHub submission (Claude Code, authorised by the owner)

- 7 commits pushed on `feature/web-push-production-readiness-20261125`:
  `0585d03`, `7f2b341`, `9b6893d`, `cc11fbd`, `8512f84`, `176bc69`, `60c55e0`.
- Pull request: https://github.com/Sasindu21/humanitarian-crisis-management-platform/pull/12 (not merged).
- **First CI run.** The frontend passed. The backend failed 2 of 189 tests on the Linux runner: the password-reset concurrency test and the analytics-cache concurrency test. These tests had never run in CI before. The cause was test-host only: one shared in-memory SQLite connection is not thread-safe. `RecoveryApplication` now opens a connection per DbContext to a temporary SQLite file, so SQLite locking serialises concurrent requests. Locally: 189/189, and 10 repeated runs of both tests had 0 failures. Fixed in a corrective commit.

## 26 November 2026: completion and verification pass (Claude Code)

**State:**

| Item | Value |
|---|---|
| Branch | `feature/web-push-production-readiness-20261125` (base `2e02ec8`) |
| Commits | none: all work is uncommitted, about 100+ changes |
| Database | `HumanitarianCrisisDB`, 11 migrations, live at http://localhost:5110 via `START-WEBSITE.cmd` |
| Plan | commit and PR plan in `PR-READINESS.md` |

**Done and verified in this pass:**

- **Server-side paging:** `GET /api/emergency-requests/search` with page, size, status, type, priority, escalated, search and sort. The staff screen uses it. Measured 97 ms / 2.2 MB down to 9 ms / 10 kB at 5,360 requests.
- **Lazy loading:** every workspace page is lazy-loaded; the initial JS fell from 694 kB to 281 kB.
- **Accessibility:** axe-core WCAG A/AA scan added to the E2E suite (Admin and citizen, every page). Fixed colour contrast; 0 violations.
- **Tests added:** account lockout; paging.
- **CI fixed:** Production mode needs explicit settings (proved by a local rehearsal); the logging variable was wrong; CI now runs xUnit.
- **Demo accounts:** `scripts/New-DemoAccounts.ps1`, local Development only, passwords saved to the user profile with an owner-only ACL. Tested: create, idempotent rerun, remote refusal, sign-in works.
- **Deployment files:** `Dockerfile`, `.dockerignore`, `deploy/docker-compose.yml`, `deploy/Caddyfile`, `deploy/.env.example`. `docker compose config` is valid; the image was **not built** because the Docker engine is off.
- **Docs:** `ARCHITECTURE.md`, `SECURITY.md`, `AI.md`, `TESTING.md`, `TROUBLESHOOTING.md`, `USABILITY-TESTING-CHECKLIST.md`, `DEPLOYMENT.md` (containers, hosting, backups, providers); README corrected; reference schema regenerated (39 tables).
- **Secret scan:** clean (only synthetic test passwords).
- **Static files:** `frontend/public` kept LF so launcher copies are identical.
- **Backups:**
  - `D:\HUMANAID-Backups\SQL\HumanitarianCrisisDB-final-verified-20261126.bak` (checksum verified).
  - Working tree: `D:\HUMANAID-Backups\Working-Tree-20261126`.
  - Evidence (screenshots, E2E, accessibility and stability results): `D:\HUMANAID-Backups\Evidence-20261126`.

**Results:**

| Check | Result |
|---|---|
| xUnit | 189/189 |
| Frontend | 36/36, lint clean, build clean |
| E2E | 170/170 (`HUMANAID_E2E_20261126_03`) |
| Audits | 0 vulnerabilities |
| EF model drift | none |
| Live site | healthy; 3 administrator accounts and all data intact |

**Remaining (external or authorisation):**

- SMTP and Twilio credentials.
- Native-speaker review.
- Usability study and formal WCAG audit.
- Docker trial build on a host with the engine.
- Hosting choice.
- SQL Server `max server memory` (instance-wide, needs administrator approval; see `TROUBLESHOOTING.md`).
- Dropping the 16 `HUMANAID_E2E_*` databases (script in `TESTING.md`, needs approval).
- Committing, pushing and opening the PR (needs authorisation).
- The academic report and presentation.

## 25–26 November 2026: earlier passes (Claude Code and Codex)

- **Codex:**
  - renamed the database to `HumanitarianCrisisDB` with a verified backup;
  - added the launcher memory preflight;
  - found the EF logging category bug;
  - analysed the memory-exhaustion incident;
  - reviewed the currency of the geographic data.
- **Claude Code:**
  - Web Push with real browser verification;
  - production fail-fast checks and the release script;
  - OpenAPI collisions fixed;
  - the brief re-traced, and escalation, merge, timeline, evidence, supply requests, briefings, assistant, routing, classification, Transport and Accessibility types, and volunteer notices added;
  - analytics cache (`RESOURCE_SEMAPHORE` stalls);
  - E2E, browser and stability suites in `tests/e2e`;
  - 133,820-request load test with 0 errors.
