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
  - Mannar is stored as මන්නාරම, the spelling printed in the table's Mannar DS row and in the MOHA register. The district heading prints මන්නාරම්. This was corrected at the owner's request by migration `20261126201959_CorrectMannarSinhalaName`, which replaces only that exact previous value.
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

### Official Tamil GN division names (Ministry of Home Affairs)

- **Source:** Ministry of Home Affairs LIFe code register, http://moha.gov.lk:8090/lifecode. Each district's GN list (`views/rpt_gn_list.php`) returns the LIFe code, GN code and the Sinhala, Tamil and English names.
- **Retrieval:** all 25 district lists were retrieved directly on 27 November 2026, one request per district. They hold 14,020 rows, and their SHA-256 checksums are archived with the HTML. Every official row is accounted for: 11,917 imported plus 2,103 excluded equals 14,020. An earlier note said 14,019; that figure came from a line count that missed the file's last row, which has no trailing newline.
- **Supplementary dataset:** `vinodliyanage/lk-moha-gn-village-dataset` (commit `4ccff3a`, MIT licence for the scraper code) is an unofficial scrape of the same register. It was used only as a cross-check: 12,332 rows are identical in English and Tamil to the live official lists. Values were taken from the official lists, not the copy.
- **Permitted use and attribution:**
  - The MOHA register publishes no licence or terms of use.
  - The DCS website states only "@ All Rights Reserved", with no reuse licence or attribution rule (checked 27 November 2026).
  - The names are factual identifiers of public administrative units. They are redistributed here only as reference data, with the source cited in this document, in `backend/Data/Reference/README.md` and in each reference file.
  - COD-AB remains under CC BY-IGO.
  - If formal clearance is required before public hosting, request it from DCS (dgcensus@statistics.gov.lk) and the Ministry of Home Affairs.
- **Matching rules.** A Tamil name is accepted only when all of these hold:
  1. The LIFe code `p-d-ds-gn` maps to the same COD-AB GN code `LKpdDDGGG`.
  2. The GN sits under the same DS code. The parent is checked by code, because DS English names differ by romanisation or alias, for example Polpithigama/Polpitigama and Hanwella/Seethawaka.
  3. Either the English GN name agrees, ignoring case and punctuation (tier A, 11,179), or the Sinhala name is identical (tier B, 738).
  4. The Tamil value contains only Tamil script, plus single A/B-style letters that also appear in the English name.
  5. No other GN in the same DS has the same Tamil name.
  6. The DS division has at least 60% name agreement overall, which guards against code-numbering differences.
- **Normalisation:** invisible zero-width and direction marks (U+200B–U+200F, U+FEFF) and repeated spaces were removed from 2,126 accepted names. No letters were changed.
- **Result:**
  - 11,917 of 13,978 GN divisions (85.26%) have a verified official Tamil name.
  - The other 2,061 (14.74%) show their English name as the documented fallback; the UI says "No verified official Tamil name; the English name is used."
  - No IDs, English or Sinhala names, codes or relationships were changed, and no Tamil name was guessed, translated or generated.
- **Excluded records** (2,103), each listed with its reason in `backend/Data/Reference/lka-gn-tamil-names-excluded.csv`:

  | Reason | Records |
  |---|---|
  | English and Sinhala names both differ from the official record | 1,146 |
  | The official LIFe code has no matching GN code here (MOHA lists 14,020 GN divisions; COD-AB lists 13,978 usable ones) | 638 |
  | The DS division fell below the agreement threshold | 219 |
  | Stray quotes or unexpected characters in the official Tamil value | 64 |
  | Duplicate Tamil names within a DS | 36 |

- **No official record:** 596 of our GN codes have no row in the official lists. They are listed in `lka-gn-tamil-names-no-official-record.csv`.
- **How databases get the names:** migration `20261126194437_AddMohaGnTamilNames` fills existing databases from the embedded `lka-gn-tamil-names-moha-lifecode.csv`. It writes only where Tamil is empty and the English name is byte-identical. The administrator DS/GN import fills the same names in a new database.
- **Caution:** MOHA's own data contains spelling variants and typos. Its district list has, for example, யாழ்பாணம் and இரத்திணபுரி, and its GN names include வெல்லவத்தை where the common form is வெள்ளவத்தை. The names are stored as officially published, and a native-speaker review is recommended.

### Province/district spelling concerns, compared with MOHA

| District | DCS Table 1.2 (stored) | MOHA register | Outcome |
|---|---|---|---|
| Kegalle (Tamil) | கேகாலை | கேகாலை | Confirmed |
| Mannar (Sinhala) | මන්නාරම් (district heading); මන්නාරම (DS row) | මන්නාරම | **Corrected to මන්නාරම** (owner decision, 27 November 2026) |
| Kurunegala (Tamil) | குருனாகல் | குருணாகலை | The two official sources disagree, and neither uses the common form குருநாகல். Unchanged; needs native-speaker or authority confirmation |

**DS and GN name coverage (live database, counted with `DATALENGTH`):**
- DS divisions: all 339 have Sinhala and Tamil names.
- GN divisions: all 13,978 have Sinhala names, and 11,917 have Tamil names, as described above.
- 530 GN rows with conflicting Sinhala spellings remain unverified.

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
