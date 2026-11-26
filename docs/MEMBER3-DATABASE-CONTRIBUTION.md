# Member 3: Database and Resource Management

## Responsibility

This document records the verified contribution of Member 3:

- SQL Server Express database validation
- EF Core migration verification
- Resource inventory, allocation, request and shelter validation
- Donation and campaign database validation
- Reproducible isolated-database test evidence
- Member 3 database documentation and ER design

Existing backend, frontend, Identity and migration work authored by other contributors is not claimed here.

## Database architecture

The database is Microsoft SQL Server Express. ASP.NET Core uses Entity Framework Core 10, with EF Core migrations under `backend/Data/Migrations/`. The migration history table is authoritative for migration order.

The normal application database is `HumanitarianCrisisDB`. Synthetic resource validation and negative tests are intended for `HumanitarianCrisisDB_Test`. The checked-in validation scripts explicitly switch to and guard the test database.

The local SQL Server instance used for validation is `.\SQLEXPRESS`.

## EF Core migration verification

The updated repository contains 13 migration source files. `HumanitarianCrisisDB_Test` has all 13
recorded in `__EFMigrationsHistory`, with no missing or unexpected IDs. The latest is
`20261126190729_AddOfficialProvinceDistrictNames`.

That upstream migration is data-only: it fills missing Sinhala and Tamil province/district names by code
and does not change tables, keys, or relationships. The isolated test database currently contains zero
province rows and zero district rows, so location-name data verification is **NO DATA**, not a pass.
The migration has been applied only to `HumanitarianCrisisDB_Test`; no migration was applied to
`HumanitarianCrisisDB` or Azure.

The upstream migration's `Down` method clears values equal to its hard-coded names without recording
whether `Up` wrote each value. It could therefore clear a matching value that predated the migration.
No location rows existed in the isolated database during this verification, and no rollback was run.

## Setup

Run SQL Server Express and SSMS, then verify the test database:

```powershell
sqlcmd -S .\SQLEXPRESS -E -d HumanitarianCrisisDB_Test -Q "SELECT DB_NAME();"
```

If an isolated test database needs a migration update, explicitly override the application connection string
for this PowerShell process and verify the target before invoking EF:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Testing'
$env:DOTNET_ENVIRONMENT = 'Testing'
$env:ConnectionStrings__DefaultConnection = 'Server=.\SQLEXPRESS;Database=HumanitarianCrisisDB_Test;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
$env:Operations__MigrateOnStartup = 'false'
$jwtBytes = New-Object byte[] 48
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($jwtBytes)
$rng.Dispose()
$env:Jwt__Key = [Convert]::ToBase64String($jwtBytes)
$env:Jwt__Issuer = 'HUMANAID-Local-Tools'
$env:Jwt__Audience = 'HUMANAID-Local-Tools'

$database = sqlcmd -S .\SQLEXPRESS -E -d HumanitarianCrisisDB_Test -h -1 -W -Q "SELECT DB_NAME();"
if ($database.Trim() -ne 'HumanitarianCrisisDB_Test') {
    throw 'Refusing to apply migrations: the configured target is not HumanitarianCrisisDB_Test.'
}

