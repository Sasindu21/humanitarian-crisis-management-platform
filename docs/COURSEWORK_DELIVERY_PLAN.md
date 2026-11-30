# HUMANAID — SE205.3 coursework delivery plan

> Status on 18 November 2026: planning/baseline audit, **not** a claim of a finished system. Source: university 2026 coursework, final-report guideline and presentation guideline supplied by the team.
>
> **Deadline**: 30 November 2026, 23:00. Confirm the NLearn submission locations and latest lecturer announcements before submission.

## Final integration status - 24 November 2026

### Follow-up verification - 26 November 2026

This section supersedes earlier limitations only where evidence is stated below. It is not a claim that every coursework requirement is complete.

- Local map tiles loaded after the Leaflet request referrer policy was corrected; the user supplied a working-map screenshot.
- Assignment, escalation and request timelines were exercised in the local website and confirmed through user screenshots.
- Gmail SMTP delivered a real case-assignment update for request #3 to the requester's inbox. Credentials remain outside source control; other computers must configure their own sender.
- Supporting JPG/PNG/PDF attachments have authenticated upload/download, size/count limits, duplicate-file checks and timeline entries. Signature checks are not antivirus scanning. Storage is in SQL Server; local browser upload verification remains pending.
- The next update implements conservative human-confirmed duplicate consolidation and case transitions. Merge retains both original records, evidence and assessments; it does not add duplicate quantities. It is restricted to the same requester, crisis, type, unit and quantity, with operational-record safeguards. It does not merge different households' needs or migrate existing allocations.
- Case completion requires recorded delivered supplies, enough active shelter placements, or a completed rescue task, and refuses unfinished allocations/tasks. A reason, role checks and audit records are required. These changes have isolated integration tests; installation and SQL Server/browser verification on the user's laptop remain pending.
- Still outstanding: a full current requirements traceability review; professional dashboard/home/mobile design; current end-to-end allocation/shelter/volunteer/donation UAT; final academic report, diagrams and submission evidence. SMS delivery and external AI-provider integration have not been verified. Current AI rules must not be presented as a validated machine-learning model.

This update records the latest available verification evidence.
The original planning sections below are retained as the
historical baseline from 18 November 2026.

| Workstream | Current status |
|---|---|
| Planning | Original coursework delivery plan preserved |
| GitHub | Integration branch committed and pushed before this documentation update |
| Frontend | React implementation integrated; recorded lint, build and 22 automated tests passed |
| Backend | ASP.NET Core implementation integrated; recorded 71 automated tests passed |
| Database | Isolated SQL Server verification recorded; 31 tables and seven migrations |
| Location management | Nine provinces and 25 districts verified in the isolated database |
| AI | Explainable rule-based recommendations with human review; not a validated ML model |
| Testing | Latest Backend CI run 45448932153 succeeded for commit 34832c6 |
| Final report | Technical test report available; academic final report not yet verified |
| Presentation | Final recording and submission not yet verified |

### Remaining limitations

- Live SMTP remains disabled.
- Financial transaction processing remains disabled.
- Verified DS and GN division datasets are unavailable.
- Some live geolocation and map-marker scenarios remain unverified.
- AI recommendations are advisory and require human approval.
- Full academic role coverage must be checked against the coursework.
- Frontend CI passed on an earlier commit; final release checks remain required.

### Remaining consolidation tasks

- Review the outstanding SQL schema reference differences.
- Review separate local worktrees and preserved utilities.
- Verify original coursework and submission requirements.
- Complete the academic report and presentation.
- Review and approve the integration pull request.
- Verify the final release before removing duplicate worktrees or databases.
- Preserve verified backups and contributor history.

### Verification references

- docs/FINAL-TEST-REPORT.md
- docs/HUMANAID-operations.md
- docs/AI-Triage-Demo.md
- docs/LOCATION-AND-MAPPING.md
- docs/OPERATIONS-ANALYTICS.md
- docs/PASSWORD-RECOVERY.md
- docs/VOLUNTEER-DONATION-MANAGEMENT.md
- Backend CI run: 45448932153
- Verified backend CI commit: 34832c6

---


## 0. Source-of-truth and merge safety

