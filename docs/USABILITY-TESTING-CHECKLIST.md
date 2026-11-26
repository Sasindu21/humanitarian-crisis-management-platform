# Real-user usability testing checklist

Automated tests prove the features work; they cannot show whether people find them easy. Run short
moderated sessions (5 participants per role group is enough to find most problems) on a **local
Development site with demo accounts** (`scripts/New-DemoAccounts.ps1`), never with real personal data.

## Before each session

- [ ] Obtain informed consent; explain the data is synthetic and the session can stop at any time.
- [ ] Ask the participant's preferred language (English, Sinhala or Tamil) and device (phone, tablet or desktop).
- [ ] Record: participant code, role, language, device, assistive technology (if any).

## Tasks (observe, do not help; note time, errors and comments)

| # | Role | Task | Success criterion |
|---|---|---|---|
| 1 | Citizen | Sign in, switch language, find the help assistant and ask where to find shelter | Correct answer found without help |
| 2 | Citizen | Submit a Food request with location and attach a photo | Request appears with evidence |
| 3 | Citizen | Find the status and timeline of the request | States the current status |
| 4 | Citizen | Turn on push notifications, then sign out | Understands what push shows |
| 5 | Case manager | Review the request, read the AI reasons, approve or override with a reason | Decision recorded |
| 6 | Case manager | Find a duplicate and combine it | Duplicate cancelled, not deleted |
| 7 | Logistics | Allocate stock, mark dispatched and delivered | Request becomes Fulfilled |
| 8 | Shelter admin | Place a household and request extra supplies from partners | Placement and supply request shown |
| 9 | Partner officer | Pledge supplies | Status becomes Pledged |
| 10 | Coordinator | Read the crisis briefing in Sinhala or Tamil and find overdue and escalated counts | Reads the correct numbers |
| 11 | Volunteer | Accept, start and complete an assignment | Completed |
| 12 | Any | Repeat one task on a phone (375 px wide) | Completed without horizontal scrolling |

## After each session

- [ ] System Usability Scale (10 questions) in the participant's language.
- [ ] "What was most confusing?" and "What would you change?"
- [ ] Log each problem with severity (blocker, major, minor), screen, language and device.

## Evidence-based improvement loop

1. Group problems by screen and severity.
2. Fix blockers and majors first, then re-test those tasks with new participants.
3. Record before and after task success and SUS scores in the final report.

## Reviews that need specialists

- **Native-speaker review** of all Sinhala and Tamil strings (`frontend/src/locales/*.js`, `NoticeLocalizer`, `CrisisBriefing`, `SupportAssistant`).
- **Formal WCAG 2.1 AA audit** with screen readers (NVDA or JAWS on Windows, TalkBack on Android). The automated axe checks find about 30–40% of issues; they do not certify conformance.