dotnet ef database update --project backend --startup-project backend --context ApplicationDbContext
```

These settings are process-local, use a throwaway signing key, and direct migrations only to the isolated test database.
Do not run the migration command unless the target verification succeeds.

## Validation scripts

- [HUMANAID_Advanced_Database_Validation.sql](../database/scripts/HUMANAID_Advanced_Database_Validation.sql) checks primary keys, foreign keys, check constraints, indexes and migration history.
- [HUMANAID_Resource_Management_Validation.sql](../database/scripts/HUMANAID_Resource_Management_Validation.sql) checks resource, allocation, request, shelter, placement and donation data, plus inventory and shelter summaries.

Both scripts use `HumanitarianCrisisDB_Test` and refuse to execute when the active database name is different.

Run them from the repository root:

```powershell
sqlcmd -S .\SQLEXPRESS -E -i database\scripts\HUMANAID_Advanced_Database_Validation.sql
sqlcmd -S .\SQLEXPRESS -E -i database\scripts\HUMANAID_Resource_Management_Validation.sql
```

## ER diagram

The diagram below includes the main Member 3 and integration entities actually represented in the EF Core model.

```mermaid
erDiagram
    APPLICATION_USER o|--o{ EMERGENCY_REQUEST : submits
    CRISIS_REPORT ||--o{ EMERGENCY_REQUEST : contains
    PROVINCE ||--o{ DISTRICT : contains
    DISTRICT ||--o{ DS_DIVISION : contains
    DS_DIVISION ||--o{ GN_DIVISION : contains
    PROVINCE o|--o{ CRISIS_REPORT : affects
    DISTRICT o|--o{ CRISIS_REPORT : affects
    GN_DIVISION o|--o{ EMERGENCY_REQUEST : locates
    GN_DIVISION o|--o{ RESOURCE_INVENTORY : locates
    APPLICATION_USER ||--o| VOLUNTEER_PROFILE : owns
    VOLUNTEER_PROFILE ||--o{ VOLUNTEER_ASSIGNMENT : receives
    EMERGENCY_REQUEST ||--o{ VOLUNTEER_ASSIGNMENT : receives
    VOLUNTEER_ASSIGNMENT ||--o{ VOLUNTEER_ASSIGNMENT_AUDIT : records
    EMERGENCY_REQUEST ||--o{ RESOURCE_ALLOCATION : allocated
    RESOURCE_TYPE ||--o{ RESOURCE_INVENTORY : stocked_as
    RESOURCE_INVENTORY ||--o{ RESOURCE_ALLOCATION : provides
    EMERGENCY_REQUEST ||--o{ SHELTER_PLACEMENT : placed_for
    SHELTER ||--o{ SHELTER_PLACEMENT : receives
    EMERGENCY_REQUEST o|--o{ RESOURCE_REQUEST : receives
    RESOURCE_TYPE o|--o{ RESOURCE_REQUEST : requested
    SHELTER o|--o{ RESOURCE_REQUEST : may_request
    RELIEF_ORGANIZATION o|--o{ RESOURCE_REQUEST : may_receive
    RELIEF_ORGANIZATION ||--o{ DONATION_RECORD : submits
    DONATION_CAMPAIGN o|--o{ DONATION_RECORD : collects
    EMERGENCY_REQUEST o|--o{ DONATION_RECORD : may_support
    DONATION_RECORD ||--o{ DONATION_MOVEMENT : tracks
    EMERGENCY_REQUEST o|--o{ DONATION_MOVEMENT : may_receive
    DONATION_CAMPAIGN o|--o{ DONATION_EXPENDITURE : funds
    EMERGENCY_REQUEST o|--o{ DONATION_EXPENDITURE : may_receive
    EMERGENCY_REQUEST ||--o{ REQUEST_HISTORY_ENTRY : records
    EMERGENCY_REQUEST ||--o| TRIAGE_RECOMMENDATION : has
    EMERGENCY_REQUEST o|--o{ EMERGENCY_REQUEST : merged_into

    APPLICATION_USER {
        string Id PK
        string FullName
        string Email
        datetime2 CreatedAt
    }
    PROVINCE {
        int Id PK
        string Code
        string NameEnglish
        string NameSinhala "nullable"
        string NameTamil "nullable"
    }
    DISTRICT {
        int Id PK
        int ProvinceId FK
        string Code
        string NameEnglish
        string NameSinhala "nullable"
        string NameTamil "nullable"
    }
    DS_DIVISION {
        int Id PK
        int DistrictId FK
        string Code
    }
    GN_DIVISION {
        int Id PK
        int DSDivisionId FK
        string Code
    }
    CRISIS_REPORT {
        int Id PK
        int ProvinceId FK
        int DistrictId FK
        string Status
    }

    EMERGENCY_REQUEST {
        int Id PK
        int CrisisReportId FK
        string RequesterUserId FK
        int GNDivisionId FK
        int MergedIntoRequestId FK
        decimal QuantityRequested
        string Status
    }
    TRIAGE_RECOMMENDATION {
        int Id PK
        int EmergencyRequestId FK
        string Priority
        int Score
        string State
    }
    REQUEST_HISTORY_ENTRY {
        int Id PK
        int EmergencyRequestId FK
        string Action
        datetimeoffset OccurredAt
    }
    VOLUNTEER_PROFILE {
        int Id PK
        string UserId FK
        bool Verified
        bool Available
    }
    VOLUNTEER_ASSIGNMENT {
        int Id PK
        int VolunteerProfileId FK
        int EmergencyRequestId FK
        string Status
    }
    VOLUNTEER_ASSIGNMENT_AUDIT {
        int Id PK
        int VolunteerAssignmentId FK
        string Action
        datetimeoffset OccurredAt
    }
    RESOURCE_TYPE {
        int Id PK
        string Code
        string NameEnglish
        string UnitOfMeasure
        bool IsActive
    }
    RESOURCE_INVENTORY {
        int Id PK
        int ResourceTypeId FK
        decimal QuantityAvailable
        string StorageLocation
        double Latitude
        double Longitude
    }
    RESOURCE_ALLOCATION {
        int Id PK
        int EmergencyRequestId FK
        int ResourceInventoryId FK
        decimal QuantityAllocated
        string Status
    }
    SHELTER {
        int Id PK
        string Name
        int Capacity
        int Occupied
    }
    SHELTER_PLACEMENT {
        int Id PK
        int ShelterId FK
        int EmergencyRequestId FK
        int People
        datetimeoffset ReleasedAt
    }
    RESOURCE_REQUEST {
        int Id PK
        int ResourceTypeId FK
        int ShelterId FK
        int EmergencyRequestId FK
        decimal Quantity
        string Status
    }
    RELIEF_ORGANIZATION {
        int Id PK
        string Name
    }
    DONATION_CAMPAIGN {
        int Id PK
        decimal TargetAmount
        datetimeoffset StartsAt
        datetimeoffset EndsAt
        string Status
    }
    DONATION_RECORD {
        int Id PK
        int ReliefOrganizationId FK
        int CampaignId FK
        decimal Quantity
        string Status
    }
    DONATION_MOVEMENT {
        int Id PK
        int DonationRecordId FK
        decimal Quantity
        string Kind
    }
    DONATION_EXPENDITURE {
        int Id PK
        int CampaignId FK
        int EmergencyRequestId FK
        decimal Amount
        string Status
    }
    CASE_NOTIFICATION {
        int Id PK
        string UserId "No database FK"
        int EmergencyRequestId "No database FK"
        string Message
        datetimeoffset CreatedAt
    }
```

`CaseNotifications.UserId` and `CaseNotifications.EmergencyRequestId` are scalar columns but have no database
foreign-key constraints in the current EF model/migrations; they are intentionally not drawn as relationships.
All drawn edges correspond to actual migration/database foreign keys, with optionality based on nullable FK columns.

## Resource and donation rule summary

| Rule | API enforcement | Database constraint | Existing verification |
|---|---|---|---|
| Negative resource stock | Inventory range rejects negative values | No dedicated stock check constraint found | 36 targeted API tests plus SQL detection |
| Zero/negative allocation | Data annotation requires at least 0.01 | No dedicated allocation check constraint found | Explicit API test; SQL detection |
| Insufficient stock | Allocation checks request remaining quantity and inventory stock | SQL transaction/update and EF execute update | Automated API test |
| Human approval before allocation | Request status must be Approved or InProgress; Logistics role required | No equivalent workflow constraint | Automated API test |
| Allocation status transitions | Approved/Dispatched/Delivered/Cancelled transition checks | No dedicated status-transition constraint | Automated API test |
| Repeated allocation status | Same status returns NoContent; unsupported transitions return Conflict | No dedicated status-transition constraint | New isolated cancellation test |
| Allocation cancellation stock restoration | Cancelled allocation restores inventory atomically | No stock restoration constraint | New isolated cancellation test |
| Duplicate stock deduction | Conditional stock update plus Serializable transaction | SQL Server update transaction | Partial; no SQL Server concurrent load test |
| Shelter capacity/occupancy | Create/update/place/release checks | `CK_Shelters_Occupancy` and coordinate constraints | Automated API tests and SQL validation |
| Resource request quantity | Data annotation requires at least 0.01 | No dedicated quantity check constraint found | Automated API test |
| Donation quantity/expenditure | Data annotations require positive values | Campaign, movement and expenditure check constraints; no DonationRecord quantity check found | Automated API and SQL validation |
| Campaign target/dates | Controller and data validation | `CK_DonationCampaigns_TargetAndDates` | Automated API and SQL validation |
| Transaction atomicity/concurrency | Serializable transactions and ExecuteUpdate | SQL Server transaction behaviour | Partial automated coverage; full SQL concurrency not claimed |

## Backend rule coverage matrix

| Item | Status | Evidence |
|---|---|---|
| Negative resource stock API rejection | Tested | Resource inventory DTO range and isolated API suite |
| Zero/negative allocation API rejection | Tested | `Allocation_rejects_zero_and_insufficient_stock_without_deducting_inventory` |
| Insufficient stock and request over-allocation | Tested | Allocation endpoint returns Conflict without deduction |
| Logistics/authorization permissions | Tested | Role matrix and operational recommendation API tests |
| Human approval before allocation | Tested | Pre-approval allocation returns Conflict |
| Duplicate/repeated allocation status | Tested | Same-cancel-status request returns NoContent |
| Cancellation stock restoration | Tested | Cancel restores stock once |
| Delivered status fulfilment | Tested | Dispatch and fulfilment-related operational tests |
| SQL Server concurrent overselling | Untested live-SQL | Implementation uses Serializable plus conditional update |
| SQL Server duplicate stock deduction under concurrent POST | Untested live-SQL | No dedicated database uniqueness/status constraint |
| Direct negative stock write prevention | Untested by constraint | Negative writes can be detected, not prevented |
| Direct zero allocation write prevention | Untested by constraint | Negative tests detect direct writes without prevention |

## Database enforcement gap

The API is a normal application-level defence for negative inventory and allocation quantities. It is not the strongest database defence:

- `ResourceInventories.QuantityAvailable` has a data annotation range but no EF/SQL check constraint.
- `ResourceAllocation.QuantityAllocated` has a data annotation range but no EF/SQL check constraint.
- Direct SQL or another untrusted database client can still insert or update invalid values unless separate constraints are added.
- The existing shelter occupancy and donation constraints provide stronger database protection for those modules.

A recommended follow-up schema change, subject to cross-module approval, is:

```sql
ALTER TABLE dbo.ResourceInventories
ADD CONSTRAINT CK_ResourceInventories_QuantityAvailable
CHECK (QuantityAvailable >= 0);

ALTER TABLE dbo.ResourceAllocations
ADD CONSTRAINT CK_ResourceAllocations_QuantityAllocated
CHECK (QuantityAllocated > 0);
```

This recommendation is not yet applied. It requires migration ownership, compatibility review and explicit approval because existing direct-write tooling or legacy test data could contain zero or negative values.

## Detailed constraint migration proposal

### Proposed EF Core configuration

Add this table configuration to `ApplicationDbContext.OnModelCreating` after the resource and request relationships:

```csharp
modelBuilder.Entity<ResourceInventory>()
    .ToTable(table => table.HasCheckConstraint(
        "CK_ResourceInventories_QuantityAvailable",
        "[QuantityAvailable] >= 0"));

modelBuilder.Entity<ResourceAllocation>()
    .ToTable(table => table.HasCheckConstraint(
        "CK_ResourceAllocations_QuantityAllocated",
        "[QuantityAllocated] > 0"));

modelBuilder.Entity<ResourceRequest>()
    .ToTable(table => table.HasCheckConstraint(
        "CK_ResourceRequests_Quantity",
        "[Quantity] > 0"));
```

The implementation must be submitted through a new EF Core migration with an updated model snapshot and designer file.
Do not add the constraints directly to `HumanitarianCrisisDB_Schema.sql` as a substitute for the migration.

### Exact SQL expected in the migration

```sql
ALTER TABLE [dbo].[ResourceInventories] WITH CHECK
ADD CONSTRAINT [CK_ResourceInventories_QuantityAvailable]
CHECK ([QuantityAvailable] >= 0);

ALTER TABLE [dbo].[ResourceAllocations] WITH CHECK
ADD CONSTRAINT [CK_ResourceAllocations_QuantityAllocated]
CHECK ([QuantityAllocated] > 0);

ALTER TABLE [dbo].[ResourceRequests] WITH CHECK
ADD CONSTRAINT [CK_ResourceRequests_Quantity]
CHECK ([Quantity] > 0);
```

### Existing-data validation

Before applying the migration:

```sql
SELECT COUNT(*) AS NegativeInventoryRows
FROM dbo.ResourceInventories
WHERE QuantityAvailable < 0;

SELECT COUNT(*) AS NonPositiveAllocationRows
FROM dbo.ResourceAllocations
WHERE QuantityAllocated <= 0;

SELECT COUNT(*) AS NonPositiveRequestRows
FROM dbo.ResourceRequests
WHERE Quantity <= 0;
```

All three counts must be zero. The test database should pass the same checks before migration.
No automatic deletion or rewriting of invalid records is proposed.

### Compatibility risks

- Existing direct SQL or legacy API clients may insert negative or zero quantities and would receive SQL error 547.
- Inventory may legitimately reach exactly zero; the proposed inventory constraint permits zero.
- Legacy allocation or resource-request records expected to contain zero may block migration.
- Cancellation/restoration must never make stock negative.
- The allocation update currently deducts stock only after checking `QuantityAvailable >= input.Quantity`, so the check remains compatible.
- API DTO ranges are already consistent with the proposed constraints.

### Rollback strategy

The migration `Down` method should drop the three constraints. If migration application fails, EF should stop at
the migration transaction boundary and the original data should remain unchanged unless partial SQL
execution has already occurred. Revalidate the original test database and constraint counts after rollback.

### Affected files

Approval would require:

- `backend/Data/ApplicationDbContext.cs`
- a new `backend/Data/Migrations/<timestamp>_AddResourceQuantityConstraints.cs`
- matching migration designer file
- `backend/Data/Migrations/ApplicationDbContextModelSnapshot.cs`
- a final update to `database/schema/HumanitarianCrisisDB_Schema.sql`
- rerun of the resource, advanced and negative test scripts

## Backup and recovery

- Completed and previously verified manually: the original database was backed up using a full copy-only SQL Server backup with checksum; the backup was verified and restored to `HumanitarianCrisisDB_Test`.
- The restored test database was updated from 11 to 12 EF Core migrations. Both databases were confirmed ONLINE, and `DBCC CHECKDB` completed on the test database without reported errors.
- That 12-migration result is historical. After integration of the upstream data migration, a fresh copy-only backup with checksum was made for `HumanitarianCrisisDB_Test`, `RESTORE VERIFYONLY ... WITH CHECKSUM` succeeded, and the isolated database was updated from 12 to 13 migrations.
- The new 13-migration history and latest ID were compared against all migration source IDs; there are no pending migrations. The current schema remains 40 tables, 40 primary keys, 43 foreign keys, 6 check constraints, and 102 indexes because the latest migration is data-only.
- A post-migration `DBCC CHECKDB` on `HumanitarianCrisisDB_Test` completed with no reported errors.
- These are actual local backup/restore and integrity checks, not a claim that a formal disaster-recovery exercise, timed recovery objective, or production failover was performed.
- Before future database changes or restores, create a SQL Server full copy-only backup with checksum and verify it.
- Keep synthetic test scripts restricted to `HumanitarianCrisisDB_Test`.
- Restore a copy into a separate test database before migration or data-test work.
- Confirm `DBCC CHECKDB` on the test database.
- Do not commit MDF/LDF or backup files.
- Restore only after checking database name, server instance and backup file ownership.

## Automated verification

Before the latest upstream integration, the prepared contribution branch passed 208 tests; this is a historical result.
After fast-forwarding to the current `origin/main`, the full isolated suite was rerun:

```powershell
dotnet test tests/HumanitarianCrisis.Api.Tests/HumanitarianCrisis.Api.Tests.csproj
```

Current result: 210 passed, 0 failed, 0 skipped.

The allocation-specific verification command was:

```powershell
dotnet test tests/HumanitarianCrisis.Api.Tests/HumanitarianCrisis.Api.Tests.csproj --filter "FullyQualifiedName~OperationalRecommendationsApiTests" --no-restore
```

Current result: 5 passed, 0 failed, 0 skipped. The allocation tests verify approval, dispatch, zero-quantity rejection, stock-shortage atomicity, and single cancellation stock restoration.

The test harness creates a fresh temporary SQLite file, sets startup migration off, replaces email with a capture sender, supplies empty VAPID settings, and does not use either SQL Server database. Web-push tests use fake senders/HTTP handlers; no external notification delivery is enabled.

## Screenshot evidence checklist

1. Git branch and working tree showing `feature/member3-database-final` and only the six intended Member 3 files.
2. SQL Server test database name and `DB_NAME()` result.
3. Advanced validation result set with all structure checks PASS.
4. Migration history showing latest migration `20261126190729_AddOfficialProvinceDistrictNames`.
5. Resource validation result set showing all checks PASS or explicitly NO DATA.
6. Full dotnet test terminal result showing 210 passed, 0 failed, 0 skipped on the updated contribution branch.
7. ER diagram rendered in Markdown or the final report.
8. Git diff limited to the reviewed Member 3 files.

## Coursework evidence continuation

Evidence numbering starts at Evidence 20:

| Evidence | Screenshot/title | Exact output or screen | Proves |
|---|---|---|---|
| 20 | Isolated test suite result | `Passed: 210, Failed: 0, Skipped: 0` | Full safe test suite passes in temporary SQLite infrastructure after integration update |
| 21 | Allocation API tests | `OperationalRecommendationsApiTests`: 5 passed, 0 failed, 0 skipped | Approval, dispatch, negative quantity, shortage rollback, and cancellation restoration |
| 22 | EF migration list | 13 migration IDs, latest `20261126190729_AddOfficialProvinceDistrictNames` | Migration order is complete and matches the updated repository |
| 23 | Advanced SQL validation | 40 tables, 40 PK, 43 FK, 6 checks, 102 indexes, 13 migrations | Test database structure is intact |
| 24 | Migration-history validation | Expected latest migration issue count 0; source/history IDs match | Latest migration is applied and none are pending |
| 25 | Resource validation summary | 10/10 PASS; rice 500 kg; shelter 150 spaces | Resource, shelter and donation data rules pass |
| 26 | Reproducible negative test script | Negative stock and zero-allocation detection; shelter/campaign constraint prevention; rollback complete | Missing resource-quantity checks are detected rather than misrepresented as database-enforced |
| 27 | Rollback verification | Stock 500.00, capacity 200, target 100000.00 | Negative-test changes did not persist |
| 28 | Original database marker check | Five marker counts all 0 | Original database received no synthetic Member 3 records |
| 29 | ER diagram | Mermaid diagram rendered | Actual Member 3 modules and relationships are documented |
| 30 | Git diff/security review | Only Member 3 files and no secrets/backups | Coursework contribution is isolated and safe |

## SQL Server concurrency evidence

A repeatable E2E test already exists in `tests/e2e/e2e-api.mjs`. It creates one isolated
`HUMANAID_E2E_<date>_<nn>` database and sends two allocation POST requests concurrently for the same
stock. The check requires exactly one 201 and one 409, then verifies that the inventory is reduced once.
The harness uses configured VAPID keys and sends a web-push test, so it does not meet the requirement to
disable all external notification delivery.

Repository evidence previously records this check passing as part of an isolated 173/173 SQL Server
browser E2E run on `HUMANAID_E2E_20261126_12`.

A fresh rerun was not claimed in this final audit. `sqlcmd -S localhost` could not reach SQL Server
because this environment exposes the active instance as `.\SQLEXPRESS`; the new E2E database name
`HUMANAID_E2E_20261127_01` was verified absent. The existing E2E script hardcodes `Server=localhost`,
and its web-push test requires external notification settings. A configurable isolated SQL Server
connection and a no-delivery push test would require a shared harness change; that change was not
approved and was not made.

## Remaining limitations

- Full concurrent overselling testing against SQL Server Express was not completed; the existing implementation uses Serializable transactions and conditional stock updates.
- Automatic database-level prevention does not exist for every resource and donation quantity; DTO/API validation prevents normal writes, while some fields remain detectable only through SQL validation.
- SQL validation is not an atomic synthetic negative-test suite and must be kept separate from write tests.

## Coursework requirement audit

The university delivery plan requires database relationships, migration verification, test evidence, backup/recovery, and an editable ER diagram. Current Member 3 status:

- Database architecture and setup: complete.
- EF Core migration verification: complete for all 13 migrations on `HumanitarianCrisisDB_Test`.
- SQL schema reference: complete and consistent by 40-table count with the test database.
- Resource/shelter/donation validation: complete.
- API negative and business-rule coverage: substantially complete; live SQL concurrent overselling remains an explicit limitation.
- Local backup, verification and isolated restore: completed and manually verified; formal disaster-recovery/failover exercise: not performed.
- Screenshot evidence: checklist prepared; no screenshots are fabricated.
- Academic report wording and final submission: outside repository implementation and awaiting the team's verified coursework report process.
