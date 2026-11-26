# Location Directory and Mapping

## Administrative directory

The existing district directory remains the display source for Sri Lanka's nine provinces and 25 districts. Province and district names reference the Department of Census and Statistics' 2024 census table 3.2. District boundary identifiers and shapes use the pinned geoBoundaries ADM2 dataset already in the frontend. The application does not invent DS or GN division names, translations, codes, or coordinates.

An Admin can import missing province and district rows from the bundled reference list using **Import missing official provinces and districts** in the directory. The operation is idempotent and inserts only codes not already present; it does not overwrite existing records.

### Official Sinhala and Tamil province and district names

All 9 provinces and 25 districts carry official Sinhala and Tamil names.

- **Source:** Department of Census and Statistics, *Statistical Abstract 2023*, Table 1.2 "Land area by Province, District and Divisional Secretariat Division". The table is trilingual; its data comes from the Survey Department. URL: https://www.statistics.gov.lk/abstract2023/CHAP1/1.2.pdf
- **Reference file:** the names are recorded with the citation and transcription notes in `backend/Data/Reference/lka-province-district-names-dcs-2023.json`. The backend (`OfficialAdministrativeNames`) and the frontend (`officialPlaceNames.js`) are tested against this file.
- **Transcription:**
  - Sinhala comes from the PDF's Unicode text layer, with the vowel signs that extraction doubles removed.
  - Tamil comes from the PDF's Bamini (legacy font) text layer, decoded to Unicode.
  - Every name was compared with the rendered page.
  - The generic words "Province" and "District" are omitted, matching the stored English names.
- **Notes from the source:**
  - Mannar's district heading prints මන්නාරම් (with hal kirima).
  - Kurunegala is printed குருனாகல் (with ன) in both its district and DS rows. The common form is குருநாகல். It is kept as printed, and a native-speaker review is recommended.
  - Kegalle's Tamil district heading is corrupt in the text layer, so கேகாலை comes from the table's Kegalle DS row.
- **How existing databases get the names:** migration `20261126190729_AddOfficialProvinceDistrictNames` fills them, matched by code. It only fills empty fields; English names, codes, IDs, relationships and any recorded name are never changed. Its `Down` clears only the exact values it wrote.
- **New databases:** the administrator import fills the names when it inserts the rows.
- **The other two sources:** the Pocket Book 2024 (Sinhala/Tamil) page and the CPH 2024 reports could not be read locally. The Pocket Book page exceeds 10 MB, and no PDF renderer is installed for the 24 MB census Tamil report. They were therefore not used as a second check.

**Collation caution.** The database default collation `SQL_Latin1_General_CP1_CI_AS` gives Sinhala characters no sort weight.
- `N'යාපනය' = N''` is true, so emptiness must be tested with `DATALENGTH` and equality with a binary collation.
- Sinhala `LIKE` ignores vowel signs. A search for වැල්ලවත්ත therefore matched 12 GN divisions instead of 3.
- DS/GN searches now compare Sinhala and Tamil names with `Latin1_General_100_CI_AS` on SQL Server.

The website shows province and district names in the selected language, everywhere they appear:
- the location directory and its search, which accepts English, Sinhala or Tamil;
- crisis area dropdowns, the reports table and the dashboard;
- the map popups;
- analytics filters and tables;
- announcements;
- the shelter, volunteer, triage and organisation lists.

Free text is translated only when it is exactly an official name. DS and GN dropdowns use the stored Sinhala and Tamil names, falling back to English where no name is recorded.

**DS and GN name review (live database, counted with `DATALENGTH`):**
- DS divisions: all 339 have Sinhala and Tamil names.
- GN divisions: all 13,978 have Sinhala names. None has a Tamil name, because the COD-AB source contains none and no official Tamil GN list is bundled. 530 GN rows with conflicting Sinhala spellings remain unverified.

An earlier report of one DS division and 30 GN divisions without Sinhala names was a collation artefact.

DS and GN divisions are not seeded because the repository contains no verified national data set for those levels. Admins can add records only with all three supplied-language names, a code, and an HTTPS URL on a `.gov.lk` host. New records remain hidden from non-admin directory searches until an Admin checks the cited source and explicitly verifies the record. Editing a verified record clears its verified state. The domain check validates the URL host; it does not automatically verify the page contents.

The optional COD-AB v03 import is a reviewed 2022 baseline rather than a current national register.
It supplies 339 DS and 13,978 usable GN rows, while the Department of Census and Statistics' 2024
administrative-structure report records 340 DS and 14,008 GN divisions. The application therefore
does not claim complete current coverage. All imported GN Tamil names remain null because the source
contains none, and 530 Sinhala-conflict rows remain unverified for administrator review.

The cascading directory selects province, district, DS division, and GN division from parent IDs. Search covers names and codes at each level. Existing divisions predating the verification fields are treated as unverified until reviewed.

## OpenStreetMap

The map uses OpenStreetMap standard tiles with visible attribution and the existing district polygons. Do not bulk-download, prefetch, or proxy OSM tiles; follow the [OpenStreetMap tile usage policy](https://operations.osmfoundation.org/policies/tiles/).

Active incidents are aggregated by verified GN division's district. The API returns only district code/name, crisis type, highest severity, and incident count; it omits report titles, free-text descriptions, exact addresses, requester identity, GN names, and coordinates. The map places a marker at a representative point derived from the district boundary and explicitly labels it approximate.

Shelter map entries contain only public coordinates, district, suitability text, and remaining capacity; private shelter address fields are not returned by the map API. Inventory coordinates are optional, range-checked for Sri Lanka, and never visible on the public map unless an authorized staff member marks that record as a public collection point. Public collection markers omit stock quantities and inventory names; Admins and Coordinators can see staff-only mapped stock.

Browser location is requested only after the user activates **Use my location**. It remains in page memory, is not submitted to the backend or persisted, and is used only for client-side straight-line distance estimates and an optional OpenStreetMap directions link. Road distance and travel time may differ. The app does not geocode free-text citizen addresses.

## Database and operations

Migration `AddAdvancedLocationAndMapping` makes existing province/district translation columns nullable, adds official-source and verification metadata for DS/GN entries, and adds optional validated coordinates plus a public-location flag to resource inventory. Existing location rows receive the safe unverified/default-private state; no administrative division records are fabricated or backfilled.

The migration `20261124095010_AddAdvancedLocationAndMapping` was applied after the volunteer/donation migration and remains recorded in the preserved `HumanitarianCrisisDB` migration history. For any other environment, review and apply the migration through the approved EF Core deployment process before enabling schema-dependent API routes. EF Core migrations remain authoritative.

See [`backend/LocationManagement.http`](../backend/LocationManagement.http) for API examples.
