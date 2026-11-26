# Volunteer and Donation Management

These workflows extend the existing HUMANAID operations API and React workspace. All data is recorded in SQL Server through EF Core. The added integration tests use a fresh in-memory SQLite database and synthetic users; they do not contact SQL Server or send email.

## Volunteers

- Signed-in users can create and edit their own skills, district, optional locality notes, availability flag, and optional availability window from **Volunteers**.
- Admins and Coordinators can verify profiles and see schedule-specific suggestions for approved requests. Suggestions use request type, recorded skills, district labels, profile verification, availability windows, and assignment overlap checks. They are rules-based and advisory, not a trained AI model.
- A coordinator must explicitly create each scheduled assignment for an already-approved assistance request. The assignment starts at `PendingAcceptance`; only its volunteer can accept or decline, start accepted work, or complete work. Staff can cancel unfinished assignments.
- Assignment state changes are recorded in `VolunteerAssignmentAudits` and can be viewed by the assigned volunteer and staff.
- A volunteer with no availability window has no time restriction beyond the availability flag. A saved window must include both endpoints and the assignment must fit entirely inside it. Once a window has ended the profile is labelled **Availability expired** (not "Available"), the volunteer is left out of suggestions and the assignment form is not offered until the volunteer saves a new window; a window that has not started yet is labelled **Available later**.

## Donations and campaigns

- Any signed-in user can register a financial (`Monetary`) or material donation record. Registration is bookkeeping only: there is no payment provider, payment authorization, transfer, refund, or automatic email.
- New contributions enter `PendingReview`. Admins approve or reject them with a required note. A rule flags a contribution for review when organization, donor, kind, amount, unit, and normalized description match a non-rejected contribution within 24 hours. A flag never automatically rejects a record.
- Financial records can be marked `Received` by staff only after administrator approval. This records a manual receipt confirmation; it does not initiate a transaction.
- Material records must be approved before collection can be recorded. Distribution is limited to previously collected quantities and requires an approved or in-progress assistance request. Each movement is recorded with its actor, time, quantity, note, and request when applicable.
- Admins and Coordinators can propose campaigns with a target and date range. Campaigns remain hidden from non-staff until an Admin approves them. Admins can close active campaigns. Monetary progress counts manually confirmed receipts; material progress counts recorded collections.
- Staff can enter expenditures as bookkeeping records. Entries remain pending until an Admin approves or rejects them with a note. Approval does not make a payment.
- All signed-in users can view approved expenditure entries; pending and rejected entries remain staff-only.
- Admins can review the audit log for donation, campaign, movement, and expenditure changes. Other users can view their own donation status; sensitive flag and review notes are staff-only.
- Existing donations remain readable as `RecordedLegacy` when their new nullable status is unset. Existing records are not backfilled or otherwise changed.

## Role gates

| Action | Required access |
| --- | --- |
| Edit own volunteer profile; respond to own assignments | Signed-in user |
| View profiles, verify volunteers, recommend/assign/cancel volunteer tasks | Admin or Coordinator |
| Register a donation; view own donation history, active campaigns, and approved expenditures | Signed-in user |
| View all donations, record receipts, collect/distribute supplies, record expenditure | Admin or Coordinator |
| Approve/reject donations, approve/reject/close campaigns, approve/reject expenditures, view audit history | Admin |
| Distribute donated supplies | Admin or Coordinator **and** approved/in-progress assistance request |

## Database migration

`AddAdvancedVolunteerDonationManagement` adds nullable volunteer schedule/location and workflow fields to existing rows, plus tables for volunteer assignment audit events, campaigns, supply movements, expenditures, and audit events. New nullable donation status/flag/campaign columns deliberately have no data backfill, so existing donation records remain unchanged. The migration is scaffolded but has **not** been applied to any SQL Server database.

The migration `20261124091525_AddAdvancedVolunteerDonationManagement` is applied and remains recorded in the preserved `HumanitarianCrisisDB` migration history. For any other environment, review and apply it only through the approved EF Core migration process; do not enable automatic production migration without the normal database change approval.

## API request examples

The `.http` file at `backend/VolunteerDonationManagement.http` lists the new endpoints and representative requests. Replace its local bearer-token variable with a token for the role required by each request. Never commit a real token.

## Known limitations

- Volunteer matching is deterministic keyword and locality scoring. Skill spelling, district labels, and availability are user-entered; travel distance and live location are not inferred.
- Duplicate screening checks exact donor/type/quantity/unit and normalized description matches within 24 hours. It is a review prompt, not fraud detection or a payment control.
- Financial amount/currency and expenditure values are manually entered records. The platform does not verify bank statements, receipts, fair market value, or physical custody.
- Donation campaign progress is based on the recorded receipt/collection actions, not external payment reconciliation or inventory accounting.
