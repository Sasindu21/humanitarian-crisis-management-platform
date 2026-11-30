# HUMANAID final integration report (30 November 2026)

This report covers the integration of IsumDilhara's repository
(`IsumDilhara/humanitarian-crisis-management-platform-2026`, commit `4c6ae2a`) into the main SQL Server
project, and the verification run after it. Earlier results stay in [FINAL-TEST-REPORT.md](FINAL-TEST-REPORT.md).

**Historical and new evidence are separate.**
- `docs/MEMBER-1-FRONTEND-REPORT.md`, `docs/MEMBER-1-FRONTEND-CHECKLIST.md` and the screenshots in
  `frontend/test/evidence/` are imported from the source repository. They describe tests carried out there.
- Only the results in the "Verification" section below were produced during this integration.

## 1. Repository comparison (file contents, not names)

Compared: source `4c6ae2a` (338 tracked files) against `release/final-project-candidate` `ac99975`.

| Category | Files | Decision |
|---|---|---|
| Identical apart from line endings | 54 of the 73 shared files that differ byte-for-byte | No action needed |
| Frontend improvements (crisis-report loading, error, empty and retry states; emergency banner with `tel:` links for 119 and 1990; HOT map tiles; `apiUrl()` for separate hosting; colour-contrast helper and tests; si/ta strings) | 23 | Integrated in `426c6ce` and `75ade33` before this pass, then reviewed line by line |
| Deployment (`frontend/vercel.json`, `frontend/.env.example`, `railway.env.example`) | 3 | Integrated; `railway.env.example` corrected (see Fixes) |
| Testing: isolated E2E capture mode (`backend/E2eTestSupport.cs`, `tests/e2e/e2e-api.mjs`, `e2e-browser.mjs`, `README.md`) | 4 + `Program.cs` hooks | **Integrated in this pass**, adapted to the default SQL Server instance, with stronger database validation |
| Backend: error helpers `IsUniqueViolation`, `IsForeignKeyViolation`, numeric overflow | `SqlErrors.cs` + 6 controllers | **Adapted to SQL Server** error numbers (547, 2601, 2627, 8115) |
| Database: PostgreSQL provider, `InitialPostgresSchema` migration, PostgreSQL check-constraint syntax, removal of SQL Server collation search and set-based Tamil fill | 8 | **Not adopted.** SQL Server stays the provider; the active migration folder is unchanged |
| Backend: weaker Production checks (SQL Server encryption check removed) | 1 | **Not adopted** (security regression) |
| Backend: trust every forwarding proxy; ignore role-seeding failures | `Program.cs` | **Not adopted** (IP spoofing and unsafe startup) |
| Generated build output (`backend/wwwroot/assets/*` from the source build) | 18 | **Not adopted**; the bundle is rebuilt from source here |
| Historical documentation and evidence | 9 | Kept, labelled as historical |

48 files exist only in this repository (for example migrations 13–15, MOHA Tamil GN data, location
reference tests and docs). All are preserved; none was deleted.

The archive branch `archive/isumdilhara-missing-files-20261130` holds 21 source-only files: 18 generated
assets, the two PostgreSQL migration files and `E2eTestSupport.cs`. The last is now integrated; the others
remain archived on purpose.

## 2. Changes made in this pass

