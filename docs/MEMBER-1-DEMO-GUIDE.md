# Member 1 demonstration guide

## Setup
Use the actual integrated main project on an authorized local Windows environment. Follow README and HUMANAID-operations.md. The documented launcher is ` .\START-WEBSITE.cmd ` (remove surrounding spaces); confirm SQL Server and the existing intended HumanitarianCrisisDB before starting. It may apply pending migrations; never run it against real/shared data without approval. Open http://localhost:5110 and check /health/ready. Alternatively use the documented Vite/API development configuration. Use synthetic accounts only and keep credentials private. Keep external messaging disabled.

## Demonstration order
1. Landing: show branding and English/Sinhala/Tamil switch; do not activate emergency calls.
2. Sign in with an authorized synthetic citizen/Viewer. Show dashboard and navigation.
3. In a separate safe empty-data or mocked API setup, open the assistance request form before any crisis reports exist. Show translated explanation, create-report action and disabled submission. Do not delete existing records to recreate this state.
4. Use the existing crisis report workflow to create a clearly synthetic record in the local test environment.
5. Submit a synthetic assistance request linked to that report. Show request history and refresh persistence.
6. Use browser responsive mode at 320px and 390px, then desktop width. Show navigation and layout; do not label emulation as physical-device testing.
7. Sign out. With an authorized staff account, show an advisory recommendation, review controls and audit history. Only make decisions on synthetic test cases.
8. Show original PR #19 and its commit history, frontend tests and documented main integration results.
9. Explain limitations: mocked FE-001 screenshot, scoped automated scans, pending human acceptance and external service checks.

If live setup or secure account access is unavailable, use the existing screenshot evidence and clearly label it historical rather than a live demonstration.
