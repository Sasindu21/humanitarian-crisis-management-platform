# Pull request readiness: `feature/web-push-production-readiness-20261125`

Nothing has been committed, pushed or merged, and no history has been rewritten. The working tree holds
work from Claude Code and Codex sessions. The groups below split it into reviewable commits under the
repository owner's identity; apply them in order. Where one file spans two groups (`TriageController.cs`,
`Program.cs`, `ApplicationDbContext.cs`, locales), stage hunks with `git add -p`, or merge those groups.

A recovery copy of all uncommitted work is in `D:\HUMANAID-Backups\Working-Tree-20261126`:

- `tracked-changes.patch` (verified to reverse-apply)
- `untracked-files.zip`
- `base-commit.txt`

## Commits (as created)

The earlier 11-commit sketch needed hunk-level staging of shared files (`Program.cs`, `ApplicationDbContext`,
controllers, locales), which would have produced intermediate commits that do not compile. The work is
instead committed in **7 self-consistent commits**, each building and testing on its own, in this order:

| # | Message | Contents |
|---|---|---|
| 1 | `feat(api): Web Push, case coordination, supply requests, briefings, assistant, routing, paging and production checks` | All backend source, the two additive migrations and snapshot, `appsettings.json` (DB name, EF logging), and backend tests (189) |
| 2 | `feat(web): push consent, case timeline and evidence, coordination panels, paging, i18n dates, WCAG contrast, lazy loading` | `frontend/src`, `frontend/public/sw.js`, `frontend/test`, `package.json` and lock (axe-core dev dependency) |
| 3 | `chore(ops): CI fixes and xUnit in CI, launcher memory preflight, release, VAPID and demo-account scripts` | `.github/workflows`, `scripts/*`, `.gitattributes` |
| 4 | `feat(deploy): Dockerfile, Compose with Caddy HTTPS, environment template` | `Dockerfile`, `.dockerignore`, `deploy/*` |
| 5 | `test(e2e): repeatable SQL Server, browser, accessibility and stability suite` | `tests/e2e/*` |
| 6 | `docs: architecture, AI, security, testing, deployment, troubleshooting, compliance, API reference` | `docs/*`, `README.md`, `backend/Data/Reference/README.md`, `database/schema/*` |
| 7 | `build: deploy rebuilt frontend bundle to backend/wwwroot` | `backend/wwwroot/**` (generated) |

No temporary artefacts are in the tree. The probes and logs stayed in the session scratchpad, and
`frontend/dist` and `bin`/`obj` are ignored.

## Pull request description (draft)

### Summary

Completes the SE205.3 software requirements found by tracing the brief line by line, and hardens the platform
for review and deployment:

- **Communication:**
  - Web Push (VAPID, service worker, consent, SSRF allow-list), verified with a real Chrome subscription and the real push service.
  - Volunteer assignment notices.
  - Every notice localised in en/si/ta.
- **Case management:**
  - Escalation, and duplicate merge that never deletes.
  - A complete request timeline.
  - Secure evidence upload (content sniffing, 5 MB, sandboxed download).
  - Transport and Accessibility request types.
  - Automatic classification shown to reviewers.
  - Server-side paging, filtering and sorting.
- **Coordination:**
  - Supply requests from logistics and shelters that partners pledge against.
  - Multilingual crisis briefings.
  - A citizen help assistant that always shows emergency numbers for danger.
  - OSRM road distance with a labelled fallback.
- **Quality:**
  - OpenAPI schema collisions fixed.
  - Dates localised and remaining strings translated.
  - Zero axe WCAG A/AA violations.
  - Initial bundle 694 → 281 kB.
  - Analytics cache, which removes 25–50 s memory-grant stalls.
  - EF logging category bug fixed.
- **Operations:**
  - Production fail-fast checks.
  - CI fixed and now runs xUnit.
  - Release script; Docker and Caddy deployment.
  - Development-only demo-account script.

### Database

- Two additive migrations: `AddWebPushSubscriptions` and `AddCaseCoordinationEvidenceAndSupplyRequests`. Both are applied to `HumanitarianCrisisDB` after verified backups. Existing users, administrators, roles, requests and geographic data are unchanged.
- Backups (checksummed, copy-only, verified) in `D:\HUMANAID-Backups\SQL\`:
  - `HumanitarianCrisisDB-before-case-coordination-20261125.bak`
  - `HumanitarianCrisisDB-final-verified-20261126.bak`

### Verification

| Check | Result |
|---|---|
| xUnit | 189/189 |
| Frontend | 36/36; lint and build clean |
| End-to-end on SQL Server and Chrome | 170/170 (live role matrix, full UAT workflow, security probes, axe, Web Push) |
| Load | 133,820 requests in 10 min, 0 errors, p95 117 ms |
| Audits | NuGet and npm: 0 vulnerabilities |
| EF model drift | none |
| Secret scan | no real secrets in Git-bound files |

Details: `docs/FINAL-TEST-REPORT.md`, `docs/RUNTIME-STABILITY.md`.

### Needs the repository owner

- SMTP and Twilio credentials, to verify live email and SMS.
- Native-speaker review of Sinhala and Tamil.
- A usability study and formal WCAG audit.
- A trial Docker build on a host with a running Docker engine.
- Choice of hosting.
- The academic report and presentation (final stage).