| Area | Change |
|---|---|
| Security / hosting | Production CSP `img-src` now allows `https://*.tile.openstreetmap.fr`. Without it the integrated HOT map tiles were blocked whenever the backend ran outside Development. New test `frontend/test/mapTileCsp.test.js` fails on the old policy and passes on the new one |
| Backend | `SqlErrors.IsUniqueViolation`, `IsForeignKeyViolation`, `IsArithmeticOverflow`. Six controllers now check the whole exception chain instead of only `InnerException`, so errors wrapped by EF's retrying strategy are still mapped to 409 |
| Testing | E2E capture mode: both `ASPNETCORE_ENVIRONMENT=E2E` and `Testing:E2E=true` are required; a local server and a disposable `HUMANAID_E2E_*` database are enforced at startup (new `E2eTestSafetyTests`, 21 cases); email/SMS/push are captured on loopback; other outbound HTTP is blocked |
| Testing | E2E harness: accepts `localhost` or `localhost\SQLEXPRESS`; a non-list error response is recorded as FAIL instead of crashing the run; a negated check now also requires HTTP 200; responsive checks extended to 320, 360, 375, 390, 412, 430, 768, 1024, 1366, 1440 and 1920 px |
| Deployment | `railway.env.example`: persistent Data Protection path instead of `/tmp/keys`; least-privilege SQL login instead of `sa`; `TrustServerCertificate=False` and `Production__AllowUntrustedSqlCertificate=false` by default; migrations off by default with a backup note; messaging disabled by default; proxy rate-limit limitation documented |
| Frontend bundle | `backend/wwwroot` rebuilt from the current source with the launcher's sync process (the committed bundle predated the integrated frontend changes) |
| Docs | This report; DEPLOYMENT (separate hosting), SECURITY (E2E mode, rejected changes, proxy limitation), TESTING, README, tests/e2e/README |

## 3. Verification

| Check | Result (30 Nov 2026, this machine) |
|---|---|
| Frontend `npm ci`, `npm run lint` | 0 vulnerabilities; lint clean (the `globalThis.process` fix in `apiUrl.js` works) |
| Frontend `npm test` | **55/55 passed** (baseline 54 + `mapTileCsp.test.js`) |
| Frontend `npm run build` | succeeded; `backend/wwwroot` synchronised by `scripts/Start-Website.ps1` (23 assets, identical file list to `frontend/dist`) |
| Backend `dotnet build` (Release) | 0 warnings, 0 errors |
| Backend `dotnet test` | **232/232 passed** (baseline 211 + 21 `E2eTestSafetyTests`) |
| EF Core | `has-pending-model-changes`: none; 15 migrations; `HumanitarianCrisisDB` has all 15 applied, 0 untrusted foreign keys or check constraints (read-only query) |
| Dependency audit | npm 0 vulnerabilities; NuGet API and tests: no vulnerable packages |
| SQL Server + Chrome E2E, capture-only mode | Run 1 (`_01`): harness crashed on a SQL timeout during memory pressure (query re-timed at 40 ms); harness fixed. Run 2 (`_02`): 259/260, the failure was the new HOT map licence attribution flagged as untranslated; harness excludes only that attribution. Run 3 (`_03`): harness crashed on an unhandled proxy socket reset; fixed. **Run 4 (`HUMANAID_E2E_FINAL_20261130_04`): 260/260 PASS, 0 FAIL**, 4 BLOCKED and 4 NOT TESTED by design (real providers, push vendor service, external services, load test, native speakers, assistive technology, physical devices, real evidence upload in browser) |
| E2E notification isolation | Email 16, SMS 14, Push 15 captured on loopback; backend blocked 0 outbound requests; no real message sent |
| E2E responsive and accessibility | no horizontal overflow at 320, 360, 375, 390, 412, 430, 768, 1024, 1366, 1440 and 1920 px; mobile menu opens with `aria-expanded` at every mobile width; axe WCAG A/AA: 0 serious/critical, 0 moderate/minor |
| E2E workflow | crisis report → request → rule-based recommendation → human approve/override/reject → escalation → allocation and concurrency → shelter placement → volunteer task → notifications → delivery closes the case → feedback → audit timeline; password reset token single use; offline sync idempotency |
| Local site (`START-WEBSITE` launcher, `HumanitarianCrisisDB`, messaging disabled) | `http://localhost:5110` 200; `/health/ready` Healthy; serves the fresh bundle; anonymous API 401; invalid login 401; no migration applied |
| Not verified | hosted Vercel/Railway deployment; real SMTP/SMS/push delivery in this pass; native-speaker review; screen-reader testing; physical devices |

The four isolated E2E databases `HUMANAID_E2E_FINAL_20261130_01`–`_04` were left in place; evidence is in
`D:\HUMANAID-E2E-Runs\run-20261130-01\` (outside the repository).