- GitHub repo: `Sasindu21/humanitarian-crisis-management-platform` (private).
- GitHub default `main` currently contains the initial repository scaffolding, not an integrated, deployable end-to-end application.
- `feature/frontend`: React/Vite crisis-report dashboard and CRUD.
- `feature/frontend-auth-integration-20261118`: draft PR for login, registration, JWT requests, logout and a frontend CI check; **not yet reviewed or merged**.
- `feature/database`: SQL Server/EF Core models and resource-types controller as pushed at review time.
- `feature/backend`: early Web API code. `feature/ai-testing`: placeholder only.
- Developer's local Visual Studio project contains newer controllers, Identity/JWT and migrations that are **not all in the remote GitHub branch**. **Do not merge, reset, force-push or overwrite any working tree until it is committed, reviewed and backed up.**
- With two active developers, work on narrowly scoped `feature/<task>` branches, one issue/PR per capability. PR review by the other developer, no direct push to `main`; require CI and an evidence screenshot before merge.
- For individual-contribution marks, record actual work performed by each person. Do not attribute AI-generated or teammates' changes to someone who did not do them. Clarify six-member presentation timing against the actual team size with course staff.

## 1. Required end-to-end demonstration

A real authenticated citizen submits an assistance request during a declared crisis. A coordinator verifies the request, reviews AI classification and urgency with explanation/confidence, **approves/modifies/rejects/defers** the recommendation (with persistent audit trail), evaluates limited inventory and shelter capacity, allocates resources with authorized approval and conflict/shortage prevention, triggers an idempotent user notification, and marks the request completed. Show the result on dashboards, map and database with repeatable test data.

The complete journey should never rely on a static-only screen, invented statistics, or an unpersisted approval event.

## 2. Nine development stages and measurable exits

| Step | Workstream | Exit criteria | Status at GitHub audit |
|---|---|---|---|
| 1 | Planning | Requirements traceability, roles, scenarios, architecture choice, risk list | Partial |
| 2 | GitHub | Safe task branches, PR review, CI, readme, secret scanning | Partial |
| 3 | Frontend | Auth, citizen requests, coordinator dashboard, inventory, shelters, volunteers, administration, responsive/accessibility | Partial |
| 4 | Backend | ASP.NET Core API for all core cases, validation, RBAC, service boundaries, resilience | Partial; local work not fully pushed |
| 5 | Database | SQL Server migrations/FKs, requests/history, approval audits, capacities, allocations, donations, notification ledger | Partial |
| 6 | AI | Working request scoring/classification and explainable recommendations; mandatory human review/override | Not verified |
| 7 | Testing | Unit, API, integration, UAT, negative and failure tests with recorded evidence | Partial |
| 8 | Final report | All 10 guideline chapters, citations, diagrams, evidence, correct links, <=4000 words | Not started in repository |
| 9 | Presentation | 10-minute recorded Zoom/Teams group demo & contribution sections, accessible OneDrive link | Not verified |

## 3. Functional modules to implement/test

### Actors and RBAC
Coursework includes Citizen, Emergency Coordinator, Incident/Case Manager, Resource/Logistics Manager, Shelter Administrator, Volunteer Coordinator, Donor/Funding Officer, Partner Organisation Officer and System Administrator. Existing demo roles Admin/Coordinator/Volunteer/Viewer do not yet implement all permissions. Produce a documented permission matrix, ensure server-side authorization, and never rely on hidden buttons for security. Public registration should not grant privileged roles.

### Crisis / citizen requests
- Crisis event and operational areas; requests with category, description, urgency, evidence reference, location, contact/privacy handling.
- Submit, verify, prioritise, assign, merge duplicates (never auto-delete valid requests), close, and track statuses with transitions and auditable history.
- Validation prevents negative quantities, invalid relationships, illegal status transitions and duplicate submissions.

### Resource, shelter, volunteer, donor
- Resource type / inventory and allocation with multi-constraint matching, stock-shortage conflicts, transactional stock reservation, dispatch lifecycle.
- Shelter capacity, occupancy and suitability; refuse over-allocation.
- Volunteer verified skills, availability, assignment, acceptance, completion.
- Donations/campaigns, allocation and transparency; payments optional.

### AI / human governance
- AI classification and urgency scoring, recommended resource/shelter/volunteer matches with confidence and rationale.
- Persist original recommendation, prompt/model/version if applicable, human action (approve/modify/reject/defer), decision-maker and timestamp, including overrides.
- Critical humanitarian action is held pending human approval; never automatically allocate critical aid based solely on AI output.
- On AI outage: return honest 'unavailable' state and allow authorized manual decision; no fake scores.

