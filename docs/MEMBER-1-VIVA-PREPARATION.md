# Member 1 viva preparation

Practice in your own words; distinguish individual work from team modules. Answers below are concise study notes.

1. **What is React?** A library for building component-based user interfaces.
2. **Why Vite?** It provides a fast development server and production bundling.
3. **What is JSX?** JavaScript syntax for describing UI elements.
4. **What is a component?** A reusable unit of UI and its associated behavior.
5. **What are props?** Inputs passed from a parent to a component.
6. **What is state?** Data that can change and trigger UI updates.
7. **What are hooks?** React functions for managing state and other component behavior.
8. **What is a controlled input?** An input whose value is maintained by React state.
9. **What is FE-001?** Clear crisis-report selection guidance for assistance requests.
10. **Why separate loading from empty?** Data may not have arrived yet; no results is a different condition.
11. **Why separate error from empty?** A failed request does not prove that no records exist.
12. **Why provide retry?** It allows recovery from a temporary data-loading failure.
13. **Why add Create crisis report?** It points the user to the prerequisite workflow.
14. **Why prevent invalid submission?** To avoid incomplete requests and unnecessary API calls; server validation still applies.
15. **Where is FE-001 UI implemented?** RequestsPage.jsx, with navigation in App.jsx.
16. **Why use crisisReportSelection.js?** It isolates deterministic selection-state logic for testing.
17. **What is a regression test?** A test that helps prevent a previously fixed issue recurring.
18. **What caused the narrow layout defect?** A fixed body minimum width contributed to overflow at 320px.
19. **How was responsiveness measured?** Compare viewport/client width with scroll width and inspect layout.
20. **Why test 320px?** Narrow screens expose constraints that may not appear on larger displays.
21. **What is color contrast?** The visual luminance difference between foreground and background.
22. **Why test contrast?** To make controls and text easier to read.
23. **What is axe-core?** An automated accessibility testing engine.
24. **Does zero axe violations mean full WCAG compliance?** No; manual and assistive-technology evaluation are still necessary.
25. **What is localization?** Adapting interface text and formats for different languages.
26. **Why use translated interpolation?** It avoids combining localized text with unintended English count labels.
27. **What is a REST API?** A resource-oriented HTTP interface between client and server.
28. **What is JWT?** A token format used by this application's bearer authentication.
29. **Authentication versus authorization?** Authentication identifies the user; authorization determines permitted actions.
30. **Why are frontend role checks insufficient?** A user can bypass the UI; the server must enforce permissions.
31. **What is SQL Server's role?** Persistent relational storage, managed by the backend and EF Core.
32. **What does EF Core do?** Maps backend entities to relational data and supports migrations.
33. **What is the mapping stack?** Leaflet with OpenStreetMap-based mapping; it is part of the integrated application.
34. **How does AI triage work here?** Deterministic rules produce advisory recommendations for authorized human review.
35. **Why human approval?** Operational decisions require accountable review rather than automatic dispatch based on a score.
36. **What is a pull request?** A proposed change with reviewable commits and checks.
37. **What is CI?** Automated integration checks such as build, lint and tests.
38. **Why is PR #19 still relevant?** It preserves individual contribution evidence even when code overlaps with main.
39. **What were the reported test results?** Member 1 baseline: 54 frontend passes; later team main: 55 frontend, 232 backend and 260 executed E2E passes, with 4 blocked and 4 not tested.
40. **What remains unverified?** Human translation, native screen reader, physical-device and staff usability testing; external providers and production deployment were not verified in the final integration pass.
41. **Why use synthetic data?** To avoid exposing real people or triggering actual emergency notifications.
42. **What would you improve next?** Complete human acceptance checks and review any actual defects found, rather than duplicate existing functionality.

Sources: [frontend report](MEMBER-1-FRONTEND-REPORT.md), [architecture](ARCHITECTURE.md), [API](API.md), [final reconciliation](MEMBER-1-FINAL-RECONCILIATION.md). 
