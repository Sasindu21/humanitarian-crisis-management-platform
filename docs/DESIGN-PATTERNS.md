# Design patterns in HUMANAID

Only patterns that exist in the code are listed. Each entry names the types involved and why the
pattern was chosen over a simpler alternative.

| Pattern | Where | Why |
|---|---|---|
| Repository | `ITriageRepository` / `EfTriageRepository` (`backend/Operations/Triage/TriageRepository.cs`) | Isolates the triage recommendation-and-review aggregate (recommendation, human decision, audit) from controllers, so the review workflow can be tested and changed without touching HTTP code. Simple CRUD controllers use the EF Core `DbContext` directly, which already acts as a repository and unit of work; wrapping them again would add code without benefit. |
| Unit of Work | `ApplicationDbContext.SaveChangesAsync` with explicit transactions for allocations, placements and the DS/GN import | Business changes and their outbox events commit together, or not at all. |
| Dependency Injection | `backend/Program.cs` registrations; constructor injection everywhere | Swappable infrastructure (SMTP, SMS, geocoding, clock via `TimeProvider`) and isolated tests (`RecoveryApplication` replaces the database and email sender). |
| Strategy | `ITriageStrategy` (`RuleBasedTriageStrategy`, `CategoryBaselineTriageStrategy`); `INotificationChannel` (`EmailNotificationChannel`, `SmsNotificationChannel`) | Triage scoring and delivery channels vary independently of the workflows that use them. A new channel (for example push) is one new class plus a registration. |
| Factory | `TriageStrategyFactory` (selects the configured strategy and the fallback); `SmsSenderFactory` (chooses Twilio or the disabled sender from configuration) | Keeps configuration-driven construction in one place instead of `if` chains in callers. |
| Null Object | `DisabledSmsSender` | SMS is optional. The disabled sender records "not configured" instead of callers checking for a missing provider. |
| Observer / Publish–Subscribe | `IOutboxEventSubscriber` with `InAppNotificationSubscriber` and `ExternalChannelSubscriber`, dispatched by `OutboxProcessor` | Controllers publish one case-notice event; any number of reactions (in-app, email, SMS) subscribe without the controllers knowing about them. |
| Transactional Outbox | `OutboxEvent`, `OutboxSignalInterceptor`, `OutboxDispatcher` (`backend/Events`) | The asynchronous, event-driven notification workflow required by the brief. Events are stored in the same transaction as the business change, delivered at least once with exponential back-off, and de-duplicated by unique keys (`CaseNotification.EventKey`, `CommunicationDeliveries(EventKey, Channel)`). |
| Options | `OutboxOptions`, `SmsOptions`, `GeocodingOptions`, `PasswordResetOptions`, `TriageOptions` | Typed, validated configuration; secrets come from environment variables or user secrets. |
| Specification-style permission groups | `OperationsAccess` role groups (`Cases`, `Logistics`, `Funding` …) shared by `[Authorize]` and business-logic checks | One definition of who may do what, mirrored by `frontend/src/workspaceAccess.js` and tested on both sides. |

## Human-in-the-loop safeguards

- AI triage, shortage ranking, anomaly signals and volunteer, shelter and resource suggestions are
  advisory. None of them changes a request's status, reserves stock or assigns people.
- Every final triage decision records the original recommendation, confidence, the human action
  (approve, override, reject or defer), the reviewer and the time.
- Suspicious-request signals (`AnomalyDetector`) explain why a request deserves a closer look; they
  never reject, delete or deprioritise it.