### External integrations
- At least one real map integration with coordinates, verified markers and geocoding/routing if available.
- At least one real communication integration (email or SMS) with safe development provider, retry/error logs and deduplication.
- No requirement for IoT or hardware telemetry.

### Quality/security
- JWT, secure password hashing, RBAC in API/business services, data minimisation, audit logging, TLS, input/file validation, rate limiting.
- Graceful handling of unavailable external services; idempotent notification processing; transactional allocation.
- Operational metrics: unresolved requests, average response time, resource utilisation, shelter occupancy, AI overrides.

## 4. Architecture and report evidence requirements

Report outline per guideline:
1. Introduction: background, problem, solution, objectives, scope.
2. Requirements: functional/NFR, roles, use-case diagram, major use cases.
3. Architecture: overview, diagrams for frontend/backend/database/external services/deployment.
4. Design: **mandatory class diagram**, ER diagram, major tables/relationships, API design, 2–4 sequence diagrams, component diagram.
5. Patterns and architectural choices: discuss **only patterns actually implemented** and alternatives.
6. AI: features, workflow, human-in-the-loop, limitations.
7. Implementation: technologies, frontend/backend/database/API, authorization, third parties.
8. Testing: unit/API/integration/UAT and outcomes.
9. Demonstration/evaluation: real UI, AI decisions, Swagger/Postman, SQL evidence, requirements evaluation.
10. Individual contributions, Git commit history and repository link; **NSBM OneDrive source-code link viewable by evaluators**; references.

Formatting: formal academic writing, section numbers, about 1.15 line spacing, numbered pages except cover, max 4,000 words excluding references/appendices, one PDF named `Group_<NUMBER>_Final_Report.pdf`.

Presentation: Zoom/Teams recording with group members present and video on; self-introduction with name and index; 10-minute guideline (4 minutes project demonstration, 1 minute per member, written for six-person group). Show objectives, architecture/OOP, live features, contribution, technologies and risks. Confirm allocation of recording time if only two members actively participate. Upload recording to NSBM OneDrive with evaluator viewing access; paste link into Word and submit in NLearn.

### Deliverable/source ambiguity to verify
The coursework describes a single ZIP bundle in the LMS; the separate final-report guidelines require a standalone PDF and accessible NSBM OneDrive source-code link; the NLearn screenshot has separate report/source and video submission areas. **Comply with the actual NLearn assignments and verify with lecturer before choosing the final upload arrangement**. Never omit the OneDrive source-code link, GitHub link or accessible presentation video link.

## 5. Immediate execution order

1. Save and push local uncommitted backend/Identity/JWT work to a backup task branch (not `main` or another contributor's branch).
2. Make a clean backend integration PR, verify database migration and startup; write API contracts/OpenAPI evidence.
3. Run frontend auth draft PR through `npm ci`, `npm run lint`, `npm run build`, live login/JWT tests; resolve failures.
4. Build/test full citizen-request workflow, including coordinator RBAC.
5. Implement auditable AI recommendation / human approval and transactional resource allocation, shelter/volunteer flows.
6. Connect notifications and mapping, and cover failures.
7. Automate and record all UAT scenarios, capture screenshots/commit evidence while features are built.
8. Write report from **verified implementation only**, not planned features; export PDF and assemble final demonstration.
9. Verify all OneDrive permissions, names, GitHub/source links and NLearn status before 30 November 23:00.

## 6. Critical UAT scenarios

- Anonymous protected endpoint -> 401; authenticated Viewer accessing Admin endpoint -> 403; valid permitted account -> 200.
- Citizen submits emergency request -> persisted DB record -> citizen sees real status.
- Coordinator identifies duplicate recommendation -> human chooses merge/reject; original record preserved.
- AI recommends higher urgency -> coordinator reviews/confirms/overrides -> immutable audit event.
- Two critical requests compete for one limited resource -> never allocate more than stock; provide shortage alternatives.
- Shelter at capacity -> reject additional allocation; log reason.
- Notification retry -> exactly one delivered notification per event.
- AI/map/notification provider unavailable -> graceful error and authorized fallback, no false success.
- Cross-role unauthorized action -> API denies and audit logs.
- Desktop, tablet and mobile flows readable/keyboard accessible.

## 7. Definition of done for each PR

- Behavior implemented in actual code and persisted where needed.
- Automated build/tests successful, no hardcoded real secrets.
- API request/response examples; role authorization tested.
- Relevant documentation/diagram and screenshot recorded.
- Other developer reviewed and approved; no risky merge or reset.
