# HUMANAID frontend

The React workspace covers citizen crisis and assistance intake, coordinator and administrator operations, and volunteer profiles and assignments. Use the companion `feature/operations-api-20261118` checkout for ASP.NET Core and SQL Server.

## Run locally

Install Node.js 24 or newer. Run the companion API with a disposable database and synthetic test accounts. The operations guide covers migrations and role setup. [HUMANAID operations guide](https://github.com/Sasindu21/humanitarian-crisis-management-platform/blob/feature/operations-api-20261118/docs/HUMANAID-operations.md)

```powershell
cd frontend
npm ci
npm run dev
```

The development proxy sends `/api` to `http://localhost:5000`. Set `HUMANAID_API_TARGET` in the terminal or `.env.local` to use a different address. To deploy `dist`, serve the frontend and API under the same HTTPS origin and route `/api/*` to ASP.NET Core. The API needs outbound HTTPS access to `was.meteo.gov.lk` for official advisories.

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
| Alerts | Official weather feed in English, Sinhala, and Tamil, plus account-specific assistance updates |
| Admin | Grant Coordinator or Volunteer to a registered account |

The UI shows service feedback when an API is unavailable. Official contact links and the bundled district map remain available after sign-in. Donations are recorded manually, directions open in OpenStreetMap, and case notices appear in the app.

## Verify

```powershell
npm run lint
npm test
npm run build
```

GitHub Actions runs these checks. Use the operations guide for browser acceptance at desktop and mobile widths, including role access, keyboard navigation, empty and failed requests, and alert fallback.

The optional **AI training demo** is a separate loopback Development exercise. Run the `feature/ai-testing` service at `http://127.0.0.1:5098` with `DemoMode=true` and a scratch `DemoDataPath`. Start Vite with `VITE_HUMANAID_TRIAGE_DEMO=true` and open it on loopback. The training demo uses built-in examples and a separate data store. **AI triage review** uses the authenticated API and its SQL audit history.

### Sources

- District names and provinces follow the [Sri Lanka 2024 census, table 3.2](https://www.statistics.gov.lk/Resource/en/Population/CPH_2024/CPH2024_Final_Eng.pdf).
- Reference boundaries use a simplified [geoBoundaries LKA ADM2 snapshot](https://github.com/wmgeolab/geoBoundaries/tree/9469f09/releaseData/gbOpen/LKA/ADM2), © OpenStreetMap contributors and Wambacher, [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/).
- Weather data comes from the [Department of Meteorology CAP RSS](https://was.meteo.gov.lk/api-docs).
