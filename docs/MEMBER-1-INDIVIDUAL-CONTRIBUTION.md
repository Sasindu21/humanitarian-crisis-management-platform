# Member 1 — Individual contribution (review draft)

SE205.3 | Rakawarana / HUMANAID | Frontend development

## Scope
This contribution concerns the React/Vite user interface, particularly FE-001, responsive layouts, localization, accessibility improvements and regression coverage. The integrated system uses ASP.NET Core Web API and SQL Server; backend, database and AI algorithms are team contributions, not claimed as individual work.

## Problem and implementation
The assistance request form needs an existing crisis report. Previously it offered limited guidance when no report existed. The revised `RequestsPage.jsx` distinguishes loading, API failure, empty and ready states; provides retry and a Create crisis report action using navigation in `App.jsx`; and preserves the required report selection and submission safeguards. The state helper `crisisReportSelection.js` makes the logic independently testable. Styles in RequestsPage.css and Sinhala/Tamil locale entries support the same interaction across screens and languages.

A real 320px overflow problem was traced to a body minimum width; the layout and narrow header spacing were corrected. Landing and workspace contrast were improved and a color contrast helper and regression test added. Localized report counts avoid mixed-language UI. The React UI consumes the secured API; the server remains the authority for access and persistence. AI recommendations are advisory, deterministic rule-based results with staff review, not autonomous decisions.

## Evidence and verification
The [frontend report](MEMBER-1-FRONTEND-REPORT.md) records synthetic citizen sign-in, report submission, assistance request history and refresh, language switching, responsive checks and sampled axe scans. The 27 November 2026 synchronized Member 1 baseline reports 54 passing frontend tests, lint and build success. A separate isolated E2E run recorded 255 executed/passed, 4 blocked and 4 not tested. Targeted evidence 109 retains 15 pass/1 failed instrumentation assertion; evidence 111 verified 13 dashboard HTTP 200 responses but 14 blocked external connection attempts had unverified origin. Evidence 110 used a mocked API, not a live server.

The team integration report dated 30 November records 55 frontend tests, 232 backend tests and 260 executed E2E checks passing (4 blocked, 4 not tested). These are team results, not newly executed individual tests. The remote main CI checks passed at 778c819. The original contribution is documented in [PR #19](https://github.com/Sasindu21/humanitarian-crisis-management-platform/pull/19). The [reconciliation record](MEMBER-1-FINAL-RECONCILIATION.md) explains overlap with main.

## Learning and limitations
The implementation illustrates why loading, error and empty states must be distinct, why responsive testing needs measured overflow rather than visual impressions, and why automated accessibility checks do not substitute for real assistive technology. Personal reflections and final wording should be confirmed by the student. Native Sinhala/Tamil review, physical devices, screen readers, staff usability and production provider verification remain outstanding. Original university report guidelines were not available for this drafting pass; adapt to the official required format.

## References
- [Member 1 frontend report](MEMBER-1-FRONTEND-REPORT.md)
- [Member 1 checklist](MEMBER-1-FRONTEND-CHECKLIST.md)
- [Final integration report](https://github.com/Sasindu21/humanitarian-crisis-management-platform/blob/main/docs/FINAL-INTEGRATION-REPORT.md) (main branch)
- [Architecture](ARCHITECTURE.md)
- [Evidence index](MEMBER-1-EVIDENCE-INDEX.md)
