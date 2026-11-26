# HUMANAID Member 3 Database ER Diagram

This diagram is based on the EF Core model, migration snapshot and SQL Server schema. It includes the
Member 3 resource, shelter and donation modules together with their relevant integration relationships.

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

    RESOURCE_TYPE ||--o{ RESOURCE_INVENTORY : stocked_as
    RESOURCE_INVENTORY ||--o{ RESOURCE_ALLOCATION : provides
    EMERGENCY_REQUEST ||--o{ RESOURCE_ALLOCATION : receives
    EMERGENCY_REQUEST o|--o{ RESOURCE_REQUEST : receives
    RESOURCE_TYPE o|--o{ RESOURCE_REQUEST : requested
    SHELTER o|--o{ RESOURCE_REQUEST : requests
    RELIEF_ORGANIZATION o|--o{ RESOURCE_REQUEST : may_receive

    SHELTER ||--o{ SHELTER_PLACEMENT : receives
    EMERGENCY_REQUEST ||--o{ SHELTER_PLACEMENT : places

    RELIEF_ORGANIZATION ||--o{ DONATION_RECORD : submits
    DONATION_CAMPAIGN o|--o{ DONATION_RECORD : collects
    EMERGENCY_REQUEST o|--o{ DONATION_RECORD : may_support
    DONATION_RECORD ||--o{ DONATION_MOVEMENT : has
    EMERGENCY_REQUEST o|--o{ DONATION_MOVEMENT : receives
    DONATION_CAMPAIGN o|--o{ DONATION_EXPENDITURE : funds
    EMERGENCY_REQUEST o|--o{ DONATION_EXPENDITURE : may_support

    APPLICATION_USER ||--o| VOLUNTEER_PROFILE : owns
    VOLUNTEER_PROFILE ||--o{ VOLUNTEER_ASSIGNMENT : receives
    EMERGENCY_REQUEST ||--o{ VOLUNTEER_ASSIGNMENT : assigns
    VOLUNTEER_ASSIGNMENT ||--o{ VOLUNTEER_ASSIGNMENT_AUDIT : records

    EMERGENCY_REQUEST ||--o| TRIAGE_RECOMMENDATION : has
    EMERGENCY_REQUEST ||--o{ REQUEST_HISTORY_ENTRY : has
    EMERGENCY_REQUEST o|--o{ EMERGENCY_REQUEST : merged_into

    APPLICATION_USER {
        string Id PK
        string FullName
        string Email
        datetime2 CreatedAt
    }
    CRISIS_REPORT {
        int Id PK
        int ProvinceId FK
        int DistrictId FK
        string Status
        string CrisisType
    }
    EMERGENCY_REQUEST {
        int Id PK
        string RequesterUserId FK
        int CrisisReportId FK
        int GNDivisionId FK
        int MergedIntoRequestId FK
        decimal QuantityRequested
        string UnitOfMeasure
        string Status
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
        int GNDivisionId FK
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
        datetime AllocatedAt
    }
    RESOURCE_REQUEST {
        int Id PK
        int ResourceTypeId FK
        int ShelterId FK
        int EmergencyRequestId FK
        int ReliefOrganizationId FK
        decimal Quantity
        string Status
    }

    SHELTER {
        int Id PK
        string Name
        string District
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

    RELIEF_ORGANIZATION {
        int Id PK
        string Name
        string District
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
        int EmergencyRequestId FK
        decimal Quantity
        string Status
    }
    DONATION_MOVEMENT {
        int Id PK
        int DonationRecordId FK
        int EmergencyRequestId FK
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
    CASE_NOTIFICATION {
        int Id PK
        string UserId "No database FK"
        int EmergencyRequestId "No database FK"
        string Message
        datetimeoffset CreatedAt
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
```

`CaseNotifications.UserId` and `CaseNotifications.EmergencyRequestId` are scalar columns but have no database
foreign-key constraints in the current EF model/migrations; they are intentionally not drawn as relationships.
All drawn edges correspond to actual migration/database foreign keys, with optionality based on nullable FK columns.
