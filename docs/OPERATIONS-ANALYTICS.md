# Operations analytics and reporting

The staff dashboard includes an aggregate analytics view for Admin and Coordinator accounts. It reads existing SQL Server-backed records through `GET /api/operations-analytics`; it does not add schema objects or apply migrations.

## Access and filters

The endpoint requires a valid bearer token with the `Admin` or `Coordinator` role. It returns aggregate operational values only; donor names, citizen descriptions, volunteer identities, and case notes are not included. Responses are marked non-cacheable.

Supported query parameters:

| Parameter | Meaning |
| --- | --- |
| `from`, `to` | Inclusive UTC calendar dates, defaulting to the last 30 dates. A range can contain at most 366 dates. |
| `provinceId`, `districtId` | Existing administrative IDs. The district must belong to the selected province when both are supplied. |
| `reportStatus` | Filters crisis-report charts and report-related KPIs only. Omit it or use `All` for every report status. |

Invalid dates and unknown or inconsistent location IDs return HTTP 400. Anonymous requests return 401 and non-staff accounts return 403.

## Metrics and interpretation

The response contains crisis reports by type, severity, status, and date; assistance requests by status, date, province, and district; inventory and shortages by resource type and unit; allocations by status and unit; shelter capacity and occupancy by district; volunteer availability and assignments; campaign progress; donations, material movements, received financial contributions and expenditures; and AI recommendation states and human review actions.

Date filters apply to records with corresponding event timestamps. Regional filtering is based on linked administrative records; reports or requests without a linked GN division cannot be attributed to a region. Shelters and volunteer profiles use their recorded district fields. Inventory, shelter capacity, and current volunteer availability are current snapshots, not historical snapshots for the selected date range. Quantities remain grouped by unit and money remains grouped by currency. Only financial donations with `Received` status contribute to received-donation totals; expenditures are grouped by approval status.

The shortage estimate compares current stock with open request quantities, subtracting active allocations, grouped by the recorded resource/request type and unit. It is an operational estimate, not an automatic allocation instruction. Analytics never approves recommendations, allocates stock, or dispatches resources.

## Local verification

Run the API from the backend launch profile and use an authenticated Admin or Coordinator token in [OperationsAnalytics.http](../backend/OperationsAnalytics.http). Automated API tests use fresh in-memory SQLite databases, synthetic Identity accounts, and no SMTP or external database. No migration is required for analytics.

The frontend provides responsive aggregate charts and tables, loading/error/empty states, CSV download, and browser printing. CSV string values that could be interpreted as spreadsheet formulas are escaped.
