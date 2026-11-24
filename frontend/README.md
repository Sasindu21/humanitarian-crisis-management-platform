# HUMANAID frontend

The React frontend is integrated in this repository with the ASP.NET Core API and SQL Server backend. For the complete local application, use the repository-root [single-command startup](../README.md#local-installation-and-startup) and [operations guide](../docs/HUMANAID-operations.md).

## Run locally

Install Node.js 24 or newer. For frontend-only development, start the API with an isolated SQL Server database and synthetic accounts. The operations guide covers migrations and role setup.

```powershell
cd frontend
npm ci
npm run dev
```

The development proxy sends `/api` to the backend's default HTTP address, `http://localhost:5083` (see `backend/Properties/launchSettings.json`). Set `HUMANAID_API_TARGET` in the terminal or `.env.local` to use a different address. To deploy `dist`, serve the frontend and API under the same HTTPS origin and route `/api/*` to ASP.NET Core. The API needs outbound HTTPS access to `was.meteo.gov.lk` for official advisories.

Public signup creates a Viewer. A user signs in again after an administrator grants a new role. The API enforces access independently of navigation.

## Coursework workflows

| Workspace | Available workflow |
| --- | --- |
| Citizen | Submit incident and assistance reports, see own request history and notices |
| Coordination | Review cases, approve/override/reject/defer recommendations, reserve stock and record dispatch/delivery |
| Inventory | Register resource types and search, add, edit or delete stock records without linked allocations |
| Shelters | Browse recorded availability, register and edit sites, place and release groups |
| Volunteers | Manage an own profile and complete assignments. Verify and assign volunteers with staff access. |
| Organizations | Register organizations, record contributions received externally, and view aggregate counts |
| Location | Search nine provinces and 25 districts, select or zoom a district, inspect public shelter locations |
| Analytics | Staff-only database-backed KPIs and aggregate charts/tables for crisis, resource, shelter, volunteer, donation and triage activity; date, province, district and report-status filters; CSV and print |
| Alerts | Official weather feed in English, Sinhala, and Tamil, plus account-specific assistance updates |
| Admin | Grant Coordinator or Volunteer to a registered account |

The UI shows service feedback when an API is unavailable. Official contact links and the bundled district map remain available after sign-in. Donations are recorded manually, directions open in OpenStreetMap, and case notices appear in the app.

The Admin and Coordinator dashboard's analytics view uses the authorized `GET /api/operations-analytics` endpoint. It reads existing records and requires no migration. See [operations analytics and reporting](../docs/OPERATIONS-ANALYTICS.md) for role access, filters, aggregation scope, and metric interpretation.

## Verify

```powershell
npm run lint
npm test
npm run build
```

GitHub Actions runs these checks. Use the operations guide for browser acceptance at desktop and mobile widths, including role access, keyboard navigation, empty and failed requests, and alert fallback.

The optional AI training demo is not part of this integrated repository or production workflow. **AI triage review** uses the authenticated API and its SQL audit history.

### Sources

- District names and provinces follow the [Sri Lanka 2024 census, table 3.2](https://www.statistics.gov.lk/Resource/en/Population/CPH_2024/CPH2024_Final_Eng.pdf).
- Reference boundaries use a simplified [geoBoundaries LKA ADM2 snapshot](https://github.com/wmgeolab/geoBoundaries/tree/9469f09/releaseData/gbOpen/LKA/ADM2), © OpenStreetMap contributors and Wambacher, [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/).
- Weather data comes from the [Department of Meteorology CAP RSS](https://was.meteo.gov.lk/api-docs).
